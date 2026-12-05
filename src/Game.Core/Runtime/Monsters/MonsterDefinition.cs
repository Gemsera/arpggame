using System;
using System.Collections.Generic;
using Game.Core.Skills;

namespace Game.Core.Monsters
{
    /// <summary>A skill a monster type uses, at a level.</summary>
    public readonly struct MonsterSkill
    {
        public SkillDefinition Skill { get; }

        /// <summary>1 to the skill's max level.</summary>
        public int Level { get; }

        public MonsterSkill(SkillDefinition skill, int level)
        {
            Skill = skill;
            Level = level;
        }

        public override string ToString() => $"{Skill?.Id} {Level}";
    }

    /// <summary>
    /// A monster type from data: its grants (life, defences, accuracy...; some scale with level), its attack base if
    /// it has one, and its skills. Level and rarity belong to a spawned monster, not to the type.
    /// </summary>
    public sealed class MonsterDefinition
    {
        private readonly MonsterGrant[] _grants;
        private readonly MonsterSkill[] _skills;

        /// <summary>Runtime-only: persist and send ids, never indices.</summary>
        public int Index { get; }

        public string Id { get; }

        public IReadOnlyList<MonsterGrant> Grants => _grants;

        /// <summary>The attack base its attack skills use; null for a monster without attacks.</summary>
        public MonsterAttack Attack { get; }

        /// <summary>
        /// How close (world units) a player must come before the monster notices them; 0 for a monster that never does
        /// (a training dummy). It attacks from its skill's reach (<see cref="Game.Core.Skills.DeliveryShape.Reach"/>).
        /// </summary>
        public double AggroRadius { get; }

        /// <summary>True if the monster ever notices players.</summary>
        public bool Aggroes => AggroRadius > 0.0;

        /// <summary>
        /// The monster's own leash (world units): it drops its target once the target is farther than this. 0 when data
        /// gives none, and then the combat rules' default applies (aggro radius × deaggro multiplier; see
        /// <see cref="MonsterAI.LeashRadius"/>). When set, it's at least <see cref="AggroRadius"/>; only monsters that
        /// aggro have one.
        /// </summary>
        public double DeaggroRadius { get; }

        /// <summary>
        /// The radius of the monster's body on the ground (world units), what hits test against. 0 when data gives none,
        /// and then the combat rules' default applies (<see cref="Game.Core.Combat.BodyRules.RadiusOr"/>).
        /// </summary>
        public double BodyRadius { get; }

        /// <summary>
        /// Its gib set's index in <see cref="Game.Core.Combat.DeathEffectTable.GibSets"/> (flesh, bone...), which picks the
        /// material burst it dies with; the table's default when data names none; -1 when there's no death effect table.
        /// </summary>
        public int GibSet { get; }

        public IReadOnlyList<MonsterSkill> Skills => _skills;

        internal MonsterDefinition(int index, string id, MonsterGrant[] grants, MonsterAttack attack, MonsterSkill[] skills,
                                   double aggroRadius = 0.0, int gibSet = -1, double deaggroRadius = 0.0,
                                   double bodyRadius = 0.0)
        {
            Index = index;
            Id = id;
            _grants = grants;
            Attack = attack;
            AggroRadius = aggroRadius;
            GibSet = gibSet;
            DeaggroRadius = deaggroRadius;
            BodyRadius = bodyRadius;
            _skills = skills;
        }

        public override string ToString() => Id;
    }

    /// <summary>
    /// Immutable table of monster types in ordinal id order.
    /// Indices are runtime-only: persist and send monster ids, never indices.
    /// </summary>
    public sealed class MonsterRegistry
    {
        private readonly MonsterDefinition[] _monsters;
        private readonly Dictionary<string, int> _indexById;

        internal MonsterRegistry(MonsterDefinition[] monsters)
        {
            _monsters = monsters;
            _indexById = new Dictionary<string, int>(monsters.Length, StringComparer.Ordinal);
            for (int i = 0; i < monsters.Length; i++)
                _indexById.Add(monsters[i].Id, i);
        }

        public int Count => _monsters.Length;

        public IReadOnlyList<MonsterDefinition> All => _monsters;

        public MonsterDefinition this[int index] => _monsters[index];

        public bool TryGetIndex(string id, out int index)
        {
            if (id == null)
            {
                index = -1;
                return false;
            }
            return _indexById.TryGetValue(id, out index);
        }

        public int GetIndex(string id)
        {
            if (!TryGetIndex(id, out int index))
                throw new KeyNotFoundException($"Unknown monster '{id}'.");
            return index;
        }
    }
}
