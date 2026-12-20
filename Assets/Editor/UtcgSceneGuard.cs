// UtcgSceneGuard.cs — keeps the views of the open scene wired after scripts are recompiled.
//
// When scripts and the scene change on disk at the same moment (an update copied into the
// project while the editor is open), Unity reloads the scene first and recompiles second.
// The scene is then read with the old classes, every field those classes did not have yet
// is dropped, and after the recompile the views sit in memory with empty references although
// the file on disk is fine. Pressing Play then throws NullReferenceException from the views.
//
// After every recompile, and on the way back from Play mode, this checks the view
// references of the open scene. When some are empty and the scene has no unsaved changes,
// the scene is loaded from disk again, which restores them.
// A field marked [OptionalReference] (GameController.Souls) may be empty on purpose: it
// still causes that one reload, but an empty one is not reported as a broken scene.
//
//   UTCG > Check UI References   runs the same check by hand and lists what is unassigned.
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UTCG.EditorTools
{
    [InitializeOnLoad]
    public static class UtcgSceneGuard
    {
        /// <summary>One empty object reference on a view of the scene.</summary>
        public struct MissingReference
        {
            public Component Owner;
            public string Field;
            /// <summary>The field is marked [OptionalReference]: empty is allowed.</summary>
            public bool Optional;

            public override string ToString()
            {
                return PathOf(Owner.transform) + " : " + Owner.GetType().Name + "." + Field + (Optional ? " (may be empty)" : "");
            }
        }

        private const string ViewNamespace = "UTCG.Presentation";
        private const string KnownBrokenKey = "UTCG.SceneGuard.KnownBroken";
        private const int MaxListed = 12;

        static UtcgSceneGuard()
        {
            EditorApplication.delayCall += CheckOpenScene;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += CheckOpenScene;
        }

        [MenuItem("UTCG/Check UI References")]
        public static void CheckMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("UTCG: leave Play mode before checking the scene.");
                return;
            }
            SessionState.EraseString(KnownBrokenKey);
            CheckOpenScene();
            var scene = SceneManager.GetActiveScene();
            var missing = FindMissingReferences(scene);
            if (!missing.Exists(m => !m.Optional)) Debug.Log("UTCG: every view reference in '" + scene.path + "' is assigned.");
            foreach (var m in missing)
            {
                if (m.Optional) Debug.Log("UTCG: left empty (allowed)  " + m, m.Owner);
                else Debug.LogWarning("UTCG: unassigned reference  " + m, m.Owner);
            }
        }

        /// <summary>
        /// Reloads the active scene from disk when its views have empty references and nothing
        /// unsaved would be lost. Does nothing in Play mode or while scripts are compiling
        /// (the recompile ends in another check).
        /// </summary>
        public static void CheckOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path)) return;

            var missing = FindMissingReferences(scene);
            if (missing.Count == 0) return;

            // a scene file that is itself incomplete (work in progress) is reported once per version
            string stamp = scene.path + "|" + File.GetLastWriteTimeUtc(scene.path).Ticks;
            if (SessionState.GetString(KnownBrokenKey, "") == stamp) return;

            if (scene.isDirty || SceneManager.sceneCount != 1)
            {
                if (!missing.Exists(m => !m.Optional)) return;   // e.g. a Soul Library just cleared in the Inspector
                Debug.LogWarning("UTCG: " + missing.Count + " view reference(s) in '" + scene.path + "' are empty, and the scene was "
                    + "not reloaded automatically because " + (scene.isDirty ? "it has unsaved changes" : "several scenes are open")
                    + ". If you did not clear them yourself, reopen the scene WITHOUT saving it.\n" + Describe(missing));
                return;
            }

            int before = missing.Count;
            string path = scene.path;
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            missing = FindMissingReferences(scene);
            // what is still empty is empty in the file too: do not reload this version of it again
            if (missing.Count > 0) SessionState.SetString(KnownBrokenKey, stamp);
            if (missing.Count < before)
                Debug.Log("UTCG: reloaded '" + path + "' from disk. It had been loaded while scripts were still compiling, "
                    + "which left " + (before - missing.Count) + " view reference(s) empty in memory.");
            var required = missing.FindAll(m => !m.Optional);
            if (required.Count == 0) return;
            Debug.LogError("UTCG: " + required.Count + " view reference(s) in '" + path + "' are not assigned in the saved scene. "
                + "Assign them in the Inspector, or run UTCG > Rebuild UI In Scene to regenerate the UI.\n" + Describe(required));
        }

        /// <summary>Every empty object-reference field on the UTCG.Presentation components of the scene.</summary>
        public static List<MissingReference> FindMissingReferences(Scene scene)
        {
            var missing = new List<MissingReference>();
            if (!scene.IsValid() || !scene.isLoaded) return missing;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var view in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (view == null || view.GetType().Namespace != ViewNamespace) continue;
                    var property = new SerializedObject(view).GetIterator();
                    bool enterChildren = true;
                    while (property.NextVisible(enterChildren))
                    {
                        // only arrays and nested classes have children worth visiting
                        enterChildren = property.propertyType == SerializedPropertyType.Generic;
                        if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                        if (property.propertyPath == "m_Script" || property.objectReferenceValue != null) continue;
                        missing.Add(new MissingReference
                        {
                            Owner = view, Field = property.propertyPath,
                            Optional = IsOptional(view.GetType(), property.propertyPath),
                        });
                    }
                }
            }
            return missing;
        }

        // a top-level field of the view marked [OptionalReference] (elements of a list count as their list)
        private static bool IsOptional(System.Type type, string propertyPath)
        {
            string name = propertyPath.Split('.')[0];
            for (var t = type; t != null; t = t.BaseType)
            {
                var field = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null) return field.IsDefined(typeof(UTCG.Presentation.OptionalReferenceAttribute), true);
            }
            return false;
        }

        private static string Describe(List<MissingReference> missing)
        {
            var lines = new List<string>();
            for (int i = 0; i < missing.Count && i < MaxListed; i++) lines.Add("  " + missing[i]);
            if (missing.Count > MaxListed) lines.Add("  ... and " + (missing.Count - MaxListed) + " more");
            return string.Join("\n", lines);
        }

        private static string PathOf(Transform t)
        {
            string path = t.name;
            for (var p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }
    }
}
