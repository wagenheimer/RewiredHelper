using I2.Loc;
using Rewired;
using UnityEngine;

// No scene or script refers to this assembly: it installs itself when the game starts. Without this line the build may
// leave it out (IL2CPP, or managed stripping on), and the texts would follow the platform instead of the device in use.
[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]

namespace Wagenheimer.RewiredHelper.I2Integration
{
    /// <summary>
    /// Built-in Rewired-aware I2 Localization specialization.
    /// Returns "Touch", "Controller" or "PC" from the active input device and
    /// automatically refreshes all localized components when the device changes at runtime.
    ///
    /// Automatically active whenever both com.wagenheimer.rewiredhelper and
    /// com.wagenheimer.i2localization are installed — no manual sample import required.
    /// </summary>
    public sealed class AutoRewiredSpecializationManager : SpecializationManager
    {
        public override string GetCurrentSpecialization()
        {
            if (RewiredInputManager.IsUsingTouch)
                return "Touch";

            if (IsConsolePlatform())
                return "Controller";

            if (RewiredInputManager.Instance != null)
            {
                return RewiredInputManager.Instance.CurrentControllerType switch
                {
                    ControllerType.Keyboard => "PC",
                    ControllerType.Mouse => "PC",
                    ControllerType.Joystick => "Controller",
                    ControllerType.Custom => "Controller",
                    _ => "PC"
                };
            }

            return "PC";
        }

        public void ForceUpdateSpecialization()
        {
            LocalizationManager.LocalizeAll(true);
        }

        private static bool IsConsolePlatform()
        {
            return Application.platform switch
            {
                RuntimePlatform.Switch => true,
                RuntimePlatform.PS4 => true,
                RuntimePlatform.PS5 => true,
                RuntimePlatform.XboxOne => true,
                _ => false
            };
        }
    }

    internal static class AutoI2SpecializationInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Install()
        {
            if (!(SpecializationManager.Singleton is AutoRewiredSpecializationManager))
            {
                SpecializationManager.Singleton = new AutoRewiredSpecializationManager();
            }

            RewiredInputManager.OnInputSpecializationChanged -= OnInputSpecializationChanged;
            RewiredInputManager.OnInputSpecializationChanged += OnInputSpecializationChanged;
        }

        private static void OnInputSpecializationChanged()
        {
            if (SpecializationManager.Singleton is AutoRewiredSpecializationManager manager)
            {
                manager.ForceUpdateSpecialization();
            }
        }
    }
}
