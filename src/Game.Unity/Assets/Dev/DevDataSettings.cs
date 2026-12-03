using UnityEngine;

namespace Game.Unity.Dev
{
    /// <summary>
    /// Optional settings for where dev scenes load game data from. Without an asset, the defaults
    /// apply. To change them, create one with Assets > Create > ARPG > Dev Data Settings and save it
    /// as Assets/Dev/Resources/DevDataSettings.asset (the name and Resources folder matter).
    /// </summary>
    [CreateAssetMenu(fileName = ResourceName, menuName = "ARPG/Dev Data Settings")]
    public sealed class DevDataSettings : ScriptableObject
    {
        public const string ResourceName = "DevDataSettings";

        /// <summary>The repo's data folder, relative to the Unity project folder (src/Game.Unity).</summary>
        public const string DefaultEditorDataPath = "../../data";

        [Tooltip("Leave empty to use the repo's data folder (" + DefaultEditorDataPath + " from the Unity project folder). " +
                 "Otherwise an absolute path, or a path relative to the Unity project folder (the folder that holds Assets).")]
        [SerializeField] private string dataPathOverride = "";

        /// <summary>The override, or an empty string for the default.</summary>
        public string DataPathOverride => dataPathOverride ?? "";

        /// <summary>The settings asset, or null if there is none (use the defaults).</summary>
        public static DevDataSettings Load() => Resources.Load<DevDataSettings>(ResourceName);
    }
}
