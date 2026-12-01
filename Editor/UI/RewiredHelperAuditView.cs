using System;
using System.Collections.Generic;
using System.Linq;

using UnityEngine;
using UnityEngine.UIElements;

namespace Wagenheimer.RewiredHelper.Editor
{
    internal sealed class RewiredHelperAuditView
    {
        private const long CopiedFeedbackMs = 1500;
        private const float IconButtonWidth = 30f;

        public VisualElement Root { get; }

        // The audit walks the whole scene, so switching Dashboard tabs reuses the last result while nothing changed.
        // Any undoable edit, a scene switch or a build-target change invalidates it; "Run Audit Now" always re-runs.
        private static List<AuditResult> _cachedResults;
        private static string _cachedKey;

        /// <summary>The last audit run from the Dashboard (null until one ran), read by the Checklist tab.</summary>
        internal static IReadOnlyList<AuditResult> CachedResults => _cachedResults;

        /// <summary>Runs the audit and caches it, for views that need results without opening the Audit tab.</summary>
        internal static IReadOnlyList<AuditResult> RunAndCache()
        {
            _cachedResults = RewiredHelperAudit.RunAudit();
            _cachedKey = CurrentCacheKey();
            return _cachedResults;
        }

        private List<AuditResult> _results;
        private AuditSeverity? _severityFilter;
        private VisualElement _resultsContainer;
        private Label _summaryLabel;
        private Label _contextLabel;
        private VisualElement _metrics;

        public RewiredHelperAuditView()
        {
            Root = new VisualElement();
            RewiredHelperUIStyle.Apply(Root);
            BuildUI();

            if (_cachedResults != null && _cachedKey == CurrentCacheKey())
            {
                _results = _cachedResults;
                RefreshResults();
            }
            else
            {
                RunAudit();
            }
        }

        private static string CurrentCacheKey() =>
            $"{UnityEngine.SceneManagement.SceneManager.GetActiveScene().path}|{UnityEditor.Undo.GetCurrentGroup()}|{UnityEditor.EditorUserBuildSettings.activeBuildTarget}";

        private void BuildUI()
        {
            var headerCard = RewiredHelperUIStyle.CreateCard("🔍 Project Setup Verification Audit",
                "Automated scan of the open scene, pause policy and project wiring. Most findings have a one-click fix.");

            var actionsRow = Row();
            actionsRow.Add(RewiredHelperUIStyle.CreateButton("▶ Run Audit Now", RunAudit, primary: true));
            var fixAll = RewiredHelperUIStyle.CreateButton("🛠 Fix All Safe Issues…", () =>
            {
                if (RewiredSetupAll.RunWithPreview()) RunAudit();
            });
            fixAll.tooltip = "Shows what will change, applies the fixes that only add or wire things in the open scene, then lists what is left. " +
                             "Fixes that rewrite scripts, migrate components or touch other scenes are never included.";
            actionsRow.Add(fixAll);
            actionsRow.Add(RewiredHelperUIStyle.CreateButton("All", () => SetFilter(null)));
            var problems = RewiredHelperUIStyle.CreateButton("Problems Only", () => SetFilter(ProblemsFilter));
            problems.tooltip = "Show failures and warnings only (hides info and passed checks).";
            actionsRow.Add(problems);
            actionsRow.Add(RewiredHelperUIStyle.CreateButton("✕ Fails Only", () => SetFilter(AuditSeverity.Fail)));
            actionsRow.Add(RewiredHelperUIStyle.CreateButton("⚠ Warnings Only", () => SetFilter(AuditSeverity.Warning)));
            if (ScanScopeBridge.IsAvailable)
            {
                var scopeBtn = RewiredHelperUIStyle.CreateButton("📁 Scan Scope…", ScanScopeBridge.OpenSettings);
                scopeBtn.tooltip = $"Code checks only read scripts in: {ScanScopeBridge.Describe()}. " +
                                   "Change it in Project Settings → Wagenheimer → Scan Scope (shared by every Wagenheimer package).";
                actionsRow.Add(scopeBtn);
            }
            headerCard.Add(actionsRow);

            var copyRow = Row();
            copyRow.Add(CreateCopyButton("📋 Copy Report", "Copy the full audit as Markdown.",
                () => _results != null ? RewiredHelperAudit.ToMarkdown(_results) : null));
            var promptBtn = CreateCopyButton("🤖 Copy AI Fix Prompt (all)",
                "Copy one ready-to-paste prompt that makes an AI agent fix every warning and failure.",
                () => _results != null ? RewiredHelperAudit.ToPromptMarkdown(_results) : null);
            promptBtn.AddToClassList("rh-toolbar-btn-primary");
            copyRow.Add(promptBtn);
            headerCard.Add(copyRow);

            _metrics = Row();
            headerCard.Add(_metrics);

            _summaryLabel = new Label("Running audit...");
            _summaryLabel.style.fontSize = 11;
            _summaryLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            headerCard.Add(_summaryLabel);

            _contextLabel = new Label();
            _contextLabel.AddToClassList("rh-check-desc");
            headerCard.Add(_contextLabel);

            Root.Add(headerCard);

            _resultsContainer = new VisualElement();
            Root.Add(_resultsContainer);
        }

