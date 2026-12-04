using System;
using Game.Core.Combat;
using Game.Core.Stats;

namespace Game.Core.Characters
{
    /// <summary>
    /// A character in combat: its life and plates, kept in step with its stats. The <see cref="Character"/> stays the
    /// build (class, level, equipment, skills); this holds what changes during a fight.
    /// </summary>
    /// <remarks>
    /// Life starts full at maximum_life and plates all intact at plate_count. When the character's
    /// <see cref="Character.Version"/> changes (equipping, crafting, a buff), the next read of <see cref="Stats"/>,
    /// <see cref="Life"/> or <see cref="Plates"/> updates the maximums, keeping the share of life and of intact plates
    /// (as monsters keep their life), and the plate rules (absorb share, strength, regrow time). Single-threaded.
    /// </remarks>
    public sealed class PlayerCombatant : ICombatant
    {
        private readonly CombatStatIndices _indices;
        private readonly LifePool _life;
        private readonly PlatePool _plates;
        private int _syncedVersion;

        public PlayerCombatant(Character character)
        {
            Character = character ?? throw new ArgumentNullException(nameof(character));
            _indices = CombatStatIndices.Create(character.Data.Stats);
            CompiledStats stats = character.Stats;
            _life = new LifePool(MaximumLife(stats));
            _plates = new PlatePool(PlateRules.CountFrom(stats, _indices), PlateRules.From(stats, _indices));
            _syncedVersion = character.Version;
        }

        public Character Character { get; }

        /// <summary>The character's compiled stats; life and plates are brought up to date first.</summary>
        public CompiledStats Stats
        {
            get
            {
                Sync();
                return Character.Stats;
            }
        }

        public LifePool Life
        {
            get
            {
                Sync();
                return _life;
            }
        }

        public PlatePool Plates
        {
            get
            {
                Sync();
                return _plates;
            }
        }

        public bool IsDead => _life.IsDead;

        /// <summary>The character's defences for hit resolution.</summary>
        public DefenderDefences Defences => DefenderDefences.From(Stats, _indices);

        /// <summary>Time passes: broken plates regrow. Returns how many regrew. Throws for NaN, infinite or negative seconds.</summary>
        public int Tick(double seconds) => Plates.Tick(seconds);

        private void Sync()
        {
            int version = Character.Version;
            if (version == _syncedVersion)
                return;
            CompiledStats stats = Character.Stats;
            _life.SetMaximum(MaximumLife(stats));
            _plates.SetMaximum(PlateRules.CountFrom(stats, _indices));
            _plates.Rules = PlateRules.From(stats, _indices);
            _syncedVersion = version;
        }

        // A compiled maximum below 0 (a big enough curse) gives 0 rather than an invalid pool.
        private double MaximumLife(CompiledStats stats)
        {
            double max = CombatStatIndices.Read(stats, _indices.MaximumLife);
            return max > 0.0 ? max : 0.0;
        }
    }
}
