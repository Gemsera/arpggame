using System.Globalization;
using System.Text;
using Game.Combat;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Skills;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// Client: receives the combat events (<see cref="HitEventRpc"/>, <see cref="DeathEventRpc"/>), logs them when
    /// <see cref="CombatDebugOptions"/> asks for it (resolving each death's layered effect from the game data), and hands
    /// hits to <see cref="DamageNumberSystem"/> and deaths to <see cref="DeathEffectSystem"/>. Every received event is
    /// consumed.
    /// </summary>
    /// <remarks>
    /// It stays in the client simulation group (not presentation) so that every client world, thin clients included,
    /// consumes the RPC entities; worlds without presentation have neither presentation system, so nothing is shown.
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public sealed partial class CombatEventReceiveSystem : SystemBase
    {
        private static readonly DamageType[] Types =
            { DamageType.Physical, DamageType.Fire, DamageType.Cold, DamageType.Lightning, DamageType.Chaos };

        private readonly StringBuilder _text = new StringBuilder();

        protected override void OnUpdate()
        {
            bool log = CombatDebugOptions.LogClientEvents;
            GameData data = log ? GameDataSystem.Get(World) : null;
            DeathEffectSystem effects = World.GetExistingSystemManaged<DeathEffectSystem>(); // null without presentation
            DamageNumberSystem numbers = World.GetExistingSystemManaged<DamageNumberSystem>(); // likewise
            var ecb = new EntityCommandBuffer(Allocator.Temp);

            foreach (var (hit, entity) in SystemAPI.Query<RefRO<HitEventRpc>>().WithAll<ReceiveRpcCommandRequest>().WithEntityAccess())
            {
                if (log)
                    Debug.Log(FormatHit(hit.ValueRO));
                numbers?.Enqueue(hit.ValueRO);
                ecb.DestroyEntity(entity);
            }

            foreach (var (death, entity) in SystemAPI.Query<RefRO<DeathEventRpc>>().WithAll<ReceiveRpcCommandRequest>().WithEntityAccess())
            {
                if (log)
                    Debug.Log(FormatDeath(death.ValueRO, data));
                effects?.Enqueue(death.ValueRO);
                ecb.DestroyEntity(entity);
            }

            ecb.Playback(EntityManager);
            ecb.Dispose();
        }

        private string FormatHit(in HitEventRpc e)
        {
            _text.Clear();
            _text.Append("[Combat] Client: ").Append(Name(e.Attacker)).Append(' ')
                 .Append(e.IsHit ? (e.IsCrit ? "crit on " : "hit on ") : "miss on ")
                 .Append(Name(e.Target)).Append(" at ").Append(Xz(e.Position.x, e.Position.z));
            if (e.IsHit)
            {
                _text.Append(':');
                float[] amounts = { e.Physical, e.Fire, e.Cold, e.Lightning, e.Chaos };
                for (int i = 0; i < amounts.Length; i++)
                {
                    if (amounts[i] > 0f)
                        _text.Append(' ').Append(amounts[i].ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
                             .Append(Types[i].ToString().ToLowerInvariant());
                }
                DamageType main = PresentationMath.MainDamageType(e.Physical, e.Fire, e.Cold, e.Lightning, e.Chaos);
                _text.Append(" (main ").Append(main.ToString().ToLowerInvariant()).Append(')');
                if (e.Killed)
                    _text.Append(", killing blow");
            }
            return _text.Append('.').ToString();
        }

        private string FormatDeath(in DeathEventRpc e, GameData data)
        {
            var info = new DeathInfo((DamageType)e.MainDamageType, (Ailment)e.Ailment, e.Overkill, e.OverkillFraction);
            _text.Clear();
            _text.Append("[Combat] Client: ").Append(e.IsPlayer ? "player" : "monster").Append(' ').Append(Name(e.Target))
                 .Append(" died at ").Append(Xz(e.Position.x, e.Position.z))
                 .Append(" facing ").Append(Xz(e.Facing.x, e.Facing.y))
                 .Append(": ").Append(info.MainDamageType.ToString().ToLowerInvariant())
                 .Append(", overkill ").Append(e.Overkill.ToString("0.##", CultureInfo.InvariantCulture))
                 .Append(" (").Append(e.OverkillFraction.ToString("0.##", CultureInfo.InvariantCulture)).Append(" of max life)")
                 .Append(", gib set ").Append(e.GibSet.Length > 0 ? e.GibSet.ToString() : "(default)");

            if (data != null && !data.DeathEffects.IsEmpty)
            {
                DeathEffectTable table = data.DeathEffects;
                if (!table.TryGetGibSet(e.GibSet.ToString(), out int gibSet))
                    gibSet = table.DefaultGibSet;
                DeathEffect effect = table.Resolve(gibSet, info);
                _text.Append(". Effect: burst ").Append(effect.HasBurst ? table.EffectId(effect.Burst) : "none")
                     .Append(", overlay ").Append(effect.HasOverlay ? table.EffectId(effect.Overlay) : "none");
                if (effect.OverlayReplacesBurst)
                    _text.Append(" (replaces the burst)");
            }
            return _text.Append('.').ToString();
        }

        private static string Name(Entity target) => target == Entity.Null ? "(gone)" : target.ToString();

        private static string Xz(float x, float z)
            => "(" + x.ToString("0.0", CultureInfo.InvariantCulture) + ", " + z.ToString("0.0", CultureInfo.InvariantCulture) + ")";
    }
}
