using Rewired;

using UnityEngine;
using UnityEngine.EventSystems;

using TMPro;

namespace Wagenheimer.RewiredHelper
{
    /// <summary>
    /// Automatically shows/hides a registered <see cref="UI.RewiredOnScreenKeyboard"/> whenever a
    /// <c>TMP_InputField</c> is selected while the active input is a joystick (Steam Deck's default control
    /// scheme, Xbox/PlayStation pads, or any Rewired joystick). Touch already gets the OS's native on-screen
    /// keyboard for free, and mouse/keyboard obviously needs none, so only the joystick case needs this.
    /// No per-field setup: place one <see cref="UI.RewiredOnScreenKeyboard"/> in the scene and it just works.
    /// </summary>
    public partial class RewiredInputManager
    {
        [Tooltip("Automatically show the on-screen keyboard when a TMP_InputField is selected with a gamepad (required for Steam Deck's on-screen-keyboard certification requirement). Off has no effect unless a RewiredOnScreenKeyboard exists in the scene.")]
        public bool ShowOnScreenKeyboardOnGamepadTextInput = true;

        [Tooltip("Only show the on-screen keyboard on Steam Deck. Other gamepads (Xbox/PlayStation pads on a PC or console) usually have a system keyboard or a physical one. The Unity Editor always shows it with a gamepad (or the Play Mode device simulation), so it can be tested.")]
        public bool OnScreenKeyboardOnlyOnSteamDeck = true;

        private static readonly System.Collections.Generic.HashSet<UI.RewiredOnScreenKeyboard> _onScreenKeyboards = new();

        /// <summary>The on-screen keyboard that is showing right now, or null. Used to lift forms above it (see <see cref="UI.RewiredKeyboardAvoider"/>).</summary>
        public static UI.RewiredOnScreenKeyboard ActiveOnScreenKeyboard
        {
            get
            {
                foreach (var keyboard in _onScreenKeyboards)
                {
                    if (keyboard != null && keyboard.isActive) return keyboard;
                }
                return null;
            }
        }

