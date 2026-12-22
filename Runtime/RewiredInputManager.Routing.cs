using Rewired;

using UnityEngine;

namespace Wagenheimer.RewiredHelper
{
    /// <summary>Escape/Return routing and the submit-to-pointer bridge.</summary>
    public partial class RewiredInputManager
    {
        /// <summary>
        /// Legacy API of the in-game RewiredHelper, where the game polled Escape from its own Update. The manager
        /// already routes Escape/Return every frame, so this does nothing: calling it would fire Escape twice.
        /// Kept so code migrated from the old RewiredHelper compiles; remove the call.
        /// </summary>
        [System.Obsolete("RewiredInputManager routes Escape/Return in its own Update; remove this call.")]
        public void CheckScapeButtons() { }

        /// <summary>Routes Escape/Return to the host's modal stack when present, otherwise to the generic EscapeButton/ReturnEscapeEvent components.</summary>
        private void HandleEscapeButtons()
        {
            if (_uiBlocker.IsUiBlocked) return;

            _modalStack.PruneInactiveTop();

            // Back = Escape / Android back / B. Menu = Start. Kept apart because an open on-screen keyboard
            // gives them opposite meanings (see HandleKeyboardBackOrMenu).
            bool backPressed = Input.GetKeyDown(KeyCode.Escape);
            bool menuPressed = false;
            if (Player != null)
            {
                backPressed |= Player.GetButtonDown("BackButton");
                menuPressed = Player.GetButtonDown("MenuButton");
            }

            if (HandleKeyboardBackOrMenu(backPressed, menuPressed)) return;

            bool escapePressed = backPressed || menuPressed;

            if (escapePressed)
            {
                if (_modalStack.ModalCount > 0 && _modalStack.TryGetTopEscapeButton(out var escapeButton) &&
                    escapeButton != null && escapeButton.interactable && escapeButton.gameObject.activeSelf)
                {
                    escapeButton.onClick.Invoke();
                }
                else if (!EscapeButton.PressedScape())
                {
                    ReturnEscapeEvent.TriggerEscape();
                }
            }

            if (Input.GetKeyDown(KeyCode.Return))
            {
                TriggerReturnConfirm();
            }

            if (AutoBridgeSubmitToPointerDown)
            {
                HandleSubmitPointerBridge();
            }
        }

        /// <summary>
        /// While an on-screen keyboard is open it owns Back and Menu: Back only closes the keyboard (a second press
        /// then reaches the form), Menu confirms the text like the keyboard's OK key. Without this, B/Start pressed
        /// while typing fired the Cancel button of the form behind and threw away what the player had typed.
        /// </summary>
        /// <returns>True when the keyboard consumed the press, so it must not reach the dialogs.</returns>
        public static bool HandleKeyboardBackOrMenu(bool backPressed, bool menuPressed)
        {
            if (!backPressed && !menuPressed) return false;

            var keyboard = ActiveOnScreenKeyboard;
            if (keyboard == null) return false;

            // Back wins when both arrive: some projects map the Escape key to MenuButton as well.
            _keyboardConsumedFrame = Time.frameCount;
            _keyboardPressHeld = true;
            if (backPressed)
            {
                WatchFormAfterKeyboardBack(keyboard.focus);
                keyboard.Close();
            }
            else
            {
                keyboard.Submit();
            }

            return true;
        }

        /// <summary>
        /// The same "Return was pressed" routing <see cref="HandleEscapeButtons"/> runs for a physical Return
        /// key: invokes the top modal dialog's <see cref="UI.Dialog.OkButton"/> if one is active, otherwise
        /// raises <see cref="ReturnEscapeEvent.TriggerOk"/>. Exposed so other confirm sources — the on-screen
        /// keyboard's "OK" key, in particular — can trigger the exact same dialog-confirm behavior a real
        /// Enter key press would, instead of only submitting the focused TMP_InputField.
        /// </summary>
        public void TriggerReturnConfirm()
        {
            if (_modalStack.ModalCount > 0 && _modalStack.TryGetTopOkButton(out var okButton) &&
                okButton != null && okButton.interactable && okButton.gameObject.activeSelf)
            {
                okButton.onClick.Invoke();
            }
            else
            {
                ReturnEscapeEvent.TriggerOk();
            }
        }

