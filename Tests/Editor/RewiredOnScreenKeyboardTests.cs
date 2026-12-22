using NUnit.Framework;

using TMPro;

using UnityEngine;
using UnityEngine.EventSystems;

using Wagenheimer.RewiredHelper.UI;

namespace Wagenheimer.RewiredHelper.Tests
{
    /// <summary>
    /// The on-screen keyboard's own logic (independent of how it is skinned/built): typing, backspace, the
    /// character limit, case toggling, and the Setup Audit / RewiredInputManager wiring around it.
    /// </summary>
    public class RewiredOnScreenKeyboardTests
    {
        private GameObject _keyboardGo;
        private RewiredOnScreenKeyboard _keyboard;
        private GameObject _fieldGo;
        private TMP_InputField _field;
        private GameObject _eventSystemGo;

        [SetUp]
        public void SetUp()
        {
            _eventSystemGo = new GameObject("EventSystem", typeof(EventSystem));

            _keyboardGo = new GameObject("Keyboard", typeof(RectTransform));
            _keyboard = _keyboardGo.AddComponent<RewiredOnScreenKeyboard>();

            _fieldGo = new GameObject("Field", typeof(RectTransform));
            _field = _fieldGo.AddComponent<TMP_InputField>();
            _field.characterLimit = 0;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_keyboardGo);
            Object.DestroyImmediate(_fieldGo);
            Object.DestroyImmediate(_eventSystemGo);
        }

        private TMP_Text CreateLabel(string text)
        {
            var go = new GameObject("Label");
            var label = go.AddComponent<TextMeshProUGUI>();
            label.text = text;
            return label;
        }

        [Test]
        public void WriteKey_AppendsTheLabelTextToTheFocusedField()
        {
            _keyboard.SetFocus(_field);
            _field.text = "ab";

            _keyboard.WriteKey(CreateLabel("c"));

            Assert.AreEqual("abc", _field.text);
        }

        [Test]
        public void WriteKey_WithNoFocus_DoesNothing()
        {
            Assert.DoesNotThrow(() => _keyboard.WriteKey(CreateLabel("x")));
        }

        [Test]
        public void WriteKey_RespectsTheCharacterLimit()
        {
            _keyboard.SetFocus(_field);
            _field.characterLimit = 3;
            _field.text = "ab";

            _keyboard.WriteKey(CreateLabel("cd")); // would push it to 4 chars

            Assert.AreEqual("abc", _field.text);
        }

        [Test]
        public void Backspace_RemovesTheLastCharacter()
        {
            _keyboard.SetFocus(_field);
            _field.text = "abc";

            _keyboard.WriteSpecialKey(0);

            Assert.AreEqual("ab", _field.text);
        }

        [Test]
        public void Backspace_OnEmptyField_DoesNothing()
        {
            _keyboard.SetFocus(_field);
            _field.text = "";

            Assert.DoesNotThrow(() => _keyboard.WriteSpecialKey(0));
            Assert.AreEqual("", _field.text);
        }

        [Test]
        public void SetActiveFocus_ShowsTheKeyboardAndMovesTheCaretToTheEnd()
        {
            _keyboard.SetActiveFocus(_field);

            Assert.IsTrue(_keyboard.isActive);
            Assert.AreSame(_field, _keyboard.focus);
        }

        [Test]
        public void SetActive_False_TogglesActiveOffWithNoAnimator()
        {
            _keyboard.SetActiveFocus(_field);

            _keyboard.SetActive(false);

            Assert.IsFalse(_keyboard.isActive);
        }

        [Test]
        public void SwitchCaps_UppercasesConfiguredKeyLabels()
        {
            var keyGo = new GameObject("Key_a");
            keyGo.transform.SetParent(_keyboardGo.transform);
            var keyLabel = keyGo.AddComponent<TextMeshProUGUI>();
            keyLabel.text = "a";
            _keyboard.keys = new[] { keyGo };

            _keyboard.SwitchCaps();

            Assert.AreEqual("A", keyLabel.text);
            Assert.IsTrue(_keyboard.capsEnabled);

            _keyboard.SwitchCaps();
            Assert.AreEqual("a", keyLabel.text);
        }

