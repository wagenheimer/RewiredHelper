using System.Collections.Generic;
using System.Linq;

using UnityEditor;

using UnityEngine;
using UnityEngine.UIElements;

namespace Wagenheimer.RewiredHelper.Editor
{
    /// <summary>
    /// Release checklist, saved per project. Items the Setup Audit can verify show its result and tick themselves when the
    /// matching checks pass; the rest stay manual. Mirrors REWIRED-CHECKLIST.md.
    /// </summary>
    internal sealed class RewiredHelperChecklistView
    {
        private const string LegacyPrefKeyPrefix = "rewiredhelper_chk_";

        /// <summary>EditorPrefs are per machine, not per project: the product GUID keeps one game's ticks out of the others.</summary>
        internal static string PrefKeyPrefix => LegacyPrefKeyPrefix + PlayerSettings.productGUID.ToString("N") + "_";

        /// <summary>Checklist item id -> Setup Audit titles that verify it.</summary>
        internal static readonly Dictionary<string, string[]> AuditedBy = new Dictionary<string, string[]>
        {
            { "setup_actions", new[] { RewiredSetupChecks.HelperActionsTitle, RewiredSetupChecks.EventSystemActionsTitle } },
            { "setup_configure", new[] { RewiredHelperAudit.ConfigureCalledTitle } },
            { "pc_cursor", new[] { RewiredSetupChecks.CursorImportTitle } },
            { "ui_cursor_option", new[] { RewiredSetupChecks.CursorOptionTitle } },
            { "ui_anybutton", new[] { RewiredSetupChecks.GamepadReachableTitle } },
            { "mob_osk", new[] { RewiredSetupChecks.OnScreenKeyboardTitle } },
        };

        internal enum AuditState { NotAudited, Passed, Failing }

        /// <summary>Passed when every mapped check ran and passed; Failing when one is a warning/failure; otherwise not audited.</summary>
        internal static AuditState StateFor(string id, IReadOnlyList<AuditResult> results)
        {
            if (results == null || !AuditedBy.TryGetValue(id, out var titles)) return AuditState.NotAudited;

            var found = results.Where(r => titles.Contains(r.Title)).ToList();
            if (found.Any(r => r.Severity == AuditSeverity.Fail || r.Severity == AuditSeverity.Warning)) return AuditState.Failing;
            return found.Count == titles.Length && found.All(r => r.Severity == AuditSeverity.Pass) ? AuditState.Passed : AuditState.NotAudited;
        }

        private IReadOnlyList<AuditResult> _audit;

        private static readonly (string Category, string Id, string Label, string Description)[] Items =
        {
            ("Setup", "setup_persistent", "Manager lives in a persistent scene", "One RewiredInputManager for the whole session; duplicates destroy themselves but hide setup mistakes."),
            ("Setup", "setup_actions", "Rewired actions exist: MenuButton, BackButton, UISubmit, MouseLeftButton", "Escape routing, submit bridge and tap-to-resume read these action names."),
            ("Setup", "setup_configure", "SetGlobalConfiguration called before first use", "Wire IUiBlocker / IModalStackProvider / IControllerHelpGate / IPauseGate from your bootstrap."),
            ("Mobile", "mob_bg", "Backgrounding the app shows no 'GAME PAUSED' overlay", "PauseOnAppBackground = Auto (Silent on mobile). Test: home button, notification shade, app switcher."),
            ("Mobile", "mob_timescale", "Time.timeScale is correct after ads, IAP sheets and the notification shade", "The manager restores the scale it found and never overwrites a value the game set while paused."),
            ("Mobile", "mob_sysui", "Ads / IAP / share sheets wrapped in RewiredInputManager.BeginSystemUi()", "Only needed if the game reacts to OnPauseChanged or forces Overlay mode."),
            ("Mobile", "mob_touch", "Touch works with no controller attached; cursor hidden on touch", "IsUsingTouch true, GameCursor disabled."),
            ("Mobile", "mob_btpad", "Connecting/disconnecting a Bluetooth pad does not pause the game", "PauseOnControllerDisconnect = Auto (off on Android/iOS)."),
            ("Mobile", "mob_back", "Android Back button closes the top modal / opens the pause menu", "Back routes to the modal stack, then EscapeButton, then ReturnEscapeEvent."),
            ("Mobile", "mob_tv", "Android TV / remote: AndroidRemote glyphs and D-pad cursor work", "Run Ensure Android Remote Glyphs; test with a real remote."),
            ("Mobile", "mob_osk", "Text fields can be typed into with a gamepad (Steam Deck Verified requirement)", "A RewiredOnScreenKeyboard in the scene covers every TMP_InputField automatically; test with a controller, no keyboard/mouse."),
            ("Desktop / Console", "pc_steam", "Steam overlay pauses and resumes (SteamManager auto-detected)", "Requires the Steamworks.NET package."),
            ("Desktop / Console", "pc_disconnect", "Unplugging the active pad pauses; replugging resumes", "Consoles wait a 2 s grace period before pausing."),
            ("Desktop / Console", "pc_editor_bg", "Play Mode does not pause when the Game view loses focus", "The Editor skips the automatic app-background pause; preview the pause screen with the Dashboard's Test Pause."),
            ("Desktop / Console", "pc_cursor", "Custom cursor texture is Read/Write, uncompressed, no mipmaps", "Otherwise the OS cannot read the pixels."),
            ("UI / Modal", "ui_stack", "Escape/Return hit the top-most Dialog", "DefaultModalStackProvider passed to Configure()."),
            ("UI / Modal", "ui_visibility", "InputVisibilityController shows the right UI per input type", "Touch, mouse/keyboard and joystick variants."),
            ("UI / Modal", "ui_cursor_option", "Custom Cursor option disappears on joystick/touch", "It only changes the OS mouse texture; hide the row with InputVisibilityController and keep the saved preference."),
            ("UI / Modal", "ui_anybutton", "Click-to-continue screens react to any gamepad button", "Splash, credits and level summary must use ReInput.controllers.GetAnyButtonDown() instead of Input.anyKey/GetMouseButton."),
            ("UI / Modal", "ui_help", "Controller Hints Panel appears on every scene, not in ControllerHelpBlockedScenes", "Right pictures for each gamepad, no button covered, never with mouse or touch."),
            ("Release", "rel_logs", "No input-switch log spam in the release build", "Logs in per-switch paths only in editor/development builds."),
            ("Release", "rel_version", "Package version bumped and CHANGELOG generated", "Automated by bump-version.yml from Conventional Commits.")
        };

