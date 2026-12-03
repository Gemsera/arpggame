using System;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    public class StatCompilerTests
    {
        private const float Tol = 1e-4f;

        private static readonly StatSource Base = new StatSource(StatSourceKind.Base, 0);
        private static readonly StatSource Helmet = new StatSource(StatSourceKind.Item, 1);
        private static readonly StatSource Ring = new StatSource(StatSourceKind.Item, 5);
        private static readonly StatSource Node = new StatSource(StatSourceKind.Passive, 1);

        private StatRegistry _reg;
        private StatCompiler _compiler;
        private int _str, _strInc, _life, _lifeInc, _lifeMore, _lifeMore2, _accuracy, _fork;

        [SetUp]
        public void SetUp()
        {
            var b = new StatRegistryBuilder();
            b.Add(new StatRecord("strength", "flat", "attributes", null, "test"));
            b.Add(new StatRecord("strength_inc", "increased", "attributes", "strength", "test"));
            b.Add(new StatRecord("life", "flat", "defences", null, "test"));
            b.Add(new StatRecord("life_inc", "increased", "defences", "life", "test"));
            b.Add(new StatRecord("life_more", "more", "defences", "life", "test"));
            b.Add(new StatRecord("life_more_b", "more", "defences", "life", "test"));
            b.Add(new StatRecord("accuracy", "flat", "offence", null, "test"));
            b.Add(new StatRecord("fork", "flag", "offence", null, "test"));
            _reg = b.Build();
            _compiler = new StatCompiler(_reg);

            _str = _reg.GetIndex("strength");
            _strInc = _reg.GetIndex("strength_inc");
            _life = _reg.GetIndex("life");
            _lifeInc = _reg.GetIndex("life_inc");
            _lifeMore = _reg.GetIndex("life_more");
            _lifeMore2 = _reg.GetIndex("life_more_b");
            _accuracy = _reg.GetIndex("accuracy");
            _fork = _reg.GetIndex("fork");
        }

        private StatCollection NewStats() => new StatCollection(_reg);

        [Test]
        public void Empty_AllZero()
        {
            CompiledStats c = _compiler.Compile(NewStats());

            for (int i = 0; i < _reg.Count; i++)
                Assert.That(c[i], Is.EqualTo(0f), _reg[i].Id);
        }

        [Test]
        public void Flat_SumsAllSources_IncludingBase()
        {
            var s = NewStats();
            s.Add(_life, 50f, Base);
            s.Add(_life, 30f, Helmet);

            Assert.That(_compiler.Compile(s)[_life], Is.EqualTo(80f).Within(Tol));
        }

        [Test]
        public void Increased_SumsThenAppliesOnce()
        {
            var s = NewStats();
            s.Add(_life, 100f, Base);
            s.Add(_lifeInc, 30f, Helmet);
            s.Add(_lifeInc, 20f, Node);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c[_life], Is.EqualTo(150f).Within(Tol));
            Assert.That(c[_lifeInc], Is.EqualTo(50f).Within(Tol));
        }

        [Test]
        public void More_EachSourceMultipliesSeparately()
        {
            var s = NewStats();
            s.Add(_life, 100f, Base);
            s.Add(_lifeMore, 20f, Helmet);
            s.Add(_lifeMore, 10f, Node);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c[_life], Is.EqualTo(132f).Within(Tol));
            Assert.That(c[_lifeMore], Is.EqualTo(32f).Within(Tol));
        }

        [Test]
        public void More_DifferentMoreStatsMultiplyTogether()
        {
            var s = NewStats();
            s.Add(_life, 100f, Base);
            s.Add(_lifeMore, 20f, Helmet);
            s.Add(_lifeMore2, 10f, Node);

            Assert.That(_compiler.Compile(s)[_life], Is.EqualTo(132f).Within(Tol));
        }

        [Test]
        public void FullFormula()
        {
            // (50 + 50) × (1 + 0.5) × 1.2 = 180
            var s = NewStats();
            s.Add(_life, 50f, Base);
            s.Add(_life, 50f, Helmet);
            s.Add(_lifeInc, 50f, Node);
            s.Add(_lifeMore, 20f, Ring);

            Assert.That(_compiler.Compile(s)[_life], Is.EqualTo(180f).Within(Tol));
        }

        [Test]
        public void ModifiersWithoutBase_GiveZero()
        {
            var s = NewStats();
            s.Add(_lifeInc, 50f, Node);
            s.Add(_lifeMore, 20f, Ring);

            Assert.That(_compiler.Compile(s)[_life], Is.EqualTo(0f));
        }

        [Test]
        public void Flag_IsOneWhenPresent()
        {
            var s = NewStats();
            s.Add(_fork, 1f, Node);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c[_fork], Is.EqualTo(1f));
            Assert.That(c.Has(_fork), Is.True);
            Assert.That(_compiler.Compile(NewStats()).Has(_fork), Is.False);
        }

        [Test]
        public void Per_ReadsFinalValueOfEarlierStage()
        {
            // strength: 20 × 1.5 = 30; life: 50 + floor(30 / 2) × 1 = 65
            var s = NewStats();
            s.Add(_str, 20f, Base);
            s.Add(_strInc, 50f, Node);
            s.Add(_life, 50f, Base);
            s.AddPer(_life, 1f, _str, 2f, Base);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c[_str], Is.EqualTo(30f).Within(Tol));
            Assert.That(c[_life], Is.EqualTo(65f).Within(Tol));
        }

        [Test]
        public void Per_ContributionIsScaledByTargetModifiers()
        {
            // life: (0 + floor(30 / 10) × 10) × 1.5 = 45
            var s = NewStats();
            s.Add(_str, 30f, Base);
            s.AddPer(_life, 10f, _str, 10f, Ring);
            s.Add(_lifeInc, 50f, Node);

            Assert.That(_compiler.Compile(s)[_life], Is.EqualTo(45f).Within(Tol));
        }

        [Test]
        public void Per_OnIncreasedStat()
        {
            // life_inc: 3 × floor(30 / 10) = 9%; life: 100 × 1.09 = 109
            var s = NewStats();
            s.Add(_str, 30f, Base);
            s.Add(_life, 100f, Base);
            s.AddPer(_lifeInc, 3f, _str, 10f, Node);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c[_lifeInc], Is.EqualTo(9f).Within(Tol));
            Assert.That(c[_life], Is.EqualTo(109f).Within(Tol));
        }

        [Test]
        public void Per_OnMoreStat()
        {
            // life_more: 1% more per 10 str = 3% → 100 × 1.03 = 103
            var s = NewStats();
            s.Add(_str, 30f, Base);
            s.Add(_life, 100f, Base);
            s.AddPer(_lifeMore, 1f, _str, 10f, Node);

            Assert.That(_compiler.Compile(s)[_life], Is.EqualTo(103f).Within(Tol));
        }

        [Test]
        public void Per_OffenceReadsDefences()
        {
            // life: 250 × 1.2 = 300; accuracy: 100 + floor(300 / 100) × 5 = 115
            var s = NewStats();
            s.Add(_life, 250f, Base);
            s.Add(_lifeInc, 20f, Node);
            s.Add(_accuracy, 100f, Base);
            s.AddPer(_accuracy, 5f, _life, 100f, Ring);

            Assert.That(_compiler.Compile(s)[_accuracy], Is.EqualTo(115f).Within(Tol));
        }

        [Test]
        public void Increased_ClampsAtZero()
        {
            var s = NewStats();
            s.Add(_life, 100f, Base);
            s.Add(_lifeInc, -150f, Node);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c[_life], Is.EqualTo(0f));
            Assert.That(c[_lifeInc], Is.EqualTo(-150f).Within(Tol));
        }

        [Test]
        public void Less_ClampsAtZero()
        {
            var s = NewStats();
            s.Add(_life, 100f, Base);
            s.Add(_lifeMore, -120f, Node);
            s.Add(_lifeMore2, 50f, Ring);

            Assert.That(_compiler.Compile(s)[_life], Is.EqualTo(0f));
        }

        [Test]
        public void NegativeFlat_IsNotClamped()
        {
            var s = NewStats();
            s.Add(_life, -20f, Node);

            Assert.That(_compiler.Compile(s)[_life], Is.EqualTo(-20f).Within(Tol));
        }

        [Test]
        public void CompileInto_OverwritesPreviousValues()
        {
            var first = NewStats();
            first.Add(_life, 100f, Base);
            first.Add(_fork, 1f, Node);
            var second = NewStats();
            second.Add(_accuracy, 10f, Base);

            var result = new CompiledStats(_reg);
            _compiler.CompileInto(first, result);
            _compiler.CompileInto(second, result);

            Assert.That(result[_life], Is.EqualTo(0f));
            Assert.That(result[_fork], Is.EqualTo(0f));
            Assert.That(result[_accuracy], Is.EqualTo(10f).Within(Tol));
        }

        [Test]
        public void Recompile_AfterRemoveSource()
        {
            var s = NewStats();
            s.Add(_life, 50f, Base);
            s.Add(_life, 30f, Helmet);
            s.Add(_lifeInc, 100f, Helmet);
            Assert.That(_compiler.Compile(s)[_life], Is.EqualTo(160f).Within(Tol));

            s.RemoveSource(Helmet);
            Assert.That(_compiler.Compile(s)[_life], Is.EqualTo(50f).Within(Tol));
        }

        // --- rounding ---

        /// <summary>A small registry with decimals: speed (2 decimals) and a damage range.</summary>
        private static StatRegistry RoundingRegistry()
        {
            var b = new StatRegistryBuilder();
            b.Add(new StatRecord("strength", "flat", "attributes", null, "test"));
            b.Add(new StatRecord("life", "flat", "defences", null, "test"));
            b.Add(StatRecord.WithTargets("speed", "flat", "offence", null, null, "test", decimals: 2));
            b.Add(new StatRecord("speed_inc", "increased", "offence", "speed", "test"));
            b.Add(new StatRecord("damage", "range", "offence", null, "test"));
            b.Add(new StatRecord("damage_inc", "increased", "offence", "damage", "test"));
            return b.Build();
        }

        [Test]
        public void Flat_RoundsDownToWholeNumbers()
        {
            // life: 10 × 1.15 = 11.5 → 11
            var s = NewStats();
            s.Add(_life, 10f, Base);
            s.Add(_lifeInc, 15f, Node);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c[_life], Is.EqualTo(11f));
            Assert.That(c.DebugRaw(_life), Is.EqualTo(11.5f).Within(Tol));
        }

        [TestCase(1.5f, 13f, 1.69f, "1.69")]   // 1.695 → 1.69
        [TestCase(1.5f, 10f, 1.65f, "1.65")]   // 1.65 stays 1.65
        [TestCase(1.65f, 0f, 1.65f, "1.65")]   // stored as 1.6499999, still 1.65
        public void Flat_WithDecimals_RoundsDownToThem(float speed, float increased, float expected, string shown)
        {
            StatRegistry reg = RoundingRegistry();
            var s = new StatCollection(reg);
            s.Add("speed", speed, Base);
            if (increased != 0f)
                s.Add("speed_inc", increased, Node);

            CompiledStats c = new StatCompiler(reg).Compile(s);
            int i = reg.GetIndex("speed");
            Assert.That(c[i], Is.EqualTo(expected).Within(1e-6f));
            Assert.That(StatFormula.Format(c[i], reg[i].Decimals), Is.EqualTo(shown));
        }

        [Test]
        public void Range_RoundsMinAndMaxSeparately()
        {
            // 10-20 × 1.33 = 13.3-26.6 → 13-26
            StatRegistry reg = RoundingRegistry();
            var s = new StatCollection(reg);
            s.AddRange("damage", 10f, 20f, Base);
            s.Add("damage_inc", 33f, Node);

            CompiledStats c = new StatCompiler(reg).Compile(s);
            int i = reg.GetIndex("damage");
            Assert.That(c.Min(i), Is.EqualTo(13f));
            Assert.That(c.Max(i), Is.EqualTo(26f));
            Assert.That(c.DebugRaw(i), Is.EqualTo(13.3f).Within(Tol));
            Assert.That(c.DebugRawMax(i), Is.EqualTo(26.6f).Within(Tol));
        }

        [Test]
        public void NegativeFlat_RoundsDown()
        {
            var s = NewStats();
            s.Add(_life, -10.5f, Node);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c[_life], Is.EqualTo(-11f));
            Assert.That(c.DebugRaw(_life), Is.EqualTo(-10.5f).Within(Tol));
        }

        [Test]
        public void Per_ReadsTheRoundedValue()
        {
            // strength 29.99 → 29. +1 life per 0.5 strength: floor(29 / 0.5) = 58; the raw value would give 59.
            var s = NewStats();
            s.Add(_str, 29.99f, Base);
            s.AddPer(_life, 1f, _str, 0.5f, Base);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c[_str], Is.EqualTo(29f));
            Assert.That(c.DebugRaw(_str), Is.EqualTo(29.99f).Within(Tol));
            Assert.That(c[_life], Is.EqualTo(58f));
        }

        [Test]
        public void IncreasedMoreAndFlags_AreNotRounded()
        {
            var s = NewStats();
            s.Add(_lifeInc, 12.5f, Node);
            s.Add(_lifeMore, 10.5f, Node);
            s.Add(_fork, 1f, Node);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c[_lifeInc], Is.EqualTo(12.5f).Within(Tol));
            Assert.That(c[_lifeMore], Is.EqualTo(10.5f).Within(Tol));
            Assert.That(c.DebugRaw(_lifeInc), Is.EqualTo(c[_lifeInc]));
            Assert.That(c.DebugRaw(_lifeMore), Is.EqualTo(c[_lifeMore]));
            Assert.That(c.DebugRawMax(_fork), Is.EqualTo(1f));
        }

        [Test]
        public void CompileInto_ClearsRawValues()
        {
            var first = NewStats();
            first.Add(_life, 11.5f, Base);
            var result = new CompiledStats(_reg);

            _compiler.CompileInto(first, result);
            _compiler.CompileInto(NewStats(), result);

            Assert.That(result.DebugRaw(_life), Is.EqualTo(0f));
            Assert.That(result.DebugRawMax(_life), Is.EqualTo(0f));
        }

        // --- scaling factor ---

        [Test]
        public void ScalingFactor_IsIncreasedTimesMore()
        {
            // life: × (1 + 0.5) × 1.2 × 1.1
            var s = NewStats();
            s.Add(_life, 100f, Base);
            s.Add(_lifeInc, 50f, Node);
            s.Add(_lifeMore, 20f, Node);
            s.Add(_lifeMore2, 10f, Ring);
            CompiledStats c = _compiler.Compile(s);

            Assert.That(_compiler.ScalingFactor(c, _life), Is.EqualTo(1.5 * 1.2 * 1.1).Within(1e-12));
        }

        [Test]
        public void ScalingFactor_WithNothingScalingTheStat_IsOne()
        {
            CompiledStats c = _compiler.Compile(NewStats());

            Assert.That(_compiler.ScalingFactor(c, _accuracy), Is.EqualTo(1.0));
            Assert.That(_compiler.ScalingFactor(c, _life), Is.EqualTo(1.0));
        }

        [Test]
        public void ScalingFactor_ClampsLikeTheCompiler()
        {
            var s = NewStats();
            s.Add(_lifeInc, -150f, Node);

            Assert.That(_compiler.ScalingFactor(_compiler.Compile(s), _life), Is.EqualTo(0.0));
        }

        [Test]
        public void ScalingFactor_BadArguments_Throw()
        {
            var b = new StatRegistryBuilder();
            b.Add(new StatRecord("life", "flat", "defences", null, "test"));
            StatRegistry otherRegistry = b.Build();
            CompiledStats other = new StatCompiler(otherRegistry).Compile(new StatCollection(otherRegistry));
            CompiledStats c = _compiler.Compile(NewStats());

            Assert.Throws<ArgumentNullException>(() => _compiler.ScalingFactor(null!, _life));
            Assert.Throws<ArgumentException>(() => _compiler.ScalingFactor(other, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => _compiler.ScalingFactor(c, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => _compiler.ScalingFactor(c, _reg.Count));
        }

        [Test]
        public void Get_ById()
        {
            var s = NewStats();
            s.Add(_life, 42f, Base);

            Assert.That(_compiler.Compile(s).Get("life"), Is.EqualTo(42f).Within(Tol));
        }

        [Test]
        public void OtherRegistry_Throws()
        {
            var b = new StatRegistryBuilder();
            b.Add(new StatRecord("life", "flat", "defences", null, "test"));
            StatRegistry other = b.Build();

            Assert.Throws<ArgumentException>(() => _compiler.Compile(new StatCollection(other)));
            Assert.Throws<ArgumentException>(() => _compiler.CompileInto(NewStats(), new CompiledStats(other)));
        }

        [Test]
        public void Nulls_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new StatCompiler(null));
            Assert.Throws<ArgumentNullException>(() => _compiler.Compile(null));
            Assert.Throws<ArgumentNullException>(() => _compiler.CompileInto(NewStats(), null));
        }
    }
}