using Game.Combat;
using Game.Core.Data;
using Unity.Entities;
using Unity.NetCode;

namespace Game.Presentation
{
    /// <summary>
    /// Client: shows the local player's life ("current / max" from <see cref="OwnerHealth"/>), plates and, while dead,
    /// the respawn countdown on the HUD (<see cref="CombatPresenter.Hud"/>). Hides the HUD while there is no local player.
    /// </summary>
    /// <remarks>
    /// The countdown is not a local timer: it counts from the replicated death tick (<see cref="PlayerDeathClock"/>, set
    /// by the server) to that tick plus the respawn delay from the combat rules, against the client's estimate of the
    /// server tick (<see cref="NetworkTime.ServerTick"/>). That estimate runs a little ahead of the server, so the
    /// countdown reaches 0 about one round trip before the respawn snapshot arrives; until then it shows "Respawning…".
    /// Runs only in worlds with presentation.
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.Presentation)]
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    public sealed partial class PlayerHudSystem : SystemBase
    {
        protected override void OnUpdate()
        {
            CombatPresenter presenter = CombatPresenter.Active;
            if (presenter == null)
                return;
            CombatHudView hud = presenter.Hud;
            if (hud == null)
                return;
            hud.TickMessage();

            foreach (var (owner, health, clock) in SystemAPI
                         .Query<RefRO<OwnerHealth>, RefRO<Health>, RefRO<PlayerDeathClock>>()
                         .WithAll<Player, GhostOwnerIsLocal>())
            {
                OwnerHealth o = owner.ValueRO;
                Health h = health.ValueRO;
                bool dead = h.IsDead;
                float fraction = o.MaxLife > 0f ? o.Life / o.MaxLife : h.LifeFraction;
                string lifeText = PresentationMath.FormatAmount(o.Life) + " / " + PresentationMath.FormatAmount(o.MaxLife);
                string respawn = dead ? PresentationMath.RespawnText(RemainingSeconds(clock.ValueRO)) : null;

                hud.Show(dead ? 0f : fraction, lifeText, h.Plates, h.MaxPlates, dead, respawn);
                return; // one local player
            }

            hud.Hide();
        }

        private float RemainingSeconds(in PlayerDeathClock clock)
        {
            if (!clock.IsDead || !SystemAPI.TryGetSingleton(out NetworkTime time))
                return 0f;
            NetworkTick now = time.ServerTick;
            NetworkTick died = clock.Tick;
            if (!now.IsValid || !died.IsValid)
                return 0f;

            GameData data = GameDataSystem.Get(World);
            double delay = data != null && data.CombatRules.Player.IsSet ? data.CombatRules.Player.RespawnSeconds : 3.0;
            int tickRate = SystemAPI.TryGetSingleton(out ClientServerTickRate rates) && rates.SimulationTickRate > 0
                ? rates.SimulationTickRate
                : RespawnTiming.DefaultTickRate;
            return RespawnTiming.RemainingSeconds(now.TicksSince(died), delay, tickRate);
        }
    }
}
