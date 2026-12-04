using System;
using System.Collections.Generic;
using System.IO;
using Game.Core.Data;
using UnityEngine;

namespace Game.DataLoading
{
    /// <summary>The outcome of loading game data: the data, or every error that stopped it.</summary>
    public sealed class GameDataLoadResult
    {
        /// <summary>The loaded data; null if loading failed.</summary>
        public GameData Data { get; }

        /// <summary>The folder it tried to load from; null if even that couldn't be worked out.</summary>
        public string DataRoot { get; }

        /// <summary>Every error, one per line of a data error report; empty on success.</summary>
        public IReadOnlyList<string> Errors { get; }

        public bool Succeeded => Data != null;

        internal GameDataLoadResult(GameData data, string dataRoot, IReadOnlyList<string> errors)
        {
            Data = data;
            DataRoot = dataRoot;
            Errors = errors;
        }
    }

    /// <summary>
    /// Loads game data once and hands out the same <see cref="GameData"/> until
    /// <see cref="Reload"/>. Used by game scenes and dev scenes alike. In the Editor it reads the repo's data folder directly (../../data from
    /// the Unity project folder), unless this machine has an override (DevDataPath, set with
    /// ARPG > Dev Data > Choose Data Folder…). Builds will read a copy in StreamingAssets/data;
    /// the build step that copies it comes later.
    /// </summary>
    /// <remarks>
    /// Loading never throws: failures come back in <see cref="GameDataLoadResult.Errors"/> and are
    /// logged to the Console, so a scene can show them instead of a half-built UI.
    /// Main thread only.
    /// </remarks>
    public static class GameDataProvider
    {
        private static GameDataLoadResult _current;

        /// <summary>Raised after <see cref="Reload"/>, with the new result (also when it failed).</summary>
        public static event Action<GameDataLoadResult> Reloaded;

        /// <summary>The loaded data, loading it on first use.</summary>
        public static GameDataLoadResult Current => _current ??= LoadNow();

        /// <summary>
        /// Loads again from disk (pick up JSON edits without restarting) and raises <see cref="Reloaded"/>.
        /// Objects built from the old data (characters, items) keep using it; rebuild them from the new one.
        /// </summary>
        public static GameDataLoadResult Reload()
        {
            _current = LoadNow();
            Reloaded?.Invoke(_current);
            return _current;
        }

        /// <summary>The data folder this platform reads from, with any override applied.</summary>
        public static string ResolveDataRoot()
        {
#if UNITY_EDITOR
            string projectFolder = Directory.GetParent(Application.dataPath).FullName;
            return DataFiles.ResolveRoot(projectFolder, DevDataPath.DefaultPath, DevDataPath.Override);
#else
            return DataFiles.ResolveRoot(Application.streamingAssetsPath, "data");
#endif
        }

        private static GameDataLoadResult LoadNow()
        {
            string root;
            try
            {
                root = ResolveDataRoot();
            }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is NotSupportedException)
            {
                return Fail(null, $"Couldn't work out the data folder: {e.Message}");
            }

            if (!DataFiles.LooksLikeDataRoot(root))
            {
#if UNITY_EDITOR
                return Fail(root, DevDataPath.HasOverride
                    ? $"No game data at '{root}' (it has no stats folder). Fix this machine's override with " +
                      "ARPG > Dev Data > Choose Data Folder…, or clear it to use the repo's data folder."
                    : $"No game data at '{root}' (it has no stats folder). If the repo layout changed, set this " +
                      "machine's data folder with ARPG > Dev Data > Choose Data Folder….");
#else
                return Fail(root, $"No game data at '{root}'. Builds need data copied to StreamingAssets/data; that build step doesn't exist yet.");
#endif
            }

            try
            {
                GameData data = GameDataLoader.LoadFromDisk(root);
                Debug.Log($"Game data loaded from {root}.");
                return new GameDataLoadResult(data, root, Array.Empty<string>());
            }
            catch (DataLoadException e)
            {
                Debug.LogError($"Game data in {root} has errors:\n{e.Message}");
                return new GameDataLoadResult(null, root, e.Errors);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // A missing domain folder (DirectoryNotFoundException) or an unreadable file.
                return Fail(root, $"Couldn't read game data in {root}: {e.Message}");
            }
        }

        private static GameDataLoadResult Fail(string root, string error)
        {
            Debug.LogError(error);
            return new GameDataLoadResult(null, root, new[] { error });
        }

        // With domain reload turned off (Enter Play Mode options), statics survive between play sessions:
        // start every session with fresh data and no stale subscribers.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlayMode()
        {
            _current = null;
            Reloaded = null;
        }
    }
}
