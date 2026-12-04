using System;
using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Loot;
using Game.Core.Monsters;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Monsters
{
    /// <summary>aggro_radius in monster data, and movement speed as a stat for characters and monsters.</summary>
    public class MovementAndAggroTests
    {
        private static readonly StatSource Buff = new StatSource(StatSourceKind.Buff, 1);

        private static Dictionary<string, string> Folders(string monsters) => new Dictionary<string, string>
        {
            ["tags"] = "{'tags': ['spell', 'projectile']}",
            ["stats"] = "{'stats': [" +
                "{'id': 'maximum_life', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'movement_speed', 'kind': 'flat', 'stage': 'defences', 'decimals': 2}," +
                "{'id': 'movement_speed_increased_percent', 'kind': 'increased', 'stage': 'defences', 'target': 'movement_speed'}," +
                "{'id': 'base_cast_time', 'kind': 'flat', 'stage': 'offence', 'decimals': 2, 'skill': true}]}",
            ["skills"] = TestSkills.File(TestSkills.Spell("bolt", stats: "{'stat': 'base_cast_time', 'value': 1}")),
            ["monster_levels"] = "{'columns': ['life', 'damage'], 'levels': [{'level': 1, 'life': 1, 'damage': 1}]}",
            ["monsters"] = "{'monsters': [" + monsters + "]}",
        };

        private static GameData Load(string monsters) => TestData.Load(Folders(monsters));

        // --- aggro radius ---

        [Test]
        public void AggroRadius_Loads()
        {
            GameData data = Load("{'id': 'imp', 'aggro_radius': 12.5, 'skills': [{'skill': 'bolt', 'level': 1}]}");

            MonsterDefinition imp = data.Monsters[0];
            Assert.That(imp.AggroRadius, Is.EqualTo(12.5));
            Assert.That(imp.Aggroes, Is.True);
        }

        [Test]
        public void NoAggroRadius_NeverNoticesAnyone()
        {
            MonsterDefinition dummy = Load("{'id': 'dummy'}").Monsters[0];

            Assert.That(dummy.AggroRadius, Is.EqualTo(0.0));
            Assert.That(dummy.Aggroes, Is.False);
        }

        [TestCase("0")]
        [TestCase("-3")]
        [TestCase("'10'")]
        [TestCase("[10]")]
        public void BadAggroRadius_IsReported(string value)
        {
            var e = Assert.Throws<DataLoadException>(() => Load("{'id': 'imp', 'aggro_radius': " + value + "}"));

            Assert.That(e!.Message, Does.StartWith("Monster data"));
            Assert.That(e.Errors, Has.Count.EqualTo(1));
            Assert.That(e.Errors[0], Does.Contain("monster 'imp': 'aggro_radius' must be a finite number greater than 0"));
        }

        // --- movement speed ---

        [Test]
        public void MonsterMovementSpeed_IsAStat_FromItsGrants()
        {
            GameData data = Load("{'id': 'imp', 'stats': [{'stat': 'movement_speed', 'value': 3}]}");
            var imp = new Monster(data, "imp", 1, MonsterRarity.Normal);
            var indices = CombatStatIndices.Create(data.Stats);

            Assert.That(CombatStatIndices.Read(imp.Stats, indices.MovementSpeed), Is.EqualTo(3.0));
        }

        [Test]
        public void MovementSpeedIncreased_AppliesToMonsters_LikeAnyStat()
        {
            GameData data = Load("{'id': 'imp', 'stats': [{'stat': 'movement_speed', 'value': 3}]}");
            var imp = new Monster(data, "imp", 1, MonsterRarity.Normal);

            imp.SetStatSource(Buff, new[] { StatGrant.Plain(data.Stats.GetIndex("movement_speed_increased_percent"), -50f) }); // a slow

            Assert.That(imp.Stats.Get("movement_speed"), Is.EqualTo(1.5));
        }

        [Test]
        public void CombatStatIndices_FindMovementSpeed_OrMinusOne()
        {
            var with = CombatStatIndices.Create(Load("{'id': 'imp'}").Stats);
            var without = CombatStatIndices.Create(TestData.Load(new Dictionary<string, string>()).Stats);

            Assert.That(with.MovementSpeed, Is.GreaterThanOrEqualTo(0));
            Assert.That(without.MovementSpeed, Is.EqualTo(-1));
            Assert.That(CombatStatIndices.MovementSpeedStat, Is.EqualTo("movement_speed"));
        }

        // --- shipped data ---

        [Test]
        public void RepoData_TheCharacterMoves_AndIncreasedSpeedApplies()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());
            var witch = new Character(data, "witch", 1);
            double speed = witch.Stats.Get("movement_speed");

            witch.SetStatSource(Buff, new[] { StatGrant.Plain(data.Stats.GetIndex("movement_speed_increased_percent"), 25f) });

            Assert.That(speed, Is.GreaterThan(0.0));
            Assert.That(witch.Stats.Get("movement_speed"), Is.EqualTo(Math.Floor(speed * 1.25 * 100 + 1e-9) / 100).Within(1e-9));
        }

        [Test]
        public void RepoData_EveryMonster_MovesAndNotices_AndCanReachWithItsSkills()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            foreach (MonsterDefinition def in data.Monsters.All)
            {
                var m = new Monster(data, def.Id, 1, MonsterRarity.Normal);
                Assert.That(m.Stats.Get("movement_speed"), Is.GreaterThan(0.0), def.Id);
                Assert.That(def.Aggroes, Is.True, def.Id);
                foreach (MonsterSkill skill in def.Skills)
                    Assert.That(skill.Skill.Shape.Reach, Is.GreaterThan(0.0), $"{def.Id}: {skill.Skill.Id}");
            }
        }
    }
}
