using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Loot;
using Game.Core.Skills;
using Game.Core.Stats;

namespace Game.Core.Monsters
{
    /// <summary>
    /// A spawned monster: a type from data at a level and rarity, with compiled stats, a life pool and compiled skills.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Stats go through a <see cref="StatOwner"/>, the same machinery a character uses: the monster base grants, the
    /// rarity's grants and the type's grants (each scaled by the level table where it says so), then any extra sources
    /// (<see cref="SetStatSource"/>: later curses and auras). So everything that works on character stats works here.
    /// </para>
    /// <para>
    /// Skills compile from the monster's entries with a <see cref="SkillBase"/>: its attack as the weapon (damage scaled
    /// by the level's damage multiplier) and the same multiplier on spell base damage. The result is a normal
    /// <see cref="CompiledSkill"/>, cached until <see cref="Version"/> changes.
    /// </para>
    /// <para>
    /// Life starts full at the compiled maximum life. When the maximum changes (a source added or removed), the
    /// fraction of life is kept. Damage and death go through <see cref="Life"/>, which returns death as data.
    /// </para>
    /// <para>
    /// Only <see cref="Stats"/> and the owner's entries are read, never a private copy, so monsters of the same type,
    /// level and rarity without extra sources can later share compiled stats. Single-threaded: a read can rebuild.
    /// </para>
    /// </remarks>
    public sealed class Monster : ICombatant
    {
        /// <summary>The source of the monster base grants (every monster's).</summary>
        public static readonly StatSource MonsterBaseSource = new StatSource(StatSourceKind.Base, 0);

        /// <summary>The source of the rarity's grants.</summary>
        public static readonly StatSource RaritySource = new StatSource(StatSourceKind.Base, 1);

        /// <summary>The source of the monster type's grants.</summary>
        public static readonly StatSource TypeSource = new StatSource(StatSourceKind.Base, 2);

        /// <summary>The stat the life pool's maximum comes from.</summary>
        public const string MaximumLifeStat = "maximum_life";

        private readonly GameData _data;
        private readonly StatOwner _owner;
        private readonly int _maximumLife; // stat index, -1 if the stat doesn't exist
        private readonly SkillBase _skillBase;
        private readonly CompiledSkillCache _skillCache = new CompiledSkillCache();
        private readonly LifePool _life;
        private int _lifeVersion;
        private SkillCompiler _skillCompiler;

        /// <param name="data">Loaded game data; the monster keeps using it.</param>
        /// <param name="monsterId">A monster id from data/monsters.</param>
        /// <param name="level">A level the monster level table has.</param>
        /// <param name="rarity">Normal, magic, rare or unique.</param>
        public Monster(GameData data, string monsterId, int level, MonsterRarity rarity)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            if (!data.Monsters.TryGetIndex(monsterId, out int index))
                throw new ArgumentException($"Unknown monster '{monsterId}'.", nameof(monsterId));
            if (!data.MonsterLevels.HasLevel(level))
                throw new ArgumentOutOfRangeException(nameof(level), level, data.MonsterLevels.IsEmpty
                    ? "There's no monster level table, so no monster level exists."
                    : $"Monster levels are 1 to {data.MonsterLevels.MaxLevel}; {level} isn't one of them.");
            if (!Enum.IsDefined(typeof(MonsterRarity), rarity))
                throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "Unknown monster rarity.");

            Definition = data.Monsters[index];
            Level = level;
            Rarity = rarity;
            _maximumLife = data.Stats.TryGetIndex(MaximumLifeStat, out int life) ? life : -1;

            double damage = data.MonsterLevels.DamageMultiplier(level);
            _skillBase = new SkillBase(Definition.Attack?.ToWeapon(damage), damage);

