// UtcgBuildScenes.cs — keeps the game's scenes in the scene list of File > Build Profiles.
// The Game scene opens the deck builder, and the deck builder opens the game, by scene name
// (SceneManager.LoadScene), which only works for scenes in that list, in Play mode too.
// When the editor loads, this adds Assets/Scenes/Game.unity and Assets/Scenes/DeckBuilder.unity
// to the list if they exist and are missing. It never removes or reorders anything, and it
// leaves a scene alone that is in the list but switched off.
//
//   UTCG > Add Game Scenes To Build Profile   does the same by hand.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UTCG.EditorTools
{
    [InitializeOnLoad]
    public static class UtcgBuildScenes
    {
        public static readonly string[] Scenes = { UtcgUiBuilder.ScenePath, UtcgUiBuilder.DeckBuilderScenePath };

        static UtcgBuildScenes()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                AddMissing();
            };
        }

        [MenuItem("UTCG/Add Game Scenes To Build Profile")]
        public static void AddMenu()
        {
            if (AddMissing() == 0) Debug.Log("UTCG: " + string.Join(" and ", Scenes) + " are already in the scene list of File > Build Profiles.");
        }

        /// <summary>Adds the scenes that exist and are not in the list yet, at its end. Returns how many were added.</summary>
        public static int AddMissing()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            var added = new List<string>();
            foreach (var path in Scenes)
            {
                if (!File.Exists(path) || list.Exists(s => s.path == path)) continue;
                list.Add(new EditorBuildSettingsScene(path, true));
                added.Add(path);
            }
            if (added.Count == 0) return 0;
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log("UTCG: added " + string.Join(", ", added) + " to the scene list of File > Build Profiles, so the game and the deck builder can open each other.");
            return added.Count;
        }
    }
}