        private static readonly string[] SubmitActionNames = { "UISubmit", "Submit" };

        // Action ids resolved once. Asking Rewired for a name that does not exist (Player.GetButtonDown("UISubmit"))
        // logs "The Action ... does not exist" on every call, i.e. every frame in a project without UI actions.
        private int[] _submitActionIds;

        private bool IsSubmitActionPressed()
        {
            if (Player == null || !ReInput.isReady) return false;

            if (_submitActionIds == null)
            {
                var ids = new System.Collections.Generic.List<int>();
                foreach (var name in SubmitActionNames)
                {
                    var id = ReInput.mapping.GetActionId(name);
                    if (id >= 0) ids.Add(id);
                }

                _submitActionIds = ids.ToArray();
            }

            foreach (var id in _submitActionIds)
            {
                if (Player.GetButtonDown(id)) return true;
            }

            return false;
        }

        /// <summary>
        /// When joystick/keyboard confirmation (UISubmit / Submit / Button A / Return) is pressed on a selected UI element,
        /// automatically dispatches PointerDown/PointerUp/PointerClick so audio listeners (like EventSounds / PointerDown SFX) trigger naturally.
        /// </summary>
        private void HandleSubmitPointerBridge()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null) return;

            var selected = es.currentSelectedGameObject;
            if (selected == null || !selected.activeInHierarchy) return;

            // A UI Toolkit runtime panel makes *its own* GameObject the Event System selection when
            // you click inside it (PanelRaycaster). Dispatching a synthetic pointer event to that
            // GameObject forwards it to the panel at eventData.position, so an old bridge click with
            // the default position landed at (0,0) — exactly the bottom-left corner where the debug
            // overlays keep their floating buttons. Panels resolve their own hit target from the real
            // pointer, so the bridge must stay out of them.
            if (selected.GetComponent<UnityEngine.UIElements.PanelRaycaster>() != null) return;

            bool submitPressed = IsSubmitActionPressed();
            if (!submitPressed)
            {
                submitPressed = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.JoystickButton0);
            }

            if (!submitPressed) return;

            var pointer = RewiredMousePosition;
            var screenPoint = pointer.sqrMagnitude > 0.01f
                ? new Vector2(pointer.x, pointer.y)
                : (Vector2)Input.mousePosition;

            var eventData = new UnityEngine.EventSystems.PointerEventData(es)
            {
                selectedObject = selected,
                button = UnityEngine.EventSystems.PointerEventData.InputButton.Left,
                position = screenPoint,
                pressPosition = screenPoint
            };

            // When a Rewired Submit action exists, the Event System's input module already submits the selected button, and
            // PointerClick would activate it a second time (a button's onClick runs for both). Then the bridge only supplies the
            // press feedback (pointer down/up) for sound listeners. Without a Submit action nothing else would press the button.
            bool moduleSubmits = _submitActionIds != null && _submitActionIds.Length > 0;

            ActiveOnScreenKeyboard?.DebugLog($"submit bridge fired on '{selected.name}' (sends PointerClick: {!moduleSubmits})");

            // 1. Dispatch pointerDown / pointerUp (and pointerClick when nothing else submits) up the hierarchy
            UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(selected, eventData, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
            UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(selected, eventData, UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
            if (!moduleSubmits)
                UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(selected, eventData, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);

            // 2. Also dispatch to any child handlers (e.g. EventSounds components attached to child objects)
            var pointerDownChildren = selected.GetComponentsInChildren<UnityEngine.EventSystems.IPointerDownHandler>();
            foreach (var handler in pointerDownChildren)
            {
                if (handler is Component c && c.gameObject != selected)
                {
                    handler.OnPointerDown(eventData);
                }
            }

            var pointerClickChildren = moduleSubmits
                ? System.Array.Empty<UnityEngine.EventSystems.IPointerClickHandler>()
                : selected.GetComponentsInChildren<UnityEngine.EventSystems.IPointerClickHandler>();
            foreach (var handler in pointerClickChildren)
            {
                if (handler is Component c && c.gameObject != selected)
                {
                    handler.OnPointerClick(eventData);
                }
            }
        }
    }
}
