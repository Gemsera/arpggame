using System;
using Game.Core.Data;
using Unity.Entities;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Creates the <see cref="ServerRandom"/> singleton when the server world starts, with a new time-based seed each
    /// session, and logs the seed. A fixed-seed setting comes later.
    /// </summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(InitializationSystemGroup))]
    public partial struct ServerRandomSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            ulong seed = (ulong)DateTime.UtcNow.Ticks;
            var random = new ServerRandom
            {
                Seed = seed,
                Combat = RandomStreams.Combat(seed),
                Loot = RandomStreams.Loot(seed),
                Dev = RandomStreams.Dev(seed),
            };

            Entity entity = state.EntityManager.CreateEntity(typeof(ServerRandom));
            state.EntityManager.SetComponentData(entity, random);
            state.EntityManager.SetName(entity, "ServerRandom");

            Debug.Log($"[Combat] Server random: seed {seed}, combat stream {RandomStreams.CombatStream}, " +
                      $"loot stream {RandomStreams.LootStream}, dev stream {RandomStreams.DevStream}.");
            state.Enabled = false; // nothing to do per frame
        }
    }
}
