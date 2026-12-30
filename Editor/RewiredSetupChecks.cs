using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

using UnityEditor;

using TMPro;

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Wagenheimer.RewiredHelper.Editor
{
    /// <summary>
    /// Scene-setup checks shared by the Dashboard audit and the manager's Inspector, so both always agree.
    /// Every failing check carries a one-click fix when one exists.
    /// </summary>
    internal static partial class RewiredSetupChecks
    {
        private const string Category = "Scene Setup";
        private const string GlyphHelperTypeName = "Rewired.Glyphs.UnityUI.UnityUITextMeshProGlyphHelper";
        private const string I2SpecializationPath = "Assets/I2/Localization/Scripts/Configurables/SpecializationManager.cs";

        // Titles other views look up (the Checklist marks its items as verified when these pass).
        internal const string HelperActionsTitle = "Rewired actions read by the helper exist";
        internal const string EventSystemActionsTitle = "Rewired actions used by the Event System exist";
        internal const string CursorImportTitle = "Custom cursor texture import settings";
        internal const string CursorOptionTitle = "Custom Cursor option follows the input device";
        internal const string GamepadReachableTitle = "Legacy Input is reachable by every device";
        internal const string OnScreenKeyboardTitle = "On-Screen Keyboard for gamepad text input";
        internal const string KeyboardOwnsBackTitle = "Back button is safe while typing on the on-screen keyboard";
        internal const string ManagerElsewhereTitle = "Rewired Helper lives in another scene";
        internal const string InputManagerPersistsTitle = "Rewired Input Manager survives scene loads";

        public static void Run(List<AuditResult> results, RewiredInputManager manager)
        {
            var inputManager = DefaultSetupGenerator.FindInputManagerInScene();

            // With a gameplay scene open, every scene check would report "missing" and offer to create a second manager
            // in the wrong scene. Point at the scene that holds it and run only the project-wide checks.
            if (manager == null && inputManager == null && TryReportManagerElsewhere(results))
            {
                RunProjectChecks(results, null);
                return;
            }

            RewiredHelperAudit.Add(results, Category, "Rewired Input Manager in the scene", inputManager != null,
                "Found in the open scene.", "Missing: no Rewired input will be processed.",
                "Creates Rewired's native Input Manager GameObject with a default configuration.",
                "Create Manager", DefaultSetupGenerator.CreateRewiredInputManager);

            RewiredHelperAudit.Add(results, Category, "RewiredInputManager component", manager != null,
                "Component present.", "Missing: input-type tracking, cursor and Escape routing will not work.",
                "Add RewiredInputManager next to the Rewired Input Manager.", "Configure", DefaultSetupGenerator.CreateRewiredInputManager);

            RewiredHelperAudit.Add(results, Category, "Event System uses Rewired's input module", DefaultSetupGenerator.HasRewiredEventSystemInScene(),
                "RewiredStandaloneInputModule active.",
                "Missing: controller UI navigation and Player Mouse will not work (Unity's default module ignores Rewired).",
                "Creates an Event System using Rewired's RewiredStandaloneInputModule.", "Create Event System",
                DefaultSetupGenerator.EnsureRewiredEventSystem);

            CheckInputManagerPersists(results, inputManager);
            CheckEventSystemActions(results);
            CheckHelperActions(results, inputManager);
            CheckDuplicateEventSystems(results);
            CheckCanvas(results);
            CheckLegacyComponent(results, manager);

            if (manager != null)
            {
                CheckCursor(results, manager);
                CheckPlayerMouse(results, manager);
                CheckRuntimeConfiguration(results, manager);
                ControllerHintsSetup.Check(results, Category, manager);
            }

            RunProjectChecks(results, manager);
            CheckOnScreenKeyboard(results, manager);
        }

        /// <summary>Checks that read project files rather than the open scene, so they hold whichever scene is open.</summary>
        private static void RunProjectChecks(List<AuditResult> results, RewiredInputManager manager)
        {
            CheckRewiredInputModulePatch(results);
            CheckProjectCursorCode(results);
            CheckHiddenMousePointer(results);
            CheckProjectCursorScripts(results);
            CheckProjectInputCode(results);
            CheckBackWhileTyping(results);
            CheckProjectLegacyInputReachability(results);
            CheckCustomCursorOptionDeviceAwareness(results);
            CheckLegacyDialog(results);
            CheckLegacyComponents(results);

            CheckGlyphs(results, manager);
            CheckI2(results);
        }

        private static bool TryReportManagerElsewhere(List<AuditResult> results)
        {
            var path = RewiredSceneLocator.FindManagerScenePath();
            if (path == null || RewiredSceneLocator.IsOpen(path)) return false;

            var open = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            results.Add(new AuditResult
            {
                Category = Category,
                Title = ManagerElsewhereTitle,
                Severity = AuditSeverity.Info,
                Detail = $"The open scene '{(string.IsNullOrEmpty(open.name) ? "Untitled" : open.name)}' has no RewiredInputManager; it lives in " +
                         $"'{path}'. Scene checks (Event System, cursor, pause screen, keyboard) are skipped here; only project-wide checks ran.",
                FixHint = "Open that scene and run the audit again to check its setup.",
                FixLabel = "Open " + Path.GetFileNameWithoutExtension(path),
                Fix = () => RewiredSceneLocator.Open(path),
                Target = AssetDatabase.LoadAssetAtPath<SceneAsset>(path),
                AffectsOtherScenes = true
            });
            return true;
        }

        /// <summary>
        /// Games that load scenes in Single mode unload the scene holding the Input Manager. Rewired keeps it with its own
        /// Don't Destroy On Load option; on a child that call is ignored and it survives only through its root.
        /// </summary>
        private static void CheckInputManagerPersists(List<AuditResult> results, Component inputManager)
        {
            if (inputManager == null) return;

            bool? ddol;
            using (var so = new SerializedObject(inputManager))
            {
                var p = so.FindProperty("_dontDestroyOnLoad");
                ddol = p != null && p.propertyType == SerializedPropertyType.Boolean ? p.boolValue : (bool?)null;
            }
            if (ddol == null) return;

            var root = inputManager.transform.root;
            var nested = root != inputManager.transform;
            RewiredHelperAudit.Add(results, Category, InputManagerPersistsTitle, ddol.Value,
                nested
                    ? $"Don't Destroy On Load is on, but the manager is inside '{root.name}': Unity ignores it on a child, so it lives and dies with " +
                      $"'{root.name}'. Fine when that object persists (a DontDestroyOnLoad singleton); otherwise make the manager a root object."
                    : "Root object with Don't Destroy On Load on: it survives scene loads.",
                "Don't Destroy On Load is off: the first Single-mode scene load destroys the Input Manager and all input stops.",
                "Turns on the Input Manager's Don't Destroy On Load option.", "Turn On", () =>
                {
                    if (inputManager == null) return;
                    using var so = new SerializedObject(inputManager);
                    so.FindProperty("_dontDestroyOnLoad").boolValue = true;
                    so.ApplyModifiedProperties();
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(inputManager.gameObject.scene);
                });
        }

        /// <summary>
        /// RewiredInputManager reads MenuButton/BackButton (Escape routing, gamepad Start/B) and MouseLeftButton (tap-to-resume,
        /// "any button"). A project whose Input Manager lacks them gets no gamepad Escape and no resume by button.
        /// </summary>
        private static void CheckHelperActions(List<AuditResult> results, Component inputManager)
        {
            if (inputManager == null) return;

            var available = RewiredUiActionsSetup.ReadActionNames(inputManager);
            if (available == null) return;

            var missing = RewiredUiActionsSetup.HelperActionNames.Where(n => !available.Contains(n)).ToList();
            RewiredHelperAudit.Add(results, Category, HelperActionsTitle, missing.Count == 0,
                "MenuButton, BackButton and MouseLeftButton are defined.",
                $"Missing: {string.Join(", ", missing)}. RewiredInputManager reads them for gamepad Escape (Start/B), tap-to-resume and " +
                "'press any button'; without them those inputs do nothing.",
                "Creates the missing actions and binds them on the Gamepad Template: MenuButton = Start, BackButton = B, " +
                "MouseLeftButton = A. Bind the mouse button in Rewired's editor if you need it. Existing actions are never modified.",
                "Create Helper Actions", () => RewiredUiActionsSetup.EnsureHelperActions(inputManager), AuditSeverity.Warning);
        }

        /// <summary>
        /// A project-local Dialog.cs duplicates the package dialog: it has no gamepad support, does
        /// not feed the modal stack and keeps every prefab pointing at an obsolete script.
        /// </summary>
        private static void CheckLegacyDialog(List<AuditResult> results)
        {
            int scripts = LegacyDialogMigrator.CountLegacyDialogs();

            if (scripts == 0)
            {
                RewiredHelperAudit.Add(results, Category, "Dialogs use the package Dialog", true,
                    "No project-local Dialog.cs found.", null, null, null, null, AuditSeverity.Info);
                return;
            }

            int references = LegacyDialogMigrator.CountLegacySerializedReferences();

            results.Add(new AuditResult
            {
                Category = Category,
                Title = "Legacy Dialog.cs still in the project",
                Severity = AuditSeverity.Warning,
                Detail = scripts + " project-local Dialog.cs found" +
                         (references > 0 ? ", referenced by " + references + " prefab/scene/asset file(s)" : "") +
                         ". The package ships an equivalent Dialog (same fields) that works with the gamepad, " +
                         "the modal stack and the on-screen keyboard.",
                FixHint = "Migrate: deletes the project Dialog.cs, repoints every serialized reference to the package " +
                          "Dialog and adds 'using Wagenheimer.RewiredHelper.UI;' to the scripts that need it. " +
                          "Commit (or back up) first — the migration rewrites prefabs and scenes.",
                Code = "// Keep the same calls after migrating:\n" +
                       "Dialogs.ShowDialog(dialog);\n" +
                       "dialogs now resolve to Wagenheimer.RewiredHelper.UI.Dialogs",
                FixLabel = "Migrate to GameDialog",
                Fix = LegacyDialogMigrator.Migrate,
                RequiresConfirmation = true
            });
        }

        /// <summary>
        /// A project-local copy of ReturnEscapeEvent / EscapeButton / InputVisibilityController shadows the
        /// package component: nothing routes Escape/Return to it, so those buttons silently stop working.
        /// </summary>
        private static void CheckLegacyComponents(List<AuditResult> results)
        {
            var legacy = LegacyComponentMigrator.FindLegacyScripts();

            if (legacy.Count == 0)
            {
                RewiredHelperAudit.Add(results, Category, "Escape/Return components come from the package", true,
                    "No project-local copy of ReturnEscapeEvent, EscapeButton or InputVisibilityController.",
                    null, null, null, null, AuditSeverity.Info);
                return;
            }

            int references = LegacyComponentMigrator.CountSerializedReferences(legacy);
            var staticUses = LegacyComponentMigrator.FindStaticMemberUses();

            results.Add(new AuditResult
            {
                Category = Category,
                Title = "Old copies of package components in the project",
                Severity = AuditSeverity.Warning,
                Detail = string.Join(", ", legacy.Select(l => l.ClassName).Distinct()) + " exist as project scripts" +
                         (references > 0 ? ", used by " + references + " scene/prefab/asset file(s)" : "") +
                         ". The old copies are not fed by RewiredInputManager, so Escape/Return handlers on them never fire." +
                         (staticUses.Count > 0
                             ? " " + staticUses.Count + " code line(s) set their static flags (EscapePressed/OkPressed) and must be removed by hand."
                             : ""),
                FixHint = "Migrate: repoints every scene/prefab reference to the package component (same fields), deletes the " +
                          "old scripts and adds 'using Wagenheimer.RewiredHelper;' where needed. Commit first.",
                FixLabel = "Migrate to package components",
                Fix = LegacyComponentMigrator.Migrate,
                RequiresConfirmation = true
            });
        }

        /// <summary>
        /// RewiredInputManager owns Escape/Return/Submit routing. A second raw Input handler in the
        /// project presses the same dialog button twice, which is the classic "Escape closes two
        /// screens" report.
        /// </summary>
        private static void CheckProjectInputCode(List<AuditResult> results)
        {
            var hits = ProjectInputScanner.FindRawInput();

            if (hits.Count == 0)
            {
                RewiredHelperAudit.Add(results, Category, "Escape/Return are owned by the helper", true,
                    "No script in the scan scope (" + ScanScopeBridge.Describe() + ") reads Escape/Return/Submit with legacy Input.",
                    null, null, null, null, AuditSeverity.Info);
                return;
            }

            var result = new AuditResult
            {
                Category = Category,
                Title = "Project code reads Escape/Return/Submit directly",
                Severity = AuditSeverity.Warning,
                Detail = hits.Count + " script line(s) read them with legacy Input (listed below). " +
                         "RewiredInputManager already routes those keys — including the gamepad Menu/Back buttons — " +
                         "so the same dialog button fires twice (or the same screen closes twice).",
                FixHint = "Remove the raw Input check and let the helper route it: register an IModalStackProvider " +
                          "(RewiredInputManager.SetGlobalConfiguration) so Escape/Return press the top dialog, and use " +
                          "EscapeButton/ReturnEscapeEvent for the rest. For deliberate legacy shortcuts, add the comment " +
                          "'rewired-helper: ignore-input' to the file.",
                Code = "RewiredInputManager.SetGlobalConfiguration(modalStack: new MyModalStack());\n" +
                       "// Escape -> top dialog EscapeButton, Return -> top dialog OkButton, gamepad Menu/Back included",
                Target = hits[0].Asset,
                FixLabel = "Comment Out Legacy Input…",
                Fix = () => RewiredLegacyInputMigrator.MigrateWithConfirmation(hits),
                RequiresConfirmation = true,
                Prompt = RewiredLegacyInputMigrator.BuildAiPrompt(hits),
                ScopeFolder = ScanScopeBridge.FolderOf(hits[0].Path),
                Locations = AuditLocation.From(hits),
                FileIgnoreMarker = ProjectInputScanner.IgnoreMarker
            };
            results.Add(result);
        }

        /// <summary>
        /// While the on-screen keyboard is open, Back only closes it. A script that reads Back/Menu directly from Rewired
        /// does not know that and can still close the form, losing what the player typed (a new profile was never created
        /// this way in Storm Tale 2).
        /// </summary>
        private static void CheckBackWhileTyping(List<AuditResult> results)
        {
            var hits = ProjectInputScanner.FindBackInputIgnoringKeyboard();

            if (hits.Count == 0)
            {
                RewiredHelperAudit.Add(results, Category, KeyboardOwnsBackTitle, true,
                    "No script in the scan scope (" + ScanScopeBridge.Describe() + ") reads BackButton/MenuButton behind the keyboard's back.",
                    null, null, null, null, AuditSeverity.Info);
                return;
            }

            results.Add(new AuditResult
            {
                Category = Category,
                Title = KeyboardOwnsBackTitle,
                Severity = AuditSeverity.Warning,
                Detail = hits.Count + " script line(s) read BackButton/MenuButton straight from the Rewired player (listed below). With the " +
                         "on-screen keyboard open the same press can close the form and lose the typed text.",
                FixHint = "Read them with the static RewiredInputManager.GetButtonDown/GetButton, which return false while the keyboard is " +
                          "using the button, or check RewiredInputManager.IsOwnedByOnScreenKeyboard first. For a script that never runs " +
                          "beside a text field, add the comment 'rewired-helper: ignore-input' to the file.",
                Code = "player.GetButtonDown(\"BackButton\") -> RewiredInputManager.GetButtonDown(\"BackButton\")",
                Target = hits[0].Asset,
                ScopeFolder = ScanScopeBridge.FolderOf(hits[0].Path),
                Locations = AuditLocation.From(hits),
                FileIgnoreMarker = ProjectInputScanner.IgnoreMarker
            });
        }

        /// <summary>
        /// Mouse/keyboard-only reads (<c>Input.GetMouseButton</c>, <c>Input.anyKey</c>, <c>Input.GetKey</c>,
        /// <c>Input.GetButton("name")</c>, <c>Input.mousePosition</c>) are invisible to a gamepad: the helper's
        /// virtual cursor does not move <c>Input.mousePosition</c>, so a controller-only player can never trigger
        /// that code. Reports every hit with a ready-to-paste AI prompt and points at the opt-out marker for
        /// deliberate developer shortcuts.
        /// </summary>
        private static void CheckProjectLegacyInputReachability(List<AuditResult> results)
        {
            var hits = ProjectInputScanner.FindLegacyInput();

            if (hits.Count == 0)
            {
                RewiredHelperAudit.Add(results, Category, GamepadReachableTitle, true,
                    "No script in the scan scope (" + ScanScopeBridge.Describe() + ") reads mouse/keyboard-only Input APIs.", null, null, null, null, AuditSeverity.Info);
                return;
            }

            int files = hits.Select(h => h.Path).Distinct().Count();
            var locations = AuditLocation.WithLegacySuggestions(hits);
            results.Add(new AuditResult
            {
                Category = Category,
                Title = GamepadReachableTitle,
                Severity = AuditSeverity.Warning,
                Detail = $"{hits.Count} line(s) in {files} script(s) read UnityEngine.Input directly. Hardware mouse/keyboard state ignores the gamepad and the " +
                         "virtual cursor (which never moves Input.mousePosition), so a joystick-only player cannot trigger " +
                         "those actions. Dev-only shortcuts can opt out with 'rewired-helper: ignore-legacy-input'.",
                FixHint = "Each line below shows its own fix. 'Fix All Lines…' swaps every drop-in call for RewiredInputManager " +
                          "(gamepad, mouse and touch included) and marks developer/cheat shortcuts keyboard-only; gameplay keys " +
                          "need a Rewired action (keyboard + gamepad) read with RewiredInputManager.GetButtonDown(\"Action\").",
                Code = "Input.anyKeyDown          -> RewiredInputManager.GetAnyButtonDown()\n" +
                       "Input.anyKey              -> RewiredInputManager.GetAnyButton()\n" +
                       "Input.mousePosition       -> RewiredInputManager.RewiredMousePosition\n" +
                       "Input.GetMouseButtonDown(0) -> RewiredInputManager.GetMouseButtonDown(0)   // gamepad A too\n" +
                       "Input.GetButtonDown(\"Jump\") -> RewiredInputManager.GetButtonDown(\"Jump\")    // Rewired action\n" +
                       "Input.GetKeyDown(KeyCode.F5) // " + ProjectInputScanner.KeyboardOnlyLineMarker + "   (dev shortcut)\n" +
                       "// Whole file is dev-only? first line: // " + ProjectInputScanner.IgnoreLegacyInputMarker,
                Target = hits[0].Asset,
                Prompt = RewiredInputAuditPrompts.BuildGamepadReachabilityPrompt(hits),
                ScopeFolder = ScanScopeBridge.FolderOf(hits[0].Path),
                Locations = locations,
                FileIgnoreMarker = ProjectInputScanner.IgnoreLegacyInputMarker,
                FixLabel = "Fix All Lines…",
                Fix = () => LegacyInputSuggester.FixAllWithConfirmation(locations),
                RequiresConfirmation = true
            });
        }

        /// <summary>
        /// The Custom Cursor toggle only affects the mouse pointer texture. On a gamepad/touch the helper draws
        /// its own cursor, so the option must disappear instead of staying visible and doing nothing.
        /// </summary>
        private static void CheckCustomCursorOptionDeviceAwareness(List<AuditResult> results)
        {
            var files = ProjectInputScanner.FindDeviceAgnosticCustomCursorOptions();

            if (files.Count == 0)
            {
                RewiredHelperAudit.Add(results, Category, CursorOptionTitle, true,
                    "No Options script exposes the preference without reacting to the active device.",
                    null, null, null, null, AuditSeverity.Info);
                return;
            }

            results.Add(new AuditResult
            {
                Category = Category,
                Title = CursorOptionTitle,
                Severity = AuditSeverity.Warning,
                Detail = $"{files.Count} script(s) expose the custom cursor preference to a Toggle but never look at the " +
                         "active device. The OS cursor texture only exists on the mouse; with a joystick/touch the helper draws its own " +
                         "cursor, so the option does nothing and should disappear.",
                FixHint = "Add InputVisibilityController to the Toggle GameObject with VisibilityMode " +
                          "ShowOnMouseOrKeyboardHideOnJoystickOrTouch (TargetAction ToggleGameObject), or subscribe to " +
                          "RewiredInputManager.OnInputSpecializationChanged and hide it while IsUsingJoystickCursor/IsUsingTouch. " +
                          "Never delete the saved preference — only hide the row.",
                Code = "var v = toggle.gameObject.AddComponent<InputVisibilityController>();\n" +
                       "v.SetVisibilityMode(InputVisibilityController.VisibilityMode.ShowOnMouseOrKeyboardHideOnJoystickOrTouch);",
                Target = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(files[0]),
                Prompt = RewiredInputAuditPrompts.BuildCustomCursorOptionPrompt(files),
                ScopeFolder = ScanScopeBridge.FolderOf(files[0]),
                Locations = AuditLocation.FromFiles(files),
                FileIgnoreMarker = ProjectInputScanner.IgnoreLegacyInputMarker
            });
        }

        /// <summary>
        /// The helper owns cursor visibility per input device. Project scripts that also toggle the
        /// OS cursor produce two pointers (game cursor + OS pointer) or none after switching between
        /// mouse and gamepad — the classic "the cursor is in the wrong place" report.
        /// </summary>
        private static void CheckProjectCursorCode(List<AuditResult> results)
        {
            var hits = ProjectCursorScanner.FindCursorOverrides();

            if (hits.Count == 0)
            {
                RewiredHelperAudit.Add(results, Category, "Cursor is owned by the helper", true,
                    "No script in the scan scope (" + ScanScopeBridge.Describe() + ") writes Cursor.visible/Cursor.SetCursor.",
                    null, null, null, null, AuditSeverity.Info);
                return;
            }

            results.Add(new AuditResult
            {
                Category = Category,
                Title = "Project code changes the OS cursor directly",
                Severity = AuditSeverity.Warning,
                Detail = $"{hits.Count} line(s) in {hits.Select(h => h.Path).Distinct().Count()} script(s) write Cursor.visible or Cursor.SetCursor. " +
                         "The helper decides cursor visibility for the active input device, so a direct toggle can " +
                         "leave two pointers on screen (game cursor + OS cursor) or none after switching devices.",
                FixHint = "Keep the player preference in the game, but let the helper apply it: assign " +
                          "RewiredInputManager.CustomCursorEnabled (the CursorTexture pointer) and call RefreshCursor() instead of " +
                          "toggling Cursor.visible. Leave UseProjectCustomCursor off unless the game really draws its own mouse pointer. " +
                          "For a deliberate fallback that only runs without the helper, add the comment " +
                          "'rewired-helper: ignore-cursor' to the file.",
                Code = "manager.CustomCursorEnabled = customCursorEnabled;\nmanager.RefreshCursor();",
                Target = hits[0].Asset,
                ScopeFolder = ScanScopeBridge.FolderOf(hits[0].Path),
                Locations = AuditLocation.From(hits),
                FileIgnoreMarker = ProjectCursorScanner.IgnoreMarker
            });
        }

        #region Core

        /// <summary>
        /// RewiredStandaloneInputModule drives menu navigation and clicks from four named Rewired actions (UIHorizontal,
        /// UIVertical, UISubmit, UICancel by default). If the project's Rewired Input Manager does not define them, gamepad and
        /// keyboard navigation and the Submit/Cancel buttons silently do nothing in menus, which looks like "joystick clicks
        /// don't work".
        /// </summary>
        private static void CheckEventSystemActions(List<AuditResult> results)
        {
            var moduleType = DefaultSetupGenerator.FindRewiredInputModuleType();
            var inputManager = DefaultSetupGenerator.FindInputManagerInScene();
            if (moduleType == null || inputManager == null) return;

            var module = UnityEngine.Object.FindObjectOfType(moduleType) as Component;
            if (module == null) return;

            var available = RewiredUiActionsSetup.ReadActionNames(inputManager);
            if (available == null) return;

            var names = RewiredUiActionsSetup.NamesFromModule(module);
            var missing = names.Values.Where(name => !available.Contains(name)).Distinct().ToList();

            RewiredHelperAudit.Add(results, Category, EventSystemActionsTitle, missing.Count == 0,
                "Every action the input module reads is defined in the Rewired Input Manager.",
                $"The Event System's input module reads {string.Join(", ", missing)}, but the Rewired Input Manager has no such action(s): " +
                "gamepad/keyboard menu navigation and Submit/Cancel cannot work.",
                "Creates the missing actions and maps them: UIHorizontal/UIVertical = left stick, D-pad and arrow keys; " +
                "UISubmit = A / Enter; UICancel = B / Escape. Existing actions are never modified.",
                "Create UI Actions", () => RewiredUiActionsSetup.EnsureUiActions(inputManager, names), AuditSeverity.Fail);
        }

        private static void CheckDuplicateEventSystems(List<AuditResult> results)
        {
            int count = RewiredHelperAudit.FindAll<EventSystem>().Count;
            RewiredHelperAudit.Add(results, Category, "Single Event System", count <= 1,
                "No duplicate Event Systems in the open scene.",
                $"{count} Event Systems in the open scene: Unity logs 'There can be only one active Event System'.",
                "Keeps only the Event System running Rewired's input module, in every scene of the project.",
                "Remove Duplicates (All Scenes)", DefaultSetupGenerator.RemoveDuplicateEventSystemsInAllScenes, AuditSeverity.Warning);
            RewiredHelperAudit.MarkLast(results, affectsOtherScenes: true);
        }

        /// <summary>
        /// Rewired's input module reads <c>ReInput.touch</c> in Awake. When the Event System awakens before Rewired is
        /// initialized (deferred platform init on iOS) that throws a NullReferenceException, the module's OnEnable never
        /// runs and UI navigation/clicks die for the session. The guard lives in Rewired's own source, so it is reported
        /// here to stay visible after a Rewired update.
        /// </summary>
        private static void CheckRewiredInputModulePatch(List<AuditResult> results)
        {
            if (!RewiredInputModulePatch.IsRewiredPresent()) return;

            RewiredHelperAudit.Add(results, Category, "Input module tolerates Rewired not initialized",
                RewiredInputModulePatch.IsApplied(),
                "Guard present in Rewired's UnityUI source (reapplied automatically after a Rewired update).",
                "Rewired's module reads ReInput.touch in Awake; when Rewired is still initializing this throws " +
                "NullReferenceException and the Event System loses UI navigation/clicks for the session (seen on iOS).",
                "Applies the guard to Rewired's UnityUI input module source. Safe and idempotent.",
                "Patch Now", RewiredInputModulePatch.Fix);
        }

        private static void CheckCanvas(List<AuditResult> results)
        {
            RewiredHelperAudit.Add(results, Category, "UI Canvas", RewiredHelperAudit.FindAll<Canvas>().Count > 0,
                "Canvas found.", "No Canvas in the open scene (needed for the game cursor and modal dialogs).",
                "Creates a Screen Space - Overlay Canvas with a GraphicRaycaster.", "Create Canvas", CreateCanvas, AuditSeverity.Warning);
        }

        private static void CreateCanvas()
        {
            var go = new GameObject("Canvas", typeof(Canvas), typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            Undo.RegisterCreatedObjectUndo(go, "Create Canvas");
        }

        private static void CheckCursor(List<AuditResult> results, RewiredInputManager manager)
        {
            // Touch-only titles never draw a game cursor, so a missing one is only a hint on mobile.
            var missing = RewiredHelperAudit.IsMobileTarget ? AuditSeverity.Info : AuditSeverity.Warning;
            RewiredHelperAudit.Add(results, Category, "Game Cursor (controller/remote cursor image)", manager.GameCursor != null,
                "Game Cursor image assigned.", "Not assigned: gamepad/remote users get no on-screen cursor.",
                "Creates a Game Cursor Image under the Canvas (hidden until joystick input), adds GameCursorPositioner and links it here.",
                "Create Game Cursor", () => DefaultSetupGenerator.CreateGameCursorAndWire(manager, new SerializedObject(manager)), missing);

            if (manager.CustomCursorEnabled)
            {
                RewiredHelperAudit.Add(results, Category, "Custom cursor texture assigned", manager.CursorTexture != null,
                    "Cursor Texture assigned.", "Custom Cursor Enabled is on, but no Cursor Texture is assigned.",
                    "Assign a Read/Write, uncompressed, no-mipmap texture to Cursor Texture.", failSeverity: AuditSeverity.Warning);

                CheckCursorImport(results, manager.CursorTexture);
            }
        }

        /// <summary>Cursor.SetCursor needs the pixels on the CPU: Read/Write on, no compression, no mipmaps.</summary>
        private static void CheckCursorImport(List<AuditResult> results, Texture2D texture)
        {
            var path = texture != null ? AssetDatabase.GetAssetPath(texture) : null;
            if (string.IsNullOrEmpty(path) || !(AssetImporter.GetAtPath(path) is TextureImporter importer)) return;

            var problems = new List<string>();
            if (!importer.isReadable) problems.Add("Read/Write is off");
            if (importer.textureCompression != TextureImporterCompression.Uncompressed) problems.Add("it is compressed");
            if (importer.mipmapEnabled) problems.Add("it has mipmaps");

            RewiredHelperAudit.Add(results, Category, CursorImportTitle, problems.Count == 0,
                "Read/Write, uncompressed, no mipmaps.",
                $"'{path}': {string.Join(", ", problems)}. The OS cursor cannot read the pixels, so the custom cursor falls back to the default arrow.",
                "Turns on Read/Write, sets compression to None and disables mipmaps on the cursor texture, then reimports it.",
                "Fix Import Settings", () => FixCursorImport(path), AuditSeverity.Warning);

            var last = results[results.Count - 1];
            last.Target = texture;
            results[results.Count - 1] = last;
        }

        private static void FixCursorImport(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) return;
            importer.isReadable = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        /// <summary>
        /// Flags the legacy backward-compatibility subclass (<c>global::RewiredHelper</c>, kept for projects that
        /// never renamed it). It works fine as-is, but the Dashboard/Inspector customization only applied to the
        /// exact <see cref="RewiredInputManager"/> type until the CustomEditor was made to also cover subclasses;
        /// migrating removes the extra indirection for good.
        /// </summary>
        private static void CheckLegacyComponent(List<AuditResult> results, RewiredInputManager manager)
        {
            if (manager == null || !RewiredLegacyMigrator.IsLegacyComponent(manager)) return;

            RewiredHelperAudit.Add(results, Category, "Using the legacy RewiredHelper component", false,
                null, $"'{manager.gameObject.name}' still uses the old 'RewiredHelper' class name (a compatibility subclass of RewiredInputManager).",
                "Swaps the component's script reference to RewiredInputManager in place: same data, no reference to this GameObject breaks.",
                "Migrate to RewiredInputManager", RewiredLegacyMigrator.MigrateOpenScenes, AuditSeverity.Warning);
            RewiredHelperAudit.MarkLast(results, requiresConfirmation: true);
        }

        private static void CheckRuntimeConfiguration(List<AuditResult> results, RewiredInputManager manager)
        {
            if (!EditorApplication.isPlaying) return;

            RewiredHelperAudit.Add(results, Category, "Runtime: Configure() called", manager.IsConfigured,
                "Initialized and configured.", "Configure() has not run in this session.",
                "Enable Auto Configure On Start, or call RewiredInputManager.SetGlobalConfiguration(...) from your bootstrap.",
                failSeverity: AuditSeverity.Fail);
        }

        #endregion

        #region Player Mouse

        /// <summary>Only offers the action that is actually missing instead of re-offering to recreate what exists.</summary>
        private static void CheckPlayerMouse(List<AuditResult> results, RewiredInputManager manager)
        {
            var severity = RewiredHelperAudit.IsMobileTarget ? AuditSeverity.Info : AuditSeverity.Warning;
            var playerMouseType = DefaultSetupGenerator.FindPlayerMouseType();
            var playerMouse = DefaultSetupGenerator.FindPlayerMouseInScene(playerMouseType);

            const string title = "Player Mouse (joystick cursor movement)";
            if (playerMouse == null)
            {
                RewiredHelperAudit.Add(results, Category, title, false, null,
                    "Rewired's Player Mouse drives the pointer from controller input. Without it the cursor shows for a joystick but never moves.",
                    "Creates Rewired's PlayerMouse and wires it to move the Game Cursor from joystick input.",
                    "Create Player Mouse", () => DefaultSetupGenerator.CreatePlayerMouseAndWire(manager), severity);
                return;
            }

            using var serialized = new SerializedObject(playerMouse);
            int configured = DefaultSetupGenerator.CountConfiguredMouseElements(serialized);
            if (configured < 0)
            {
                // Different Rewired version: don't claim a false failure.
                results.Add(new AuditResult { Category = Category, Title = title, Severity = AuditSeverity.Info,
                    Detail = "Detected, but its Elements list could not be inspected: verify a horizontal/vertical axis is bound." });
                return;
            }

            RewiredHelperAudit.Add(results, Category, title, configured > 0,
                "Player Mouse has movement elements.", "Player Mouse exists but has no axis bound, so the cursor stays fixed.",
                "Binds the horizontal/vertical movement axes to Player Mouse's Elements list.",
                "Auto-Configure Elements", () => DefaultSetupGenerator.ConfigureMouseMovementElements(playerMouse), severity);

            if (configured > 0 && manager.GameCursor != null)
                CheckCursorWiring(results, manager, playerMouse, serialized, severity);
        }

        private static void CheckCursorWiring(List<AuditResult> results, RewiredInputManager manager, Component playerMouse,
            SerializedObject playerMouseSerialized, AuditSeverity severity)
        {
            var positioner = manager.GameCursor.GetComponent<UI.GameCursorPositioner>();
            RewiredHelperAudit.Add(results, Category, "Game Cursor Positioner", positioner != null,
                "GameCursorPositioner present.",
                "Without it the cursor only lines up on a Screen Space - Overlay Canvas with a 1:1 Canvas Scaler.",
                "Adds GameCursorPositioner to the Game Cursor.", "Add Positioner",
                () => Undo.AddComponent<UI.GameCursorPositioner>(manager.GameCursor.gameObject), severity);

            bool positionWired = IsEventWiredTo(playerMouseSerialized.FindProperty("_onScreenPositionChanged"), positioner, "SetScreenPosition");
            bool enabledWired = IsEventWired(playerMouseSerialized.FindProperty("_onEnabledStateChanged"));
            RewiredHelperAudit.Add(results, Category, "Player Mouse events wired to the cursor", positionWired && enabledWired,
                "Position and visibility events are wired.",
                positionWired
                    ? "On Enabled State Changed is not wired to control the Game Cursor's visibility."
                    : "On Screen Position Changed is not wired to GameCursorPositioner.SetScreenPosition (the cursor may drift off-screen).",
                "Rewires both events to the Game Cursor.", "Fix Wiring",
                () => DefaultSetupGenerator.WirePlayerMouseEvents(manager, playerMouse), severity);

            CheckInputModuleUsesPlayerMouse(results, playerMouse, severity);
        }

        /// <summary>
        /// An empty PlayerMice list makes Rewired's input module fall back to Input.mousePosition,
        /// so hover/clicks happen at the hardware pointer while the visible cursor is elsewhere.
        /// </summary>
        private static void CheckInputModuleUsesPlayerMouse(List<AuditResult> results, Component playerMouse, AuditSeverity severity)
        {
            var moduleType = DefaultSetupGenerator.FindRewiredInputModuleType();
            if (moduleType == null) return;

            var module = UnityEngine.Object.FindObjectOfType(moduleType) as UnityEngine.EventSystems.BaseInputModule;
            if (module == null) return;

            bool usesPlayerMouse = false;
            using (var serialized = new SerializedObject(module))
            {
                var mice = serialized.FindProperty("playerMice");
                if (mice == null) return;

                for (int i = 0; i < mice.arraySize; i++)
                {
                    if (mice.GetArrayElementAtIndex(i).objectReferenceValue == playerMouse)
                    {
                        usesPlayerMouse = true;
                        break;
                    }
                }
            }

            RewiredHelperAudit.Add(results, Category, "Event System reads the on-screen cursor", usesPlayerMouse,
                "RewiredStandaloneInputModule is using the Player Mouse.",
                "The Event System is not using this Player Mouse, so UI raycasts fall back to Input.mousePosition: the cursor moves but clicks land wherever the hardware pointer is.",
                "Registers the Player Mouse with the Event System's input module.",
                "Register Player Mouse", () => DefaultSetupGenerator.RegisterPlayerMouseWithInputModule(playerMouse), severity);
        }

        private static bool IsEventWiredTo(SerializedProperty eventProp, UnityEngine.Object target, string methodName)
        {
            var calls = eventProp?.FindPropertyRelative("m_PersistentCalls.m_Calls");
            if (calls == null || target == null) return false;

            for (int i = 0; i < calls.arraySize; i++)
            {
                var call = calls.GetArrayElementAtIndex(i);
                if (call.FindPropertyRelative("m_Target").objectReferenceValue == target &&
                    call.FindPropertyRelative("m_MethodName").stringValue == methodName)
                    return true;
            }
            return false;
        }

        private static bool IsEventWired(SerializedProperty eventProp)
        {
            var calls = eventProp?.FindPropertyRelative("m_PersistentCalls.m_Calls");
            if (calls == null) return false;

            for (int i = 0; i < calls.arraySize; i++)
            {
                var call = calls.GetArrayElementAtIndex(i);
                if (call.FindPropertyRelative("m_Target").objectReferenceValue != null &&
                    !string.IsNullOrEmpty(call.FindPropertyRelative("m_MethodName").stringValue))
                    return true;
            }
            return false;
        }

        #endregion

        #region On-Screen Keyboard

        /// <summary>
        /// Steam Deck's "Deck Verified" checklist fails a game whose text fields have no way to type with only a
        /// controller. A single RewiredOnScreenKeyboard in the scene covers every TMP_InputField automatically
        /// (RewiredInputManager shows/hides it when one is selected with a joystick), so this only needs one check.
        /// </summary>
        private static void CheckOnScreenKeyboard(List<AuditResult> results, RewiredInputManager manager)
        {
            int inputFields = RewiredHelperAudit.FindAll<TMP_InputField>().Count;
            var existingKeyboard = DefaultSetupGenerator.FindOnScreenKeyboardInScene();
            bool hasKeyboard = existingKeyboard != null;

            if (DefaultSetupGenerator.IsLegacyGeneratedKeyboard(existingKeyboard))
            {
                RewiredHelperAudit.Add(results, Category, "On-screen keyboard uses an outdated generated layout", false, string.Empty,
                    "The keyboard in this scene was generated by an older version (old spacing and colours). Newer versions add a QWERTY layout with proper key widths and a refreshed look.",
                    "Replaces the generated keyboard with the current layout. Only touches keyboards named 'OnScreenKeyboard' created by this package.",
                    "Upgrade keyboard", () => DefaultSetupGenerator.UpgradeLegacyOnScreenKeyboard(), AuditSeverity.Warning);
            }

            // A persistent Main/bootstrap scene usually has no TMP_InputField itself (the forms live in prefabs or other scenes),
            // so staying silent here hid the keyboard from the audit. Say so, and offer the keyboard for this scene.
            if (inputFields == 0)
            {
                if (!hasKeyboard)
                {
                    RewiredHelperAudit.Add(results, Category, OnScreenKeyboardTitle, false, string.Empty,
                        "No TMP_InputField in the open scene, so none is needed here. If your forms live in prefabs or other scenes " +
                        "(e.g. the persistent Main/bootstrap scene), add the on-screen keyboard to the scene that shows them.",
                        "Builds a plain QWERTY keyboard in this scene; shown automatically for any TMP_InputField selected with a gamepad.",
                        "Create On-Screen Keyboard", () => DefaultSetupGenerator.CreateOnScreenKeyboardAndWire(), AuditSeverity.Info);
                }

                return;
            }

            RewiredHelperAudit.Add(results, Category, OnScreenKeyboardTitle, hasKeyboard,
                $"Found, covering all {inputFields} TMP_InputField(s) in the scene.",
                $"{inputFields} TMP_InputField(s) in the scene but no RewiredOnScreenKeyboard: a gamepad or Steam Deck " +
                "player has no way to type (fails Valve's Deck Verified on-screen-keyboard requirement).",
                "Builds a plain, fully working QWERTY keyboard and registers it; shown automatically for any TMP_InputField selected with a gamepad.",
                "Create On-Screen Keyboard", () => DefaultSetupGenerator.CreateOnScreenKeyboardAndWire(),
                manager != null && !manager.ShowOnScreenKeyboardOnGamepadTextInput ? AuditSeverity.Info : AuditSeverity.Warning);

            CheckSteamDeckDetection(results);
        }

        /// <summary>
        /// Steam Deck hardware detection (used for suspend/resume handling) needs Steamworks.NET 2025.165.0+
        /// (<c>SteamUtils.IsRunningOnSteamHardware</c>, which replaced the older, now-removed
        /// <c>IsSteamRunningOnSteamDeck</c>). Only relevant when Steamworks.NET is installed at all.
        /// </summary>
        private static void CheckSteamDeckDetection(List<AuditResult> results)
        {
            if (FindType("Steamworks.SteamUtils") == null) return; // Steamworks.NET not installed: nothing to check

            RewiredHelperAudit.Add(results, Category, "Steamworks.NET supports Steam Deck detection",
                RewiredInputManager.SupportsSteamDeckDetection,
                "Steamworks.NET is new enough (2025.165.0+): Deck suspend/resume is detected automatically.",
                "Steamworks.NET is older than 2025.165.0: RewiredInputManager.IsSteamDeck always reports false, so " +
                "Deck's suspend/resume falls back to the general desktop pause instead of being specifically detected.",
                "Update the package: https://github.com/rlabrecque/Steamworks.NET.git?path=/com.rlabrecque.steamworks.net",
                failSeverity: AuditSeverity.Info);
        }

        #endregion

        #region Glyphs and I2

        private static void CheckGlyphs(List<AuditResult> results, RewiredInputManager manager)
        {
            bool hasGlyphs = FindType(GlyphHelperTypeName) != null;
            RewiredHelperAudit.Add(results, Category, "Rewired Glyphs add-on", hasGlyphs,
                "Detected in the project.", "Not installed: UI labels cannot show dynamic controller icons.",
                "Extract Assets/Rewired/Internal/Assets/Extras/GlyphsUnityUITMProAddonV2.zip (optional).", failSeverity: AuditSeverity.Info);
            if (!hasGlyphs) return;

            var providerType = DefaultSetupGenerator.FindGlyphProviderType();
            if (manager != null)
            {
                bool hasProvider = providerType != null && manager.GetComponent(providerType) != null;
                RewiredHelperAudit.Add(results, Category, "Glyph Provider", hasProvider,
                    "Glyph Provider present.",
                    "Without a Glyph Provider every <rewiredElement> glyph tag falls back to plain text instead of an icon.",
                    "Adds Rewired's GlyphProvider component to the Input Manager.", "Add Glyph Provider",
                    () => DefaultSetupGenerator.EnsureGlyphProvider(manager.gameObject), AuditSeverity.Warning);
            }

            CheckAndroidRemoteGlyphs(results);
        }

        private static void CheckAndroidRemoteGlyphs(List<AuditResult> results)
        {
            var inputManager = DefaultSetupGenerator.FindInputManagerInScene();
            if (inputManager == null || !AndroidRemoteGlyphSetup.HasAndroidCustomController(inputManager)) return;

            RewiredHelperAudit.Add(results, Category, "Android Remote glyphs ready", AndroidRemoteGlyphSetup.IsAndroidRemoteGlyphSetReady(inputManager),
                "Glyph set generated.",
                "AndroidController exists but has no registered glyph set: TV remote users see raw names ('Left', 'Escape').",
                "Fills element keys, generates the SpriteGlyphSet with Rewired's generator, copies matching sprites, registers it and reloads the provider.",
                "Ensure Android Remote Glyphs", () => AndroidRemoteGlyphSetup.EnsureAndroidRemoteGlyphs(), AuditSeverity.Warning);
        }

        private static void CheckI2(List<AuditResult> results)
        {
            if (FindType("I2.Loc.LocalizationManager") == null) return;

            if (File.Exists(I2SpecializationPath) && !File.ReadAllText(I2SpecializationPath).Contains("partial class SpecializationManager"))
            {
                results.Add(new AuditResult
                {
                    Category = Category, Title = "I2 SpecializationManager is partial", Severity = AuditSeverity.Fail,
                    Detail = $"'{I2SpecializationPath}' must declare 'public partial class SpecializationManager' so the Rewired Helper integration compiles.",
                    FixHint = "Add the 'partial' keyword to the class declaration."
                });
                return;
            }

            bool hasAutoIntegration = FindType("Wagenheimer.RewiredHelper.I2Integration.AutoRewiredSpecializationManager") != null;
            bool hasSampleIntegration = FindType("Wagenheimer.RewiredHelper.Integration.I2SpecializationImportedMarker") != null;
            bool hasIntegration = hasAutoIntegration || hasSampleIntegration;
            RewiredHelperAudit.Add(results, Category, "I2 Localization integration active", hasIntegration,
                hasAutoIntegration
                    ? "Built-in automatic Rewired specialization active (no manual sample needed)."
                    : "Integration sample is imported.",
                "I2 Localization detected, but the specialization helper is not active.",
                "Update com.wagenheimer.i2localization / com.wagenheimer.rewiredhelper for automatic setup, or import the fallback sample.",
                "Import Integration", I2IntegrationImporter.Import, AuditSeverity.Warning);

            bool termsOk = DefaultSetupGenerator.AllI2TermsExist(out int missingCount, out var missingTerms);
            RewiredHelperAudit.Add(results, Category, "I2 Localization terms", termsOk,
                "All Rewired Helper terms exist.", DescribeMissingTerms(missingCount, missingTerms),
                "Checks every term Rewired Helper needs and adds the missing ones with an English translation.",
                "Verify/Add Terms", DefaultSetupGenerator.EnsureI2Terms, AuditSeverity.Warning);
        }

        private static string DescribeMissingTerms(int missingCount, List<string> missingTerms)
        {
            var sb = new StringBuilder(missingCount == 1
                ? "1 term is missing an English translation in the I2 Language Source:"
                : $"{missingCount} terms are missing or have no English translation in the I2 Language Source:");
            foreach (var term in DefaultSetupGenerator.GetRequiredI2Terms().Keys)
                sb.Append('\n').Append(missingTerms != null && missingTerms.Contains(term) ? "❌ " : "✅ ").Append(term);
            return sb.ToString();
        }

        private static Type FindType(string fullName)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type;
                try { type = assembly.GetType(fullName, false); }
                catch { continue; }
                if (type != null) return type;
            }
            return null;
        }

        #endregion
    }
}
