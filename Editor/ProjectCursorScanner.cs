using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;

namespace Wagenheimer.RewiredHelper.Editor
{
    public sealed class CursorCodeHit
    {
        public string Path;
        public int Line;
        public string Snippet;

        public string ScriptName => System.IO.Path.GetFileName(Path);
        public UnityEngine.Object Asset => AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(Path);
    }

    /// <summary>
    /// Finds project scripts that write the OS cursor directly (<c>Cursor.visible</c> /
    /// <c>Cursor.SetCursor</c>). The helper decides cursor visibility from the active input
    /// device, so a second owner shows two pointers (project cursor + OS cursor) or none at all.
    /// </summary>
    public static class ProjectCursorScanner
    {
        static readonly Regex CursorWrite = new Regex(
            @"Cursor\s*\.\s*(visible\s*=|SetCursor\s*\()",
            RegexOptions.Compiled);

        /// <summary>
        /// Put <c>rewired-helper: ignore-cursor</c> in a comment to opt a file out of this scan.
        /// Use it for deliberate fallbacks that only run when the helper is not installed.
        /// </summary>
        public const string IgnoreMarker = "rewired-helper: ignore-cursor";

        const int MaxFileBytes = 512 * 1024;

        public static List<CursorCodeHit> FindCursorOverrides(int maxHits = 20) =>
            FindLines(IsCursorWriteLine, maxHits, "Cursor");

        /// <summary>
        /// Lines that turn <c>RewiredInputManager.UseProjectCustomCursor</c> on (anything but a literal <c>false</c>).
        /// That flag hides the OS pointer on PC because it promises the game draws its own mouse pointer; when the
        /// game does not, players are left with no visible mouse at all.
        /// </summary>
        public static List<CursorCodeHit> FindHiddenPointerWrites(int maxHits = 20) =>
            FindLines(IsHiddenPointerWriteLine, maxHits, "UseProjectCustomCursor");

        /// <summary>
        /// Project scripts that declare a cursor class of their own (<c>GameCursor</c>, <c>GameCursorPositioner</c>,
        /// <c>CustomCursor</c>) next to the helper's. The helper draws and places every pointer, so a project copy is at
        /// best dead code and at worst a second cursor or a stale reference that hides the real one.
        /// </summary>
        public static List<CursorCodeHit> FindProjectCursorScripts(int maxHits = 20) =>
            FindLines(IsCursorClassLine, maxHits, "Cursor");

        static readonly Regex HiddenPointerWrite = new Regex(
            @"UseProjectCustomCursor\s*=(?!=)(?!\s*false\b)",
            RegexOptions.Compiled);

        static readonly Regex CursorClass = new Regex(
            @"\bclass\s+(GameCursor|GameCursorPositioner|CustomCursor)\b",
            RegexOptions.Compiled);

        /// <summary>Pure rule: a line that sets UseProjectCustomCursor to something other than false.</summary>
        public static bool IsHiddenPointerWriteLine(string line) =>
            ProjectInputScanner.IsInCode(line, HiddenPointerWrite.Match(line ?? string.Empty));

        /// <summary>Pure rule: a line that declares a project cursor class.</summary>
        public static bool IsCursorClassLine(string line) =>
            ProjectInputScanner.IsInCode(line, CursorClass.Match(line ?? string.Empty));

        /// <summary>Scans the project scripts in the shared scan scope, line by line, for lines matching <paramref name="isHit"/>.</summary>
        static List<CursorCodeHit> FindLines(Func<string, bool> isHit, int maxHits, string preFilter)
        {
            var hits = new List<CursorCodeHit>();

            IEnumerable<string> scripts;
            try
            {
                scripts = AssetDatabase.FindAssets("t:MonoScript")
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => p.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) &&
                                p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return hits;
            }

            var ignoredPrefixes = ProjectInputScanner.ReadIgnoredPathPrefixes();

            foreach (string path in scripts)
            {
                // Same filters as the input scans: shared scan scope, /Editor/ folders and RewiredHelperIgnore.txt.
                if (!ScanScopeBridge.IsOwned(path)) continue;
                if (ProjectInputScanner.IsIgnoredPath(path, ignoredPrefixes)) continue;

                string text;
                try
                {
                    var info = new FileInfo(path);
                    if (!info.Exists || info.Length == 0 || info.Length > MaxFileBytes) continue;
                    text = File.ReadAllText(path);
                }
                catch
                {
                    continue;
                }

                // Cheap pre-filter: most scripts never mention the cursor.
                if (text.IndexOf(preFilter, StringComparison.Ordinal) < 0) continue;

                // Explicit opt-out for deliberate fallbacks (see IgnoreMarker).
                if (text.IndexOf(IgnoreMarker, StringComparison.OrdinalIgnoreCase) >= 0) continue;

                string[] lines = text.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    if (!isHit(lines[i])) continue;

                    hits.Add(new CursorCodeHit
                    {
                        Path = path,
                        Line = i + 1,
                        Snippet = lines[i].Trim()
                    });

                    if (hits.Count >= maxHits) return hits;
                }
            }

            return hits;
        }

        /// <summary>Pure rule for one source line: a cursor write that is not inside a line comment.</summary>
        public static bool IsCursorWriteLine(string line) =>
            ProjectInputScanner.IsInCode(line, CursorWrite.Match(line ?? string.Empty));
    }
}
