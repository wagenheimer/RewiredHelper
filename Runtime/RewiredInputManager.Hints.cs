using System;

using Rewired;

using UnityEngine.SceneManagement;

namespace Wagenheimer.RewiredHelper
{
    // When the controller help may appear: shared by the hints panel (UI/ControllerHintsPanel.cs, the standard) and by the
    // older one-time dialog opened through OnShowControllerHelp.
    public partial class RewiredInputManager
    {
        /// <summary>
        /// The player really is on a gamepad. CurrentControllerType alone is not enough: it says Joystick before any input, and a
        /// PC can report a pad nobody is holding, or a virtual XInput one.
        /// </summary>
        public bool IsGamepadInUse =>
            ReInput.isReady && !IsUsingTouch && CurrentControllerType == ControllerType.Joystick &&
            (IsGamepadForcedInEditor ||
             ReInput.controllers.GetLastActiveController()?.type == ControllerType.Joystick);

        /// <summary>
        /// The dashboard is simulating a gamepad. DebugForceControllerType exists only in the Editor, so builds must never name it.
        /// </summary>
        private static bool IsGamepadForcedInEditor =>
#if UNITY_EDITOR
            DebugForceControllerType == ControllerType.Joystick;
#else
            false;
#endif

        /// <summary>
        /// The hints panel may appear now: gamepad in use, UI not blocked, no on-screen keyboard, scene not in
        /// ControllerHelpBlockedScenes and the IControllerHelpGate of the game agrees.
        /// </summary>
        public bool CanShowControllerHints =>
            IsGamepadInUse && !_uiBlocker.IsUiBlocked && !UIBlockerOverlay.Enabled && !IsOnScreenKeyboardActive &&
            !IsControllerHelpBlockedHere() && _controllerHelpGate.CanShowControllerHelp;

        private bool IsControllerHelpBlockedHere()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            foreach (string blocked in ControllerHelpBlockedScenes)
                if (!string.IsNullOrEmpty(blocked) && string.Equals(blocked, sceneName, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }
    }
}