            _owner = new StatOwner(data.Stats, new Content(this));
            _life = new LifePool(ReadMaximumLife());
            _lifeVersion = _owner.Version;
        }

        public GameData Data => _data;
        public MonsterDefinition Definition { get; }
        public string Id => Definition.Id;
        public int Level { get; }
        public MonsterRarity Rarity { get; }

        /// <summary>Compiled stats. Rebuilds first if needed.</summary>
        public CompiledStats Stats
        {
            get
            {
                SyncLife();
                return _owner.Stats;
            }
        }

        /// <summary>Goes up by one on every change. A view or cache compares it to know when to refresh.</summary>
        public int Version => _owner.Version;

        /// <summary>How many times the stats have been rebuilt. For tests only.</summary>
        internal int RebuildCount => _owner.RebuildCount;

        /// <summary>The life pool, its maximum brought up to date with the stats first.</summary>
        public LifePool Life
        {
            get
            {
                SyncLife();
                return _life;
            }
        }

        public bool IsDead => _life.IsDead;

        /// <summary>Monsters have no plates yet; giving them plates later is data, not a new code path.</summary>
        public PlatePool Plates => null;

        /// <summary>The weapon and spell multiplier its skills compile with (level-scaled attack, damage multiplier).</summary>
        public SkillBase SkillBase => _skillBase;

        /// <summary>The type's skills.</summary>
        public IReadOnlyList<MonsterSkill> Skills => Definition.Skills;

        /// <summary>True if the monster's type has the skill. Throws for an unknown skill id.</summary>
        public bool HasSkill(string skillId) => PositionOfSkill(SkillIndex(skillId)) >= 0;

        /// <summary>
        /// One of its skills compiled now. Cached until <see cref="Version"/> changes. Throws for an unknown skill id
        /// or a skill the monster doesn't have.
        /// </summary>
        public CompiledSkill GetCompiledSkill(string skillId)
        {
            int skillIndex = SkillIndex(skillId);
            int position = PositionOfSkill(skillIndex);
            if (position < 0)
                throw new KeyNotFoundException($"Monster '{Id}' doesn't have skill '{skillId}'.");

            int version = _owner.Version;
            if (_skillCache.TryGet(version, skillIndex, out CompiledSkill cached))
                return cached;

            _skillCompiler ??= new SkillCompiler(_data);
            MonsterSkill skill = Definition.Skills[position];
            CompiledSkill compiled = _skillCompiler.Compile(_owner.Entries, skill.Skill, skill.Level, _skillBase);
            _skillCache.Set(version, skillIndex, compiled);
            return compiled;
        }

        /// <summary>
        /// Sets the grants of one extra stat source, replacing any it had: later curses and auras. Base sources are
        /// reserved for the monster base, rarity and type grants, and Item sources for later. Grants are checked at once.
        /// </summary>
        public void SetStatSource(StatSource source, IReadOnlyList<StatGrant> grants)
        {
            if (source.Kind == StatSourceKind.Base || source.Kind == StatSourceKind.Item)
                throw new ArgumentException($"{source.Kind} sources are reserved for the monster's own grants.", nameof(source));
            if (grants == null)
                throw new ArgumentNullException(nameof(grants));
            _owner.SetSource(source, grants);
        }

        /// <summary>Removes an extra stat source. False (and no change) if it isn't set.</summary>
        public bool RemoveStatSource(StatSource source) => _owner.RemoveSource(source);

        /// <summary>Marks the monster for a rebuild when something it can't see changed.</summary>
        public void Invalidate() => _owner.MarkChanged();

        public override string ToString() => $"{Id} (level {Level}, {Rarity})";

        // --- internals ---

        /// <summary>Brings the life pool's maximum up to date when the stats may have changed.</summary>
        private void SyncLife()
        {
            int version = _owner.Version;
            if (version == _lifeVersion)
                return;
            _life.SetMaximum(ReadMaximumLife());
            _lifeVersion = version;
        }

        /// <summary>The compiled maximum life; 0 if the stat is missing or went below 0 (a big enough curse).</summary>
        private double ReadMaximumLife()
        {
            double max = _maximumLife >= 0 ? _owner.Stats[_maximumLife] : 0.0;
            return max > 0.0 ? max : 0.0;
        }

        private void FillOwn(StatCollection stats)
        {
            MonsterLevelTable levels = _data.MonsterLevels;
            foreach (MonsterGrant grant in _data.MonsterBase.Grants)
                grant.ApplyTo(stats, MonsterBaseSource, levels, Level);
            foreach (StatGrant grant in _data.MonsterBase.RarityGrants(Rarity))
                grant.ApplyTo(stats, RaritySource);
            foreach (MonsterGrant grant in Definition.Grants)
                grant.ApplyTo(stats, TypeSource, levels, Level);
        }

        private int SkillIndex(string skillId)
        {
            if (!_data.Skills.TryGetIndex(skillId, out int index))
                throw new ArgumentException($"Unknown skill '{skillId}'.", nameof(skillId));
            return index;
        }

        private int PositionOfSkill(int skillIndex)
        {
            IReadOnlyList<MonsterSkill> skills = Definition.Skills;
            for (int i = 0; i < skills.Count; i++)
            {
                if (skills[i].Skill.Index == skillIndex)
                    return i;
            }
            return -1;
        }

        /// <summary>The monster's side of its <see cref="StatOwner"/>: its own grants; nothing depends on the sources yet.</summary>
        private sealed class Content : IStatContent
        {
            private readonly Monster _monster;

            public Content(Monster monster) => _monster = monster;

            public bool PollChanges() => false;

            public void FillOwn(StatCollection stats) => _monster.FillOwn(stats);

            public void FillDependent(StatCollection stats, StatCompiler compiler) { }
        }
    }
}
