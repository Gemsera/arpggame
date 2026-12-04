using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    /// <summary>The optional "description" on stats: read, kept on the definition, ignored by the game.</summary>
    public class StatDescriptionTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private static StatRegistry Load(string stats)
            => StatDataLoader.Load(new[] { new DataFile("stats/core.json", J("{'stats': [" + stats + "]}")) });

        [Test]
        public void Description_IsKeptOnTheDefinition()
        {
            StatRegistry reg = Load("{'id': 'plate_regrow_seconds', 'kind': 'flat', 'stage': 'defences', 'decimals': 2," +
                                    " 'description': '0 means plates never regrow.'}");

            Assert.That(reg[reg.GetIndex("plate_regrow_seconds")].Description, Is.EqualTo("0 means plates never regrow."));
        }

        [Test]
        public void NoDescription_IsNull()
        {
            StatRegistry reg = Load("{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}");

            Assert.That(reg[0].Description, Is.Null);
        }

        [Test]
        public void Description_WorksOnEveryKind()
        {
            StatRegistry reg = Load(
                "{'id': 'armour', 'kind': 'flat', 'stage': 'defences', 'description': 'a'}," +
                "{'id': 'armour_increased_percent', 'kind': 'increased', 'stage': 'defences', 'target': 'armour', 'description': 'b'}," +
                "{'id': 'damage', 'kind': 'range', 'stage': 'offence', 'description': 'c'}," +
                "{'id': 'projectiles_fork', 'kind': 'flag', 'stage': 'offence', 'description': 'd'}," +
                "{'id': 'local_armour', 'kind': 'flat', 'stage': 'defences', 'local': true, 'description': 'e'}");

            Assert.That(reg[reg.GetIndex("armour_increased_percent")].Description, Is.EqualTo("b"));
            Assert.That(reg[reg.GetIndex("projectiles_fork")].Description, Is.EqualTo("d"));
            Assert.That(reg[reg.GetIndex("local_armour")].Description, Is.EqualTo("e"));
        }

        [TestCase("''", "'description' must not be empty")]
        [TestCase("'   '", "'description' must not be empty")]
        [TestCase("5", "'description' must be a string")]
        [TestCase("['a']", "'description' must be a string")]
        public void BadDescription_IsReported(string value, string expected)
        {
            var e = Assert.Throws<DataLoadException>(() =>
                Load("{'id': 'armour', 'kind': 'flat', 'stage': 'defences', 'description': " + value + "}"));

            Assert.That(e!.Errors, Has.Some.Contains(expected), string.Join("\n", e.Errors));
        }

        [Test]
        public void Description_DoesntChangeTheCompiledValue()
        {
            StatRegistry with = Load("{'id': 'armour', 'kind': 'flat', 'stage': 'defences', 'description': 'x'}");
            StatRegistry without = Load("{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}");
            var source = new StatSource(StatSourceKind.Base, 0);
            var a = new StatCollection(with);
            var b = new StatCollection(without);
            a.Add(0, 12.5f, source);
            b.Add(0, 12.5f, source);

            Assert.That(new StatCompiler(with).Compile(a).Get("armour"), Is.EqualTo(new StatCompiler(without).Compile(b).Get("armour")));
        }

        [Test]
        public void RepoData_PlateRegrowSeconds_SaysWhatZeroMeans()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            string description = data.Stats[data.Stats.GetIndex("plate_regrow_seconds")].Description;

            Assert.That(description, Does.Contain("0 means plates never regrow"));
        }
    }
}
