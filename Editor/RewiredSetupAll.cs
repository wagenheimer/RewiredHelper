using System;
using System.Collections.Generic;
using System.Linq;

using UnityEditor;

using UnityEngine;

namespace Wagenheimer.RewiredHelper.Editor
{
    /// <summary>
    /// One click to bring a scene to a working Rewired Helper setup: runs the Setup Audit and applies every one-click fix, repeating
    /// because later checks depend on earlier ones (the Event System needs the manager, the UI actions need the Event System, ...).
    /// Fixes that rewrite other scenes or migrate legacy components are left to the Setup Audit, where they can be reviewed first.
    /// </summary>
    internal static class RewiredSetupAll
    {
        private const int MaxPasses = 6;

        [MenuItem(RewiredHelperMenu.SetUpEverything, priority = RewiredHelperMenu.SetUpEverythingPriority)]
        internal static void SetUpEverythingMenu() => RunWithPreview();

        private const int MaxPreviewLines = 15;

        /// <summary>
        /// Shows what will be applied and what is left for review (fixes that ask first or touch other scenes), applies the
        /// safe ones on confirmation, then reports what changed and what still needs attention. Returns false when cancelled.
        /// </summary>
        internal static bool RunWithPreview()
        {
            const string title = "Rewired Helper: Fix All Safe Issues";
            var results = RewiredHelperAudit.RunAudit();
            var safe = results.Where(IsSafeFix).ToList();
            var review = results.Where(r => r.Fix != null && !IsSafeFix(r) &&
                                            (r.Severity >= AuditSeverity.Warning || r.AffectsOtherScenes)).ToList();
            bool addsKeyboard = WillAddOnScreenKeyboard();

            if (safe.Count == 0 && !addsKeyboard)
            {
                EditorUtility.DisplayDialog(title, "Nothing to fix automatically." + DescribeReview(review), "OK");
                return false;
            }

            var lines = safe.Take(MaxPreviewLines).Select(r => $"• {r.FixLabel}: {r.Title}").ToList();
            if (safe.Count > MaxPreviewLines) lines.Add($"… and {safe.Count - MaxPreviewLines} more");
            if (addsKeyboard) lines.Add("• Create On-Screen Keyboard (this scene holds the manager)");

            if (!EditorUtility.DisplayDialog(title,
                    "Will apply in the open scene:\n" + string.Join("\n", lines) +
                    "\n\nFixes that become possible after these run too (the Event System needs the manager, and so on)." +
                    DescribeReview(review), "Apply", "Cancel"))
                return false;

            var applied = Run();
            var remaining = RewiredHelperAudit.RunAudit().Where(r => r.Severity == AuditSeverity.Fail || r.Severity == AuditSeverity.Warning).ToList();

            var summary = applied.Count == 0
                ? "Nothing was applied."
                : "Applied:\n• " + string.Join("\n• ", applied);
            summary += remaining.Count == 0
                ? "\n\n✓ No warnings or failures left."
                : $"\n\n{remaining.Count} finding(s) still need attention:\n" +
                  string.Join("\n", remaining.Take(MaxPreviewLines).Select(r => $"• {r.Title}")) +
                  "\n\nThey are manual, ask first, or change other scenes: review them in the Setup Audit.";

            EditorUtility.DisplayDialog(title, summary, "OK");
            return true;
        }

        private static string DescribeReview(List<AuditResult> review)
        {
            if (review.Count == 0) return string.Empty;
            return "\n\nLeft for you to review (they ask first, rewrite scripts or change other scenes):\n" +
                   string.Join("\n", review.Take(MaxPreviewLines).Select(r => $"• {r.FixLabel}: {r.Title}"));
        }

        private static bool WillAddOnScreenKeyboard() =>
            DefaultSetupGenerator.FindInputManagerInScene() != null && DefaultSetupGenerator.FindOnScreenKeyboardInScene() == null;

        /// <summary>Applies the safe one-click fixes until the audit has nothing left to fix. Returns the labels of what was applied.</summary>
        internal static List<string> Run()
        {
            var applied = new List<string>();
            var attempted = new HashSet<string>();

            for (var pass = 0; pass < MaxPasses; pass++)
            {
                var fixes = RewiredHelperAudit.RunAudit().Where(IsSafeFix).ToList();
                var progressed = false;

                foreach (var result in fixes)
                {
                    // A fix that did not clear its finding must not be retried forever.
                    if (!attempted.Add($"{result.Category}|{result.Title}")) continue;

                    progressed = true;
                    try
                    {
                        result.Fix();
                        applied.Add(result.FixLabel);
                        RewiredAuditHistory.Record(result.Title, result.FixLabel);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[RewiredHelper] '{result.FixLabel}' failed: {ex.Message}");
                    }
                }

                if (!progressed) break;
            }

            EnsureOnScreenKeyboard(applied);
            return applied;
        }

        /// <summary>
        /// The keyboard check stays quiet when the open scene has no input field (forms often live in prefabs), so the audit never offers
        /// it there. A persistent scene with the manager is exactly where it belongs, so Set Up Everything adds it.
        /// </summary>
        private static void EnsureOnScreenKeyboard(List<string> applied)
        {
            if (DefaultSetupGenerator.FindInputManagerInScene() == null) return;
            if (DefaultSetupGenerator.FindOnScreenKeyboardInScene() != null) return;

            DefaultSetupGenerator.CreateOnScreenKeyboardAndWire();
            applied.Add("Create On-Screen Keyboard");
            RewiredAuditHistory.Record("On-Screen Keyboard for gamepad text input", "Create On-Screen Keyboard");
        }

        private static bool IsSafeFix(AuditResult result) => RewiredHelperAudit.IsSafeFix(result);
    }
}
