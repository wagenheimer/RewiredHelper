using I2.Loc;
using Rewired;
using UnityEngine;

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

        /// <summary>
        /// Rewrites the labels whose term has a per-device variant ("[i2s_...]"), then raises
        /// <see cref="LocalizationManager.OnLocalizeEvent"/> for texts set from code.
        /// Not <c>LocalizeAll(true)</c>: that rewrites every label, including those whose text the game completed
        /// from code ("Owned: {0}", a reason appended to a message), and would undo it on each device switch.
        /// </summary>
        public void ForceUpdateSpecialization()
        {
            foreach (var localize in Resources.FindObjectsOfTypeAll<Localize>())
            {
                // Skip prefab assets: their instances are localized when enabled.
                if (localize == null || !localize.gameObject.scene.IsValid()) continue;

                // FinalTerm is empty until the first localization; mTerm is the serialized one.
                var primary = string.IsNullOrEmpty(localize.FinalTerm) ? localize.mTerm : localize.FinalTerm;
                var secondary = string.IsNullOrEmpty(localize.FinalSecondaryTerm) ? localize.mTermSecondary : localize.FinalSecondaryTerm;
                if (HasSpecialization(primary) || HasSpecialization(secondary))
                    localize.OnLocalize(true);
            }

            LocalizationManager.LocalizeAll();
        }

        private static bool HasSpecialization(string term)
        {
            if (string.IsNullOrEmpty(term) || term == "-") return false;

            var data = LocalizationManager.GetTermData(term);
            return data != null && HasSpecialization(data.Languages);
        }

        private static bool HasSpecialization(string[] translations)
        {
            if (translations == null) return false;

            foreach (var text in translations)
                if (text != null && text.Contains("[i2s_")) return true;

            return false;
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
