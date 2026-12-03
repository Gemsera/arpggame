using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Stats;

namespace Game.Core.Skills
{
    /// <summary>
    /// Compiles one skill for one character or monster: its entries + skill level + <see cref="SkillBase"/> (the attack
    /// weapon, the spell base multiplier) → <see cref="CompiledSkill"/>. Where the skill came from (given directly,
    /// later a gem) and whose it is don't matter here.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The character's collection is only read. Each compile builds its own collection: a copy of the character's
    /// entries, the skill's grants under <c>StatSource(Skill, skill index)</c>, and the weapon's or skill's base
    /// values. So a skill's stats never reach the character or another skill.
    /// </para>
    /// <para>
    /// Steps: (1) an attack needs an active weapon with one of the skill's weapon tags. (2) The context is
    /// the skill's tags plus, for attacks, the skill tags the weapon's item tags declare. (3) A first compile of
    /// the character's entries plus the skill's grants gives damage effectiveness (100 if the skill doesn't set it),
    /// a spell's base damage, crit chance and cast time. (4) The real collection: the character's entries and the
    /// skill's grants, with every entry of an added-damage stat (<see cref="DamageTypes.AddedStatId"/>) scaled by
    /// effectiveness: plain, range and per entries alike, each keeping its stat and so its tag conditions; for
    /// attacks the weapon's damage (also scaled), attack speed and crit chance; for spells the base damage
    /// (not scaled by effectiveness, but by <see cref="SkillBase.SpellBaseMultiplier"/>) and crit chance. (5) Compiling it under the context gives every number, with the normal
    /// increased, more and tag rules. A spell's casts per second are (cast speed factor / cast time), computed in
    /// double from <see cref="StatCompiler.ScalingFactor"/> and rounded once to cast_speed's decimals: 1 / 0.75 can't
    /// be stored exactly as a float entry.
    /// </para>
    /// <para>Build once per GameData and reuse; not thread-safe (it shares one stat compiler).</para>
    /// </remarks>
    public sealed class SkillCompiler
    {
        private const double DefaultDamageEffectiveness = 100.0;

        private readonly GameData _data;
        private readonly StatRegistry _stats;
        private readonly StatCompiler _compiler;

        // Stat indices, or -1 when the data doesn't have the stat.
        private readonly int[] _added, _skillBase;
        private readonly bool[] _isAdded;
        private readonly int _effectiveness, _baseCrit, _baseCastTime;
        private readonly int _crit, _critMultiplier, _attackSpeed, _castSpeed, _accuracy;

        public SkillCompiler(GameData data)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            _stats = data.Stats;
            _compiler = new StatCompiler(_stats);

            int types = DamageTypes.All.Count;
            _added = new int[types];
            _skillBase = new int[types];
            _isAdded = new bool[_stats.Count];
            foreach (DamageType type in DamageTypes.All)
            {
                _added[(int)type] = Index(DamageTypes.AddedStatId(type));
                _skillBase[(int)type] = Index(DamageTypes.SkillBaseStatId(type));
                if (_added[(int)type] >= 0)
                    _isAdded[_added[(int)type]] = true;
            }

            _effectiveness = Index("damage_effectiveness");
            _baseCrit = Index("base_critical_chance");
            _baseCastTime = Index("base_cast_time");
            _crit = Index("critical_chance");
            _critMultiplier = Index("critical_multiplier");
            _attackSpeed = Index("attack_speed");
            _castSpeed = Index("cast_speed");
            _accuracy = Index("accuracy_rating");
        }

        private int Index(string id) => _stats.TryGetIndex(id, out int index) ? index : -1;

        /// <summary>A character's skill: the main-hand item as the weapon, spell base multiplier 1.</summary>
        /// <param name="characterStats">The character's entries (base, class, passives, buffs, active items). Only read.</param>
        /// <param name="skill">A skill from this compiler's GameData.</param>
        /// <param name="level">1 to the skill's max level.</param>
        /// <param name="mainHand">The main-hand item, or null. Attacks use it; spells ignore it.</param>
        /// <param name="mainHandActive">False if the main-hand item is equipped but inactive (requirements not met).</param>
        public CompiledSkill Compile(StatCollection characterStats, SkillDefinition skill, int level, Item mainHand,
                                     bool mainHandActive)
        {
            if (mainHand != null && (mainHand.Base.Index >= _data.ItemBases.Count ||
                                     !ReferenceEquals(_data.ItemBases[mainHand.Base.Index], mainHand.Base)))
                throw new ArgumentException("The main-hand item isn't from this compiler's game data.", nameof(mainHand));
            AttackWeapon weapon = mainHand == null ? null : AttackWeapon.FromItem(mainHand, mainHandActive, _stats);
            return Compile(characterStats, skill, level, new SkillBase(weapon));
        }