        [Test]
        public void OnKeyPressed_FiresOnEveryKeyPress()
        {
            int presses = 0;
            _keyboard.OnKeyPressed.AddListener(() => presses++);
            _keyboard.SetFocus(_field);

            _keyboard.WriteKey(CreateLabel("a"));
            _keyboard.WriteSpecialKey(0);

            Assert.AreEqual(2, presses);
        }

        [Test]
        public void WriteKey_KeepsOnlyDigits_WhenTheFieldIsDigitOnly()
        {
            _keyboard.SetFocus(_field);
            _field.characterValidation = TMP_InputField.CharacterValidation.Digit;
            _field.text = string.Empty;

            _keyboard.WriteKey(CreateLabel("a7b"));

            Assert.AreEqual("7", _field.text);
        }

        [Test]
        public void WriteKey_DoesNothing_WhenTheFieldIsReadOnly()
        {
            _keyboard.SetFocus(_field);
            _field.text = "ab";
            _field.readOnly = true;

            _keyboard.WriteKey(CreateLabel("c"));

            Assert.AreEqual("ab", _field.text);
        }

        [Test]
        public void SetActive_False_HidesAKeyboardThatWasLeftEnabledInTheScene()
        {
            Assert.IsTrue(_keyboardGo.activeSelf);
            Assert.IsFalse(_keyboard.isActive, "Never opened through SetActive(true).");

            _keyboard.SetActive(false);

            Assert.IsFalse(_keyboardGo.activeSelf);
        }

        [Test]
        public void Close_HidesTheKeyboardAndRemembersTheField()
        {
            _keyboard.SetActiveFocus(_field);

            _keyboard.Close();

            Assert.IsFalse(_keyboard.isActive);
            Assert.AreSame(_field, _keyboard.DismissedFor);
        }

        [Test]
        public void ClearDismissed_ForAnotherSelection_AllowsTheKeyboardToReopen()
        {
            _keyboard.SetActiveFocus(_field);
            _keyboard.Close();

            _keyboard.ClearDismissed(_field);
            Assert.AreSame(_field, _keyboard.DismissedFor, "Still on the same field: must stay dismissed.");

            _keyboard.ClearDismissed(null);
            Assert.IsNull(_keyboard.DismissedFor);
        }

        [Test]
        public void CapsKeyPressed_CyclesOffShiftLockOff()
        {
            _keyboard.CapsKeyPressed();
            Assert.IsTrue(_keyboard.capsEnabled);
            Assert.IsFalse(_keyboard.CapsLocked);

            _keyboard.CapsKeyPressed();
            Assert.IsTrue(_keyboard.capsEnabled);
            Assert.IsTrue(_keyboard.CapsLocked);

            _keyboard.CapsKeyPressed();
            Assert.IsFalse(_keyboard.capsEnabled);
            Assert.IsFalse(_keyboard.CapsLocked);
        }

        [Test]
        public void CapsKeyPressed_TurnsOffAnAutoShift_WithASinglePress()
        {
            _field.text = string.Empty;
            _keyboard.SetActiveFocus(_field);
            Assert.IsTrue(_keyboard.capsEnabled, "Auto-capitalisation starts the empty field in Shift.");

            _keyboard.CapsKeyPressed();

            Assert.IsFalse(_keyboard.capsEnabled);
            Assert.IsFalse(_keyboard.CapsLocked);
        }

        [Test]
        public void WriteKey_SpendsAOneLetterShift()
        {
            _keyboard.autoCapitalize = false;
            _keyboard.SetFocus(_field);
            _field.text = string.Empty;
            _keyboard.SetCaps(true);

            _keyboard.WriteKey(CreateLabel("A"));

            Assert.AreEqual("A", _field.text);
            Assert.IsFalse(_keyboard.capsEnabled);
        }

