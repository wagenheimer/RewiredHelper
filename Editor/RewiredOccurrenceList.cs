using System;
using System.Collections.Generic;
using System.Linq;

using UnityEditor;

using UnityEngine;
using UnityEngine.UIElements;

using Object = UnityEngine.Object;

namespace Wagenheimer.RewiredHelper.Editor
{
    /// <summary>
    /// The "review one by one" list of a code finding: every offending line grouped by script, each with its
    /// suggested change, Open (jumps to the line), the per-line Fix when one exists and a Reviewed checkbox.
    /// Each script header has "Ignore file" (writes the finding's opt-out marker on the first line).
    /// Reviewed marks persist per project in EditorPrefs, keyed by the line's text so they survive line shifts.
    /// </summary>
    internal static class RewiredOccurrenceList
    {
        private const string PrefsPrefix = "RewiredHelper.Reviewed.";
        private const string OpenStatePrefix = "RewiredHelper.Occurrences.";
        private const string HideReviewedKey = "RewiredHelper.Occurrences.HideReviewed";

        private sealed class Context
        {
            public string Title;
            public IReadOnlyList<AuditLocation> Locations;
            public string FileIgnoreMarker;
            public Action OnFixed;
            public VisualElement List;
            public Foldout Foldout;
        }

        public static VisualElement Create(string findingTitle, IReadOnlyList<AuditLocation> locations,
            string fileIgnoreMarker = null, Action onFixed = null)
        {
            var openKey = OpenStatePrefix + findingTitle;
            var foldout = new Foldout { value = SessionState.GetBool(openKey, true) };
            foldout.AddToClassList("rh-occ");
            foldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.target == foldout) SessionState.SetBool(openKey, evt.newValue);
            });

            var context = new Context
            {
                Title = findingTitle,
                Locations = locations,
                FileIgnoreMarker = fileIgnoreMarker,
                OnFixed = onFixed,
                List = new VisualElement(),
                Foldout = foldout
            };

            foldout.Add(BuildToolbar(context));
            foldout.Add(context.List);
            Fill(context);
            return foldout;
        }

        private static VisualElement BuildToolbar(Context context)
        {
            var bar = new VisualElement();
            bar.AddToClassList("rh-occ-toolbar");

            var hide = new Toggle("Hide reviewed") { value = EditorPrefs.GetBool(HideReviewedKey, false) };
            hide.AddToClassList("rh-occ-hide");
            hide.RegisterValueChangedCallback(evt =>
            {
                EditorPrefs.SetBool(HideReviewedKey, evt.newValue);
                Fill(context);
            });
            bar.Add(hide);

            var clear = new Button(() =>
            {
                foreach (var location in context.Locations) SetReviewed(context.Title, location, false);
                Fill(context);
            }) { text = "Reset reviewed", tooltip = "Mark every line of this finding as not reviewed again." };
            clear.AddToClassList("rh-toolbar-btn");
            clear.AddToClassList("rh-occ-btn");
            bar.Add(clear);
            return bar;
        }

        private static void Fill(Context context)
        {
            context.List.Clear();
            string title = context.Title;
            var locations = context.Locations;

            int reviewed = locations.Count(l => IsReviewed(title, l));
            int left = locations.Count - reviewed;
            context.Foldout.text = left == 0
                ? $"✓ All {locations.Count} occurrence(s) reviewed"
                : $"{left} to review  ·  {reviewed}/{locations.Count} reviewed";

            bool hideReviewed = EditorPrefs.GetBool(HideReviewedKey, false);

            foreach (var file in locations.GroupBy(l => l.Path).OrderByDescending(g => g.Count(l => !IsReviewed(title, l))))
            {
                var visible = file
                    .OrderBy(l => IsReviewed(title, l))
                    .ThenBy(l => l.Line)
                    .Where(l => !hideReviewed || !IsReviewed(title, l))
                    .ToList();
                if (visible.Count == 0) continue;

                context.List.Add(CreateFileHeader(context, file.Key, file.Count(l => !IsReviewed(title, l)), file.Count()));

                foreach (var location in visible)
                    context.List.Add(CreateLine(context, location));
            }
        }

        private static VisualElement CreateFileHeader(Context context, string path, int left, int total)
        {
            var row = new VisualElement();
            row.AddToClassList("rh-occ-file-row");

            var label = new Label($"{System.IO.Path.GetFileName(path)}  ({left}/{total})") { tooltip = path };
            label.AddToClassList("rh-occ-file");
            row.Add(label);

            if (!string.IsNullOrEmpty(context.FileIgnoreMarker))
            {
                var ignore = new Button(() =>
                {
                    if (!EditorUtility.DisplayDialog("Ignore File",
                            $"Ignore every '{context.Title}' warning in {System.IO.Path.GetFileName(path)}?\n\n" +
                            $"Adds this comment on the first line of the script:\n// {context.FileIgnoreMarker}\n\n" +
                            "Delete the comment to bring the warnings back.",
                            "Ignore File", "Cancel"))
                        return;

                    if (LegacyInputSuggester.IgnoreFile(path, context.FileIgnoreMarker))
                        context.OnFixed?.Invoke();
                })
                {
                    text = "Ignore file",
                    tooltip = $"Ignore all of this finding's warnings in this script (adds // {context.FileIgnoreMarker})."
                };
                ignore.AddToClassList("rh-toolbar-btn");
                ignore.AddToClassList("rh-occ-btn");
                row.Add(ignore);
            }

            return row;
        }

        private static VisualElement CreateLine(Context context, AuditLocation location)
        {
            bool reviewed = IsReviewed(context.Title, location);

            var block = new VisualElement();
            block.AddToClassList("rh-occ-block");
            if (reviewed) block.AddToClassList("rh-occ-done");

            var row = new VisualElement();
            row.AddToClassList("rh-occ-line");

            var check = new Toggle { value = reviewed, tooltip = "Reviewed: keep it as is (deliberate) or already handled." };
            check.AddToClassList("rh-occ-check");
            check.RegisterValueChangedCallback(evt =>
            {
                SetReviewed(context.Title, location, evt.newValue);
                Fill(context);
            });
            row.Add(check);

            var number = new Label(location.Line > 0 ? location.Line.ToString() : "file");
            number.AddToClassList("rh-occ-number");
            row.Add(number);

            var snippet = new Label(string.IsNullOrEmpty(location.Snippet) ? location.Path : location.Snippet.Trim());
            snippet.AddToClassList("rh-occ-snippet");
            snippet.tooltip = location.Path + (location.Line > 0 ? ":" + location.Line : string.Empty);
            row.Add(snippet);

            var open = new Button(() => Open(location)) { text = "Open", tooltip = "Open the script at this line." };
            open.AddToClassList("rh-toolbar-btn");
            open.AddToClassList("rh-occ-btn");
            row.Add(open);

            if (!string.IsNullOrEmpty(location.FixLabel) && location.FixedLine != null && location.Line > 0)
            {
                var fix = new Button(() =>
                {
                    if (LegacyInputSuggester.Apply(location, location.FixedLine))
                        context.OnFixed?.Invoke();
                })
                {
                    text = location.FixLabel,
                    tooltip = "Writes this line:\n" + location.FixedLine.Trim()
                };
                fix.AddToClassList("rh-toolbar-btn");
                fix.AddToClassList("rh-toolbar-btn-primary");
                fix.AddToClassList("rh-occ-btn");
                row.Add(fix);
            }

            block.Add(row);

            if (!string.IsNullOrEmpty(location.Suggestion))
            {
                var hint = new Label(location.Suggestion);
                hint.AddToClassList("rh-occ-hint");
                block.Add(hint);
            }

            return block;
        }

        private static void Open(AuditLocation location)
        {
            var asset = AssetDatabase.LoadAssetAtPath<Object>(location.Path);
            if (asset == null)
            {
                Debug.LogWarning($"[RewiredHelper] Script not found: {location.Path}");
                return;
            }

            AssetDatabase.OpenAsset(asset, Mathf.Max(location.Line, 1));
        }

        private static string Key(string findingTitle, AuditLocation location)
        {
            // Per project (two projects can share a path), per finding, per line text (survives line shifts).
            string identity = $"{Application.dataPath}|{findingTitle}|{location.Path}|{(location.Snippet ?? string.Empty).Trim()}";
            return PrefsPrefix + Hash128.Compute(identity);
        }

        internal static bool IsReviewed(string findingTitle, AuditLocation location) =>
            EditorPrefs.GetBool(Key(findingTitle, location), false);

        private static void SetReviewed(string findingTitle, AuditLocation location, bool value)
        {
            if (value) EditorPrefs.SetBool(Key(findingTitle, location), true);
            else EditorPrefs.DeleteKey(Key(findingTitle, location));
        }
    }
}