        /// <param name="entries">The character's or monster's entries. Only read.</param>
        /// <param name="skill">A skill from this compiler's GameData.</param>
        /// <param name="level">1 to the skill's max level.</param>
        /// <param name="skillBase">The attack weapon (or none) and the spell base multiplier. Not <c>default</c>.</param>
        public CompiledSkill Compile(StatCollection entries, SkillDefinition skill, int level, in SkillBase skillBase)
        {
            if (entries == null)
                throw new ArgumentNullException(nameof(entries));
            if (skill == null)
                throw new ArgumentNullException(nameof(skill));
            if (!ReferenceEquals(entries.Registry, _stats))
                throw new ArgumentException("The entries must use this compiler's stat registry.", nameof(entries));
            if (skill.Index >= _data.Skills.Count || !ReferenceEquals(_data.Skills[skill.Index], skill))
                throw new ArgumentException($"Skill '{skill.Id}' isn't from this compiler's game data.", nameof(skill));
            if (!skillBase.IsValid)
                throw new ArgumentException("The skill base has no spell base multiplier; build it with new SkillBase(...).", nameof(skillBase));
            IReadOnlyList<StatGrant> grants = skill.GrantsAt(level); // throws for a level the skill doesn't have

            AttackWeapon weapon = skillBase.Weapon;
            bool attack = skill.Kind == SkillKind.Attack;
            if (attack)
            {
                if (weapon == null)
                    return CompiledSkill.Unusable(skill, level, SkillUnusableReason.NoWeapon, skill.Tags);
                if (!weapon.IsActive)
                    return CompiledSkill.Unusable(skill, level, SkillUnusableReason.WeaponInactive, skill.Tags);
                if (!skill.CanUseWeapon(weapon.ItemTags))
                    return CompiledSkill.Unusable(skill, level, SkillUnusableReason.WrongWeapon, skill.Tags);
            }

            TagSet context = attack ? skill.Tags | _data.ItemTagSkillTags.ToSkillTags(weapon.ItemTags) : skill.Tags;
            var source = new StatSource(StatSourceKind.Skill, skill.Index);

            // The skill's grants on their own, so they can be copied (and their added damage scaled) like the character's.
            var skillGrants = new StatCollection(_stats, allowSkillStats: true);
            foreach (StatGrant grant in grants)
                grant.ApplyTo(skillGrants, source);

            // First pass: the skill's own numbers (effectiveness, a spell's base damage, crit and cast time).
            var first = new StatCollection(_stats, allowSkillStats: true);
            CopyEntries(entries, first, scale: 1.0);
            CopyEntries(skillGrants, first, scale: 1.0);
            CompiledStats firstCompiled = _compiler.Compile(first, context);

            double effectiveness = _effectiveness >= 0 && HasEntries(first, _effectiveness)
                ? firstCompiled[_effectiveness]
                : DefaultDamageEffectiveness;
            double castTime = _baseCastTime >= 0 ? firstCompiled[_baseCastTime] : 0.0;
            if (!attack && !(castTime > 0.0))
                return CompiledSkill.Unusable(skill, level, SkillUnusableReason.NoCastTime, context);

            // The skill's collection. All added damage is scaled: the character's and any the skill grants itself.
            double scale = Math.Max(0.0, effectiveness) / 100.0;
            var stats = new StatCollection(_stats, allowSkillStats: true);
            CopyEntries(entries, stats, scale);
            CopyEntries(skillGrants, stats, scale);

            if (attack)
            {
                foreach (DamageType type in DamageTypes.All)
                {
                    int t = (int)type;
                    if (_added[t] >= 0 && weapon.Deals(type))
                        AddDamage(stats, _added[t], weapon.DamageMin(type) * scale, weapon.DamageMax(type) * scale, source);
                }
                if (_attackSpeed >= 0 && weapon.AttackSpeed > 0.0)
                    stats.Add(_attackSpeed, (float)weapon.AttackSpeed, source);
                if (_crit >= 0 && weapon.CriticalChance > 0.0)
                    stats.Add(_crit, (float)weapon.CriticalChance, source);
            }
            else
            {
                foreach (DamageType type in DamageTypes.All)
                {
                    int t = (int)type;
                    if (_added[t] >= 0 && _skillBase[t] >= 0 && HasEntries(first, _skillBase[t]))
                        AddDamage(stats, _added[t], firstCompiled.Min(_skillBase[t]) * skillBase.SpellBaseMultiplier,
                                  firstCompiled.Max(_skillBase[t]) * skillBase.SpellBaseMultiplier, source);
                }
                if (_crit >= 0 && _baseCrit >= 0 && HasEntries(first, _baseCrit))
                    stats.Add(_crit, (float)firstCompiled[_baseCrit], source);
            }

            CompiledStats compiled = _compiler.Compile(stats, context);

            double usesPerSecond;
            if (attack)
                usesPerSecond = Read(compiled, _attackSpeed);
            else if (_castSpeed >= 0)
                usesPerSecond = StatFormula.RoundDown(_compiler.ScalingFactor(compiled, _castSpeed) / castTime,
                                                      _stats[_castSpeed].Decimals);
            else
                usesPerSecond = 1.0 / castTime;

            var min = new double[DamageTypes.All.Count];
            var max = new double[DamageTypes.All.Count];
            foreach (DamageType type in DamageTypes.All)
            {
                int t = (int)type;
                if (_added[t] < 0)
                    continue;
                min[t] = compiled.Min(_added[t]);
                max[t] = compiled.Max(_added[t]);
            }

            return new CompiledSkill(
                skill, level, SkillUnusableReason.None, context, min, max, effectiveness,
                criticalChance: Read(compiled, _crit),
                criticalMultiplier: Read(compiled, _critMultiplier),
                usesPerSecond: usesPerSecond,
                accuracy: attack ? Read(compiled, _accuracy) : 0.0,
                alwaysHits: !attack,
                stats: compiled);
        }

