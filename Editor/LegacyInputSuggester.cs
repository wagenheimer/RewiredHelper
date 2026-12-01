using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

using UnityEditor;

using UnityEngine;

namespace Wagenheimer.RewiredHelper.Editor
{
    /// <summary>What to do with one legacy-Input line: the replacement it gets, or why it stays.</summary>
    internal enum LegacyLineKind
    {
        /// <summary>Every legacy call on the line has a drop-in RewiredInputManager replacement.</summary>
        Replace,

        /// <summary>Keyboard shortcut for developers/cheats: keep it, mark it keyboard-only.</summary>
        DevShortcut,

        /// <summary>Gameplay keyboard key: needs a Rewired action (keyboard + gamepad), a human decision.</summary>
        GameplayKey
    }

    internal sealed class LegacyLineSuggestion
    {
        public LegacyLineKind Kind;
        public string Suggestion;
        public string FixLabel;

        /// <summary>The line after the fix (replacement or keyboard-only marker).</summary>
        public string FixedLine;
    }

    /// <summary>
    /// Turns each line found by <see cref="ProjectInputScanner.FindLegacyInput"/> into a concrete suggestion
    /// and a one-click edit:
    /// <list type="bullet">
    /// <item><description><c>Input.anyKeyDown/anyKey</c>, <c>Input.mousePosition</c>, <c>Input.GetMouseButton*</c>,
    /// <c>Input.GetButton*("x")</c>, <c>Input.GetAxis*("x")</c> become the static RewiredInputManager
    /// equivalents on the same line (gamepad and virtual cursor included);</description></item>
    /// <item><description>keyboard keys used as developer/cheat shortcuts get the
    /// <see cref="ProjectInputScanner.KeyboardOnlyLineMarker"/> comment (intentionally keyboard-only);</description></item>
    /// <item><description>gameplay keys are explained (create a Rewired action) and can also be marked.</description></item>
    /// </list>
    /// Pure text rules, unit-testable; <see cref="Apply"/> rewrites the file only when the line is unchanged.
    /// </summary>
    internal static class LegacyInputSuggester
    {
        private const string Manager = "RewiredInputManager";
        private const string Namespace = "Wagenheimer.RewiredHelper";

        private static readonly (Regex Pattern, string Replacement)[] Replacements =
        {
            (new Regex(@"\bInput\s*\.\s*anyKeyDown\b"), Manager + ".GetAnyButtonDown()"),
            (new Regex(@"\bInput\s*\.\s*anyKey\b"), Manager + ".GetAnyButton()"),
            (new Regex(@"\bInput\s*\.\s*mousePosition\b"), Manager + ".RewiredMousePosition"),
            (new Regex(@"\bInput\s*\.\s*GetMouseButton(Down|Up)?\s*\("), Manager + ".GetMouseButton$1("),
            (new Regex(@"\bInput\s*\.\s*GetButton(Down|Up)?\s*\(\s*(""[^""]*"")"), Manager + ".GetButton$1($2"),
            (new Regex(@"\bInput\s*\.\s*GetAxis(Raw)?\s*\(\s*(""[^""]*"")"), Manager + ".GetAxis$1($2")
        };

        private static readonly Regex KeyRead = new Regex(@"\bInput\s*\.\s*GetKey(?:Down|Up)?\s*\(");
        private static readonly Regex OtherLegacy = new Regex(@"\bInput\s*\.\s*(mouseScrollDelta|GetButton|GetAxis)");
        private static readonly Regex NamedAction = new Regex(@"GetButton(?:Down|Up)?\(\s*""([^""]*)""|GetAxis(?:Raw)?\(\s*""([^""]*)""");

        /// <summary>Signs that a keyboard read is a developer or cheat shortcut, not gameplay.</summary>
        private static readonly Regex DevSigns = new Regex(
            @"isCheat|Cheat|Application\s*\.\s*isEditor|Debug\s*\.\s*isDebugBuild|DEVELOPMENT_BUILD|" +
            @"KeyCode\s*\.\s*F\d{1,2}\b|KeyCode\s*\.\s*(Left|Right)(Control|Alt|Shift|Command)",
            RegexOptions.IgnoreCase);

