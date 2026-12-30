using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using Wagenheimer.RewiredHelper.UI;

namespace Wagenheimer.RewiredHelper.Editor
{
    /// <summary>
    /// What a new <see cref="ControllerHintsPanel"/> says: the lines for the actions this package knows, their translations, and
    /// the conversion of the rows of an old Controller Help dialog. No scene access, so it is unit-tested.
    /// </summary>
    internal static class ControllerHintsDefaults
    {
        // In the order they appear. An action the project does not have is left out; one that has no gamepad button is hidden by
        // the panel at runtime, and so is a second line with the same picture (MouseX and UIHorizontal on the left stick).
        private static readonly ControllerHint[] Known =
        {
            new ControllerHint("PointerX", "padpointer", "Pointer"),
            new ControllerHint("MouseX", "padpointer", "Pointer"),
            new ControllerHint("UIHorizontal", "padmove", "Move"),
            new ControllerHint("MouseLeftButton", "padselect", "Select"),
            new ControllerHint("BackButton", "back", "Back"),
            new ControllerHint("MenuButton", "padmenu", "Menu"),
        };

        // Must stay above Translations: static fields are initialised in the order they are written.
        private static readonly string[] Languages =
            { "English", "French", "German", "Italian", "Spanish", "Russian", "Czech", "Polish", "Portuguese", "Dutch", "Korean", "Japanese" };

        /// <summary>term -> (I2 language name -> text). One word each: the lines are narrow.</summary>
        internal static readonly Dictionary<string, Dictionary<string, string>> Translations = new Dictionary<string, Dictionary<string, string>>
        {
            ["padpointer"] = Texts("Pointer", "Pointeur", "Zeiger", "Puntatore", "Puntero", "Указатель", "Ukazatel", "Wskaźnik", "Ponteiro", "Aanwijzer", "포인터", "ポインター"),
            ["padmove"] = Texts("Move", "Déplacer", "Bewegen", "Muovi", "Mover", "Движение", "Pohyb", "Ruch", "Mover", "Bewegen", "이동", "移動"),
            ["padselect"] = Texts("Select", "Choisir", "Auswählen", "Seleziona", "Elegir", "Выбрать", "Vybrat", "Wybierz", "Selecionar", "Kiezen", "선택", "決定"),
            ["padmenu"] = Texts("Menu", "Menu", "Menü", "Menu", "Menú", "Меню", "Menu", "Menu", "Menu", "Menu", "메뉴", "メニュー"),
            ["back"] = Texts("Back", "Retour", "Zurück", "Indietro", "Volver", "Назад", "Zpět", "Wstecz", "Voltar", "Terug", "뒤로", "戻る"),
        };

        private static Dictionary<string, string> Texts(params string[] texts) =>
            Languages.Zip(texts, (language, text) => (language, text)).ToDictionary(p => p.language, p => p.text);

        /// <summary>The lines for a project with these Rewired actions. Null (unknown) gives every known line.</summary>
        internal static List<ControllerHint> For(ICollection<string> actionNames)
        {
            var result = new List<ControllerHint>();
            foreach (ControllerHint known in Known)
                if ((actionNames == null || actionNames.Contains(known.action)) && result.All(h => h.term != known.term))
                    result.Add(Copy(known));
            return result;
        }

        /// <summary>One row of the old dialog: an action ("MouseX+MouseY" for a pair of axes), its text and its I2 term, if any.</summary>
        internal readonly struct OldRow
        {
            public readonly string Action, Text, Term;

            public OldRow(string action, string text = null, string term = null)
            {
                Action = action;
                Text = text;
                Term = term;
            }
        }

        /// <summary>
        /// Lines equivalent to the old rows, in the same order. The text and term written in the old dialog win; then the known
        /// ones; then the name of the action. The two axes of a stick become one line, as the dialog also did.
        /// </summary>
        internal static List<ControllerHint> FromOldRows(IEnumerable<OldRow> rows)
        {
            var result = new List<ControllerHint>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (OldRow row in rows)
            {
                if (string.IsNullOrEmpty(row.Action)) continue;
                string action = row.Action.Split('+')[0];
                bool isSecondAxis = action.EndsWith("Y", StringComparison.Ordinal) && seen.Contains(action.Substring(0, action.Length - 1) + "X");
                if (isSecondAxis || !seen.Add(action)) continue;

                ControllerHint known = Known.FirstOrDefault(h => h.action == action);
                string label = !string.IsNullOrEmpty(row.Text) ? Sentence(row.Text) : known?.label ?? Nicify(action);
                result.Add(new ControllerHint(action, !string.IsNullOrEmpty(row.Term) ? row.Term : known?.term ?? "", label));
            }
            return result;
        }

        private static ControllerHint Copy(ControllerHint h) => new ControllerHint(h.action, h.term, h.label, h.secondAction, h.context);

        /// <summary>"MoveCameraLeft" -> "Move Camera Left".</summary>
        internal static string Nicify(string name)
        {
            var text = new StringBuilder();
            for (var i = 0; i < name.Length; i++)
            {
                if (i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1])) text.Append(' ');
                text.Append(name[i]);
            }
            return text.ToString();
        }

        /// <summary>The old dialog wrote everything in capitals; the panel does not: "BACK" -> "Back". Mixed case stays.</summary>
        private static string Sentence(string text) =>
            text.Any(char.IsLower) || text.Length < 2 ? text : text.Substring(0, 1) + text.Substring(1).ToLowerInvariant();
    }
}
