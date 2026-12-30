using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

using TMPro;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.UI;

using Wagenheimer.RewiredHelper.UI;

namespace Wagenheimer.RewiredHelper.Editor
{
    /// <summary>
    /// Creates the <see cref="ControllerHintsPanel"/> (the standard way to show the gamepad controls) and moves a project from the
    /// old Controller Help dialog to it. Used by the menu, the Setup Audit, the Inspector and the Unity CLI.
    ///
    /// The migration edits the prefab that holds the RewiredInputManager when there is one, or else the open scene. It adds the
    /// panel, copies the rows of the old dialog and disconnects the dialog from OnShowControllerHelp. It never deletes the dialog:
    /// games also open it from a menu, or reuse its art.
    /// </summary>
    internal static class ControllerHintsSetup
    {
        private const string Title = "Rewired Helper: Controller Hints Panel";
        private const string PanelName = "Controller Hints Panel";
        private const int SortingOrder = 29000; // over the game; Unity's limit is 32767 and cursors sit above this

        // Listeners of OnShowControllerHelp that open something: these with "true", or a method named Show... or Open...
        // Any other one (analytics, a sound, hiding the HUD) is kept and reported.
        private static readonly string[] SwitchMethods = { "SetActive", "set_enabled" };
        private static readonly string[] OpeningPrefixes = { "Show", "Open" };

        /// <summary>What a migration did, for the message, the log and the CLI.</summary>
        internal sealed class Report
        {
            public string Where;
            public bool CreatedPanel;
            public int HintsFromDialog;
            public readonly List<string> Disconnected = new List<string>();
            public readonly List<string> Kept = new List<string>();
            public List<string> CodeToReview = new List<string>();
            public string Error;

            public string Describe()
            {
                if (Error != null) return Error;
                var text = new StringBuilder($"In {Where}:\n");
                text.AppendLine(CreatedPanel
                    ? "• Panel created" + (HintsFromDialog > 0 ? $" with {HintsFromDialog} line(s) of the old dialog." : " with the standard lines.")
                    : "• The panel was already there; its lines were not changed.");
                foreach (string item in Disconnected) text.AppendLine("• Disconnected from OnShowControllerHelp: " + item);
                foreach (string item in Kept) text.AppendLine("• Kept (does not look like opening a dialog): " + item);
                foreach (string item in CodeToReview) text.AppendLine("• Review by hand: " + item);
                text.Append("The old dialog was not deleted: delete it if nothing else opens it.");
                return text.ToString();
            }
        }

        // ── create ────────────────────────────────────────────────────────────────

        [MenuItem(RewiredHelperMenu.CreateControllerHints, priority = RewiredHelperMenu.CreateControllerHintsPriority)]
        internal static void CreateInScene()
        {
            var existing = RewiredHelperAudit.FindAll<ControllerHintsPanel>().FirstOrDefault();
            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                return;
            }

            RewiredInputManager manager = RewiredHelperAudit.FindAll<RewiredInputManager>().FirstOrDefault();
            if (manager == null)
            {
                Debug.LogWarning("[RewiredHelper] No RewiredInputManager in the open scene: open the scene or prefab that has it first.");
                return;
            }

            ControllerHintsPanel panel = CreatePanel(manager, null);
            Undo.RegisterCreatedObjectUndo(panel.gameObject, "Create Controller Hints Panel");
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            DefaultSetupGenerator.EnsureTranslations(ControllerHintsDefaults.Translations);
            Selection.activeGameObject = panel.gameObject;
            Debug.Log("[RewiredHelper] Controller Hints Panel created under the Rewired Input Manager. Edit its Hints list in the Inspector.");
        }

