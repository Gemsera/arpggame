using System.Collections.Generic;
using Game.Combat;
using Game.Core.Skills;
using Unity.Entities;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// Client: damage numbers for hits the local player deals (coloured by main damage type) or takes (red), with
    /// "Miss" / "Evade" for avoided hits; crits and killing blows are bigger. Hits between others show nothing.
    /// <see cref="CombatEventReceiveSystem"/> hands over each received <see cref="HitEventRpc"/> (<see cref="Enqueue"/>),
    /// which is classified right away, while its entities still exist; each frame the queued numbers are added to the
    /// HUD's <see cref="DamageNumberView"/> and the live ones are moved.
    /// </summary>
    /// <remarks>
    /// The amount is the hit's damage after mitigation, before it was split between plates and life (HitEventRpc carries
    /// HitResult.Final), so damage taken includes what plates absorbed. Off unless
    /// <see cref="CombatPresentationSettings.ShowDamageNumbers"/>; turning it off clears the numbers on screen. Runs only
    /// in worlds with presentation.
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.Presentation)]
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    public sealed partial class DamageNumberSystem : SystemBase
    {
        private const int MaxPending = 256; // more hits than this between two frames: the oldest are dropped

        private readonly struct Pending
        {
            public readonly NumberDecision Decision;
            public readonly Vector3 Position;
            public readonly double Total;
            public readonly DamageType MainType;

            public Pending(NumberDecision decision, Vector3 position, double total, DamageType mainType)
            {
                Decision = decision;
                Position = position;
                Total = total;
                MainType = mainType;
            }
        }

        private readonly List<Pending> _pending = new List<Pending>();
        private int _sequence;

        /// <summary>
        /// Classifies a received hit and queues its number, if it gets one. Called by
        /// <see cref="CombatEventReceiveSystem"/> in the frame the hit arrives.
        /// </summary>
        public void Enqueue(in HitEventRpc hit)
        {
            CombatPresenter presenter = CombatPresenter.Active;
            if (presenter == null || presenter.Settings == null || !presenter.Settings.ShowDamageNumbers)
                return;

            // Dealt needs only the attacker: a killing blow can arrive after the target's ghost is gone (Target is
            // Entity.Null then), and the number still shows at the hit's position.
            // Later, minions and totems will resolve to their owning player here, so their hits count as dealt.
            bool attackerIsLocal = LocalPlayer.Is(EntityManager, hit.Attacker);
            bool targetIsLocal = LocalPlayer.Is(EntityManager, hit.Target);
            HitAvoidance avoidance = hit.IsHit ? HitAvoidance.None : HitAvoidance.Evaded;
            NumberDecision decision = DamageNumberMath.Decide(attackerIsLocal, targetIsLocal, hit.IsCrit, hit.Killed, avoidance);
            if (!decision.IsShown)
                return;

            double total = DamageNumberMath.Total(hit.Physical, hit.Fire, hit.Cold, hit.Lightning, hit.Chaos);
            DamageType main = PresentationMath.MainDamageType(hit.Physical, hit.Fire, hit.Cold, hit.Lightning, hit.Chaos);
            if (_pending.Count >= MaxPending)
                _pending.RemoveAt(0);
            _pending.Add(new Pending(decision, hit.Position, total, main));
        }

        protected override void OnUpdate()
        {
            CombatPresenter presenter = CombatPresenter.Active;
            CombatPresentationSettings settings = presenter != null ? presenter.Settings : null;
            DamageNumberView numbers = presenter != null ? presenter.Hud?.Numbers : null;
            if (settings == null || numbers == null)
            {
                _pending.Clear();
                return;
            }
            if (!settings.ShowDamageNumbers)
            {
                _pending.Clear();
                if (numbers.LiveCount > 0)
                    numbers.Clear();
                return;
            }

            Camera camera = Camera.main;
            if (camera != null)
            {
                Vector3 right = camera.transform.right;
                foreach (Pending p in _pending)
                    Add(numbers, settings, camera, right, p);
            }
            _pending.Clear();

            // Frame time, not simulation time: numbers move smoothly at any frame rate. Fully qualified, because inside
            // a SystemBase "Time" means the system's own (obsolete) Time property.
            numbers.Update(UnityEngine.Time.deltaTime, camera, settings.NumberLifetime, settings.NumberRise, settings.NumberScreenMargin);
        }

        private void Add(DamageNumberView numbers, CombatPresentationSettings settings, Camera camera, Vector3 right,
                         in Pending p)
        {
            Vector3 world = p.Position + Vector3.up * settings.NumberStartHeight
                            + right * DamageNumberMath.SideOffset(_sequence++, settings.NumberSideStep);
            Vector3 viewport = camera.WorldToViewportPoint(world);
            if (!DamageNumberMath.IsOnScreen(viewport.x, viewport.y, viewport.z, settings.NumberScreenMargin))
                return; // off screen or behind the camera: no label

            string text;
            Color color;
            switch (p.Decision.Text)
            {
                case NumberText.Miss:
                    text = settings.MissText;
                    color = settings.AvoidedColor;
                    break;
                case NumberText.Evade:
                    text = settings.EvadeText;
                    color = settings.AvoidedColor;
                    break;
                default:
                    text = PresentationMath.FormatAmount(p.Total); // summed as doubles, rounded down once
                    color = p.Decision.Side == NumberSide.Taken ? settings.TakenColor : settings.DamageTypeColor(p.MainType);
                    break;
            }
            float size = p.Decision.Style == NumberStyle.Big ? settings.NumberBigFontSize : settings.NumberFontSize;
            numbers.Add(world, text, color, size, settings.NumberCap);
        }
    }
}