        private static double Read(CompiledStats compiled, int statIndex) => statIndex >= 0 ? compiled[statIndex] : 0.0;

        private static bool HasEntries(StatCollection stats, int statIndex)
            => stats.EntriesFor(statIndex).Count > 0 || stats.PerEntriesFor(statIndex).Count > 0;

        /// <summary>
        /// Copies every entry of <paramref name="from"/> into <paramref name="to"/>, keeping its stat and source.
        /// Entries of added-damage stats are scaled: plain and range values, and the value of per entries. They keep
        /// their stat, so any tag condition on it still applies under the skill's tags.
        /// </summary>
        private void CopyEntries(StatCollection from, StatCollection to, double scale)
        {
            for (int i = 0; i < _stats.Count; i++)
            {
                double s = _isAdded[i] ? scale : 1.0;
                bool isRange = _stats[i].Kind == StatKind.Range;

                foreach (StatEntry e in from.EntriesFor(i))
                {
                    if (isRange)
                        to.AddRange(i, Scaled(e.Value, s), Scaled(e.Max, s), e.Source);
                    else
                        to.Add(i, Scaled(e.Value, s), e.Source);
                }
                foreach (PerEntry p in from.PerEntriesFor(i))
                    to.AddPer(i, Scaled(p.Value, s), p.PerStatIndex, p.PerAmount, p.Source);
            }
        }

        private static float Scaled(float value, double scale)
            => scale == 1.0 ? value : (float)(StatFormula.Widen(value) * scale);

        /// <summary>Base damage into an added-damage stat: a range stat takes min and max, a flat one the min.</summary>
        private void AddDamage(StatCollection stats, int statIndex, double min, double max, StatSource source)
        {
            if (_stats[statIndex].Kind == StatKind.Range)
                stats.AddRange(statIndex, (float)min, (float)max, source);
            else
                stats.Add(statIndex, (float)min, source);
        }
    }
}
