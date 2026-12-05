using System.Globalization;
using System.Text;
using Game.Core.Combat;
using Game.Core.Skills;
using Unity.Entities;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Server, for now the only reader of <see cref="HitEvent"/>s: logs them when <see cref="CombatDebugOptions"/> asks
    /// for it, then clears them. U5b replaces it with the one event system that sends events to clients.
    /// </summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(HitResolutionSystem))]
    public sealed partial class HitLogSystem : SystemBase
    {
        private static readonly DamageType[] Types =
            { DamageType.Physical, DamageType.Fire, DamageType.Cold, DamageType.Lightning, DamageType.Chaos };

        private readonly StringBuilder _text = new StringBuilder();

        protected override void OnCreate()
        {
            RequireForUpdate<CombatQueues>();
        }

        protected override void OnUpdate()
        {
            DynamicBuffer<HitEvent> events = SystemAPI.GetSingletonBuffer<HitEvent>();
            if (events.Length == 0)
                return;

            if (CombatDebugOptions.LogHits)
            {
                for (int i = 0; i < events.Length; i++)
                    Debug.Log(Format(events[i]));
            }
            events.Clear();
        }

        private string Format(in HitEvent e)
        {
            _text.Clear();
            _text.Append("[Combat] Server: ").Append(CombatNames.Describe(World, e.Attacker));
            if (!e.IsHit)
                return _text.Append(" missed ").Append(CombatNames.Describe(World, e.Target)).Append('.').ToString();

            _text.Append(e.IsCrit ? " crit " : " hit ").Append(CombatNames.Describe(World, e.Target)).Append(" for ");
            bool any = false;
            foreach (DamageType type in Types)
            {
                double amount = e.Damage.Get(type);
                if (!(amount > 0.0))
                    continue;
                if (any)
                    _text.Append(" + ");
                _text.Append(amount.ToString("0.##", CultureInfo.InvariantCulture)).Append(' ').Append(type.ToString().ToLowerInvariant());
                any = true;
            }
            if (!any)
                _text.Append("no damage");
            _text.Append(" (main ").Append(e.MainType.ToString().ToLowerInvariant()).Append(')');

            if (EntityManager.HasComponent<CombatLife>(e.Target))
            {
                CombatLife life = EntityManager.GetComponentData<CombatLife>(e.Target);
                _text.Append(", life ").Append(life.Life.Current.ToString("0.##", CultureInfo.InvariantCulture))
                     .Append('/').Append(life.Life.Maximum.ToString("0.##", CultureInfo.InvariantCulture))
                     .Append(", plates ").Append(life.Plates.Intact).Append('/').Append(life.Plates.Maximum);
            }
            if (e.Killed)
                _text.Append(". Killed: ").Append(e.Death.MainDamageType.ToString().ToLowerInvariant())
                     .Append(", overkill ").Append(e.Death.Overkill.ToString("0.##", CultureInfo.InvariantCulture));
            return _text.Append('.').ToString();
        }
    }
}