        /// <summary>
        /// True only in the Unity Editor, where the keyboard is always allowed so it can be tested with a gamepad. (The Play Mode device
        /// simulation, <c>DebugForceControllerType</c>, is itself Editor-only, so it must not be referenced from code that ships in builds.)
        /// </summary>
        private static bool IsOnScreenKeyboardTestingInEditor
        {
            get
            {
#if UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>Pure rule for whether the keyboard may open on this device. The Editor and a simulated device (testing) always count.</summary>
        public static bool IsOnScreenKeyboardAllowed(bool onlyOnSteamDeck, bool isSteamDeck, bool testingInEditor) =>
            !onlyOnSteamDeck || isSteamDeck || testingInEditor;

        private GameObject _lastKeyboardSelection;

        public static void RegisterOnScreenKeyboard(UI.RewiredOnScreenKeyboard keyboard)
        {
            if (keyboard != null) _onScreenKeyboards.Add(keyboard);
        }

        public static void UnregisterOnScreenKeyboard(UI.RewiredOnScreenKeyboard keyboard)
        {
            if (keyboard != null) _onScreenKeyboards.Remove(keyboard);
        }

        /// <summary>
        /// Registers every <see cref="UI.RewiredOnScreenKeyboard"/> already in the scene, including inactive
        /// ones. The generated keyboard starts inactive (so it never runs <c>OnEnable</c> to register itself),
        /// which is why the manager must scan for it rather than rely on self-registration alone. Safe to call
        /// repeatedly: it drops entries destroyed with a previous scene and uses a set, so re-adding is a no-op.
        /// </summary>
        internal void DiscoverOnScreenKeyboards()
        {
            _onScreenKeyboards.RemoveWhere(keyboard => keyboard == null);

#pragma warning disable 0618 // FindObjectsOfType(Type, bool) is the only active+inactive overload on Unity 2021.3
            foreach (var keyboard in UnityEngine.Object.FindObjectsOfType<UI.RewiredOnScreenKeyboard>(true))
                _onScreenKeyboards.Add(keyboard);
#pragma warning restore 0618
        }

        /// <summary>True while any registered on-screen keyboard is showing.</summary>
        public static bool IsOnScreenKeyboardActive
        {
            get
            {
                foreach (var keyboard in _onScreenKeyboards)
                {
                    if (keyboard != null && keyboard.isActive) return true;
                }
                return false;
            }
        }

        // Frame in which the keyboard used a Back/Menu press. Scripts that run later in that same frame see the keyboard
        // already closed, so "is it open" alone would let the same press reach them.
        private static int _keyboardConsumedFrame = -1;

        // True from the press the keyboard used until that button is let go. A button stays down for many frames, so a script
        // reading GetButton (held) or GetButtonUp (released) would otherwise still react to it after the keyboard closed.
        private static bool _keyboardPressHeld;

        /// <summary>
        /// True when <paramref name="action"/> is Back or Menu and the on-screen keyboard is using it (it is open, or it
        /// closed with this very press, which counts until the button is released). <see cref="GetButtonDown"/>,
        /// <see cref="GetButton"/>, <see cref="GetButtonUp"/> and <see cref="anyButton"/> already honour it; code that reads
        /// the Rewired player directly should check it first.
        /// </summary>
        public static bool IsOwnedByOnScreenKeyboard(string action) =>
            (action == "BackButton" || action == "MenuButton") &&
            KeyboardOwnsPress(IsOnScreenKeyboardActive, Time.frameCount == _keyboardConsumedFrame, _keyboardPressHeld);

        /// <summary>The ownership rule on its own, so it can be tested without a controller.</summary>
        public static bool KeyboardOwnsPress(bool keyboardOpen, bool consumedThisFrame, bool pressStillHeld) =>
            keyboardOpen || consumedThisFrame || pressStillHeld;

        // Runs at the start of every Update. Reads the raw player on purpose: the public GetButton hides the owned press.
        private static void ReleaseKeyboardPressWhenLetGo()
        {
            if (!_keyboardPressHeld || Time.frameCount == _keyboardConsumedFrame) return;

            // The release frame itself still belongs to the keyboard, hence GetButtonUp / GetKeyUp.
            _keyboardPressHeld =
                Input.GetKey(KeyCode.Escape) || Input.GetKeyUp(KeyCode.Escape) ||
                PlayerAction(p => p.GetButton("BackButton") || p.GetButtonUp("BackButton") ||
                                  p.GetButton("MenuButton") || p.GetButtonUp("MenuButton"));
        }

        // Statics survive between Play sessions when the project disables the domain reload; without this a press or a
        // watched form from the previous session would leak into the next one.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetKeyboardPressState()
        {
            _keyboardConsumedFrame = -1;
            _keyboardPressHeld = false;
            _watchedField = null;
            _watchedFieldName = null;
            _watchUntil = 0f;
        }

        // Seconds after a Back press in which the form must still be there. Longer than a dialog's closing animation,
        // because a form closed by mistake only disappears when that animation ends.
        private const float FormWatchSeconds = 1f;

        private static TMP_InputField _watchedField;
        private static string _watchedFieldName;
        private static float _watchUntil;

        /// <summary>
        /// Self-check for every game: Back on an open keyboard must leave the form alone. Starts watching the field that was
        /// being typed in; <see cref="CheckFormSurvivedKeyboardBack"/> warns if it disappears.
        /// </summary>
        private static void WatchFormAfterKeyboardBack(TMP_InputField field)
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            if (field == null || !field.isActiveAndEnabled) return;

            _watchedField = field;
            _watchedFieldName = field.name;
            _watchUntil = Time.unscaledTime + FormWatchSeconds;
        }

        private static void CheckFormSurvivedKeyboardBack()
        {
            if (_watchedFieldName == null || Time.frameCount == _keyboardConsumedFrame) return;

            var formClosed = _watchedField == null || !_watchedField.isActiveAndEnabled;
            if (formClosed)
            {
                Debug.LogWarning($"[RewiredHelper] The form with the field '{_watchedFieldName}' closed when Back was pressed on the " +
                                 "on-screen keyboard, so the typed text was lost. Another script or component is reading Back/Escape: " +
                                 "use RewiredInputManager.GetButtonDown(\"BackButton\") or check " +
                                 "RewiredInputManager.IsOwnedByOnScreenKeyboard(\"BackButton\") there. The Setup Audit lists the lines.");
            }

            // Any new press is the player's own choice (a second Back closes the form on purpose, a click may press Cancel).
            var newPress = Input.anyKeyDown || GetAnyButtonDown();
            if (formClosed || newPress || Time.unscaledTime > _watchUntil)
            {
                _watchedField = null;
                _watchedFieldName = null;
            }
        }

        /// <summary>
        /// After CLOSE / B the field stays selected, so the selection does not change and nothing would reopen the keyboard.
        /// Pressing A (submit) on that field brings it back.
        /// </summary>
        private void TryReopenDismissedKeyboard(GameObject selected)
        {
            if (selected == null || CurrentControllerType != ControllerType.Joystick) return;

            var inputField = selected.GetComponent<TMP_InputField>();
            if (inputField == null) return;
            if (!IsOnScreenKeyboardAllowed(OnScreenKeyboardOnlyOnSteamDeck, IsSteamDeck, IsOnScreenKeyboardTestingInEditor)) return;
            if (!IsSubmitActionPressed() && !Input.GetKeyDown(KeyCode.JoystickButton0)) return;

            foreach (var keyboard in _onScreenKeyboards)
            {
                if (keyboard != null && !keyboard.isActive && keyboard.DismissedFor == inputField)
                    keyboard.ReopenFor(inputField);
            }
        }

        /// <summary>
        /// Where the keyboard is not allowed (everything except Steam Deck, unless turned off) it must never be visible, even when the scene
        /// was saved with it enabled: a phone or tablet already has its own keyboard and has no way to close this one.
        /// </summary>
        private void HideKeyboardsWhereNotAllowed()
        {
            if (_onScreenKeyboards.Count == 0) return;
            if (IsOnScreenKeyboardAllowed(OnScreenKeyboardOnlyOnSteamDeck, IsSteamDeck, IsOnScreenKeyboardTestingInEditor)) return;

            foreach (var keyboard in _onScreenKeyboards)
            {
                if (keyboard != null && keyboard.gameObject.activeSelf)
                    keyboard.SetActive(false);
            }
        }

        private void HandleOnScreenKeyboard()
        {
            HideKeyboardsWhereNotAllowed();
            if (!ShowOnScreenKeyboardOnGamepadTextInput || _onScreenKeyboards.Count == 0) return;

            var eventSystem = EventSystem.current;
            var selected = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
            if (selected == _lastKeyboardSelection)
            {
                TryReopenDismissedKeyboard(selected);
                return;
            }

            _lastKeyboardSelection = selected;

            var inputField = selected != null ? selected.GetComponent<TMP_InputField>() : null;
            bool wantsKeyboard = inputField != null && CurrentControllerType == ControllerType.Joystick &&
                                 IsOnScreenKeyboardAllowed(OnScreenKeyboardOnlyOnSteamDeck, IsSteamDeck, IsOnScreenKeyboardTestingInEditor);

            foreach (var keyboard in _onScreenKeyboards)
            {
                if (keyboard == null) continue;

                // The player closed the keyboard on this field: stay closed until the selection moves elsewhere.
                keyboard.ClearDismissed(inputField);
                bool dismissed = inputField != null && keyboard.DismissedFor == inputField;

                if (wantsKeyboard && !dismissed)
                {
                    if (!keyboard.isActive || keyboard.focus != inputField)
                        keyboard.SetActiveFocus(inputField);
                    else
                        keyboard.RestoreKeySelection();
                }
                else if (keyboard.isActive && !keyboard.ContainsSelection(selected))
                {
                    // Selecting one of the keyboard's own keys (D-pad / stick) must NOT count as leaving the field,
                    // otherwise the keyboard would close the moment the player tried to type.
                    keyboard.SetActive(false);
                }
            }
        }
    }
}
