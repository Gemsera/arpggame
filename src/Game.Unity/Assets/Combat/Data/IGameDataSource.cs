using Game.DataLoading;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Where combat worlds get their game data. Today: the data folder on disk (the repo's in the Editor,
    /// StreamingAssets in builds). Later: data a server sends, or a download, without touching any system.
    /// </summary>
    public interface IGameDataSource
    {
        /// <summary>Loads (or returns already loaded) game data. Never throws: failures come back in the result.</summary>
        GameDataLoadResult Load();
    }

    /// <summary>Game data from the local data folder, through <see cref="GameDataProvider"/> (loaded once, cached).</summary>
    public sealed class LocalFilesGameDataSource : IGameDataSource
    {
        public GameDataLoadResult Load() => GameDataProvider.Current;
    }

    /// <summary>The data source combat worlds use. Set it before the worlds are created to load from somewhere else.</summary>
    public static class GameDataSources
    {
        public static IGameDataSource Current { get; set; } = new LocalFilesGameDataSource();

        // With domain reload off, statics survive between play sessions: start each one with the default.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlayMode() => Current = new LocalFilesGameDataSource();
    }
}
