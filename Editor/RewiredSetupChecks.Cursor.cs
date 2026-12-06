using System.Collections.Generic;
using System.Linq;

namespace Wagenheimer.RewiredHelper.Editor
{
    /// <summary>
    /// Project-code checks that keep every pointer owned by the helper: the mouse pointer (OS cursor, with the optional
    /// CursorTexture) and the gamepad pointer (the helper's GameCursor image).
    /// </summary>
    internal static partial class RewiredSetupChecks
    {
        internal const string HiddenPointerTitle = "Mouse pointer is never hidden by UseProjectCustomCursor";
        internal const string ProjectCursorScriptsTitle = "No project cursor scripts next to the helper's";

        /// <summary>
        /// UseProjectCustomCursor tells the helper the game draws its own mouse pointer, so the helper hides the OS
        /// pointer on PC. A game that turns it on for a "custom cursor" option without drawing a pointer ships with an
        /// invisible mouse: players report a "frozen" mouse and cannot leave menus.
        /// </summary>
        private static void CheckHiddenMousePointer(List<AuditResult> results)
        {
            var hits = ProjectCursorScanner.FindHiddenPointerWrites();

            if (hits.Count == 0)
            {
                RewiredHelperAudit.Add(results, Category, HiddenPointerTitle, true,
                    "No script in the scan scope (" + ScanScopeBridge.Describe() + ") turns UseProjectCustomCursor on.",
                    null, null, null, null, AuditSeverity.Info);
                return;
            }

            results.Add(new AuditResult
            {
                Category = Category,
                Title = HiddenPointerTitle,
                Severity = AuditSeverity.Fail,
                Detail = $"{hits.Count} line(s) in {hits.Select(h => h.Path).Distinct().Count()} script(s) turn " +
                         "RewiredInputManager.UseProjectCustomCursor on. On PC that hides the Windows/macOS pointer, because it " +
                         "promises the game draws its own mouse pointer. The helper's GameCursor is only the gamepad pointer, so " +
                         "unless the game moves a pointer of its own every frame, players are left with no visible mouse.",
                FixHint = "For a \"custom cursor\" option, set CustomCursorEnabled instead: the helper then shows the OS pointer " +
                          "with CursorTexture (a hardware cursor, always above every Canvas and without lag). Keep " +
                          "UseProjectCustomCursor = false. Add 'rewired-helper: ignore-cursor' to the file only if the game " +
                          "really draws its own mouse pointer.",
                Code = "manager.UseProjectCustomCursor = false;\nmanager.CustomCursorEnabled = customCursorEnabled;\nmanager.RefreshCursor();",
                Target = hits[0].Asset,
                ScopeFolder = ScanScopeBridge.FolderOf(hits[0].Path),
                Locations = AuditLocation.From(hits),
                FileIgnoreMarker = ProjectCursorScanner.IgnoreMarker
            });
        }

        /// <summary>
        /// A project GameCursor (often left empty after migrating to the helper) sits on the cursor object next to the
        /// helper's components. It does nothing, hides which component really drives the pointer and invites code that
        /// assumes the game draws its own cursor.
        /// </summary>
        private static void CheckProjectCursorScripts(List<AuditResult> results)
        {
            var hits = ProjectCursorScanner.FindProjectCursorScripts();

            if (hits.Count == 0)
            {
                RewiredHelperAudit.Add(results, Category, ProjectCursorScriptsTitle, true,
                    "The project declares no GameCursor / GameCursorPositioner / CustomCursor class; the helper's are used.",
                    null, null, null, null, AuditSeverity.Info);
                return;
            }

            results.Add(new AuditResult
            {
                Category = Category,
                Title = ProjectCursorScriptsTitle,
                Severity = AuditSeverity.Warning,
                Detail = $"{hits.Count} project script(s) declare their own cursor class " +
                         $"({string.Join(", ", hits.Select(h => h.ScriptName).Distinct())}). The helper draws and places every " +
                         "pointer (Wagenheimer.RewiredHelper.UI.GameCursor / GameCursorPositioner and CursorTexture), so a project " +
                         "copy is dead code at best and a second, misplaced cursor at worst.",
                FixHint = "Remove the project script and its components from prefabs and scenes (Unity reports them as missing " +
                          "scripts otherwise), and use the helper's GameCursor Image on RewiredInputManager. Add " +
                          "'rewired-helper: ignore-cursor' to the file to keep a deliberate one.",
                Target = hits[0].Asset,
                ScopeFolder = ScanScopeBridge.FolderOf(hits[0].Path),
                Locations = AuditLocation.From(hits),
                FileIgnoreMarker = ProjectCursorScanner.IgnoreMarker
            });
        }
    }
}