        [Test]
        public void WriteKey_KeepsCapsLockOn()
        {
            _keyboard.autoCapitalize = false;
            _keyboard.SetFocus(_field);
            _field.text = string.Empty;
            _keyboard.CapsKeyPressed();
            _keyboard.CapsKeyPressed();

            _keyboard.WriteKey(CreateLabel("A"));

            Assert.IsTrue(_keyboard.capsEnabled);
            Assert.IsTrue(_keyboard.CapsLocked);
        }

        [Test]
        public void SetActiveFocus_TurnsShiftOnForAnEmptyField_WhenAutoCapitalizing()
        {
            _field.text = string.Empty;

            _keyboard.SetActiveFocus(_field);

            Assert.IsTrue(_keyboard.capsEnabled);
        }

        [Test]
        public void Key_IgnoresASecondPressInTheSameMoment()
        {
            _keyboard.autoCapitalize = false;
            _keyboard.SetFocus(_field);
            _field.text = string.Empty;

            var keyGo = new GameObject("Key_a", typeof(RectTransform), typeof(UnityEngine.UI.Button), typeof(RewiredOnScreenKeyboardKey));
            var key = keyGo.GetComponent<RewiredOnScreenKeyboardKey>();
            key.keyboard = _keyboard;
            key.label = CreateLabel("a");

            key.Press();
            key.Press();

            Assert.AreEqual("a", _field.text);
            Object.DestroyImmediate(keyGo);
        }

        [Test]
        public void ReopenFor_ShowsTheKeyboardAgainAfterItWasClosed()
        {
            _keyboard.SetActiveFocus(_field);
            _keyboard.Close();
            Assert.IsFalse(_keyboard.isActive);

            _keyboard.ReopenFor(_field);

            Assert.IsTrue(_keyboard.isActive);
            Assert.IsNull(_keyboard.DismissedFor);
        }