        public VisualElement Root { get; }

        private Label _progressLabel;

        public RewiredHelperChecklistView()
        {
            Root = new VisualElement();
            RewiredHelperUIStyle.Apply(Root);
            BuildUI();
        }

        private void BuildUI()
        {
            _audit = RewiredHelperAuditView.CachedResults;
            var headerCard = RewiredHelperUIStyle.CreateCard("📋 Release Review Checklist",
                "Saved for this project. Items marked AUDIT are confirmed by the Setup Audit; the others need a test on a device.");

            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 8 } };
            _progressLabel = new Label();
            _progressLabel.style.fontSize = 11;
            _progressLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _progressLabel.style.color = new Color(0.35f, 0.85f, 0.45f);
            topRow.Add(_progressLabel);
            var buttons = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            buttons.Add(RewiredHelperUIStyle.CreateButton(_audit == null ? "▶ Verify with Audit" : "↻ Re-run Audit", () =>
            {
                RewiredHelperAuditView.RunAndCache();
                Rebuild();
            }));
            buttons.Add(RewiredHelperUIStyle.CreateButton("↺ Reset All", ResetChecklist));
            topRow.Add(buttons);
            headerCard.Add(topRow);
            Root.Add(headerCard);

            foreach (var group in Items.GroupBy(i => i.Category))
            {
                var card = RewiredHelperUIStyle.CreateCard(group.Key);
                foreach (var item in group)
                    card.Add(CreateItem(item.Id, item.Label, item.Description));
                Root.Add(card);
            }

            UpdateProgress();
        }

        private VisualElement CreateItem(string id, string label, string description)
        {
            var element = new VisualElement();
            element.AddToClassList("rh-checklist-item");

            var state = StateFor(id, _audit);
            bool isChecked = state == AuditState.Passed || EditorPrefs.GetBool(PrefKeyPrefix + id, false);
            if (isChecked) element.AddToClassList("checked");

            // An item the audit confirms is not a manual tick: lock it so the progress reflects the project, not a click.
            var toggle = new Toggle { value = isChecked };
            toggle.SetEnabled(state != AuditState.Passed);
            toggle.RegisterValueChangedCallback(evt =>
            {
                EditorPrefs.SetBool(PrefKeyPrefix + id, evt.newValue);
                element.EnableInClassList("checked", evt.newValue);
                UpdateProgress();
            });
            element.Add(toggle);

            var textCol = new VisualElement();
            textCol.AddToClassList("rh-checklist-text");

            var title = new Label(label);
            title.AddToClassList("rh-checklist-title");
            textCol.Add(title);

            if (state != AuditState.NotAudited)
            {
                var badge = new Label(state == AuditState.Passed ? "AUDIT ✓ verified automatically" : "AUDIT ✕ failing: see Setup Audit");
                badge.style.fontSize = 10;
                badge.style.unityFontStyleAndWeight = FontStyle.Bold;
                badge.style.color = state == AuditState.Passed ? new Color(0.35f, 0.85f, 0.45f) : new Color(0.94f, 0.33f, 0.31f);
                textCol.Add(badge);
            }

            var desc = new Label(description);
            desc.AddToClassList("rh-checklist-desc");
            desc.style.whiteSpace = WhiteSpace.Normal;
            textCol.Add(desc);

            element.Add(textCol);
            return element;
        }

        private void UpdateProgress()
        {
            int total = Items.Length;
            int done = Items.Count(i => StateFor(i.Id, _audit) == AuditState.Passed || EditorPrefs.GetBool(PrefKeyPrefix + i.Id, false));
            int auto = Items.Count(i => StateFor(i.Id, _audit) == AuditState.Passed);
            _progressLabel.text = $"Progress: {done} / {total} verified ({done * 100 / total}%)" +
                                  (auto > 0 ? $"  ·  {auto} by the audit" : _audit == null ? "  ·  run the audit to verify items automatically" : string.Empty);
        }

        private void ResetChecklist()
        {
            if (!EditorUtility.DisplayDialog("Reset Checklist", "Reset all checklist items to unchecked?", "RESET", "CANCEL"))
                return;

            foreach (var item in Items)
                EditorPrefs.DeleteKey(PrefKeyPrefix + item.Id);

            Rebuild();
        }

        private void Rebuild()
        {
            Root.Clear();
            BuildUI();
        }
    }
}
