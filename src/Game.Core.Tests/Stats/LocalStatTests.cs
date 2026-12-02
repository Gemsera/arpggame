using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    /// <summary>The "local" flag and "global_target" on stats: reading, linking, and keeping local stats out of collections.</summary>
    public class LocalStatTests
    {
        private static readonly StatSource Item = new StatSource(StatSourceKind.Item, 1);

        private static string J(string s) => s.Replace('\'', '"');

        // A valid set: global stats, local stats with and without a global target, and a local increased stat.
        private const string Entries =
            "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
            "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
            "{'id': 'armour_inc', 'kind': 'increased', 'stage': 'defences', 'target': 'armour'}," +
            "{'id': 'damage', 'kind': 'range', 'stage': 'offence'}," +
            "{'id': 'local_armour', 'kind': 'flat', 'stage': 'defences', 'local': true, 'global_target': 'armour'}," +
            "{'id': 'local_armour_inc', 'kind': 'increased', 'stage': 'defences', 'target': 'local_armour', 'local': true}," +
            "{'id': 'local_damage', 'kind': 'range', 'stage': 'offence', 'local': true}";

        private static DataFile StatsFile(string extraEntry = null)
            => new DataFile("stats/core.json",
                J("{'stats': [" + Entries + (extraEntry == null ? "" : "," + extraEntry) + "]}"));

        private static StatRegistry Load(string extraEntry = null) => StatDataLoader.Load(new[] { StatsFile(extraEntry) });

        private static DataLoadException LoadFails(string extraEntry)
            => Assert.Throws<DataLoadException>(() => Load(extraEntry));

        // --- reading ---

        [Test]
        public void Reader_ReadsLocalAndGlobalTarget()
        {
            IReadOnlyList<StatRecord> records = StatJsonReader.Read(J(
                "{'stats': [" +
                "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'local_armour', 'kind': 'flat', 'stage': 'defences', 'local': true, 'global_target': 'armour'}," +
                "{'id': 'local_damage', 'kind': 'range', 'stage': 'offence', 'local': false}" +
                "]}"), "stats.json");

            Assert.That(records[0].IsLocal, Is.False);
            Assert.That(records[0].GlobalTarget, Is.Null);
            Assert.That(records[1].IsLocal, Is.True);
            Assert.That(records[1].GlobalTarget, Is.EqualTo("armour"));
            Assert.That(records[2].IsLocal, Is.False);
        }

        [TestCase("'local': 'yes'", "'local' must be true or false")]
        [TestCase("'local': 1", "'local' must be true or false")]
        [TestCase("'global_target': ['armour']", "'global_target' must be a string")]
        public void Reader_BadValues_Fail(string field, string expected)
        {
            var ex = Assert.Throws<DataLoadException>(() => StatJsonReader.Read(J(
                "{'stats': [{'id': 'x', 'kind': 'flat', 'stage': 'defences', " + field + "}]}"), "stats.json"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain(expected));
        }

        // --- linking ---

        [Test]
        public void Load_LinksLocalFlagAndGlobalTarget()
        {
            StatRegistry reg = Load();
            StatDefinition armour = reg[reg.GetIndex("armour")];
            StatDefinition local = reg[reg.GetIndex("local_armour")];
            StatDefinition localInc = reg[reg.GetIndex("local_armour_inc")];
            StatDefinition localDamage = reg[reg.GetIndex("local_damage")];

            Assert.That(armour.IsLocal, Is.False);
            Assert.That(armour.HasGlobalTarget, Is.False);
            Assert.That(armour.GlobalTargetIndex, Is.EqualTo(StatDefinition.NoTarget));

            Assert.That(local.IsLocal, Is.True);
            Assert.That(local.GlobalTargetIndex, Is.EqualTo(armour.Index));

            Assert.That(localInc.IsLocal, Is.True);
            Assert.That(localInc.TargetIndex, Is.EqualTo(local.Index));
            Assert.That(localInc.HasGlobalTarget, Is.False);

            // Weapon damage stays on the item: local, no global target.
            Assert.That(localDamage.IsLocal, Is.True);
            Assert.That(localDamage.HasGlobalTarget, Is.False);
        }

        [TestCase("{'id': 'x', 'kind': 'more', 'stage': 'defences', 'target': 'local_armour', 'local': true}")]
        [TestCase("{'id': 'x', 'kind': 'flag', 'stage': 'defences', 'local': true}")]
        public void LocalMoreOrFlag_Fails(string entry)
        {
            var ex = LoadFails(entry);

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("stat 'x'").And.Contain("local stats must be flat, range or increased"));
        }

        [Test]
        public void LocalWithRequires_Fails()
        {
            TagRegistry tags = TagDataLoader.Load(new[] { new DataFile("tags/core.json", J("{'tags': ['projectile']}")) });

            var ex = Assert.Throws<DataLoadException>(() => StatDataLoader.Load(new[]
            {
                StatsFile("{'id': 'x', 'kind': 'flat', 'stage': 'offence', 'local': true, 'requires': ['projectile']}"),
            }, tags));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("stat 'x'").And.Contain("local stats can't have requires"));
        }

        [Test]
        public void LocalIncreased_TargetingGlobalStat_Fails()
        {
            var ex = LoadFails("{'id': 'x', 'kind': 'increased', 'stage': 'defences', 'target': 'armour', 'local': true}");

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("target 'armour' is global"));
        }

        [Test]
        public void GlobalIncreased_TargetingLocalStat_Fails()
        {
            var ex = LoadFails("{'id': 'x', 'kind': 'increased', 'stage': 'defences', 'target': 'local_armour'}");

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("target 'local_armour' is local"));
        }

        [TestCase("{'id': 'x', 'kind': 'flat', 'stage': 'defences', 'global_target': 'armour'}",
                  "only local stats can have a global_target")]
        [TestCase("{'id': 'x', 'kind': 'increased', 'stage': 'defences', 'target': 'local_armour', 'local': true, 'global_target': 'armour_inc'}",
                  "only flat and range local stats can have a global_target")]
        [TestCase("{'id': 'x', 'kind': 'flat', 'stage': 'defences', 'local': true, 'global_target': 'nope'}",
                  "unknown global_target 'nope'")]
        [TestCase("{'id': 'x', 'kind': 'flat', 'stage': 'defences', 'local': true, 'global_target': 'local_armour'}",
                  "global_target 'local_armour' is local")]
        [TestCase("{'id': 'x', 'kind': 'flat', 'stage': 'offence', 'local': true, 'global_target': 'damage'}",
                  "global_target 'damage' must be a flat stat")]
        [TestCase("{'id': 'x', 'kind': 'range', 'stage': 'offence', 'local': true, 'global_target': 'armour'}",
                  "global_target 'armour' must be a range stat")]
        public void BadGlobalTarget_Fails(string entry, string expected)
        {
            var ex = LoadFails(entry);

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("stat 'x'").And.Contain(expected));
        }

        // --- decimals ---

        [Test]
        public void Decimals_DefaultToZero_AndAreRead()
        {
            StatRegistry reg = Load("{'id': 'local_speed', 'kind': 'flat', 'stage': 'offence', 'local': true, 'decimals': 2}");

            Assert.That(reg[reg.GetIndex("local_speed")].Decimals, Is.EqualTo(2));
            Assert.That(reg[reg.GetIndex("local_armour")].Decimals, Is.EqualTo(0));
            Assert.That(reg[reg.GetIndex("armour")].Decimals, Is.EqualTo(0));
        }

        [Test]
        public void Decimals_GlobalFlatAndRange_AreRead()
        {
            StatRegistry reg = StatDataLoader.Load(new[] { new DataFile("stats/core.json", J("{'stats': [" +
                "{'id': 'speed', 'kind': 'flat', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'fire', 'kind': 'range', 'stage': 'offence', 'decimals': 1}," +
                "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}" +
                "]}")) });

            Assert.That(reg[reg.GetIndex("speed")].Decimals, Is.EqualTo(2));
            Assert.That(reg[reg.GetIndex("fire")].Decimals, Is.EqualTo(1));
            Assert.That(reg[reg.GetIndex("life")].Decimals, Is.EqualTo(0));
        }

        [TestCase("{'id': 'x', 'kind': 'increased', 'stage': 'defences', 'target': 'local_armour', 'local': true, 'decimals': 2}",
                  "only flat and range stats can have decimals")]
        [TestCase("{'id': 'x', 'kind': 'increased', 'stage': 'defences', 'target': 'armour', 'decimals': 2}",
                  "only flat and range stats can have decimals")]
        [TestCase("{'id': 'x', 'kind': 'more', 'stage': 'defences', 'target': 'armour', 'decimals': 2}",
                  "only flat and range stats can have decimals")]
        [TestCase("{'id': 'x', 'kind': 'flag', 'stage': 'defences', 'decimals': 2}",
                  "only flat and range stats can have decimals")]
        [TestCase("{'id': 'x', 'kind': 'flat', 'stage': 'defences', 'decimals': 5}",
                  "decimals must be 0 to 4")]
        [TestCase("{'id': 'x', 'kind': 'flat', 'stage': 'defences', 'local': true, 'decimals': 5}",
                  "decimals must be 0 to 4")]
        [TestCase("{'id': 'x', 'kind': 'flat', 'stage': 'defences', 'local': true, 'decimals': -1}",
                  "decimals must be 0 to 4")]
        [TestCase("{'id': 'x', 'kind': 'flat', 'stage': 'defences', 'local': true, 'decimals': 1.5}",
                  "'decimals' must be a whole number")]
        public void BadDecimals_Fail(string entry, string expected)
        {
            var ex = LoadFails(entry);

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain(expected));
        }

        // A global speed stat with the given decimals and a local one with 2 that targets it.
        private static StatRegistry LoadSpeedPair(string globalDecimals)
            => Load("{'id': 'speed', 'kind': 'flat', 'stage': 'offence'" + globalDecimals + "}," +
                    "{'id': 'local_speed', 'kind': 'flat', 'stage': 'offence', 'local': true, 'decimals': 2, 'global_target': 'speed'}");

        [TestCase(", 'decimals': 2")]
        [TestCase(", 'decimals': 3")]
        public void GlobalTarget_WithAtLeastTheLocalDecimals_Loads(string globalDecimals)
        {
            StatRegistry reg = LoadSpeedPair(globalDecimals);

            Assert.That(reg[reg.GetIndex("local_speed")].GlobalTargetIndex, Is.EqualTo(reg.GetIndex("speed")));
        }

        [TestCase("", 0)]
        [TestCase(", 'decimals': 1", 1)]
        public void GlobalTarget_WithFewerDecimals_Fails(string globalDecimals, int kept)
        {
            var ex = Assert.Throws<DataLoadException>(() => LoadSpeedPair(globalDecimals));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("stat 'local_speed'")
                .And.Contain($"global_target 'speed' keeps {kept} decimals, fewer than the 2"));
        }

        [Test]
        public void GlobalTarget_WithFewerDecimals_ReportedForRanges()
        {
            var ex = LoadFails("{'id': 'local_fire', 'kind': 'range', 'stage': 'offence', 'local': true, " +
                               "'decimals': 1, 'global_target': 'damage'}");

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("global_target 'damage' keeps 0 decimals, fewer than the 1"));
        }

        [Test]
        public void GlobalTarget_WithBadDecimals_ReportsOnlyTheBadDecimals()
        {
            var ex = Assert.Throws<DataLoadException>(() => LoadSpeedPair(", 'decimals': 9"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("stat 'speed'").And.Contain("decimals must be 0 to 4"));
        }

        // --- collections ---

        [Test]
        public void Collection_Add_LocalStat_Throws()
        {
            var stats = new StatCollection(Load());

            var ex = Assert.Throws<ArgumentException>(() => stats.Add("local_armour", 10f, Item));
            Assert.That(ex.Message, Does.Contain("'local_armour' is local"));
            Assert.That(stats.EntryCount, Is.EqualTo(0));
        }

        [Test]
        public void Collection_AddRange_LocalStat_Throws()
        {
            var stats = new StatCollection(Load());

            var ex = Assert.Throws<ArgumentException>(() => stats.AddRange("local_damage", 1f, 3f, Item));
            Assert.That(ex.Message, Does.Contain("'local_damage' is local"));
        }

        [Test]
        public void Collection_AddPer_LocalTargetOrPerStat_Throws()
        {
            var stats = new StatCollection(Load());

            var target = Assert.Throws<ArgumentException>(() => stats.AddPer("local_armour", 1f, "strength", 10f, Item));
            Assert.That(target.Message, Does.Contain("'local_armour' is local"));

            var per = Assert.Throws<ArgumentException>(() => stats.AddPer("armour", 1f, "local_armour", 10f, Item));
            Assert.That(per.Message, Does.Contain("'local_armour' is local"));
            Assert.That(stats.PerEntryCount, Is.EqualTo(0));
        }

        [Test]
        public void Collection_GlobalTargetOfLocalStat_StillWorks()
        {
            StatRegistry reg = Load();
            var stats = new StatCollection(reg);

            stats.Add("armour", 25f, Item);

            Assert.That(stats.Sum(reg.GetIndex("armour")), Is.EqualTo(25f));
        }

        // --- grants files (character grants) ---

        private static List<string> ReadGrantErrors(string grantsJson)
        {
            var errors = new List<string>();
            StatGrantReader.ReadFile(J("{'grants': [" + grantsJson + "]}"), "base.json", Load(), errors);
            return errors;
        }

        [Test]
        public void GrantsFile_LocalStat_Fails()
        {
            List<string> errors = ReadGrantErrors("{'stat': 'local_armour', 'value': 5}");

            Assert.That(errors, Has.Count.EqualTo(1));
            Assert.That(errors[0], Does.Contain("'local_armour' is a local stat"));
        }

        [Test]
        public void GrantsFile_PerLocalStat_Fails()
        {
            List<string> errors = ReadGrantErrors("{'stat': 'armour', 'value': 1, 'per': {'stat': 'local_armour', 'amount': 10}}");

            Assert.That(errors, Has.Some.Contains("per grants can't use local stats"));
        }
    }
}