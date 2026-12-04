using Game.Core.Data;
using UnityEditor;
using UnityEngine;

namespace Game.DataLoading.Editor
{
    /// <summary>ARPG > Dev Data menu: choose, clear and show the data folder the Editor loads, and reload it.</summary>
    internal static class DevDataMenu
    {
        private const string Root = "ARPG/Dev Data/";

        [MenuItem(Root + "Choose Data Folder…", priority = 0)]
        private static void ChooseFolder()
        {
            string start = SafeResolve() ?? Application.dataPath;
            string chosen = EditorUtility.OpenFolderPanel("Game data folder (the one with stats/, items/…)", start, "");
            if (string.IsNullOrEmpty(chosen))
                return; // cancelled

            if (!DataFiles.LooksLikeDataRoot(chosen) &&
                !EditorUtility.DisplayDialog("Not a data folder?",
                                             $"'{chosen}' has no stats folder, so it probably isn't the game data folder.",
                                             "Use it anyway", "Cancel"))
                return;

            DevDataPath.SetOverride(chosen);
            Debug.Log($"Dev data folder set to {chosen} (this machine only).");
            GameDataProvider.Reload();
        }

        [MenuItem(Root + "Clear Data Folder Override", priority = 1)]
        private static void ClearOverride()
        {
            DevDataPath.ClearOverride();
            Debug.Log($"Dev data folder override cleared; using {SafeResolve()}.");
            GameDataProvider.Reload();
        }

        [MenuItem(Root + "Clear Data Folder Override", validate = true)]
        private static bool CanClearOverride() => DevDataPath.HasOverride;

        [MenuItem(Root + "Show Data Folder", priority = 20)]
        private static void ShowFolder()
        {
            string root = SafeResolve();
            string source = DevDataPath.HasOverride ? "override on this machine" : "default";
            Debug.Log($"Dev data folder ({source}): {root}");
            if (root != null && System.IO.Directory.Exists(root))
                EditorUtility.RevealInFinder(root);
        }

        [MenuItem(Root + "Reload Game Data", priority = 21)]
        private static void Reload()
        {
            GameDataLoadResult result = GameDataProvider.Reload();
            if (result.Succeeded)
                Debug.Log($"Game data reloaded from {result.DataRoot}.");
        }

        private static string SafeResolve()
        {
            try
            {
                return GameDataProvider.ResolveDataRoot();
            }
            catch (System.Exception e) when (e is System.ArgumentException || e is System.IO.IOException ||
                                             e is System.NotSupportedException)
            {
                return null;
            }
        }
    }
}
