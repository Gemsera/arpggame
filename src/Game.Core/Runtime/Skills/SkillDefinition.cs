using System;
using System.Collections.Generic;
using Game.Core.Stats;

namespace Game.Core.Skills
{
    /// <summary>Attack or spell, from the skill's tags (exactly one of "attack" and "spell").</summary>
    public enum SkillKind : byte
    {
        /// <summary>Deals a percentage of weapon damage; speed, crit and range come from the weapon.</summary>
        Attack,

        /// <summary>Base damage from the skill's level table; crit and cast time from the skill.</summary>
        Spell,
    }

    /// <summary>How the skill reaches its target. More kinds (area, beam, nova...) come with the skills that need them.</summary>
    public enum SkillDelivery : byte
    {
        Melee,
        Projectile,
    }

    /// <summary>One row of a skill's level table: the stats the skill has at that level, on top of its constant stats.</summary>
    public sealed class SkillLevel
    {
        private readonly StatGrant[] _grants;

        /// <summary>1-based.</summary>
        public int Level { get; }

        /// <summary>This row's stats only; <see cref="SkillDefinition.GrantsAt"/> adds the constant ones.</summary>
        public IReadOnlyList<StatGrant> Grants => _grants;

        internal SkillLevel(int level, StatGrant[] grants)
        {
            Level = level;
            _grants = grants ?? Array.Empty<StatGrant>();
        }
    }

    /// <summary>
    /// One skill as defined in data: tags, attack or spell, delivery, which weapons can use it, and a
    /// level table. Where a character got the skill (given directly, later a gem in a gem cluster)
    /// is not part of it.
    /// </summary>
    public sealed class SkillDefinition
    {
        private readonly StatGrant[] _constantGrants;
        private readonly SkillLevel[] _levels;

        public int Index { get; }
        public string Id { get; }

        /// <summary>Skill tags (data/tags). Character stats are compiled under these, so tag conditions apply.</summary>
        public TagSet Tags { get; }

        public SkillKind Kind { get; }

        /// <summary>Melee or projectile; the same as <see cref="Shape"/>'s type.</summary>
        public SkillDelivery Delivery => Shape.Type;

        /// <summary>How the skill reaches its targets: melee range and arc, or projectile speed, radius and distance.</summary>
        public DeliveryShape Shape { get; }

        /// <summary>
        /// Attacks only: item tags (data/item_tags) of weapons that can use the skill; the main-hand weapon
        /// needs at least one of them. Empty for spells.
        /// </summary>
        public TagSet WeaponTags { get; }

        /// <summary>Stats the skill has at every level.</summary>
        public IReadOnlyList<StatGrant> ConstantGrants => _constantGrants;

        /// <summary>The level table: level 1 at index 0, with no gaps.</summary>
        public IReadOnlyList<SkillLevel> Levels => _levels;

        public int MaxLevel => _levels.Length;

        /// <summary>
        /// When in a use the skill releases (the projectile leaves, the swing lands), as a fraction of the use time:
        /// above 0, at most 1. 0 when data gives none, and then the combat rules' default applies (see
        /// <see cref="SkillUseMath.ReleaseFraction"/>). Animations are authored to match it.
        /// </summary>
        public double ReleaseFraction { get; }

        internal SkillDefinition(int index, string id, TagSet tags, SkillKind kind, DeliveryShape shape, TagSet weaponTags,
                                 StatGrant[] constantGrants, SkillLevel[] levels, double releaseFraction = 0.0)
        {
            Index = index;
            Id = id;
            Tags = tags;
            Kind = kind;
            Shape = shape;
            WeaponTags = weaponTags;
            _constantGrants = constantGrants ?? Array.Empty<StatGrant>();
            _levels = levels ?? Array.Empty<SkillLevel>();
            ReleaseFraction = releaseFraction;
        }

        /// <summary>The row for a level (1 to <see cref="MaxLevel"/>).</summary>
        public SkillLevel GetLevel(int level)
        {
            if (level < 1 || level > _levels.Length)
                throw new ArgumentOutOfRangeException(nameof(level), level, $"Skill '{Id}' has levels 1 to {_levels.Length}.");
            return _levels[level - 1];
        }

        /// <summary>Every stat the skill has at a level: the constant stats, then that level's row.</summary>
        public IReadOnlyList<StatGrant> GrantsAt(int level)
        {
            SkillLevel row = GetLevel(level);
            var all = new StatGrant[_constantGrants.Length + row.Grants.Count];
            _constantGrants.CopyTo(all, 0);
            for (int i = 0; i < row.Grants.Count; i++)
                all[_constantGrants.Length + i] = row.Grants[i];
            return all;
        }

        /// <summary>
        /// Whether a weapon with these item tags can use the skill: spells always; attacks if the weapon has
        /// at least one of <see cref="WeaponTags"/>.
        /// </summary>
        public bool CanUseWeapon(TagSet weaponItemTags) => Kind == SkillKind.Spell || weaponItemTags.Overlaps(WeaponTags);

        public override string ToString() => Id;
    }

    /// <summary>
    /// Immutable table of skills in ordinal id order.
    /// Indices are runtime-only: persist and send skill ids, never indices.
    /// </summary>
    public sealed class SkillRegistry
    {
        private readonly SkillDefinition[] _skills;
        private readonly Dictionary<string, int> _indexById;

        internal SkillRegistry(SkillDefinition[] skills)
        {
            _skills = skills;
            _indexById = new Dictionary<string, int>(skills.Length, StringComparer.Ordinal);
            for (int i = 0; i < skills.Length; i++)
                _indexById.Add(skills[i].Id, i);
        }

        public int Count => _skills.Length;

        public IReadOnlyList<SkillDefinition> All => _skills;

        public SkillDefinition this[int index] => _skills[index];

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
                throw new KeyNotFoundException($"Unknown skill '{id}'.");
            return index;
        }
    }
}