        public void RunAudit()
        {
            _results = RewiredHelperAudit.RunAudit();
            _cachedResults = _results;
            _cachedKey = CurrentCacheKey();
            RefreshResults();
        }

        /// <summary>Sentinel filter value meaning "failures and warnings" (not a real severity).</summary>
        private const AuditSeverity ProblemsFilter = (AuditSeverity)(-1);

        private bool Matches(AuditResult r)
        {
            if (!_severityFilter.HasValue) return true;
            if (_severityFilter.Value == ProblemsFilter)
                return r.Severity == AuditSeverity.Fail || r.Severity == AuditSeverity.Warning;
            return r.Severity == _severityFilter.Value;
        }

        private void SetFilter(AuditSeverity? filter)
        {
            _severityFilter = filter;
            RefreshResults();
        }

        private void RefreshResults()
        {
            _resultsContainer.Clear();
            if (_results == null || _results.Count == 0)
            {
                _resultsContainer.Add(RewiredHelperUIStyle.CreateCallout("No audit results to display."));
                return;
            }

            UpdateSummary();
            AddHistoryCard();

            var filtered = _results.Where(Matches);
            foreach (var group in filtered.GroupBy(r => r.Category))
            {
                var card = RewiredHelperUIStyle.CreateCard(group.Key);
                AddCategoryPromptButton(card, group.Key);

                // Problems first (failures, warnings, info), passed checks folded away so the open ones stand out.
                foreach (var item in group.Where(r => r.Severity != AuditSeverity.Pass).OrderByDescending(r => r.Severity))
                    card.Add(CreateRow(item));

                var passed = group.Where(r => r.Severity == AuditSeverity.Pass).ToList();
                if (passed.Count > 0)
                {
                    var key = "RewiredHelper.Audit.Passed." + group.Key;
                    var fold = new Foldout { text = $"✓ {passed.Count} passed", value = UnityEditor.SessionState.GetBool(key, false) };
                    fold.RegisterValueChangedCallback(e => { if (e.target == fold) UnityEditor.SessionState.SetBool(key, e.newValue); });
                    foreach (var item in passed) fold.Add(CreateRow(item));
                    card.Add(fold);
                }
                _resultsContainer.Add(card);
            }
        }

        private void UpdateSummary()
        {
            int fails = _results.Count(r => r.Severity == AuditSeverity.Fail);
            int warnings = _results.Count(r => r.Severity == AuditSeverity.Warning);
            int passes = _results.Count(r => r.Severity == AuditSeverity.Pass);
            int infos = _results.Count(r => r.Severity == AuditSeverity.Info);

            _metrics.Clear();
            _metrics.Add(Metric("Failures", fails, fails > 0 ? new Color(0.94f, 0.33f, 0.31f) : Muted));
            _metrics.Add(Metric("Warnings", warnings, warnings > 0 ? new Color(0.96f, 0.65f, 0.14f) : Muted));
            _metrics.Add(Metric("Info", infos, Muted));
            _metrics.Add(Metric("Passed", passes, new Color(0.35f, 0.85f, 0.45f)));

            var elsewhere = _results.Any(r => r.Title == RewiredSetupChecks.ManagerElsewhereTitle);
            var scene = string.IsNullOrEmpty(RewiredHelperAudit.LastRunScene) ? "Untitled" : RewiredHelperAudit.LastRunScene;
            _contextLabel.text = $"Audited scene: {scene}{(elsewhere ? " (project checks only: the manager lives in another scene)" : string.Empty)}" +
                                 $"  ·  target {UnityEditor.EditorUserBuildSettings.activeBuildTarget}" +
                                 (RewiredHelperAudit.LastRunTime == default ? string.Empty : $"  ·  run at {RewiredHelperAudit.LastRunTime:HH:mm:ss}");

            if (fails > 0)
            {
                _summaryLabel.text = $"❌ {fails} critical failure(s) found: resolve before publishing.";
                SetSummaryClass("rh-summary-fail");
            }
            else if (warnings > 0)
            {
                _summaryLabel.text = $"⚠️ {warnings} warning(s) found: review recommended.";
                SetSummaryClass("rh-summary-warn");
            }
            else
            {
                _summaryLabel.text = $"✓ All {passes} automated checks passed cleanly!";
                SetSummaryClass("rh-summary-pass");
            }
        }

        /// <summary>What was already fixed from the Audit in this editor session, newest first.</summary>
        private void AddHistoryCard()
        {
            var entries = RewiredAuditHistory.Entries();
            if (entries.Count == 0) return;

            var card = RewiredHelperUIStyle.CreateCard("✔ Done so far", "Fixes applied from the Audit in this editor session.");
            foreach (var entry in entries.Take(8))
            {
                var line = new Label($"{entry.Time:HH:mm:ss}   {entry.FixLabel}   ({entry.Title})");
                line.AddToClassList("rh-check-desc");
                card.Add(line);
            }

            var clear = RewiredHelperUIStyle.CreateButton("Clear", () =>
            {
                RewiredAuditHistory.Clear();
                RefreshResults();
            });
            clear.style.alignSelf = Align.FlexStart;
            card.Add(clear);
            _resultsContainer.Add(card);
        }