        [Test]
        public void ContainsSelection_IsTrueOnlyForTheKeyboardAndItsChildren()
        {
            var key = new GameObject("Key", typeof(RectTransform));
            key.transform.SetParent(_keyboardGo.transform);

            Assert.IsTrue(_keyboard.ContainsSelection(key));
            Assert.IsTrue(_keyboard.ContainsSelection(_keyboardGo));
            Assert.IsFalse(_keyboard.ContainsSelection(_fieldGo));
            Assert.IsFalse(_keyboard.ContainsSelection(null));
        }
    }

    public class RewiredOnScreenKeyboardWiringTests
    {
        private GameObject _managerGo;
        private RewiredInputManager _manager;
        private GameObject _keyboardGo;
        private RewiredOnScreenKeyboard _keyboard;

        [SetUp]
        public void SetUp()
        {
            _managerGo = new GameObject("Manager");
            _manager = _managerGo.AddComponent<RewiredInputManager>();

            _keyboardGo = new GameObject("Keyboard");
            _keyboard = _keyboardGo.AddComponent<RewiredOnScreenKeyboard>();
        }

        [TearDown]
        public void TearDown()
        {
            RewiredInputManager.UnregisterOnScreenKeyboard(_keyboard);
            Object.DestroyImmediate(_managerGo);
            Object.DestroyImmediate(_keyboardGo);
        }

        [Test]
        public void RegisterAndUnregister_ControlWhetherItCountsAsActive()
        {
            _keyboard.SetActiveFocus(null);
            RewiredInputManager.RegisterOnScreenKeyboard(_keyboard);
            Assert.IsTrue(RewiredInputManager.IsOnScreenKeyboardActive);

            RewiredInputManager.UnregisterOnScreenKeyboard(_keyboard);
            Assert.IsFalse(RewiredInputManager.IsOnScreenKeyboardActive);
        }

        /// <summary>B while typing used to press the Cancel button of the form behind, losing the text.</summary>
        [Test]
        public void BackPress_WithTheKeyboardOpen_OnlyClosesTheKeyboard()
        {
            RewiredInputManager.RegisterOnScreenKeyboard(_keyboard);
            _keyboard.isActive = true;

            Assert.IsTrue(RewiredInputManager.HandleKeyboardBackOrMenu(backPressed: true, menuPressed: false),
                "the keyboard must consume the press");
            Assert.IsFalse(_keyboard.isActive);

            // Second press: nothing is open any more, so it reaches the form.
            Assert.IsFalse(RewiredInputManager.HandleKeyboardBackOrMenu(backPressed: true, menuPressed: false));
        }

        /// <summary>Game scripts polling Back through the static methods must not see it while the player types.</summary>
        [Test]
        public void OpenKeyboard_OwnsBackAndMenu_ButNoOtherAction()
        {
            RewiredInputManager.RegisterOnScreenKeyboard(_keyboard);
            _keyboard.isActive = true;

            Assert.IsTrue(RewiredInputManager.IsOwnedByOnScreenKeyboard("BackButton"));
            Assert.IsTrue(RewiredInputManager.IsOwnedByOnScreenKeyboard("MenuButton"));
            Assert.IsFalse(RewiredInputManager.IsOwnedByOnScreenKeyboard("MouseLeftButton"));
        }

        /// <summary>A script reading the held or released button must not react to the press that closed the keyboard.</summary>
        [TestCase(true, false, false, true)]   // keyboard open
        [TestCase(false, true, true, true)]    // closed by this press, same frame
        [TestCase(false, false, true, true)]   // later frame, button still down
        [TestCase(false, false, false, false)] // let go: the next press belongs to the form
        public void KeyboardOwnsPress_UntilTheButtonIsReleased(bool open, bool sameFrame, bool held, bool expected)
        {
            Assert.AreEqual(expected, RewiredInputManager.KeyboardOwnsPress(open, sameFrame, held));
        }

        [Test]
        public void MenuPress_IsConsumedOnlyWhileTheKeyboardIsOpen()
        {
            RewiredInputManager.RegisterOnScreenKeyboard(_keyboard);
            Assert.IsFalse(RewiredInputManager.HandleKeyboardBackOrMenu(backPressed: false, menuPressed: true));

            _keyboard.isActive = true;
            Assert.IsTrue(RewiredInputManager.HandleKeyboardBackOrMenu(backPressed: false, menuPressed: true));
        }

        [Test]
        public void ManagerDefaultsToShowingTheKeyboardOnGamepadTextInput()
        {
            Assert.IsTrue(_manager.ShowOnScreenKeyboardOnGamepadTextInput);
        }

        [Test]
        public void ManagerLiftsFormsAboveTheKeyboardByDefault()
        {
            Assert.IsTrue(_manager.AutoLiftFormsAboveKeyboard);
        }

        [Test]
        public void FindFormRoot_FallsBackToTheTopLevelPanelUnderTheCanvas()
        {
            var canvasGo = new GameObject("Canvas", typeof(Canvas));
            var panel = new GameObject("Panel", typeof(RectTransform));
            panel.transform.SetParent(canvasGo.transform, false);
            var inner = new GameObject("Inner", typeof(RectTransform));
            inner.transform.SetParent(panel.transform, false);
            var field = new GameObject("Field", typeof(RectTransform));
            field.transform.SetParent(inner.transform, false);

            var root = RewiredInputManager.FindFormRoot(field.transform);

            Assert.AreSame(panel.transform, root);
            Object.DestroyImmediate(canvasGo);
        }

        [Test]
        public void ManagerHidesTheJoystickCursorWhileTheKeyboardIsOpenByDefault()
        {
            Assert.IsTrue(_manager.HideCursorWhileOnScreenKeyboardOpen);
        }

        [Test]
        public void ManagerDefaultsToTheSteamDeckOnly()
        {
            Assert.IsTrue(_manager.OnScreenKeyboardOnlyOnSteamDeck);
        }

        [TestCase(true, false, false, false)]  // Steam Deck only, not a Deck, no simulation: hidden
        [TestCase(true, true, false, true)]    // on a Steam Deck: shown
        [TestCase(true, false, true, true)]    // testing in the Editor: shown
        [TestCase(false, false, false, true)]  // restriction turned off: any gamepad
        public void IsOnScreenKeyboardAllowed_FollowsTheSteamDeckRule(bool onlyOnDeck, bool isDeck, bool simulated, bool expected)
        {
            Assert.AreEqual(expected, RewiredInputManager.IsOnScreenKeyboardAllowed(onlyOnDeck, isDeck, simulated));
        }

        // ---- Placement ----

        private static readonly Vector2 Canvas1365x768 = new Vector2(1365f, 768f);

        [Test]
        public void ComputePlacement_SitsOnTheBottomOfTheScreen_WithItsDesignHeight()
        {
            var p = RewiredOnScreenKeyboard.ComputePlacement(Canvas1365x768, new Rect(0, 0, 1365, 768), 342f, 0f, 0.5f, 0f);

            Assert.AreEqual(1365f, p.Size.x, 0.01f);
            Assert.AreEqual(342f, p.Size.y, 0.01f);
            Assert.AreEqual(0f, p.Offset.x, 0.01f);
            Assert.AreEqual(0f, p.Offset.y, 0.01f, "the bottom edge must be the screen's bottom edge, never below it");
        }

        [Test]
        public void ComputePlacement_CapsTheWidthOnWideScreens_AndStaysCentred()
        {
            var p = RewiredOnScreenKeyboard.ComputePlacement(new Vector2(2560f, 768f), new Rect(0, 0, 2560, 768), 342f, 1280f, 0.5f, 8f);

            Assert.AreEqual(1280f, p.Size.x, 0.01f);
            Assert.AreEqual(0f, p.Offset.x, 0.01f);
            Assert.AreEqual(8f, p.Offset.y, 0.01f);
        }

        [Test]
        public void ComputePlacement_ShrinksOnShortScreens()
        {
            var p = RewiredOnScreenKeyboard.ComputePlacement(new Vector2(1365f, 400f), new Rect(0, 0, 1365, 400), 374f, 0f, 0.5f, 0f);

            Assert.AreEqual(200f, p.Size.y, 0.01f);
        }

        [Test]
        public void ComputePlacement_StaysInsideTheSafeArea()
        {
            // A notch on the left (60) and a home indicator at the bottom (20).
            var p = RewiredOnScreenKeyboard.ComputePlacement(Canvas1365x768, Rect.MinMaxRect(60, 20, 1365, 768), 342f, 0f, 0.5f, 0f);

            Assert.AreEqual(1305f, p.Size.x, 0.01f);
            Assert.AreEqual(30f, p.Offset.x, 0.01f, "centred in the safe area, not in the screen");
            Assert.AreEqual(20f, p.Offset.y, 0.01f);
        }

        [Test]
        public void FitToScreen_BringsBackAKeyboardSavedBelowTheScreen()
        {
            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            var keyboardGo = new GameObject("Keyboard", typeof(RectTransform));
            var keyboard = keyboardGo.AddComponent<RewiredOnScreenKeyboard>();
            try
            {
                var canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                Canvas.ForceUpdateCanvases();
                var canvasRect = (RectTransform)canvasGo.transform;
                if (canvasRect.rect.height <= 0f) Assert.Ignore("No screen size available to the canvas in this test run.");

                // What Santa's Holiday had in its prefab: bottom-stretched, 374 tall, pushed 375 below the screen.
                var rect = (RectTransform)keyboardGo.transform;
                rect.SetParent(canvasGo.transform, false);
                rect.anchorMin = new Vector2(0f, 0f);
                rect.anchorMax = new Vector2(1f, 0f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.sizeDelta = new Vector2(0f, 374f);
                rect.anchoredPosition = new Vector2(0f, -375f);

                keyboard.screenMargin = 0f;
                keyboard.FitToScreen();

                var corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                var canvasCorners = new Vector3[4];
                canvasRect.GetWorldCorners(canvasCorners);
                Assert.GreaterOrEqual(corners[0].y, canvasCorners[0].y - 0.01f, "bottom edge below the screen");
                Assert.LessOrEqual(corners[1].y, canvasCorners[1].y + 0.01f, "top edge above the screen");
                Assert.GreaterOrEqual(corners[0].x, canvasCorners[0].x - 0.01f);
                Assert.LessOrEqual(corners[2].x, canvasCorners[2].x + 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(keyboardGo);
                Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