        /// <summary>A child of the manager, so it lives as long as it does, with a canvas of its own.</summary>
        private static ControllerHintsPanel CreatePanel(RewiredInputManager manager, List<ControllerHint> hints)
        {
            var go = new GameObject(PanelName, typeof(Canvas), typeof(CanvasScaler)) { layer = LayerMask.NameToLayer("UI") };
            go.transform.SetParent(manager.transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            // No GraphicRaycaster on purpose: the panel must never catch a click or a touch.
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f; // by the height: the same size in 16:9, ultrawide and Steam Deck

            var panel = go.AddComponent<ControllerHintsPanel>();
            if (hints == null || hints.Count == 0)
            {
                // The manager normally sits on the same object as Rewired's Input Manager, which has the actions.
                Component rewired = manager.GetComponent("InputManager");
                if (rewired == null) rewired = DefaultSetupGenerator.FindInputManagerInScene();
                hints = ControllerHintsDefaults.For(rewired != null ? RewiredUiActionsSetup.ReadActionNames(rewired) : null);
            }
            panel.Hints.AddRange(hints);
            return panel;
        }

        // ── migrate ───────────────────────────────────────────────────────────────

        [MenuItem(RewiredHelperMenu.MigrateControllerHelp, priority = RewiredHelperMenu.MigrateControllerHelpPriority)]
        internal static void MigrateWithConfirmation()
        {
            if (!EditorUtility.DisplayDialog(Title,
                    "Replaces the Controller Help dialog by the Controller Hints Panel, a small panel in a corner that does not stop the game.\n\n" +
                    "• Adds the panel under the RewiredInputManager, with the lines of the old dialog.\n" +
                    "• Disconnects the dialog from OnShowControllerHelp, so it no longer opens by itself.\n" +
                    "• Does not delete the dialog.\n\n" +
                    "When the manager is in a prefab, the prefab is changed and saved. Commit first.",
                    "Migrate", "Cancel"))
                return;

            Report report = Migrate(null);
            Debug.Log("[RewiredHelper] " + report.Describe());
            EditorUtility.DisplayDialog(Title, report.Describe(), "OK");
        }

        /// <summary>Migrates one prefab, or (null) whatever holds the manager of the open scene. Running it again changes nothing.</summary>
        internal static Report Migrate(string prefabPath)
        {
            Report report;
            if (!string.IsNullOrEmpty(prefabPath)) report = MigratePrefab(prefabPath);
            else
            {
                RewiredInputManager manager = RewiredHelperAudit.FindAll<RewiredInputManager>().FirstOrDefault();
                if (manager == null)
                    return new Report { Error = "No RewiredInputManager in the open scene. Open its scene, or give the path of its prefab." };

                report = MigrateLoaded(manager);
            }

            if (report.Error != null) return report;
            DefaultSetupGenerator.EnsureTranslations(ControllerHintsDefaults.Translations);
            report.CodeToReview = FindCodeUses();
            return report;
        }

        /// <summary>
        /// The manager of the open scene. The change goes to its prefab only when everything it needs is in that prefab; with the
        /// dialog or a panel added in the scene, only the scene knows the whole picture, and the prefab would get a second panel
        /// without the lines of the dialog.
        /// </summary>
        internal static Report MigrateLoaded(RewiredInputManager manager)
        {
            var report = new Report { Where = "the open scene" };
            // Outermost: with prefabs inside prefabs (a manager inside Main), the outer one holds the dialog and the listener.
            GameObject instance = PrefabUtility.GetOutermostPrefabInstanceRoot(manager);
            string path = instance != null ? PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instance) : null;
            // A prefab of a package is read only.
            if (!string.IsNullOrEmpty(path) && path.StartsWith("Assets/", StringComparison.Ordinal) && IsAllInside(instance, manager))
            {
                report = MigratePrefab(path);
                if (report.Error != null) return report;
            }
            // Also after a prefab: the scene may override the listeners of its instance.
            MigrateScene(manager, report);
            return report;
        }

        private static bool IsAllInside(GameObject instance, RewiredInputManager manager)
        {
            IEnumerable<GameObject> parts = FindDialogs(manager)
                .Concat(RewiredHelperAudit.FindAll<ControllerHelpRowBuilder>().Select(b => b.gameObject))
                .Concat(RewiredHelperAudit.FindAll<ControllerHintsPanel>().Select(p => p.gameObject))
                .Append(manager.gameObject);
            // An object added to the instance in the scene is its child but not part of the prefab.
            return !PrefabUtility.IsAddedComponentOverride(manager) &&
                   parts.All(p => PrefabUtility.GetOutermostPrefabInstanceRoot(p) == instance);
        }