        /// <summary>A per-category "copy AI prompt" button in the card header, for fixing one area at a time.</summary>
        private void AddCategoryPromptButton(VisualElement card, string category)
        {
            var header = card.Q(className: "rh-card-header");
            if (header == null) return;

            var button = CreateCopyButton("🤖 Copy prompt", "Copy an AI prompt that fixes only the findings in this category.",
                () => _results != null ? RewiredHelperAudit.ToPromptMarkdown(_results, category) : null);
            button.style.marginLeft = 8;
            header.Add(button);
        }

        private void SetSummaryClass(string className)
        {
            _summaryLabel.RemoveFromClassList("rh-summary-fail");
            _summaryLabel.RemoveFromClassList("rh-summary-warn");
            _summaryLabel.RemoveFromClassList("rh-summary-pass");
            _summaryLabel.AddToClassList(className);
        }

        private VisualElement CreateRow(AuditResult item)
        {
            var trailing = new List<VisualElement> { CreateIconButton("📋", "Copy this finding.", () => FormatFinding(item)) };
            if (!string.IsNullOrEmpty(item.Prompt))
                trailing.Add(CreateIconButton("🤖", "Copy an AI prompt that fixes this finding.", () => item.Prompt));
            if (!string.IsNullOrEmpty(item.ScopeFolder) && ScanScopeBridge.IsAvailable)
                trailing.Add(CreateIgnoreFolderButton(item.ScopeFolder));

            return RewiredInspectorWidgets.CreateCheckRow(item, RunAudit, trailing);
        }

        /// <summary>Excludes the folder from every Wagenheimer code check (shared scan scope), then re-runs the audit.</summary>
        private Button CreateIgnoreFolderButton(string folder)
        {
            var button = new Button(() =>
            {
                if (!UnityEditor.EditorUtility.DisplayDialog("Ignore Folder",
                        $"Exclude '{folder}' from every Wagenheimer code check?\n\nYou can undo it in Project Settings → Wagenheimer → Scan Scope.",
                        "Ignore Folder", "Cancel"))
                    return;

                ScanScopeBridge.ExcludeFolder(folder);
                RunAudit();
            })
            {
                tooltip = $"Ignore {folder} in every Wagenheimer code check (Project Settings → Wagenheimer → Scan Scope)."
            };
            RewiredHelperUIStyle.ApplyIconText(button, "🚫");
            button.AddToClassList("rh-toolbar-btn");
            button.style.width = IconButtonWidth;
            button.style.marginLeft = 4;
            button.style.marginRight = 0;
            button.style.paddingLeft = 0;
            button.style.paddingRight = 0;
            return button;
        }

        private static readonly Color Muted = new Color(0.6f, 0.64f, 0.7f);

        private static VisualElement Metric(string label, int value, Color color)
        {
            var box = new VisualElement { style = { marginRight = 16, alignItems = Align.FlexStart } };
            var number = new Label(value.ToString()) { style = { fontSize = 18, unityFontStyleAndWeight = FontStyle.Bold, color = color } };
            var caption = new Label(label) { style = { fontSize = 10, color = Muted } };
            box.Add(number);
            box.Add(caption);
            return box;
        }

        private static VisualElement Row() =>
            new() { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 8, flexWrap = Wrap.Wrap } };

        private static string FormatFinding(AuditResult r)
        {
            var text = $"[{r.Severity}] {r.Category} - {r.Title}";
            if (!string.IsNullOrEmpty(r.Detail)) text += "\n" + r.Detail;
            if (!string.IsNullOrEmpty(r.FixHint)) text += "\nHow to fix: " + r.FixHint;
            return text;
        }

        private static Button CreateIconButton(string icon, string tooltip, Func<string> getText)
        {
            var button = CreateCopyButton(icon, tooltip, getText, "✓");
            button.style.width = IconButtonWidth;
            button.style.marginLeft = 4;
            button.style.marginRight = 0;
            button.style.paddingLeft = 0;
            button.style.paddingRight = 0;
            return button;
        }

        private static Button CreateCopyButton(string label, string tooltip, Func<string> getText, string copiedLabel = "✓ Copied")
        {
            var button = new Button { tooltip = tooltip };
            RewiredHelperUIStyle.ApplyIconText(button, label);
            button.AddToClassList("rh-toolbar-btn");
            button.clicked += () =>
            {
                var text = getText();
                RewiredHelperUIStyle.ApplyIconText(button, string.IsNullOrEmpty(text) ? "Run the audit first" : copiedLabel);
                if (!string.IsNullOrEmpty(text))
                    GUIUtility.systemCopyBuffer = text;

                button.schedule.Execute(() => RewiredHelperUIStyle.ApplyIconText(button, label)).ExecuteLater(CopiedFeedbackMs);
            };
            return button;
        }
    }
}
