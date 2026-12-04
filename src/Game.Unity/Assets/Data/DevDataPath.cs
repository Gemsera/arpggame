#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Game.DataLoading
{
    /// <summary>
    /// Where game data is loaded from in the Editor. The override is a per-user, per-machine
    /// setting kept in EditorPrefs (never in the project, so it isn't committed and doesn't ship),
    /// keyed by this project's folder so other checkouts on the same machine don't share it.
    /// Set and clear it with ARPG > Dev Data in the menu bar.
    /// </summary>
    public static class DevDataPath
    {
        /// <summary>The repo's data folder, relative to the Unity project folder (src/Game.Unity).</summary>
        public const string DefaultPath = "../../data";

        // Kept from when this lived in Game.Unity.Dev, so existing overrides on people's machines still apply.
        private const string KeyPrefix = "Game.Unity.Dev.DataPathOverride:";

        private static string Key => KeyPrefix + Application.dataPath;

        /// <summary>The override (absolute, or relative to the Unity project folder), or "" for the default.</summary>
        public static string Override => EditorPrefs.GetString(Key, "");

        public static bool HasOverride => !string.IsNullOrWhiteSpace(Override);

        public static void SetOverride(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                ClearOverride();
            else
                EditorPrefs.SetString(Key, path.Trim());
        }

        public static void ClearOverride() => EditorPrefs.DeleteKey(Key);
    }
}
#endif
