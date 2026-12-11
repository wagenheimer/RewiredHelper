using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Wagenheimer.RewiredHelper.Editor
{
    /// <summary>
    /// One-shot helper that migrates a consuming project away from a legacy, project-local
    /// <c>Dialog.cs</c> (global namespace, Assembly-CSharp) onto this package's dialog types
    /// (<see cref="Wagenheimer.RewiredHelper.UI.Dialog"/> / <c>ModalDialogStack</c> / legacy <c>Dialogs</c>).
    ///
    /// It performs these steps, all idempotent:
    /// <list type="number">
    /// <item>Deletes the legacy <c>Dialog.cs</c> script(s) and their <c>.meta</c>.</item>
    /// <item>Repoints every serialized reference (prefabs, scenes, assets, controllers) from the
    /// legacy script GUID to this package's <c>Dialog</c> script GUID, so no "Missing Script" appears.</item>
    /// <item>Adds <c>using Wagenheimer.RewiredHelper.UI;</c> to project scripts that reference the
    /// legacy types but do not import the namespace yet.</item>
    /// <item>Adapts the migrated dialogs to behaviours the legacy script had in code (see <see cref="LegacyTraits"/>):
    /// adds missing <see cref="CanvasGroup"/>s, keeps the "scale in" of panels that had none, and keeps sprite fading.</item>
    /// </list>
    ///
    /// The migration is intentionally conservative: it never rewrites identifiers, only adds a
    /// using and swaps the script GUID. Review the console report afterwards.
    /// </summary>
    public static class LegacyDialogMigrator
    {
        private const string MenuPath = RewiredHelperMenu.MigrateLegacyDialog;
        private const string PackageUsing = "using Wagenheimer.RewiredHelper.UI;";

        private static readonly string[] SerializedExtensions = { ".prefab", ".unity", ".asset", ".controller", ".playable", ".mat" };

        // Tokens that can only come from the legacy global dialog types.
        private static readonly string[] StrongTokens =
        {
            "IBloqueiaDialogosDeSerExibidos",
            "ShowDialogEffect",
            "Dialogs."
        };

        [MenuItem(MenuPath, priority = RewiredHelperMenu.MigrateLegacyDialogPriority)]
        public static void Migrate() => MigrateInternal(interactive: true);

        /// <summary>
        /// Same migration without any prompt, for automation (CI, batch scripts) and for the audit's
        /// one-click fix when a confirmation was already shown.
        /// </summary>
        public static void MigrateSilent() => MigrateInternal(interactive: false);

        static void MigrateInternal(bool interactive)
        {
            var newGuid = FindPackageDialogGuid();
            if (string.IsNullOrEmpty(newGuid))
            {
                if (interactive)
                    EditorUtility.DisplayDialog("Rewired Helper",
                        "Could not find this package's Dialog.cs. Is com.wagenheimer.rewiredhelper installed?",
                        "OK");
                else
                    Debug.LogWarning("[RewiredHelper] MigrateSilent: package Dialog.cs not found.");
                return;
            }

            var legacy = FindLegacyDialogScripts();
            if (legacy.Count == 0)
            {
                if (interactive)
                    EditorUtility.DisplayDialog("Rewired Helper",
                        "No legacy project-local Dialog.cs was found. Nothing to migrate.",
                        "OK");
                return;
            }

            if (interactive && !EditorUtility.DisplayDialog("Migrate Legacy Dialog",
                    $"Found {legacy.Count} legacy Dialog.cs file(s):\n\n" +
                    string.Join("\n", legacy.Select(l => l.path)) +
                    "\n\nThis will delete them and repoint serialized references to the package Dialog.\n" +
                    "Make sure the project is under source control (backup) before continuing.",
                    "Migrate", "Cancel"))
                return;

            if (!interactive && AnySceneDirty())
            {
                Debug.LogWarning("[RewiredHelper] MigrateSilent: save the open scenes first.");
                return;
            }

            if (interactive && !UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var traits = LegacyTraits.From(legacy.Select(l => File.ReadAllText(ToAbsolute(l.path))));
            var migratedFiles = new List<string>();
            var repointed = RepointSerializedReferences(legacy, newGuid, migratedFiles);

            foreach (var l in legacy)
                AssetDatabase.DeleteAsset(l.path);

            AssetDatabase.Refresh();

            var usingAdded = AddNamespaceUsings(legacy);

            AssetDatabase.Refresh();

            var adapted = AdaptMigratedDialogs(migratedFiles, traits);

            Debug.Log($"[RewiredHelper] Legacy Dialog migration complete. " +
                      $"Deleted {legacy.Count} script(s), repointed {repointed} asset(s), " +
                      $"added the namespace using to {usingAdded} script(s), adapted {adapted} dialog(s).");
        }

        // ── discovery ──────────────────────────────────────────────────────────────

        private static string FindPackageDialogGuid()
        {
            foreach (var guid in AssetDatabase.FindAssets("Dialog t:MonoScript"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                if (path.IndexOf("RewiredHelper", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!path.EndsWith("/UI/Dialog.cs")) continue;
                if (path.StartsWith("Assets/")) continue; // not the installed package copy
                return guid;
            }

            return null;
        }

        /// <summary>How many project-local legacy <c>Dialog.cs</c> files exist. Used by the audit.</summary>
        public static int CountLegacyDialogs() => FindLegacyDialogScripts().Count;

        /// <summary>How many prefabs/scenes/assets still reference the legacy dialog script.</summary>
        public static int CountLegacySerializedReferences()
        {
            var legacy = FindLegacyDialogScripts();
            if (legacy.Count == 0) return 0;

            var legacyGuids = new HashSet<string>(legacy.Select(l => l.guid));
            var dataPath = ToAbsolute("Assets");
            var count = 0;

            foreach (var file in Directory.GetFiles(dataPath, "*", SearchOption.AllDirectories))
            {
                var ext = Path.GetExtension(file).ToLowerInvariant();
                if (!SerializedExtensions.Contains(ext)) continue;

                string text;
                try { text = File.ReadAllText(file); }
                catch { continue; }

                if (legacyGuids.Any(text.Contains)) count++;
            }

            return count;
        }

        private static List<(string path, string guid)> FindLegacyDialogScripts()
        {
            var result = new List<(string path, string guid)>();

            foreach (var guid in AssetDatabase.FindAssets("Dialog t:MonoScript"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                if (!path.StartsWith("Assets/") || !path.EndsWith("/Dialog.cs")) continue;
                if (path.IndexOf("RewiredHelper", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;

                // Confirm it really is the legacy global Dialog component (content-based, so it
                // still works while the project is in a broken/compiling state).
                string text;
                try { text = File.ReadAllText(ToAbsolute(path)); }
                catch { continue; }

                if (!Regex.IsMatch(text, @"(^|\s)class\s+Dialog\s*:\s*MonoBehaviour")) continue;
                if (Regex.IsMatch(text, @"\bnamespace\s+[\w\.]+\s*\{")) continue; // namespaced => not the legacy one

                result.Add((path, guid));
            }

            return result;
        }

        // ── serialized reference remap ─────────────────────────────────────────────

        private static int RepointSerializedReferences(List<(string path, string guid)> legacy, string newGuid,
            List<string> changedFiles)
        {
            var legacyGuids = new HashSet<string>(legacy.Select(l => l.guid));
            var dataPath = ToAbsolute("Assets");
            var changed = 0;

            foreach (var file in Directory.GetFiles(dataPath, "*", SearchOption.AllDirectories))
            {
                var ext = Path.GetExtension(file).ToLowerInvariant();
                if (!SerializedExtensions.Contains(ext)) continue;

                var text = File.ReadAllText(file);
                if (!legacyGuids.Any(text.Contains)) continue;

                var updated = text;
                foreach (var g in legacyGuids)
                    updated = updated.Replace("guid: " + g, "guid: " + newGuid);

                if (updated != text)
                {
                    File.WriteAllText(file, updated);
                    changedFiles.Add(ToAssetPath(file));
                    changed++;
                }
            }

            return changed;
        }

        // ── behaviour adaptation ───────────────────────────────────────────────────

        /// <summary>What the legacy script did in code that the package expresses as component settings.</summary>
        public readonly struct LegacyTraits
        {
            /// <summary>Panels without a CanvasGroup scaled in from zero instead of fading.</summary>
            public readonly bool ScalesPanelsWithoutCanvasGroup;

            /// <summary>Child SpriteRenderers were faded together with the panel.</summary>
            public readonly bool FadesSprites;

            public LegacyTraits(bool scalesPanelsWithoutCanvasGroup, bool fadesSprites)
            {
                ScalesPanelsWithoutCanvasGroup = scalesPanelsWithoutCanvasGroup;
                FadesSprites = fadesSprites;
            }

            public static LegacyTraits From(IEnumerable<string> sources)
            {
                var code = StripComments(string.Join("\n", sources));
                return new LegacyTraits(code.Contains("DOScale"), code.Contains("SpriteRenderer"));
            }
        }

        /// <summary>Applies <paramref name="traits"/> to one migrated dialog. Returns true when it changed.</summary>
        public static bool AdaptDialog(UI.Dialog dialog, LegacyTraits traits) =>
            AdaptDialog(dialog, traits, dialog.TryGetComponent<CanvasGroup>(out _));

        /// <summary>Same, stating whether the panel had a CanvasGroup under the legacy script.</summary>
        public static bool AdaptDialog(UI.Dialog dialog, LegacyTraits traits, bool hadCanvasGroup)
        {
            var changed = false;
            if (!hadCanvasGroup)
            {
                dialog.gameObject.AddComponent<CanvasGroup>();
                changed = true;
            }

            var serialized = new SerializedObject(dialog);

            if (!hadCanvasGroup && traits.ScalesPanelsWithoutCanvasGroup && dialog.ShowEffect == UI.ShowDialogEffect.Fade)
            {
                serialized.FindProperty(nameof(UI.Dialog.ShowEffect)).intValue = (int)UI.ShowDialogEffect.Scale;
                serialized.FindProperty(nameof(UI.Dialog.StartScale)).floatValue = 0f;
            }
            else if (hadCanvasGroup && traits.FadesSprites && !dialog.UseFadeSpriteRenderers
                     && dialog.GetComponentsInChildren<SpriteRenderer>(true).Length > 0)
            {
                serialized.FindProperty(nameof(UI.Dialog.UseFadeSpriteRenderers)).boolValue = true;
            }

            if (!serialized.ApplyModifiedPropertiesWithoutUndo()) return changed;

            PrefabUtility.RecordPrefabInstancePropertyModifications(dialog);
            return true;
        }

        private static int AdaptMigratedDialogs(List<string> files, LegacyTraits traits)
        {
            var adapted = 0;
            bool AdaptAll(GameObject root)
            {
                var changed = false;
                foreach (var dialog in root.GetComponentsInChildren<UI.Dialog>(true))
                {
                    if (!AdaptDialog(dialog, traits)) continue;
                    adapted++;
                    changed = true;
                }
                return changed;
            }

            // Prefabs first, so scene instances inherit the values instead of overriding them.
            foreach (var path in files.Where(f => f.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase)))
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (AdaptAll(root)) PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            var scenes = files.Where(f => f.EndsWith(".unity", System.StringComparison.OrdinalIgnoreCase)).ToList();
            if (scenes.Count == 0) return adapted;

            var setup = UnityEditor.SceneManagement.EditorSceneManager.GetSceneManagerSetup();
            foreach (var path in scenes)
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path);
                var changed = false;
                foreach (var root in scene.GetRootGameObjects()) changed |= AdaptAll(root);
                if (!changed) continue;

                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            }

            if (setup.Length > 0 && setup.All(s => !string.IsNullOrEmpty(s.path)))
                UnityEditor.SceneManagement.EditorSceneManager.RestoreSceneManagerSetup(setup);

            return adapted;
        }

        private static bool AnySceneDirty()
        {
            for (var i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) return true;
            return false;
        }

        // ── using injection ────────────────────────────────────────────────────────

        private static int AddNamespaceUsings(List<(string path, string guid)> legacy)
        {
            var legacyPaths = new HashSet<string>(legacy.Select(l => l.path));
            var dataPath = ToAbsolute("Assets");
            var changed = 0;

            foreach (var file in Directory.GetFiles(dataPath, "*.cs", SearchOption.AllDirectories))
            {
                var assetPath = ToAssetPath(file);
                if (legacyPaths.Contains(assetPath)) continue;
                if (assetPath.IndexOf("RewiredHelper", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;

                // Third-party code never used the project's Dialog; a using there is just noise
                // (and conflicts with the next asset update).
                if (assetPath.IndexOf("/Plugins/", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (assetPath.IndexOf("/ThirdParty/", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;

                if (assetPath.StartsWith("Assets/Rewired/", System.StringComparison.OrdinalIgnoreCase)) continue;

                var text = File.ReadAllText(file);
                if (text.Contains(PackageUsing)) continue;
                // A script with its own Dialog type would become ambiguous with the using.
                if (Regex.IsMatch(StripComments(text), @"\b(class|struct|enum)\s+Dialog\b")) continue;
                if (!NeedsNamespace(text)) continue;

                var updated = InsertUsing(text);
                if (updated == null || updated == text) continue;

                File.WriteAllText(file, updated, new UTF8Encoding(true));
                changed++;
                Debug.Log($"[RewiredHelper] Added '{PackageUsing}' to {assetPath}");
            }

            return changed;
        }

        private static bool NeedsNamespace(string text)
        {
            // Comments/strings mention "Dialog" a lot (third-party plugins), so look at code only.
            var code = Regex.Replace(StripComments(text), "\"(\\\\.|[^\"\\\\\n])*\"", "\"\"");

            if (StrongTokens.Any(code.Contains)) return true;
            return Regex.IsMatch(code, @"\bDialog\b") || Regex.IsMatch(code, @"\bDialogs\b");
        }

        static string StripComments(string text)
        {
            // Block comments first, then line comments; keeps strings untouched enough for this check.
            text = Regex.Replace(text, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
            return Regex.Replace(text, @"//[^\n]*", string.Empty);
        }

        private static string InsertUsing(string text)
        {
            var lines = text.Replace("\r\n", "\n").Split('\n').ToList();

            var lastUsing = -1;
            for (var i = 0; i < lines.Count; i++)
            {
                var trimmed = lines[i].Trim();
                if (trimmed.StartsWith("using ") && trimmed.EndsWith(";")) { lastUsing = i; continue; }
                if (lastUsing >= 0 && trimmed.Length > 0 && !trimmed.StartsWith("//")) break;
            }

            if (lastUsing >= 0)
                lines.Insert(lastUsing + 1, PackageUsing);
            else
                lines.Insert(0, PackageUsing);

            return string.Join("\n", lines);
        }

        // ── path helpers ───────────────────────────────────────────────────────────

        private static string ToAbsolute(string assetPath) =>
            Path.Combine(Directory.GetCurrentDirectory(), assetPath).Replace('/', Path.DirectorySeparatorChar);

        private static string ToAssetPath(string absolutePath) =>
            "Assets" + absolutePath.Substring(ToAbsolute("Assets").Length).Replace('\\', '/');
    }
}
