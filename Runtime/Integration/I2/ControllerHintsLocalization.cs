using I2.Loc;

using TMPro;

using UnityEngine;

using Wagenheimer.RewiredHelper.UI;

namespace Wagenheimer.RewiredHelper.I2Integration
{
    /// <summary>
    /// Gives the texts of the <see cref="ControllerHintsPanel"/> to I2 Localization: every label gets a Localize with the term of
    /// its hint, so it follows a change of language by itself. A term that does not exist keeps the English label.
    /// </summary>
    internal static class ControllerHintsLocalization
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Install() => ControllerHintsPanel.LabelBinder = Bind;

        private static void Bind(TMP_Text label, ControllerHint hint, string fontTerm)
        {
            ControllerHintsPanel.WriteEnglish(label, hint, fontTerm); // stays when the term does not exist
            if (string.IsNullOrEmpty(hint.term) || LocalizationManager.GetTermData(hint.term) == null) return;

            var localize = label.gameObject.AddComponent<Localize>();
            if (string.IsNullOrEmpty(fontTerm)) localize.SetTerm(hint.term);
            else localize.SetTerm(hint.term, fontTerm); // I2: the secondary term of a TMP text is its font
        }
    }
}
