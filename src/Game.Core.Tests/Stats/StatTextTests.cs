using System;
using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    /// <summary>StatText: display text for compiled stats and grants, by kind.</summary>
    public class StatTextTests
    {
        private static readonly StatSource Base = new StatSource(StatSourceKind.Base, 0);

        private StatRegistry _reg;
        private StatCompiler _compiler;

        [SetUp]
        public void SetUp()
        {
            _reg = StatDataLoader.Load(new[] { new DataFile("stats/core.json", ("{'stats': [" +
                "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'life_inc', 'kind': 'increased', 'stage': 'defences', 'target': 'life'}," +
                "{'id': 'life_more', 'kind': 'more', 'stage': 'defences', 'target': 'life'}," +
                "{'id': 'speed', 'kind': 'flat', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'damage', 'kind': 'range', 'stage': 'offence'}," +
                "{'id': 'damage_inc', 'kind': 'increased', 'stage': 'offence', 'target': 'damage'}," +
                "{'id': 'fork', 'kind': 'flag', 'stage': 'offence'}" +
                "]}").Replace('\'', '"')) });
            _compiler = new StatCompiler(_reg);
        }

        private int I(string id) => _reg.GetIndex(id);

        private string ValueOf(string id, Action<StatCollection> fill)
        {
            var s = new StatCollection(_reg);
            fill(s);
            return StatText.Value(_compiler.Compile(s), I(id));
        }

        // --- compiled values ---

        [Test]
        public void Flat_UsesTheStatsDecimals()
        {
            Assert.That(ValueOf("life", s => s.Add("life", 120f, Base)), Is.EqualTo("120"));
            Assert.That(ValueOf("speed", s => s.Add("speed", 1.5f, Base)), Is.EqualTo("1.50"));
            Assert.That(ValueOf("speed", s => s.Add("speed", 1.65f, Base)), Is.EqualTo("1.65"));
        }

        [Test]
        public void Range_ShowsMinAndMax()
        {
            // 10-20 × 1.33 = 13.3-26.6 → 13-26
            string text = ValueOf("damage", s =>
            {
                s.AddRange("damage", 10f, 20f, Base);
                s.Add("damage_inc", 33f, Base);
            });

            Assert.That(text, Is.EqualTo("13–26"));
        }

        [TestCase(50f, "50% increased")]
        [TestCase(12.5f, "12.5% increased")]
        [TestCase(0f, "0% increased")]
        [TestCase(-10f, "10% reduced")]
        public void Increased_ReadsIncreasedOrReduced(float value, string expected)
        {
            Assert.That(ValueOf("life_inc", s => s.Add("life_inc", value, Base)), Is.EqualTo(expected));
        }

        [Test]
        public void More_ReadsMoreOrLess()
        {
            Assert.That(ValueOf("life_more", s =>
            {
                s.Add("life_more", 20f, Base);
                s.Add("life_more", 10f, Base);
            }), Is.EqualTo("32% more"));
            Assert.That(ValueOf("life_more", s => s.Add("life_more", -20f, Base)), Is.EqualTo("20% less"));
        }

        [Test]
        public void Flag_ReadsYesOrNo()
        {
            Assert.That(ValueOf("fork", s => s.Add("fork", 1f, Base)), Is.EqualTo("yes"));
            Assert.That(ValueOf("fork", s => { }), Is.EqualTo("no"));
        }

        [Test]
        public void Line_IsIdAndValue()
        {
            var s = new StatCollection(_reg);
            s.Add("life", 120f, Base);

            Assert.That(StatText.Line(_compiler.Compile(s), I("life")), Is.EqualTo("life: 120"));
        }

        [Test]
        public void IsZero_ChecksBothEndsOfARange()
        {
            var s = new StatCollection(_reg);
            s.Add("life", 5f, Base);
            s.AddRange("damage", 0f, 4f, Base);
            CompiledStats c = _compiler.Compile(s);

            Assert.That(StatText.IsZero(c, I("strength")), Is.True);
            Assert.That(StatText.IsZero(c, I("life")), Is.False);
            Assert.That(StatText.IsZero(c, I("damage")), Is.False);
            Assert.That(StatText.IsZero(_compiler.Compile(new StatCollection(_reg)), I("damage")), Is.True);
        }

        // --- grants ---

        [Test]
        public void Grant_EveryShape()
        {
            Assert.That(StatText.Grant(_reg, StatGrant.Plain(I("life"), 5f)), Is.EqualTo("life: 5"));
            Assert.That(StatText.Grant(_reg, StatGrant.Plain(I("speed"), 1.65f)), Is.EqualTo("speed: 1.65"));
            Assert.That(StatText.Grant(_reg, StatGrant.Range(I("damage"), 1f, 3f)), Is.EqualTo("damage: 1–3"));
            Assert.That(StatText.Grant(_reg, StatGrant.Plain(I("life_inc"), 10f)), Is.EqualTo("life_inc: 10% increased"));
            Assert.That(StatText.Grant(_reg, StatGrant.Per(I("life"), 1f, I("strength"), 2f)), Is.EqualTo("life: 1 per 2 strength"));
            Assert.That(StatText.Grant(_reg, StatGrant.Per(I("life"), 1f, I("strength"), 0.5f)), Is.EqualTo("life: 1 per 0.5 strength"));
        }

        // --- numbers ---

        [TestCase(12.0, "12")]
        [TestCase(12.5, "12.5")]
        [TestCase(0.125, "0.13")]
        [TestCase(-3.0, "-3")]
        [TestCase(-0.001, "0")]
        public void Number_HasUpToTwoDecimals_NoTrailingZeros(double value, string expected)
        {
            Assert.That(StatText.Number(value), Is.EqualTo(expected));
        }

        [Test]
        public void Number_StoredFloat_KeepsItsDigits()
        {
            Assert.That(StatText.Number(1.65f), Is.EqualTo("1.65"));
            Assert.That(StatText.Number(29.99f), Is.EqualTo("29.99"));
        }

        [Test]
        public void NullArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => StatText.Value((CompiledStats)null, 0));
            Assert.Throws<ArgumentNullException>(() => StatText.Line(null, 0));
            Assert.Throws<ArgumentNullException>(() => StatText.IsZero(null, 0));
            Assert.Throws<ArgumentNullException>(() => StatText.Value((StatDefinition)null, 1.0));
            Assert.Throws<ArgumentNullException>(() => StatText.Range(null, 1.0, 2.0));
            Assert.Throws<ArgumentNullException>(() => StatText.Grant(null, StatGrant.Plain(0, 1f)));
        }
    }
}