        private static readonly Regex DevPaths = new Regex(@"Editor|Debug|Cheat|Test", RegexOptions.IgnoreCase);

        public static LegacyLineSuggestion Suggest(string path, string line)
        {
            string trimmed = line ?? string.Empty;
            string replaced = trimmed;
            foreach (var (pattern, replacement) in Replacements)
                replaced = pattern.Replace(replaced, replacement);

            bool stillKeys = KeyRead.IsMatch(replaced);
            bool stillOther = OtherLegacy.IsMatch(replaced);

            if (!stillKeys && !stillOther && replaced != trimmed)
            {
                var actions = NamedAction.Matches(replaced).Cast<Match>()
                    .Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value)
                    .Where(a => !string.IsNullOrEmpty(a)).Distinct().ToList();

                return new LegacyLineSuggestion
                {
                    Kind = LegacyLineKind.Replace,
                    Suggestion = "→ " + replaced.Trim() +
                                 (actions.Count > 0
                                     ? $"   (needs the Rewired action{(actions.Count > 1 ? "s" : "")} {string.Join(", ", actions.Select(a => "'" + a + "'"))})"
                                     : "   (gamepad, mouse and touch included)"),
                    FixLabel = "Replace",
                    FixedLine = replaced
                };
            }

            if (stillKeys && (DevSigns.IsMatch(trimmed) || DevPaths.IsMatch(path ?? string.Empty)))
            {
                return new LegacyLineSuggestion
                {
                    Kind = LegacyLineKind.DevShortcut,
                    Suggestion = "Developer/cheat shortcut: keep it on the keyboard. Marking it removes it from the audit.",
                    FixLabel = "Mark dev shortcut",
                    FixedLine = WithMarker(trimmed)
                };
            }

            return new LegacyLineSuggestion
            {
                Kind = LegacyLineKind.GameplayKey,
                Suggestion = stillKeys
                    ? "Keyboard key in gameplay: create a Rewired action bound to the key and a gamepad button, then use " +
                      Manager + ".GetButtonDown(\"Action\"). If it is keyboard-only on purpose, mark it."
                    : "No drop-in replacement (e.g. mouseScrollDelta): read it through Rewired, or mark it keyboard/mouse-only.",
                FixLabel = "Mark keyboard-only",
                FixedLine = WithMarker(trimmed)
            };
        }

        private static string WithMarker(string line) =>
            line.TrimEnd() + " // " + ProjectInputScanner.KeyboardOnlyLineMarker;

        /// <summary>Rewrites one line when it still reads exactly like the scan saw it. Returns false otherwise.</summary>
        public static bool Apply(AuditLocation location, string fixedLine, bool import = true, bool addUsing = true)
        {
            try
            {
                string text = File.ReadAllText(location.Path);
                string newline = text.Contains("\r\n") ? "\r\n" : "\n";
                var lines = text.Split('\n');
                int index = location.Line - 1;

                if (index < 0 || index >= lines.Length || lines[index].Trim() != (location.Snippet ?? string.Empty).Trim())
                {
                    Debug.LogWarning($"[RewiredHelper] {location.Path}:{location.Line} changed since the audit; run it again.");
                    return false;
                }

                string original = lines[index].TrimEnd('\r');
                string indent = original.Substring(0, original.Length - original.TrimStart().Length);
                bool hadCr = lines[index].EndsWith("\r", StringComparison.Ordinal);
                lines[index] = indent + fixedLine.Trim() + (hadCr ? "\r" : string.Empty);

                string result = string.Join("\n", lines);
                if (addUsing && fixedLine.Contains(Manager + ".") && !HasNamespace(result))
                    result = "using " + Namespace + ";" + newline + result;

                File.WriteAllText(location.Path, result, new UTF8Encoding(HasBom(location.Path)));
                if (import) AssetDatabase.ImportAsset(location.Path);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[RewiredHelper] Could not edit {location.Path}: {ex.Message}");
                return false;
            }
        }

