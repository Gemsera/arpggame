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