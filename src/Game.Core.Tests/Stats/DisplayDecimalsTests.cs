using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    /// <summary>"display_decimals": how many decimals displays show, separate from how many a stat keeps.</summary>
    public class DisplayDecimalsTests
    {
        private static readonly StatSource Base = new StatSource(StatSourceKind.Base, 0);

        private static string J(string s) => s.Replace('\'', '"');

        private static StatRegistry Load(string entries)
            => StatDataLoader.Load(new[] { new DataFile("stats/core.json", J("{'stats': [" + entries + "]}")) });

        private static DataLoadException LoadFails(string entries)
            => Assert.Throws<DataLoadException>(() => Load(entries));

        private const string Stats =
            "{'id': 'damage', 'kind': 'range', 'stage': 'offence', 'decimals': 2, 'display_decimals': 0}," +
            "{'id': 'speed', 'kind': 'flat', 'stage': 'offence', 'decimals': 2}," +
            "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}," +
            "{'id': 'damage_inc', 'kind': 'increased', 'stage': 'offence', 'target': 'damage'}";

        [Test]
        public void DefaultsToTheStatsDecimals()
        {
            StatRegistry reg = Load(Stats);

            Assert.That(reg[reg.GetIndex("speed")].DisplayDecimals, Is.EqualTo(2));
            Assert.That(reg[reg.GetIndex("life")].DisplayDecimals, Is.EqualTo(0));
            Assert.That(reg[reg.GetIndex("damage_inc")].DisplayDecimals, Is.EqualTo(0));
        }

        [Test]
        public void IsRead_AndLeavesDecimalsAlone()
        {
            StatRegistry reg = Load(Stats);
            StatDefinition damage = reg[reg.GetIndex("damage")];

            Assert.That(damage.DisplayDecimals, Is.EqualTo(0));
            Assert.That(damage.Decimals, Is.EqualTo(2));
        }

        [Test]
        public void StatText_ShowsDisplayDecimals_WhileValuesKeepTheirs()
        {
            StatRegistry reg = Load(Stats);
            var s = new StatCollection(reg);
            s.AddRange("damage", 10.25f, 20.75f, Base);
            s.Add("damage_inc", 10f, Base); // 11.275-22.825 → kept as 11.27-22.82
            CompiledStats c = new StatCompiler(reg).Compile(s);
            int damage = reg.GetIndex("damage");

            Assert.That(c.Min(damage), Is.EqualTo(11.27).Within(1e-9));
            Assert.That(c.Max(damage), Is.EqualTo(22.82).Within(1e-9));
            Assert.That(StatText.Value(c, damage), Is.EqualTo("11–22")); // fewer display decimals: rounded down
        }

        [Test]
        public void StatText_DefaultDisplay_IsUnchanged()
        {
            StatRegistry reg = Load(Stats);
            var s = new StatCollection(reg);
            s.Add("speed", 1.5f, Base);

            Assert.That(StatText.Value(new StatCompiler(reg).Compile(s), reg.GetIndex("speed")), Is.EqualTo("1.50"));
        }

        [Test]
        public void Grants_UseDisplayDecimals()
        {
            StatRegistry reg = Load(Stats);

            Assert.That(StatText.Grant(reg, StatGrant.Range(reg.GetIndex("damage"), 1f, 3.5f)), Is.EqualTo("damage: 1–3"));
        }

        // --- rounding for display ---

        private const string RoundingStats =
            "{'id': 'damage', 'kind': 'range', 'stage': 'offence', 'decimals': 2, 'display_decimals': 0}," +
            "{'id': 'speed', 'kind': 'flat', 'stage': 'offence', 'decimals': 2}," +
            "{'id': 'chance', 'kind': 'flat', 'stage': 'offence', 'decimals': 2, 'display_decimals': 1}";

        [TestCase(11.99, "11")]
        [TestCase(11.5, "11")]
        [TestCase(11.0, "11")]
        [TestCase(-0.5, "-1")]
        public void FewerDisplayDecimals_RoundDown(double value, string expected)
        {
            StatRegistry reg = Load(RoundingStats);

            Assert.That(StatText.Amount(reg[reg.GetIndex("damage")], value), Is.EqualTo(expected));
        }

        [TestCase(1.649, "1.6")]
        [TestCase(1.65, "1.6")]
        [TestCase(1.7, "1.7")]
        public void FewerDisplayDecimals_RoundDown_ToTheShownDecimals(double value, string expected)
        {
            StatRegistry reg = Load(RoundingStats);

            Assert.That(StatText.Amount(reg[reg.GetIndex("chance")], value), Is.EqualTo(expected));
        }

        [Test]
        public void FewerDisplayDecimals_StoredFloats_DontLoseAStep()
        {
            // 0.7f is 0.69999999 as a float; read with Widen it shows 0.7, not 0.6.
            StatRegistry reg = Load(RoundingStats);

            Assert.That(StatText.Grant(reg, StatGrant.Plain(reg.GetIndex("chance"), 0.7f)), Is.EqualTo("chance: 0.7"));
            Assert.That(StatText.Grant(reg, StatGrant.Range(reg.GetIndex("damage"), 3f, 7f)), Is.EqualTo("damage: 3–7"));
        }

        [TestCase(1.5, "1.50")]
        [TestCase(1.65, "1.65")]
        [TestCase(1.6499999761581421, "1.65")] // 1.65f stored as a float: same decimals, so rounded to nearest
        public void SameDisplayDecimals_RoundToNearest(double value, string expected)
        {
            StatRegistry reg = Load(RoundingStats);

            Assert.That(StatText.Amount(reg[reg.GetIndex("speed")], value), Is.EqualTo(expected));
        }

        [Test]
        public void Amount_NullDefinition_Throws()
        {
            Assert.Throws<System.ArgumentNullException>(() => StatText.Amount(null!, 1.0));
        }

        [TestCase("{'id': 'x', 'kind': 'flat', 'stage': 'offence', 'decimals': 1, 'display_decimals': 2}",
                  "stat 'x': display_decimals must be 0 to 1 (the stat's decimals)")]
        [TestCase("{'id': 'x', 'kind': 'flat', 'stage': 'offence', 'display_decimals': 1}",
                  "stat 'x': display_decimals must be 0 to 0 (the stat's decimals)")]
        [TestCase("{'id': 'x', 'kind': 'flat', 'stage': 'offence', 'decimals': 2, 'display_decimals': -1}",
                  "stat 'x': display_decimals must be 0 to 2 (the stat's decimals)")]
        [TestCase("{'id': 'x', 'kind': 'increased', 'stage': 'defences', 'target': 'life', 'display_decimals': 0}",
                  "stat 'x': only flat and range stats can have display_decimals")]
        [TestCase("{'id': 'x', 'kind': 'flat', 'stage': 'offence', 'decimals': 2, 'display_decimals': 1.5}",
                  "'display_decimals' must be a whole number")]
        public void BadDisplayDecimals_Fail(string entry, string expected)
        {
            var ex = LoadFails("{'id': 'life', 'kind': 'flat', 'stage': 'defences'}," + entry);

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain(expected));
        }

        [Test]
        public void RepoData_DamageShowsWholeNumbers_ButKeepsTwoDecimals()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            foreach (string id in new[] { "physical_damage", "fire_damage", "cold_damage", "lightning_damage" })
            {
                StatDefinition def = data.Stats[data.Stats.GetIndex(id)];
                Assert.That(def.Decimals, Is.EqualTo(2), id);
                Assert.That(def.DisplayDecimals, Is.EqualTo(0), id);
            }
        }
    }
}
