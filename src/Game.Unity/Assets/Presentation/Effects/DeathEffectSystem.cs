using System.Collections.Generic;
using System.Text;
using Game.Combat;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Skills;
using Unity.Entities;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// Client: plays each death's layered effect. <see cref="CombatEventReceiveSystem"/> hands over the received
    /// <see cref="DeathEventRpc"/>s (<see cref="Enqueue"/>); each frame this resolves them with the game data's
    /// <see cref="DeathEffectTable"/> (the gib set's burst and the main damage type's overlay, or only the overlay when
    /// its rule replaces the burst) and plays the prefabs from the <see cref="DeathEffectLibrary"/> at the death's
    /// position, facing its way, scaled by overkill (<see cref="PresentationMath.OverkillScale"/>).
    /// </summary>
    /// <remarks>
    /// Instances come from one <see cref="EffectPool"/> per effect, capped by the settings, so a long fight doesn't keep
    /// creating GameObjects. The library is checked against the data once (and again if the library asset is swapped):
    /// every problem is logged in one message, and effects without a prefab are skipped quietly from then on.
    /// A dead player's burst and the hiding of its mesh (<see cref="DeadPlayerVisibilitySystem"/>) can be a tick or two
    /// apart; that is accepted. Runs only in worlds with presentation.
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.Presentation)]
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    public sealed partial class DeathEffectSystem : SystemBase
    {
        private const int MaxPending = 256; // more deaths than this between two frames: the oldest are dropped

        private readonly List<DeathEventRpc> _pending = new List<DeathEventRpc>();

        private DeathEffectLibrary _library;    // the library the prefabs below came from
        private DeathEffectTable _table;
        private PooledEffect[] _prefabs;        // by effect index in _table.EffectIds; null = skipped
        private EffectPool[] _pools;            // by effect index, created on first use
        private GameObject _poolRoot;

        /// <summary>Queues a received death for the next frame. Called by <see cref="CombatEventReceiveSystem"/>.</summary>
        public void Enqueue(in DeathEventRpc death)
        {
            if (_pending.Count >= MaxPending)
                _pending.RemoveAt(0);
            _pending.Add(death);
        }

        protected override void OnDestroy()
        {
            DestroyPools();
        }

        protected override void OnUpdate()
        {
            if (_pending.Count == 0)
                return;

            CombatPresenter presenter = CombatPresenter.Active;
            GameData data = GameDataSystem.Get(World);
            if (presenter == null || presenter.Settings == null || presenter.DeathEffects == null || data == null
                || data.DeathEffects.IsEmpty)
            {
                _pending.Clear(); // nothing to show them with
                return;
            }

            CombatPresentationSettings settings = presenter.Settings;
            Prepare(presenter.DeathEffects, data.DeathEffects);

            foreach (DeathEventRpc death in _pending)
                Play(death, settings);
            _pending.Clear();
        }

        private void Play(in DeathEventRpc e, CombatPresentationSettings settings)
        {
            DeathEffectTable table = _table;
            int type = e.MainDamageType;
            if (type >= DamageTypes.All.Count)
                return; // unknown type: nothing to resolve
            if (!table.TryGetGibSet(e.GibSet.ToString(), out int gibSet))
                gibSet = table.DefaultGibSet;

            var info = new DeathInfo((DamageType)type, (Ailment)e.Ailment, e.Overkill, e.OverkillFraction);
            DeathEffect effect = table.Resolve(gibSet, info);

            float scale = PresentationMath.OverkillScale(e.OverkillFraction, settings.OverkillMinScale,
                                                         settings.OverkillMaxScale, settings.OverkillFractionAtMax);
            Vector3 facing = new Vector3(e.Facing.x, 0f, e.Facing.y);
            Quaternion rotation = facing.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(facing, Vector3.up) : Quaternion.identity;
            Vector3 position = e.Position;

            if (effect.HasBurst)
                PlayEffect(effect.Burst, position, rotation, scale, settings);
            if (effect.HasOverlay)
                PlayEffect(effect.Overlay, position, rotation, scale, settings);
        }

        private void PlayEffect(int index, Vector3 position, Quaternion rotation, float scale,
                                CombatPresentationSettings settings)
        {
            PooledEffect prefab = _prefabs[index];
            if (prefab == null)
                return; // reported once by the check
            EffectPool pool = _pools[index];
            if (pool == null)
            {
                var parent = new GameObject(_table.EffectId(index)).transform;
                parent.SetParent(_poolRoot.transform, false);
                pool = _pools[index] = new EffectPool(prefab, settings.EffectPoolSize, parent);
            }
            pool.Play(position, rotation, scale);
        }

        /// <summary>Matches the library to the data, once per library and table; logs every problem together.</summary>
        private void Prepare(DeathEffectLibrary library, DeathEffectTable table)
        {
            if (library == _library && table == _table)
                return;

            DestroyPools();
            _library = library;
            _table = table;

            List<string> problems = DeathEffectLibraryCheck.Check(table.ResolvableEffectIds, library.Describe(), out _);
            if (problems.Count > 0)
            {
                var text = new StringBuilder();
                text.Append("[Presentation] Death effect library '").Append(library.name).Append("' has ")
                    .Append(problems.Count).Append(problems.Count == 1 ? " problem:" : " problems:");
                foreach (string p in problems)
                    text.Append("\n- ").Append(p);
                Debug.LogError(text.ToString(), library);
            }

            _prefabs = new PooledEffect[table.EffectIds.Count];
            for (int i = 0; i < _prefabs.Length; i++)
                _prefabs[i] = library.Find(table.EffectId(i));
            _pools = new EffectPool[_prefabs.Length];
            _poolRoot = new GameObject("[Death effect pools]");
        }

        private void DestroyPools()
        {
            if (_poolRoot != null)
            {
                if (Application.isPlaying)
                    Object.Destroy(_poolRoot);
                else
                    Object.DestroyImmediate(_poolRoot);
            }
            _poolRoot = null;
            _pools = null;
            _prefabs = null;
            _library = null;
            _table = null;
        }
    }
}
