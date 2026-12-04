using System;
using Game.Core.Skills;
using Game.Core.Stats;

namespace Game.Core.Combat
{
    /// <summary>
    /// The stat indices hit resolution reads, looked up by id once per registry so that building
    /// <see cref="DefenderDefences"/>, <see cref="PlateRules"/> and the pools' maximums needs no string lookups. A stat the registry doesn't have is -1 and reads as 0.
    /// Blittable.
    /// </summary>
    public readonly struct CombatStatIndices
    {
        public const string EvasionStat = "evasion_rating";
        public const string ArmourStat = "armour";
        public const string MaximumLifeStat = "maximum_life";
        public const string PlateCountStat = "plate_count";
        public const string PlateAbsorbStat = "plate_absorb_percent";
        public const string PlateStrengthStat = "plate_strength";
        /// <summary>Seconds for one plate to regrow; 0 means plates never regrow.</summary>
        public const string PlateRegrowStat = "plate_regrow_seconds";

        /// <summary>World units per second.</summary>
        public const string MovementSpeedStat = "movement_speed";

        public int Evasion { get; }
        public int Armour { get; }
        public int MaximumLife { get; }
        public int PlateCount { get; }
        public int PlateAbsorbPercent { get; }
        public int PlateStrength { get; }
        public int PlateRegrowSeconds { get; }
        public int MovementSpeed { get; }

        private readonly int _fireRes, _coldRes, _lightningRes, _chaosRes;
        private readonly int _fireMax, _coldMax, _lightningMax, _chaosMax;

        private CombatStatIndices(StatRegistry stats)
        {
            Evasion = Find(stats, EvasionStat);
            Armour = Find(stats, ArmourStat);
            MaximumLife = Find(stats, MaximumLifeStat);
            PlateCount = Find(stats, PlateCountStat);
            PlateAbsorbPercent = Find(stats, PlateAbsorbStat);
            PlateStrength = Find(stats, PlateStrengthStat);
            PlateRegrowSeconds = Find(stats, PlateRegrowStat);
            MovementSpeed = Find(stats, MovementSpeedStat);
            _fireRes = Find(stats, ResistanceStatId(DamageType.Fire));
            _coldRes = Find(stats, ResistanceStatId(DamageType.Cold));
            _lightningRes = Find(stats, ResistanceStatId(DamageType.Lightning));
            _chaosRes = Find(stats, ResistanceStatId(DamageType.Chaos));
            _fireMax = Find(stats, MaxResistanceStatId(DamageType.Fire));
            _coldMax = Find(stats, MaxResistanceStatId(DamageType.Cold));
            _lightningMax = Find(stats, MaxResistanceStatId(DamageType.Lightning));
            _chaosMax = Find(stats, MaxResistanceStatId(DamageType.Chaos));
        }

        /// <summary>Looks up every index in a registry.</summary>
        public static CombatStatIndices Create(StatRegistry stats)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            return new CombatStatIndices(stats);
        }

        /// <summary>"fire_resistance"...; physical has no resistance (armour covers it), so it gives null.</summary>
        public static string ResistanceStatId(DamageType type)
            => type == DamageType.Physical ? null : $"{Name(type)}_resistance";

        /// <summary>"max_fire_resistance"...; null for physical.</summary>
        public static string MaxResistanceStatId(DamageType type)
            => type == DamageType.Physical ? null : $"max_{Name(type)}_resistance";

        /// <summary>The resistance stat's index for a type; -1 for physical or a missing stat.</summary>
        public int Resistance(DamageType type)
        {
            switch (type)
            {
                case DamageType.Fire: return _fireRes;
                case DamageType.Cold: return _coldRes;
                case DamageType.Lightning: return _lightningRes;
                case DamageType.Chaos: return _chaosRes;
                default: return -1;
            }
        }

        /// <summary>The maximum-resistance stat's index for a type; -1 for physical or a missing stat.</summary>
        public int MaxResistance(DamageType type)
        {
            switch (type)
            {
                case DamageType.Fire: return _fireMax;
                case DamageType.Cold: return _coldMax;
                case DamageType.Lightning: return _lightningMax;
                case DamageType.Chaos: return _chaosMax;
                default: return -1;
            }
        }

        /// <summary>A stat's compiled value, or 0 when <paramref name="index"/> is -1 (the registry doesn't have it).</summary>
        public static double Read(CompiledStats stats, int index) => index >= 0 ? stats[index] : 0.0;

        private static int Find(StatRegistry stats, string id)
            => id != null && stats.TryGetIndex(id, out int index) ? index : -1;

        private static string Name(DamageType type) => type.ToString().ToLowerInvariant();
    }
}
