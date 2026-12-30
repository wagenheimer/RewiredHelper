using System;

using UnityEngine;

namespace Wagenheimer.RewiredHelper.UI
{
    /// <summary>One line of the <see cref="ControllerHintsPanel"/>: the picture of a gamepad button and what it does.</summary>
    [Serializable]
    public class ControllerHint
    {
        [Tooltip("Rewired action. Its picture comes from the element of the gamepad it is mapped to; not mapped = line hidden.")]
        public string action;

        [Tooltip("Optional second action, for a pair such as LB and RB that share one text.")]
        public string secondAction;

        [Tooltip("I2 Localization term of the text. Without I2, or when the term does not exist, the label below is used.")]
        public string term;

        [Tooltip("Text in English, one or two words.")]
        public string label;

        [Tooltip("Empty = always. Otherwise the line shows only while ControllerHintsPanel.SetContext was given this name, " +
                 "or while the active scene has it.")]
        public string context;

        public ControllerHint() { }

        public ControllerHint(string action, string term, string label, string secondAction = "", string context = "")
        {
            this.action = action;
            this.term = term;
            this.label = label;
            this.secondAction = secondAction;
            this.context = context;
        }

        /// <summary>True when the line belongs to the current context or scene (names compared without case).</summary>
        public bool AppliesTo(string currentContext, string sceneName) =>
            string.IsNullOrEmpty(context) ||
            string.Equals(context, currentContext, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(context, sceneName, StringComparison.OrdinalIgnoreCase);
    }
}
