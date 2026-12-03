using System;
using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    /// <summary>
    /// A collection refuses skill stats unless it was made for one skill, so a character's own stats never hold
    /// them and one skill's stats can't leak into the character or another skill.
    /// </summary>
    public class StatCollectionSkillStatTests
    {
        private static readonly StatSource Source = new StatSource(StatSourceKind.Skill, 0);

        private static readonly StatRegistry Reg = StatDataLoader.Load(new[] { new DataFile("stats/core.json", (
            "{'stats': [" +
            "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
            "{'id': 'fire_damage', 'kind': 'range', 'stage': 'offence'}," +
            "{'id': 'base_cast_time', 'kind': 'flat', 'stage': 'attributes', 'decimals': 2, 'skill': true}," +
            "{'id': 'damage_effectiveness', 'kind': 'flat', 'stage': 'offence', 'skill': true}," +
            "{'id': 'skill_fire_damage', 'kind': 'range', 'stage': 'offence', 'skill': true}" +
            "]}").Replace('\'', '"')) });

        private static int I(string id) => Reg.GetIndex(id);

        [Test]
        public void ByDefault_SkillStatsAreRefused()
        {
            var stats = new StatCollection(Reg);

            Assert.That(stats.AllowsSkillStats, Is.False);
            var add = Assert.Throws<ArgumentException>(() => stats.Add(I("damage_effectiveness"), 150f, Source));
            Assert.That(add.Message, Does.Contain("'damage_effectiveness' is a skill stat"));
            Assert.Throws<ArgumentException>(() => stats.Add("damage_effectiveness", 150f, Source));
            Assert.Throws<ArgumentException>(() => stats.AddRange(I("skill_fire_damage"), 1f, 2f, Source));
            Assert.Throws<ArgumentException>(() => stats.AddRange("skill_fire_damage", 1f, 2f, Source));
            Assert.That(stats.EntryCount, Is.EqualTo(0));
        }

        [Test]
        public void ByDefault_PerEntriesCantUseSkillStats_EitherSide()
        {
            var stats = new StatCollection(Reg);

            // The per stat is a skill stat.
            var per = Assert.Throws<ArgumentException>(() => stats.AddPer(I("damage_effectiveness"), 1f, I("base_cast_time"), 1f, Source));
            Assert.That(per.Message, Does.Contain("is a skill stat"));
            // Only the target is a skill stat.
            Assert.Throws<ArgumentException>(() => stats.AddPer(I("damage_effectiveness"), 1f, I("strength"), 1f, Source));
            // Only the per stat is a skill stat.
            Assert.Throws<ArgumentException>(() => stats.AddPer("strength", 1f, "base_cast_time", 1f, Source));
            Assert.That(stats.PerEntryCount, Is.EqualTo(0));
        }

        [Test]
        public void ByDefault_OrdinaryStatsStillWork()
        {
            var stats = new StatCollection(Reg);

            stats.Add("strength", 10f, Source);
            stats.AddRange("fire_damage", 1f, 3f, Source);

            Assert.That(stats.EntryCount, Is.EqualTo(2));
        }

        [Test]
        public void SkillCollection_AcceptsSkillStats()
        {
            var stats = new StatCollection(Reg, allowSkillStats: true);

            stats.Add("damage_effectiveness", 150f, Source);
            stats.AddRange("skill_fire_damage", 9f, 14f, Source);
            stats.AddPer("damage_effectiveness", 1f, "base_cast_time", 1f, Source);

            Assert.That(stats.AllowsSkillStats, Is.True);
            Assert.That(stats.EntryCount, Is.EqualTo(2));
            Assert.That(stats.PerEntryCount, Is.EqualTo(1));
        }

        [Test]
        public void Character_RefusesSkillStatsInAStatSource()
        {
            GameData data = TestData.Load(new Dictionary<string, string>
            {
                ["stats"] = "{'stats': [" +
                    "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
                    "{'id': 'dexterity', 'kind': 'flat', 'stage': 'attributes'}," +
                    "{'id': 'intelligence', 'kind': 'flat', 'stage': 'attributes'}," +
                    "{'id': 'damage_effectiveness', 'kind': 'flat', 'stage': 'offence', 'skill': true}]}",
                ["character_classes"] = "{'classes': [{'id': 'witch'}]}",
            });
            var witch = new Character(data, "witch", 1);
            var grants = new[] { StatGrant.Plain(data.Stats.GetIndex("damage_effectiveness"), 100f) };

            Assert.Throws<ArgumentException>(() => witch.SetStatSource(new StatSource(StatSourceKind.Buff, 1), grants));
            Assert.That(witch.Version, Is.EqualTo(0));
        }
    }
}
