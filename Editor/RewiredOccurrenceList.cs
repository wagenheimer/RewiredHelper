using System.Collections.Generic;
using System.Linq;

using UnityEditor;

using UnityEngine;
using UnityEngine.UIElements;

namespace Wagenheimer.RewiredHelper.Editor
{
    /// <summary>
    /// The "review one by one" list of a code finding: every offending line grouped by script, each with
    /// Open (jumps to the line) and a Reviewed checkbox. Reviewed marks persist per project in EditorPrefs and
    /// are keyed by the line's text, so they survive edits that shift line numbers. Reviewed lines sink to the
    /// bottom of their file and dim; the header counts what is left.
    /// </summary>
    internal static class RewiredOccurrenceList
    {
        private const string PrefsPrefix = "RewiredHelper.Reviewed.";
        private const string OpenStatePrefix = "RewiredHelper.Occurrences.";
        private const string HideReviewedKey = "RewiredHelper.Occurrences.HideReviewed";

        public static VisualElement Create(string findingTitle, IReadOnlyList<AuditLocation> locations)
        {
            var openKey = OpenStatePrefix + findingTitle;
            var foldout = new Foldout { value = SessionState.GetBool(openKey, true) };
            foldout.AddToClassList("rh-occ");
            foldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.target == foldout) SessionState.SetBool(openKey, evt.newValue);
            });

            var list = new VisualElement();
            foldout.Add(BuildToolbar(findingTitle, locations, list, foldout));
            foldout.Add(list);

            Fill(findingTitle, locations, list, foldout);
            return foldout;
        }

        private static VisualElement BuildToolbar(
            string findingTitle, IReadOnlyList<AuditLocation> locations, VisualElement list, Foldout foldout)
        {
            var bar = new VisualElement();
            bar.AddToClassList("rh-occ-toolbar");

            var hide = new Toggle("Hide reviewed") { value = EditorPrefs.GetBool(HideReviewedKey, false) };
            hide.AddToClassList("rh-occ-hide");
            hide.RegisterValueChangedCallback(evt =>
            {
                EditorPrefs.SetBool(HideReviewedKey, evt.newValue);
                Fill(findingTitle, locations, list, foldout);
            });
            bar.Add(hide);

            var clear = new Button(() =>
            {
                foreach (var location in locations) SetReviewed(findingTitle, location, false);
                Fill(findingTitle, locations, list, foldout);
            }) { text = "Reset reviewed", tooltip = "Mark every line of this finding as not reviewed again." };
            clear.AddToClassList("rh-toolbar-btn");
            clear.AddToClassList("rh-occ-btn");
            bar.Add(clear);
            return bar;
        }

        private static void Fill(string findingTitle, IReadOnlyList<AuditLocation> locations, VisualElement list, Foldout foldout)
        {
            list.Clear();

            int reviewed = locations.Count(l => IsReviewed(findingTitle, l));
            int left = locations.Count - reviewed;
            foldout.text = left == 0
                ? $"✓ All {locations.Count} occurrence(s) reviewed"
                : $"{left} to review  ·  {reviewed}/{locations.Count} reviewed";

            bool hideReviewed = EditorPrefs.GetBool(HideReviewedKey, false);

            foreach (var file in locations.GroupBy(l => l.Path).OrderByDescending(g => g.Count(l => !IsReviewed(findingTitle, l))))
            {
                var visible = file
                    .OrderBy(l => IsReviewed(findingTitle, l))
                    .ThenBy(l => l.Line)
                    .Where(l => !hideReviewed || !IsReviewed(findingTitle, l))
                    .ToList();
                if (visible.Count == 0) continue;

                int fileLeft = file.Count(l => !IsReviewed(findingTitle, l));
                var header = new Label($"{file.First().FileName}  ({fileLeft}/{file.Count()})");
                header.AddToClassList("rh-occ-file");
                header.tooltip = file.Key;
                list.Add(header);

                foreach (var location in visible)
                    list.Add(CreateLine(findingTitle, location, () => Fill(findingTitle, locations, list, foldout)));
            }
        }

        private static VisualElement CreateLine(string findingTitle, AuditLocation location, System.Action onChanged)
        {
            bool reviewed = IsReviewed(findingTitle, location);

            var row = new VisualElement();
            row.AddToClassList("rh-occ-line");
            if (reviewed) row.AddToClassList("rh-occ-done");

            var check = new Toggle { value = reviewed, tooltip = "Reviewed: keep it (deliberate) or already migrated." };
            check.AddToClassList("rh-occ-check");
            check.RegisterValueChangedCallback(evt =>
            {
                SetReviewed(findingTitle, location, evt.newValue);
                onChanged();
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
            return row;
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
