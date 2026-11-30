using System;
using System.Collections.Generic;
using System.Linq;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.SceneManagement;

namespace Wagenheimer.RewiredHelper.Editor
{
    /// <summary>
    /// Finds the scene that holds the RewiredInputManager (usually a persistent Main/bootstrap scene) without opening it:
    /// a scene's dependencies include the scripts of every component in it, prefab instances included.
    /// </summary>
    internal static class RewiredSceneLocator
    {
        private const string LegacyComponentTypeName = "RewiredHelper";

        private static string _cachedKey;
        private static string _cachedPath;

        /// <summary>Path of the first Build Settings scene (enabled ones first) that contains the manager, or null.</summary>
        internal static string FindManagerScenePath()
        {
            var scenes = EditorBuildSettings.scenes
                .Where(s => !string.IsNullOrEmpty(s.path))
                .OrderByDescending(s => s.enabled)
                .Select(s => s.path)
                .ToList();
            if (scenes.Count == 0) return null;

            var key = string.Join("|", scenes) + "|" + string.Join("|", scenes.Select(SafeTimestamp));
            if (key == _cachedKey) return _cachedPath;

            var scripts = ManagerScriptPaths();
            _cachedPath = scripts.Count == 0
                ? null
                : scenes.FirstOrDefault(scene => SafeDependencies(scene).Any(scripts.Contains));
            _cachedKey = key;
            return _cachedPath;
        }

        internal static bool IsOpen(string scenePath)
        {
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && string.Equals(scene.path, scenePath, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// <summary>Opens the scene after offering to save the open ones; the caller re-runs the audit.</summary>
        internal static void Open(string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath) || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        }

        /// <summary>The .cs files of RewiredInputManager and of its legacy subclass.</summary>
        private static HashSet<string> ManagerScriptPaths()
        {
            var types = new List<Type> { typeof(RewiredInputManager) };
            var legacy = typeof(RewiredInputManager).Assembly.GetType(LegacyComponentTypeName, false);
            if (legacy != null) types.Add(legacy);

            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var guid in types.SelectMany(t => AssetDatabase.FindAssets(t.Name + " t:MonoScript")).Distinct())
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!types.Any(t => path.EndsWith("/" + t.Name + ".cs", StringComparison.OrdinalIgnoreCase))) continue;

                var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                if (script != null && types.Contains(script.GetClass())) paths.Add(path);
            }
            return paths;
        }

        private static IEnumerable<string> SafeDependencies(string scenePath)
        {
            try { return AssetDatabase.GetDependencies(scenePath, true); }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RewiredHelper] Could not read the dependencies of '{scenePath}': {ex.Message}");
                return Array.Empty<string>();
            }
        }

        private static string SafeTimestamp(string path)
        {
            try { return System.IO.File.GetLastWriteTimeUtc(path).Ticks.ToString(); }
            catch { return "0"; }
        }
    }
}
