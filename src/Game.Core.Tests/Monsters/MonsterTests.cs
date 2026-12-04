using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Loot;
using Game.Core.Monsters;
using Game.Core.Skills;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Monsters
{
    /// <summary>A spawned monster: stats through StatOwner, level and rarity scaling, skills, life and death.</summary>
    public class MonsterTests
    {
        private const double Tol = 1e-9;
        private static readonly StatSource Curse = new StatSource(StatSourceKind.Buff, 1);

        private static Dictionary<string, string> Folders() => new Dictionary<string, string>
        {
            ["tags"] = "{'tags': ['attack', 'spell', 'melee', 'projectile', 'physical', 'fire']}",
            ["stats"] = "{'stats': [" +
                "{'id': 'maximum_life', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'maximum_life_more_percent', 'kind': 'more', 'stage': 'defences', 'target': 'maximum_life'}," +
                "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'fire_resistance', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'accuracy_rating', 'kind': 'flat', 'stage': 'offence'}," +
                "{'id': 'physical_damage', 'kind': 'range', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'fire_damage', 'kind': 'range', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'critical_chance', 'kind': 'flat', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'critical_multiplier', 'kind': 'flat', 'stage': 'offence'}," +
                "{'id': 'attack_speed', 'kind': 'flat', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'cast_speed', 'kind': 'flat', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'damage_effectiveness', 'kind': 'flat', 'stage': 'offence', 'skill': true}," +
                "{'id': 'skill_fire_damage', 'kind': 'range', 'stage': 'offence', 'decimals': 2, 'skill': true}," +
                "{'id': 'base_cast_time', 'kind': 'flat', 'stage': 'offence', 'decimals': 2, 'skill': true}" +
                "]}",
            ["item_tags"] = "{'tags': ['melee_weapon']}",
            ["skills"] = "{'skills': [" +
                "{'id': 'strike', 'tags': ['attack', 'melee', 'physical'], 'delivery': 'melee', 'weapon_tags': ['melee_weapon']," +
                "  'stats': [{'stat': 'damage_effectiveness', 'value': 150}], 'levels': [{'level': 1, 'stats': []}]}," +
                "{'id': 'bolt', 'tags': ['spell', 'projectile', 'fire'], 'delivery': 'projectile'," +
                "  'stats': [{'stat': 'base_cast_time', 'value': 1}]," +
                "  'levels': [{'level': 1, 'stats': [{'stat': 'skill_fire_damage', 'min': 10, 'max': 20}]}]}," +
                "{'id': 'unused', 'tags': ['spell'], 'delivery': 'projectile', 'levels': [{'level': 1, 'stats': []}]}" +
                "]}",
            ["monster_levels"] = "{'columns': ['life', 'damage', 'armour'], 'levels': [" +
                "{'level': 1, 'life': 1, 'damage': 1, 'armour': 1}," +
                "{'level': 2, 'life': 1.5, 'damage': 1.25, 'armour': 1.1}," +
                "{'level': 3, 'life': 2, 'damage': 1.5, 'armour': 1.2}]}",
            ["monster_base"] = "{'grants': [{'stat': 'critical_multiplier', 'value': 150}], 'rarities': {" +
                "'normal': [], 'magic': [{'stat': 'maximum_life_more_percent', 'value': 50}]," +
                "'rare': [{'stat': 'maximum_life_more_percent', 'value': 100}], 'unique': [{'stat': 'maximum_life_more_percent', 'value': 200}]}}",
            ["monsters"] = "{'monsters': [" +
                "{'id': 'brute', 'stats': [{'stat': 'maximum_life', 'value': 100, 'scale': 'life'}, {'stat': 'armour', 'value': 20, 'scale': 'armour'}," +
                "  {'stat': 'fire_resistance', 'value': -10}, {'stat': 'accuracy_rating', 'value': 50}]," +
                "  'attack': {'weapon_tags': ['melee_weapon'], 'damage': {'physical': [10, 20]}, 'attack_speed': 1.25, 'critical_chance': 5}," +
                "  'skills': [{'skill': 'strike', 'level': 1}]}," +
                "{'id': 'caster', 'stats': [{'stat': 'maximum_life', 'value': 40, 'scale': 'life'}], 'skills': [{'skill': 'bolt', 'level': 1}]}," +
                "{'id': 'dummy'}" +
                "]}",
        };

        private GameData _data;

        [SetUp]
        public void SetUp() => _data = TestData.Load(Folders());

        private Monster New(string id = "brute", int level = 1, MonsterRarity rarity = MonsterRarity.Normal)
            => new Monster(_data, id, level, rarity);

        private StatGrant[] Grant(string stat, float value) => new[] { StatGrant.Plain(_data.Stats.GetIndex(stat), value) };

        // --- creating ---

        [Test]
        public void New_KeepsWhatItWasGiven()
        {
            Monster m = New("brute", 2, MonsterRarity.Rare);

            Assert.That(m.Id, Is.EqualTo("brute"));
            Assert.That(m.Definition, Is.SameAs(_data.Monsters[_data.Monsters.GetIndex("brute")]));
            Assert.That(m.Level, Is.EqualTo(2));
            Assert.That(m.Rarity, Is.EqualTo(MonsterRarity.Rare));
            Assert.That(m.Data, Is.SameAs(_data));
            Assert.That(m.IsDead, Is.False);
            Assert.That(m.ToString(), Is.EqualTo("brute (level 2, Rare)"));
        }

        [Test]
        public void New_BadArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => _ = new Monster(null!, "brute", 1, MonsterRarity.Normal));
            var unknown = Assert.Throws<ArgumentException>(() => New("nope"));
            Assert.That(unknown!.Message, Does.Contain("Unknown monster 'nope'"));
            var level = Assert.Throws<ArgumentOutOfRangeException>(() => New(level: 4));
            Assert.That(level!.Message, Does.Contain("Monster levels are 1 to 3; 4 isn't one of them."));
            Assert.Throws<ArgumentOutOfRangeException>(() => New(level: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => New(rarity: (MonsterRarity)9));
        }

        // --- stats ---

        [Test]
        public void Stats_HaveTheBaseTypeAndUnscaledGrants()
        {
            CompiledStats s = New().Stats;

            Assert.That(s.Get("maximum_life"), Is.EqualTo(100.0));
            Assert.That(s.Get("armour"), Is.EqualTo(20.0));
            Assert.That(s.Get("fire_resistance"), Is.EqualTo(-10.0));
            Assert.That(s.Get("accuracy_rating"), Is.EqualTo(50.0));
            Assert.That(s.Get("critical_multiplier"), Is.EqualTo(150.0));
        }

        [TestCase(1, 100.0, 20.0, 50.0)]
        [TestCase(2, 150.0, 22.0, 50.0)]
        [TestCase(3, 200.0, 24.0, 50.0)]
        public void Stats_ScaleWithLevel_WhereTheGrantSaysSo(int level, double life, double armour, double accuracy)
        {
            CompiledStats s = New(level: level).Stats;

            Assert.That(s.Get("maximum_life"), Is.EqualTo(life));
            Assert.That(s.Get("armour"), Is.EqualTo(armour));
            Assert.That(s.Get("accuracy_rating"), Is.EqualTo(accuracy)); // no 'scale'
        }

        [TestCase(MonsterRarity.Normal, 100.0)]
        [TestCase(MonsterRarity.Magic, 150.0)]
        [TestCase(MonsterRarity.Rare, 200.0)]
        [TestCase(MonsterRarity.Unique, 300.0)]
        public void Stats_GetTheRaritysGrants(MonsterRarity rarity, double life)
        {
            Assert.That(New(rarity: rarity).Stats.Get("maximum_life"), Is.EqualTo(life));
        }

        [Test]
        public void Stats_LevelAndRarity_Combine()
        {
            Assert.That(New(level: 3, rarity: MonsterRarity.Magic).Stats.Get("maximum_life"), Is.EqualTo(300.0)); // 200 × 1.5
        }

        [Test]
        public void SetStatSource_AddsGrants_AndBumpsVersion()
        {
            Monster m = New();
            int version = m.Version;

            m.SetStatSource(Curse, Grant("fire_resistance", -20));

            Assert.That(m.Version, Is.EqualTo(version + 1));
            Assert.That(m.Stats.Get("fire_resistance"), Is.EqualTo(-30.0));
            Assert.That(m.RemoveStatSource(Curse), Is.True);
            Assert.That(m.Stats.Get("fire_resistance"), Is.EqualTo(-10.0));
            Assert.That(m.RemoveStatSource(Curse), Is.False);
        }

        [Test]
        public void SetStatSource_ReservedKinds_AndBadGrants_Throw()
        {
            Monster m = New();

            Assert.Throws<ArgumentException>(() => m.SetStatSource(new StatSource(StatSourceKind.Base, 9), Grant("armour", 1)));
            Assert.Throws<ArgumentException>(() => m.SetStatSource(new StatSource(StatSourceKind.Item, 9), Grant("armour", 1)));
            Assert.Throws<ArgumentNullException>(() => m.SetStatSource(Curse, null!));
            Assert.Catch(() => m.SetStatSource(Curse, Grant("damage_effectiveness", 1)));
            Assert.That(m.Stats.Get("armour"), Is.EqualTo(20.0));
        }

        [Test]
        public void Stats_RebuildOnlyWhenSomethingChanged()
        {
            Monster m = New();
            _ = m.Stats;
            int rebuilds = m.RebuildCount; // the constructor already built once, for the life pool

            _ = m.Stats;
            _ = m.Life;
            Assert.That(m.RebuildCount, Is.EqualTo(rebuilds));

            m.SetStatSource(Curse, Grant("armour", 5));
            m.SetStatSource(Curse, Grant("armour", 6));
            _ = m.Stats;
            Assert.That(m.RebuildCount, Is.EqualTo(rebuilds + 1));

            m.Invalidate();
            _ = m.Stats;
            Assert.That(m.RebuildCount, Is.EqualTo(rebuilds + 2));
        }

        [Test]
        public void TwoMonsters_DontShareSources()
        {
            Monster a = New(), b = New();

            a.SetStatSource(Curse, Grant("armour", 100));

            Assert.That(a.Stats.Get("armour"), Is.EqualTo(120.0));
            Assert.That(b.Stats.Get("armour"), Is.EqualTo(20.0));
        }

        // --- skills ---

        [Test]
        public void Attack_UsesTheLevelScaledAttack()
        {
            Monster m = New(level: 2);

            CompiledSkill s = m.GetCompiledSkill("strike");

            Assert.That(s.Usable, Is.True);
            Assert.That(s.DamageMin(DamageType.Physical), Is.EqualTo(18.75).Within(Tol)); // 10 × 1.25 × 1.5
            Assert.That(s.DamageMax(DamageType.Physical), Is.EqualTo(37.5).Within(Tol));  // 20 × 1.25 × 1.5
            Assert.That(s.UsesPerSecond, Is.EqualTo(1.25).Within(Tol));
            Assert.That(s.CriticalChance, Is.EqualTo(5.0).Within(Tol));
            Assert.That(s.CriticalMultiplier, Is.EqualTo(150.0));
            Assert.That(s.Accuracy, Is.EqualTo(50.0));
        }

        [TestCase(1, 10.0, 20.0)]
        [TestCase(3, 15.0, 30.0)]
        public void Spell_BaseDamage_ScalesWithTheLevel(int level, double min, double max)
        {
            CompiledSkill s = New("caster", level).GetCompiledSkill("bolt");

            Assert.That(s.Usable, Is.True);
            Assert.That(s.DamageMin(DamageType.Fire), Is.EqualTo(min).Within(Tol));
            Assert.That(s.DamageMax(DamageType.Fire), Is.EqualTo(max).Within(Tol));
        }

        [Test]
        public void SkillBase_IsTheLevelScaledAttack_AndTheDamageMultiplier()
        {
            SkillBase b = New(level: 3).SkillBase;

            Assert.That(b.SpellBaseMultiplier, Is.EqualTo(1.5));
            Assert.That(b.Weapon, Is.Not.Null);
            Assert.That(b.Weapon.DamageMin(DamageType.Physical), Is.EqualTo(15.0).Within(Tol));
            Assert.That(New("caster").SkillBase.Weapon, Is.Null);
        }

        [Test]
        public void Skills_AreTheTypes()
        {
            Monster m = New();

            Assert.That(m.Skills, Is.SameAs(m.Definition.Skills));
            Assert.That(m.HasSkill("strike"), Is.True);
            Assert.That(m.HasSkill("bolt"), Is.False);
        }

        [Test]
        public void GetCompiledSkill_BadIds_Throw()
        {
            Monster m = New();

            Assert.Throws<ArgumentException>(() => m.GetCompiledSkill("nope"));
            Assert.Throws<ArgumentException>(() => m.HasSkill("nope"));
            var e = Assert.Throws<KeyNotFoundException>(() => m.GetCompiledSkill("bolt"));
            Assert.That(e!.Message, Does.Contain("Monster 'brute' doesn't have skill 'bolt'"));
        }

        [Test]
        public void GetCompiledSkill_IsCached_UntilTheVersionChanges()
        {
            Monster m = New();
            CompiledSkill first = m.GetCompiledSkill("strike");

            Assert.That(m.GetCompiledSkill("strike"), Is.SameAs(first));

            m.SetStatSource(Curse, Grant("accuracy_rating", 25));
            CompiledSkill after = m.GetCompiledSkill("strike");

            Assert.That(after, Is.Not.SameAs(first));
            Assert.That(after.Accuracy, Is.EqualTo(75.0));
        }

        [Test]
        public void Compiling_DoesntChangeTheMonster()
        {
            Monster m = New();
            CompiledStats stats = m.Stats;
            int version = m.Version;
            int rebuilds = m.RebuildCount;

            _ = m.GetCompiledSkill("strike");

            Assert.That(m.Version, Is.EqualTo(version));
            Assert.That(m.RebuildCount, Is.EqualTo(rebuilds));
            Assert.That(m.Stats, Is.SameAs(stats));
            Assert.That(stats.Get("damage_effectiveness"), Is.EqualTo(0.0));
            Assert.That(stats.Max(_data.Stats.GetIndex("physical_damage")), Is.EqualTo(0.0));
        }

        // --- life ---

        [Test]
        public void Life_StartsFull_AtTheCompiledMaximum()
        {
            Monster m = New(level: 2, rarity: MonsterRarity.Magic);

            Assert.That(m.Life.Maximum, Is.EqualTo(225.0)); // 100 × 1.5 × 1.5
            Assert.That(m.Life.Current, Is.EqualTo(225.0));
        }

        [Test]
        public void Life_KeepsItsFraction_WhenTheMaximumChanges()
        {
            Monster m = New();
            m.Life.TakeDamage(DamageAmounts.Of(DamageType.Physical, 30));

            m.SetStatSource(Curse, Grant("maximum_life", 100));

            Assert.That(m.Life.Maximum, Is.EqualTo(200.0));
            Assert.That(m.Life.Current, Is.EqualTo(140.0).Within(Tol));

            m.RemoveStatSource(Curse);

            Assert.That(m.Life.Maximum, Is.EqualTo(100.0));
            Assert.That(m.Life.Current, Is.EqualTo(70.0).Within(Tol));
        }

        [Test]
        public void Life_ReadingStats_AlsoSyncsTheMaximum()
        {
            Monster m = New();
            LifePool life = m.Life;

            m.SetStatSource(Curse, Grant("maximum_life", 100));
            _ = m.Stats;

            Assert.That(life.Maximum, Is.EqualTo(200.0)); // same pool, already up to date
        }

        [Test]
        public void Death_IsReportedOnce_WithTheKillingHitsMainType()
        {
            Monster m = New();

            LifeDamageResult kill = m.Life.TakeDamage(new DamageAmounts(20, 130, 0, 0, 0));
            LifeDamageResult again = m.Life.TakeDamage(DamageAmounts.Of(DamageType.Physical, 10));

            Assert.That(kill.Died, Is.True);
            Assert.That(kill.Taken, Is.EqualTo(100.0));
            Assert.That(kill.Death.MainDamageType, Is.EqualTo(DamageType.Fire));
            Assert.That(kill.Death.Overkill, Is.EqualTo(50.0));
            Assert.That(kill.Death.Ailment, Is.EqualTo(Ailment.None));
            Assert.That(again.Died, Is.False);
            Assert.That(again.WasAlreadyDead, Is.True);
            Assert.That(m.IsDead, Is.True);
        }

        [Test]
        public void Death_StaysDead_WhenTheMaximumChanges()
        {
            Monster m = New();
            m.Life.TakeDamage(DamageAmounts.Of(DamageType.Physical, 1000));

            m.SetStatSource(Curse, Grant("maximum_life", 100));

            Assert.That(m.Life.IsDead, Is.True);
            Assert.That(m.Life.Current, Is.EqualTo(0.0));
            Assert.That(m.Life.Maximum, Is.EqualTo(200.0));
        }

        [Test]
        public void Dummy_WithNoLife_DiesToAnyDamage()
        {
            Monster m = New("dummy");

            Assert.That(m.Life.Maximum, Is.EqualTo(0.0));
            Assert.That(m.Skills, Is.Empty);
            Assert.That(m.SkillBase.Weapon, Is.Null);
            Assert.That(m.Life.TakeDamage(DamageAmounts.Of(DamageType.Cold, 1)).Died, Is.True);
        }

        // --- shipped data ---

        [Test]
        public void RepoData_EveryMonster_AtEveryLevelAndRarity_HasLifeAndUsableSkills()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            foreach (MonsterDefinition def in data.Monsters.All)
            {
                for (int level = 1; level <= data.MonsterLevels.MaxLevel; level++)
                {
                    foreach (MonsterRarity rarity in Enum.GetValues(typeof(MonsterRarity)))
                    {
                        var m = new Monster(data, def.Id, level, rarity);
                        string what = $"{def.Id} level {level} {rarity}";
                        Assert.That(m.Life.Maximum, Is.GreaterThan(0.0), what);
                        foreach (MonsterSkill skill in m.Skills)
                            Assert.That(m.GetCompiledSkill(skill.Skill.Id).Usable, Is.True, $"{what}: {skill.Skill.Id}");
                    }
                }
            }
        }
    }
}