        private static Report MigratePrefab(string path)
        {
            var report = new Report { Where = path };
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return new Report { Error = "Prefab not found: " + path };

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var manager = root.GetComponentInChildren<RewiredInputManager>(true);
                if (manager == null) return new Report { Error = "No RewiredInputManager inside " + path };
                bool hasChanged = Apply(manager, root.GetComponentsInChildren<ControllerHelpRowBuilder>(true),
                    root.GetComponentInChildren<ControllerHintsPanel>(true) != null, report, out _);
                if (!hasChanged) return report;
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool wasSaved);
                if (!wasSaved) return new Report { Error = DescribeFailedSave(root, path) };
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return report;
        }

        /// <summary>Unity refuses to save a prefab that has a missing script anywhere inside: say where they are.</summary>
        private static string DescribeFailedSave(GameObject root, string path)
        {
            List<string> broken = root.GetComponentsInChildren<Transform>(true)
                .Where(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0).Select(t => t.name).ToList();
            return $"Nothing was changed: Unity could not save {path}. " + (broken.Count > 0
                ? "Remove or fix the missing scripts on: " + string.Join(", ", broken) + ". Then migrate again."
                : "See the Console for the reason.");
        }

        private static void MigrateScene(RewiredInputManager manager, Report report)
        {
            bool hasPanel = RewiredHelperAudit.FindAll<ControllerHintsPanel>().Count > 0;
            if (!Apply(manager, RewiredHelperAudit.FindAll<ControllerHelpRowBuilder>(), hasPanel, report, out ControllerHintsPanel panel)) return;
            if (panel != null) Undo.RegisterCreatedObjectUndo(panel.gameObject, "Migrate Controller Help");
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        }

        /// <summary>The migration itself, on loaded objects. True when something changed.</summary>
        internal static bool Apply(RewiredInputManager manager, IEnumerable<ControllerHelpRowBuilder> dialogs, bool hasPanel, Report report,
            out ControllerHintsPanel panel)
        {
            panel = null;
            if (!hasPanel)
            {
                List<ControllerHint> hints = ControllerHintsDefaults.FromOldRows(dialogs.SelectMany(ReadRows));
                report.HintsFromDialog = hints.Count;
                report.CreatedPanel = true;
                panel = CreatePanel(manager, hints);
                CopyFont(FindDialogs(manager), panel);
            }

            return Disconnect(manager, report) || panel != null;
        }

        /// <summary>Rows written by hand in the dialog, with their texts; or else its list of actions; or nothing (it showed them all).</summary>
        private static IEnumerable<ControllerHintsDefaults.OldRow> ReadRows(ControllerHelpRowBuilder dialog)
        {
            const string prefix = "Row_";
            var rows = new List<ControllerHintsDefaults.OldRow>();
            foreach (Transform row in dialog.transform)
            {
                if (!row.name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                Transform description = row.Find("Description");
                TMP_Text text = description != null ? description.GetComponent<TMP_Text>() : null;
                rows.Add(new ControllerHintsDefaults.OldRow(row.name.Substring(prefix.Length), text != null ? text.text : null,
                    description != null ? ReadTerm(description) : null));
            }
            return rows.Count > 0 ? rows : dialog.ActionNames.Select(a => new ControllerHintsDefaults.OldRow(a));
        }

        /// <summary>The objects that the listeners of OnShowControllerHelp open.</summary>
        private static List<GameObject> FindDialogs(RewiredInputManager manager)
        {
            var dialogs = new List<GameObject>();
            using var so = new SerializedObject(manager);
            SerializedProperty calls = Calls(so);
            for (var i = 0; i < calls.arraySize; i++)
            {
                SerializedProperty call = calls.GetArrayElementAtIndex(i);
                if (!OpensSomething(call)) continue;
                UnityEngine.Object target = call.FindPropertyRelative("m_Target").objectReferenceValue;
                GameObject dialog = target is Component component ? component.gameObject : target as GameObject;
                if (dialog != null) dialogs.Add(dialog);
            }
            return dialogs;
        }

        /// <summary>
        /// The panel gets the font most used in the dialog, and its I2 term: the default font of TextMesh Pro has no Russian,
        /// Japanese or Korean letters, and the font of the dialog already solved that in each game.
        /// </summary>
        private static void CopyFont(List<GameObject> dialogs, ControllerHintsPanel panel)
        {
            List<TMP_Text> texts = dialogs.SelectMany(d => d.GetComponentsInChildren<TMP_Text>(true)).ToList();
            TMP_FontAsset font = MostCommon(texts.Select(t => t.font).Where(f => f != null));
            string fontTerm = MostCommon(texts.Select(t => ReadTerm(t, "mTermSecondary")).Where(t => !string.IsNullOrEmpty(t)));

            using var so = new SerializedObject(panel);
            so.FindProperty("font").objectReferenceValue = font;
            so.FindProperty("fontTerm").stringValue = fontTerm ?? string.Empty;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T MostCommon<T>(IEnumerable<T> items) =>
            items.GroupBy(i => i).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();

        /// <summary>A term of an I2 Localize on the object, without a reference to I2.</summary>
        private static string ReadTerm(Component target, string field = "mTerm")
        {
            Component localize = target.GetComponent("Localize");
            if (localize == null) return null;
            using var so = new SerializedObject(localize);
            return so.FindProperty(field)?.stringValue;
        }

        private static bool Disconnect(RewiredInputManager manager, Report report)
        {
            using var so = new SerializedObject(manager);
            SerializedProperty calls = Calls(so);
            bool hasChanged = false;
            for (int i = calls.arraySize - 1; i >= 0; i--)
            {
                SerializedProperty call = calls.GetArrayElementAtIndex(i);
                string description = Describe(call);
                if (!OpensSomething(call))
                {
                    if (!report.Kept.Contains(description)) report.Kept.Add(description);
                    continue;
                }
                report.Disconnected.Add(description);
                calls.DeleteArrayElementAtIndex(i);
                hasChanged = true;
            }
            so.ApplyModifiedProperties();
            return hasChanged;
        }

        private static SerializedProperty Calls(SerializedObject manager) =>
            manager.FindProperty(nameof(RewiredInputManager.OnShowControllerHelp) + ".m_PersistentCalls.m_Calls");

        private static bool OpensSomething(SerializedProperty call)
        {
            string method = call.FindPropertyRelative("m_MethodName").stringValue;
            return SwitchMethods.Contains(method) ? BoolArgument(call) : OpeningPrefixes.Any(p => method.StartsWith(p, StringComparison.Ordinal));
        }

        private static bool BoolArgument(SerializedProperty call) => call.FindPropertyRelative("m_Arguments.m_BoolArgument").boolValue;

        private static string Describe(SerializedProperty call)
        {
            string method = call.FindPropertyRelative("m_MethodName").stringValue;
            UnityEngine.Object target = call.FindPropertyRelative("m_Target").objectReferenceValue;
            string argument = SwitchMethods.Contains(method) ? $"({(BoolArgument(call) ? "true" : "false")})" : string.Empty;
            return $"{(target != null ? target.name : "(missing object)")}.{method}{argument}";
        }

        /// <summary>The old dialog still opens by itself: a listener in the Inspector that opens something.</summary>
        internal static bool HasOldDialog(RewiredInputManager manager)
        {
            using var so = new SerializedObject(manager);
            SerializedProperty calls = Calls(so);
            for (var i = 0; i < calls.arraySize; i++)
                if (OpensSomething(calls.GetArrayElementAtIndex(i)))
                    return true;
            return false;
        }

        /// <summary>Listeners added by code, which only a person (or an AI) can remove. "path:line".</summary>
        private static List<string> FindCodeUses()
        {
            var uses = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".cs", StringComparison.Ordinal)) continue;
                string[] lines;
                try { lines = File.ReadAllLines(path); }
                catch (IOException ex)
                {
                    Debug.LogWarning($"[RewiredHelper] Could not read {path}: {ex.Message}");
                    continue;
                }
                for (var i = 0; i < lines.Length; i++)
                    if (lines[i].Contains(nameof(RewiredInputManager.OnShowControllerHelp))) uses.Add($"{path}:{i + 1}");
            }
            return uses;
        }

        // ── audit ─────────────────────────────────────────────────────────────────

        internal const string AuditTitle = "Gamepad controls use the Controller Hints Panel";

        internal static void Check(List<AuditResult> results, string category, RewiredInputManager manager)
        {
            ControllerHintsPanel panel = RewiredHelperAudit.FindAll<ControllerHintsPanel>().FirstOrDefault();
            bool hasOldDialog = HasOldDialog(manager);
            var result = new AuditResult { Category = category, Title = AuditTitle, Target = panel != null ? panel : (UnityEngine.Object)manager };
            if (hasOldDialog)
            {
                result.Severity = AuditSeverity.Warning;
                result.Detail = "OnShowControllerHelp still opens the old Controller Help dialog, which covers the game once and is never seen again.";
                result.FixHint = "Adds the panel with the lines of the dialog and disconnects the dialog, without deleting it. Commit first.";
                result.FixLabel = "Migrate to Hints Panel";
                result.Fix = MigrateWithConfirmation;
                result.RequiresConfirmation = true;
                result.Prompt = BuildAiPrompt();
            }
            else if (panel == null)
            {
                result.Severity = AuditSeverity.Warning;
                result.Detail = "Nothing tells the player what the buttons of the gamepad do.";
                result.FixHint = "Creates the panel under the Rewired Input Manager with the lines for the actions of this project.";
                result.FixLabel = "Create Controller Hints Panel";
                result.Fix = CreateInScene;
            }
            else
            {
                result.Severity = AuditSeverity.Pass;
                result.Detail = $"Panel found, with {panel.Hints.Count} line(s).";
            }
            results.Add(result);
        }

        /// <summary>The whole migration as a task for an AI coding agent. Keep in step with AGENTS.md and the README.</summary>
        internal static string BuildAiPrompt() =>
            "In this Unity project, replace the old Controller Help dialog of com.wagenheimer.rewiredhelper by its Controller Hints Panel.\n\n" +
            "1. Commit first. Find the scene or prefab with the RewiredInputManager.\n" +
            "2. Run `unity command rewired migrate-help --path <prefab>` (no --path when the manager is in the open scene), or the menu " +
            "Tools > Wagenheimer > Rewired Helper > Migrate > Controller Help Dialog to Hints Panel. Read the report.\n" +
            "3. Each \"Review by hand\" line is code that listens to OnShowControllerHelp: remove the listener if it only opens the dialog.\n" +
            "4. Edit the Hints list of the ControllerHintsPanel: one line per thing the player does (action, I2 term, one or two words in " +
            "English). Use secondAction for pairs such as LB/RB, and context for lines of one screen only: the name of the scene, or a name " +
            "given to ControllerHintsPanel.SetContext(\"level\") when that screen opens (SetContext(null) when it closes).\n" +
            "5. Add the I2 terms that do not exist, in every language of the project, and check that Font and Font Term of the panel cover " +
            "all of them (the default TextMesh Pro font has no Russian, Japanese or Korean letters).\n" +
            "6. Search for other users of the dialog (a Controls button in Options, a field in Main). Only delete the dialog, its prefab and " +
            "script when there are none.\n" +
            "7. Test in Play Mode with `unity command rewired force-input --type joystick`: the panel shows for some seconds on every scene, " +
            "with the right pictures, does not cover buttons, and never appears with mouse or touch. Check the longest language.\n" +
            "Do not write a panel, a glyph reader or an input listener of your own.";
    }
}