        private static void EnsureUsing(string path)
        {
            try
            {
                string text = File.ReadAllText(path);
                if (HasNamespace(text)) return;
                string newline = text.Contains("\r\n") ? "\r\n" : "\n";
                File.WriteAllText(path, "using " + Namespace + ";" + newline + text, new UTF8Encoding(HasBom(path)));
            }
            catch (Exception ex)
            {
                Debug.LogError($"[RewiredHelper] Could not add the using line to {path}: {ex.Message}");
            }
        }

        /// <summary>
        /// Puts <paramref name="marker"/> as a comment on the first line of the script, which opts the whole
        /// file out of the matching code check. Returns false when the file already carries it or cannot be written.
        /// </summary>
        public static bool IgnoreFile(string path, string marker)
        {
            try
            {
                string text = File.ReadAllText(path);
                if (text.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0) return false;
                string newline = text.Contains("\r\n") ? "\r\n" : "\n";
                File.WriteAllText(path, "// " + marker + newline + text, new UTF8Encoding(HasBom(path)));
                AssetDatabase.ImportAsset(path);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[RewiredHelper] Could not mark {path}: {ex.Message}");
                return false;
            }
        }

        private static bool HasNamespace(string text) =>
            Regex.IsMatch(text, @"^\s*using\s+" + Regex.Escape(Namespace) + @"\s*;", RegexOptions.Multiline) ||
            Regex.IsMatch(text, @"^\s*namespace\s+" + Regex.Escape(Namespace) + @"\b", RegexOptions.Multiline);

        private static bool HasBom(string path)
        {
            var bytes = File.ReadAllBytes(path);
            return bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        }

        /// <summary>
        /// "Fix" of the whole finding: replaces every line with a drop-in equivalent and marks every dev
        /// shortcut, after a confirmation listing the counts. Gameplay keys stay for a human decision.
        /// </summary>
        public static void FixAllWithConfirmation(IReadOnlyList<AuditLocation> locations)
        {
            var plan = locations
                .Select(l => (Location: l, Suggestion: Suggest(l.Path, l.Snippet)))
                .Where(p => p.Suggestion.Kind != LegacyLineKind.GameplayKey)
                .ToList();

            int replace = plan.Count(p => p.Suggestion.Kind == LegacyLineKind.Replace);
            int mark = plan.Count(p => p.Suggestion.Kind == LegacyLineKind.DevShortcut);
            int left = locations.Count - plan.Count;

            if (plan.Count == 0)
            {
                EditorUtility.DisplayDialog("Fix Legacy Input",
                    $"Nothing automatic left: the {left} remaining line(s) are gameplay keys that need a Rewired action. " +
                    "Review them one by one in the list.", "OK");
                return;
            }

            if (!EditorUtility.DisplayDialog("Fix Legacy Input",
                    $"{replace} line(s) will switch to RewiredInputManager (gamepad, mouse and touch included).\n" +
                    $"{mark} developer/cheat shortcut(s) will be marked keyboard-only.\n" +
                    $"{left} gameplay key(s) stay for you to review.\n\nScripts are edited in place (use version control to review).",
                    "Fix", "Cancel"))
                return;

            int done = 0;
            // Lines first (the using line is added once per file afterwards, so no pending line number shifts).
            foreach (var step in plan)
                if (Apply(step.Location, step.Suggestion.FixedLine, import: false, addUsing: false)) done++;

            foreach (var path in plan.Where(p => p.Suggestion.Kind == LegacyLineKind.Replace).Select(p => p.Location.Path).Distinct())
                EnsureUsing(path);

            foreach (var path in plan.Select(p => p.Location.Path).Distinct())
                AssetDatabase.ImportAsset(path);

            Debug.Log($"[RewiredHelper] Legacy Input: {done}/{plan.Count} line(s) fixed, {left} gameplay key(s) left to review.");
        }
    }
}
