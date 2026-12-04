using System.Collections.Generic;
using Game.Core.Data;
using Game.DataLoading;
using Unity.Entities;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Holds a netcode world's game data. Game data is a plain C# object, and Unity 6.6 deprecates managed components,
    /// so it lives here, in a managed system, rather than on an entity: systems that need it ask this system
    /// (<see cref="Get"/>). Loads once, when the world is created.
    /// </summary>
    /// <remarks>
    /// On failure the errors are logged (by the data source, and a summary here) and the world gets a
    /// <see cref="GameDataMissing"/> singleton. In host mode both worlds share the same loaded <see cref="GameData"/>,
    /// which is immutable; separate client and server processes each load their own.
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation | WorldSystemFilterFlags.ClientSimulation)]
    [UpdateInGroup(typeof(InitializationSystemGroup))]
    public sealed partial class GameDataSystem : SystemBase
    {
        /// <summary>The loaded data; null when loading failed.</summary>
        public GameData Data { get; private set; }

        /// <summary>Every load error; empty when loading succeeded.</summary>
        public IReadOnlyList<string> Errors { get; private set; } = System.Array.Empty<string>();

        public bool HasData => Data != null;

        /// <summary>A world's game data, or null if the world has none (failed to load, or not a combat world).</summary>
        public static GameData Get(World world) => world?.GetExistingSystemManaged<GameDataSystem>()?.Data;

        protected override void OnCreate()
        {
            GameDataLoadResult result = GameDataSources.Current.Load();
            Data = result.Data;
            Errors = result.Errors;

            if (!result.Succeeded)
            {
                Entity missing = EntityManager.CreateEntity(typeof(GameDataMissing));
                EntityManager.SetName(missing, "GameDataMissing");
                Debug.LogError($"[Combat] {World.Name} has no game data ({Errors.Count} error(s), listed above); combat systems won't run.");
            }

            Enabled = false; // nothing to do per frame
        }

        protected override void OnUpdate()
        {
        }
    }
}
