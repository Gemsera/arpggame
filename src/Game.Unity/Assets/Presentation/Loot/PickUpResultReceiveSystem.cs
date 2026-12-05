using Game.Combat;
using Game.Core.Loot;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// Client: receives <see cref="PickUpResultRpc"/>s (sent only to the player who asked) and shows a short HUD message:
    /// "Picked up iron_ring", "Too far", "Inventory full", "Already taken". Consumes every result, HUD or not.
    /// </summary>
    /// <remarks>
    /// In the client simulation group, like <see cref="CombatEventReceiveSystem"/>, so every client world consumes the
    /// RPC entities; without a presenter and HUD the message is just dropped.
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public sealed partial class PickUpResultReceiveSystem : SystemBase
    {
        protected override void OnCreate()
        {
            RequireForUpdate(SystemAPI.QueryBuilder().WithAll<PickUpResultRpc, ReceiveRpcCommandRequest>().Build());
        }

        protected override void OnUpdate()
        {
            CombatHudView hud = CombatPresenter.Active != null ? CombatPresenter.Active.Hud : null;
            float seconds = CombatPresenter.Active != null && CombatPresenter.Active.Settings != null
                ? CombatPresenter.Active.Settings.HudMessageSeconds
                : 2f;

            var ecb = new EntityCommandBuffer(Allocator.Temp);
            foreach (var (result, entity) in SystemAPI.Query<RefRO<PickUpResultRpc>>()
                         .WithAll<ReceiveRpcCommandRequest>().WithEntityAccess())
            {
                string text = PickUpMessages.Text((PickUpResult)result.ValueRO.Result, result.ValueRO.BaseId.ToString());
                if (text != null)
                {
                    hud?.ShowMessage(text, seconds);
                    if (CombatDebugOptions.LogLoot)
                        Debug.Log("[Loot] Client: " + text);
                }
                ecb.DestroyEntity(entity);
            }
            ecb.Playback(EntityManager);
            ecb.Dispose();
        }
    }
}
