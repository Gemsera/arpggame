using System;
using System.Collections.Generic;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    public class StatGrantTests
    {
        private const float Tol = 1e-4f;

        private static readonly StatSource Base = new StatSource(StatSourceKind.Base, 0);

        private static string J(string s) => s.Replace('\'', '"');

        private StatRegistry _reg;

        [SetUp]
        public void SetUp()
        {
            var b = new StatRegistryBuilder();
            b.Add(new StatRecord("strength", "flat", "attributes", null, "test"));
            b.Add(new StatRecord("strength_inc", "increased", "attributes", "strength", "test"));
            b.Add(new StatRecord("life", "flat", "defences", null, "test"));
            b.Add(new StatRecord("life_inc", "increased", "defences", "life", "test"));
            b.Add(new StatRecord("fire", "range", "offence", null, "test"));
            b.Add(new StatRecord("fork", "flag", "offence", null, "test"));
            _reg = b.Build();
        }

        private int I(string id) => _reg.GetIndex(id);

        /// <summary>Reads one file holding the given grants; returns grants and errors.</summary>
        private List<StatGrant> Read(string grantsJson, out List<string> errors)
        {
            errors = new List<string>();
            return StatGrantReader.ReadFile(J("{'grants': [" + grantsJson + "]}"), "base.json", _reg, errors);
        }

        private StatGrant ReadOne(string grantJson)
        {
            List<StatGrant> grants = Read(grantJson, out List<string> errors);
            Assert.That(errors, Is.Empty);
            Assert.That(grants, Has.Count.EqualTo(1));
            return grants[0];
        }

        private string ReadFails(string grantJson)
        {
            List<StatGrant> grants = Read(grantJson, out List<string> errors);
            Assert.That(grants, Is.Empty);
            Assert.That(errors, Is.Not.Empty);
            return errors[0];
        }

        // --- reading ---

        [Test]
        public void Plain()
        {
            StatGrant g = ReadOne("{'stat': 'life', 'value': 50}");

            Assert.That(g.Kind, Is.EqualTo(StatGrantKind.Value));
            Assert.That(g.StatIndex, Is.EqualTo(I("life")));
            Assert.That(g.Value, Is.EqualTo(50f));
            Assert.That(g.PerStatIndex, Is.EqualTo(StatGrant.NoPerStat));
        }

        [Test]
        public void Plain_DecimalAndNegative()
        {
            Assert.That(ReadOne("{'stat': 'life_inc', 'value': -2.5}").Value, Is.EqualTo(-2.5f));
        }

        [Test]
        public void Range()
        {
            StatGrant g = ReadOne("{'stat': 'fire', 'min': 2, 'max': 5}");

            Assert.That(g.Kind, Is.EqualTo(StatGrantKind.Range));
            Assert.That(g.Value, Is.EqualTo(2f));
            Assert.That(g.Max, Is.EqualTo(5f));
        }

        [Test]
        public void Per()
        {
            StatGrant g = ReadOne("{'stat': 'life', 'value': 1, 'per': {'stat': 'strength', 'amount': 2}}");

            Assert.That(g.Kind, Is.EqualTo(StatGrantKind.Per));
            Assert.That(g.StatIndex, Is.EqualTo(I("life")));
            Assert.That(g.PerStatIndex, Is.EqualTo(I("strength")));
            Assert.That(g.PerAmount, Is.EqualTo(2f));
        }

        [Test]
        public void NullPer_IsPlain()
        {
            Assert.That(ReadOne("{'stat': 'life', 'value': 5, 'per': null}").Kind, Is.EqualTo(StatGrantKind.Value));
        }

        [Test]
        public void BadGrant_DoesNotDropGoodOnes()
        {
            List<StatGrant> grants = Read("{'stat': 'life', 'value': 1}, {'stat': 'nope', 'value': 1}, {'stat': 'fork', 'value': 1}",
                                          out List<string> errors);

            Assert.That(grants, Has.Count.EqualTo(2));
            Assert.That(errors, Has.Count.EqualTo(1));
        }

        [Test]
        public void Error_IncludesLine()
        {
            var errors = new List<string>();
            StatGrantReader.ReadFile(J("{'grants': [\n{'stat': 'life', 'value': 1},\n{'stat': 'nope', 'value': 1}]}"),
                                     "base.json", _reg, errors);

            Assert.That(errors[0], Does.StartWith("base.json:3").And.Contain("unknown stat 'nope'"));
        }

        [TestCase("{'value': 1}", "missing 'stat'")]
        [TestCase("{'stat': 1, 'value': 1}", "'stat' must be a string")]
        [TestCase("{'stat': 'nope', 'value': 1}", "unknown stat 'nope'")]
        [TestCase("{'stat': 'life'}", "missing 'value'")]
        [TestCase("{'stat': 'life', 'value': '5'}", "'value' must be a number")]
        [TestCase("{'stat': 'life', 'value': 1, 'valu': 2}", "unknown property 'valu'")]
        [TestCase("{'stat': 'life', 'min': 1, 'max': 2}", "isn't a range")]
        [TestCase("{'stat': 'fire', 'value': 3}", "is a range")]
        [TestCase("{'stat': 'fire', 'min': 3}", "needs both 'min' and 'max'")]
        [TestCase("{'stat': 'fire', 'min': 5, 'max': 2}", "greater than max")]
        [TestCase("{'stat': 'fire', 'min': 1, 'max': 2, 'per': {'stat': 'strength', 'amount': 1}}", "is a range")]
        [TestCase("'life'", "each grant must be an object")]
        public void BadGrant_Fails(string grant, string expected)
        {
            Assert.That(ReadFails(grant), Does.Contain(expected));
        }

        [TestCase("{'stat': 'life', 'value': 1, 'per': 2}", "'per' must be an object")]
        [TestCase("{'stat': 'life', 'value': 1, 'per': {'amount': 2}}", "missing 'stat'")]
        [TestCase("{'stat': 'life', 'value': 1, 'per': {'stat': 'nope', 'amount': 2}}", "unknown stat 'nope'")]
        [TestCase("{'stat': 'life', 'value': 1, 'per': {'stat': 'strength'}}", "missing 'amount'")]
        [TestCase("{'stat': 'life', 'value': 1, 'per': {'stat': 'strength', 'amount': 0}}", "greater than 0")]
        [TestCase("{'stat': 'life', 'value': 1, 'per': {'stat': 'strength', 'amount': -1}}", "greater than 0")]
        [TestCase("{'stat': 'life', 'value': 1, 'per': {'stat': 'strength', 'amount': 1, 'x': 1}}", "unknown property 'x'")]
        [TestCase("{'stat': 'fork', 'value': 1, 'per': {'stat': 'strength', 'amount': 1}}", "can't add to 'fork'")]
        [TestCase("{'stat': 'life', 'value': 1, 'per': {'stat': 'strength_inc', 'amount': 1}}", "must be a flat stat")]
        [TestCase("{'stat': 'life_inc', 'value': 1, 'per': {'stat': 'life', 'amount': 1}}", "must be in a stage before")]
        [TestCase("{'stat': 'strength', 'value': 1, 'per': {'stat': 'life', 'amount': 1}}", "must be in a stage before")]
        public void BadPer_Fails(string grant, string expected)
        {
            Assert.That(ReadFails(grant), Does.Contain(expected));
        }

        [TestCase("[]", "root must be an object")]
        [TestCase("{}", "'grants' must be an array")]
        [TestCase("{'grants': [], 'extra': 1}", "unknown property 'extra'")]
        [TestCase("{'grants': [", "invalid JSON")]
        public void BadFile_Fails(string json, string expected)
        {
            var errors = new List<string>();
            List<StatGrant> grants = StatGrantReader.ReadFile(J(json), "base.json", _reg, errors);

            Assert.That(grants, Is.Empty);
            Assert.That(errors[0], Does.StartWith("base.json").And.Contain(expected));
        }

        [Test]
        public void Nulls_Throw()
        {
            var errors = new List<string>();
            Assert.Throws<ArgumentNullException>(() => StatGrantReader.ReadFile(null, "a", _reg, errors));
            Assert.Throws<ArgumentNullException>(() => StatGrantReader.ReadFile("{}", "a", null, errors));
            Assert.Throws<ArgumentNullException>(() => StatGrantReader.ReadFile("{}", "a", _reg, null));
        }

        // --- applying ---

        [Test]
        public void ApplyTo_AddsEachKind()
        {
            var stats = new StatCollection(_reg);
            StatGrant.Plain(I("life"), 50f).ApplyTo(stats, Base);
            StatGrant.Range(I("fire"), 2f, 5f).ApplyTo(stats, Base);
            StatGrant.Per(I("life"), 1f, I("strength"), 2f).ApplyTo(stats, Base);

            Assert.That(stats.Sum(I("life")), Is.EqualTo(50f));
            Assert.That(stats.SumMax(I("fire")), Is.EqualTo(5f));
            Assert.That(stats.PerEntriesFor(I("life")), Has.Count.EqualTo(1));
            Assert.That(stats.EntriesFor(I("life"))[0].Source, Is.EqualTo(Base));
        }

        [Test]
        public void ApplyTo_NullCollection_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => StatGrant.Plain(0, 1f).ApplyTo(null, Base));
        }

        [Test]
        public void ReadApplyCompile_EndToEnd()
        {
            // strength 20 × 1.5 = 30; life 50 + floor(30 / 2) × 1 = 65
            List<StatGrant> grants = Read(
                "{'stat': 'strength', 'value': 20}," +
                "{'stat': 'strength_inc', 'value': 50}," +
                "{'stat': 'life', 'value': 50}," +
                "{'stat': 'life', 'value': 1, 'per': {'stat': 'strength', 'amount': 2}}",
                out List<string> errors);
            Assert.That(errors, Is.Empty);

            var stats = new StatCollection(_reg);
            foreach (StatGrant g in grants)
                g.ApplyTo(stats, Base);

            CompiledStats c = new StatCompiler(_reg).Compile(stats);
            Assert.That(c[I("life")], Is.EqualTo(65f).Within(Tol));
        }

        [Test]
        public void ToString_ShowsKind()
        {
            Assert.That(StatGrant.Plain(1, 5f).ToString(), Is.EqualTo("#1 5"));
            Assert.That(StatGrant.Range(2, 1f, 3f).ToString(), Is.EqualTo("#2 1-3"));
            Assert.That(StatGrant.Per(1, 1f, 0, 2f).ToString(), Is.EqualTo("#1 1 per 2 #0"));
        }
    }
}