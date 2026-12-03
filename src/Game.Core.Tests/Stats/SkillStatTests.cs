using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    /// <summary>
    /// The "skill" flag on stats: reading it, the builder's rules, and every loader outside skill data refusing
    /// skill stats (item bases, mods, the character base, class grants).
    /// </summary>
    public class SkillStatTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private const string StatsJson =
            "{'stats': [" +
            "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
            "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}," +
            "{'id': 'damage_effectiveness', 'kind': 'flat', 'stage': 'offence', 'skill': true}," +
            "{'id': 'base_cast_time', 'kind': 'flat', 'stage': 'attributes', 'decimals': 2, 'skill': true}," +
            "{'id': 'skill_fire_damage', 'kind': 'range', 'stage': 'offence', 'decimals': 2, 'skill': true}," +
            "{'id': 'accuracy', 'kind': 'flat', 'stage': 'offence'}" +
            "]}";

        private static StatRegistry LoadStats(string extraEntry)
            => StatDataLoader.Load(new[] { new DataFile("stats/core.json",
                J("{'stats': [{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
                  "{'id': 'damage_effectiveness', 'kind': 'flat', 'stage': 'offence', 'skill': true}," + extraEntry + "]}")) });

        // --- reading and building ---

        [Test]
        public void Flag_IsRead_AndDefaultsToFalse()
        {
            StatRegistry reg = StatDataLoader.Load(new[] { new DataFile("stats/core.json", J(StatsJson)) });

            Assert.That(reg[reg.GetIndex("damage_effectiveness")].IsSkillStat, Is.True);
            Assert.That(reg[reg.GetIndex("skill_fire_damage")].IsSkillStat, Is.True);
            Assert.That(reg[reg.GetIndex("life")].IsSkillStat, Is.False);
        }

        [TestCase("'skill': 'yes'")]
        [TestCase("'skill': 1")]
        public void BadFlagValue_Fails(string field)
        {
            var ex = Assert.Throws<DataLoadException>(() => StatJsonReader.Read(J(
                "{'stats': [{'id': 'x', 'kind': 'flat', 'stage': 'offence', " + field + "}]}"), "stats.json"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("stats.json:").And.Contain("'skill' must be true or false"));
        }

        [Test]
        public void LocalSkillStat_Fails()
        {
            var ex = Assert.Throws<DataLoadException>(() => LoadStats(
                "{'id': 'local_x', 'kind': 'flat', 'stage': 'offence', 'local': true, 'skill': true}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("stat 'local_x': a stat can't be both local and a skill stat"));
        }

        [Test]
        public void LocalStat_CantHaveASkillStatAsGlobalTarget()
        {
            var ex = Assert.Throws<DataLoadException>(() => LoadStats(
                "{'id': 'local_eff', 'kind': 'flat', 'stage': 'offence', 'local': true, 'global_target': 'damage_effectiveness'}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("stat 'local_eff': global_target 'damage_effectiveness' is a skill stat"));
        }

        // --- refused outside skill data ---

        private static Dictionary<string, string> Folders() => new Dictionary<string, string>
        {
            ["stats"] = StatsJson,
            ["item_tags"] = "{'tags': ['ring']}",
            ["item_classes"] = "{'classes': [{'id': 'ring', 'size': [1, 1]}]}",
            ["item_bases"] = "{'bases': [{'id': 'ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1}]}",
        };

        private static DataLoadException LoadFails(Dictionary<string, string> folders)
            => Assert.Throws<DataLoadException>(() => TestData.Load(folders));

        [Test]
        public void SameDataWithoutSkillStats_Loads()
        {
            Dictionary<string, string> folders = Folders();
            folders["characters"] = "{'grants': [{'stat': 'life', 'value': 10}]}";

            Assert.DoesNotThrow(() => TestData.Load(folders));
        }

        [Test]
        public void CharacterBase_RefusesSkillStats()
        {
            Dictionary<string, string> folders = Folders();
            folders["characters"] = "{'grants': [{'stat': 'damage_effectiveness', 'value': 150}]}";

            var ex = LoadFails(folders);

            Assert.That(ex.Message, Does.StartWith("Character data"));
            Assert.That(ex.Errors[0], Does.Contain("'damage_effectiveness' is a skill stat; only skill data can grant it"));
        }

        [Test]
        public void CharacterBase_RefusesSkillStatsAsPerStats()
        {
            Dictionary<string, string> folders = Folders();
            folders["characters"] = "{'grants': [{'stat': 'accuracy', 'value': 1, 'per': {'stat': 'base_cast_time', 'amount': 1}}]}";

            var ex = LoadFails(folders);

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("per stat 'base_cast_time' is a skill stat; only skill data can use it"));
        }

        [Test]
        public void ClassGrants_RefuseSkillStats()
        {
            Dictionary<string, string> folders = Folders();
            folders["character_classes"] = "{'classes': [{'id': 'witch', 'grants': [{'stat': 'skill_fire_damage', 'min': 1, 'max': 2}]}]}";

            var ex = LoadFails(folders);

            Assert.That(ex.Message, Does.StartWith("Character class data"));
            Assert.That(ex.Errors[0], Does.Contain("'skill_fire_damage' is a skill stat; only skill data can grant it"));
        }

        [Test]
        public void ItemImplicits_RefuseSkillStats()
        {
            Dictionary<string, string> folders = Folders();
            folders["item_bases"] = "{'bases': [{'id': 'ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1," +
                                    " 'implicits': [{'stat': 'damage_effectiveness', 'value': 10}]}]}";

            var ex = LoadFails(folders);

            Assert.That(ex.Message, Does.StartWith("Item base data"));
            Assert.That(ex.Errors[0], Does.Contain("'damage_effectiveness' is a skill stat; only skill data can grant it"));
        }

        [Test]
        public void Mods_RefuseSkillStats()
        {
            Dictionary<string, string> folders = Folders();
            folders["mods"] = "{'mods': [{'id': 'eff', 'sources': ['forge'], 'spawn': [{'tag': 'ring', 'weight': 1000}]," +
                              " 'tiers': [{'level': 1, 'grants': [{'stat': 'damage_effectiveness', 'roll': [10, 20]}]}]}]}";

            var ex = LoadFails(folders);

            Assert.That(ex.Message, Does.StartWith("Mod data"));
            Assert.That(ex.Errors[0], Does.Contain("'damage_effectiveness' is a skill stat; only skill data can grant it"));
        }

        [Test]
        public void RepoData_TheSkillStatsAreFlagged()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            foreach (string id in new[] { "skill_physical_damage", "skill_fire_damage", "damage_effectiveness", "base_cast_time", "base_critical_chance" })
                Assert.That(data.Stats[data.Stats.GetIndex(id)].IsSkillStat, Is.True, id);
            Assert.That(data.Stats[data.Stats.GetIndex("fire_damage")].IsSkillStat, Is.False);
        }
    }
}
