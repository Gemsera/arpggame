using System;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    public class StatCollectionPerTests
    {
        private static readonly StatSource Base = new StatSource(StatSourceKind.Base, 0);
        private static readonly StatSource Ring = new StatSource(StatSourceKind.Item, 5);

        private StatRegistry _reg;
        private int _str, _strInc, _life, _lifeInc, _accuracy, _fork;

        [SetUp]
        public void SetUp()
        {
            var b = new StatRegistryBuilder();
            b.Add(new StatRecord("strength", "flat", "attributes", null, "test"));
            b.Add(new StatRecord("strength_inc", "increased", "attributes", "strength", "test"));
            b.Add(new StatRecord("life", "flat", "defences", null, "test"));
            b.Add(new StatRecord("life_inc", "increased", "defences", "life", "test"));
            b.Add(new StatRecord("accuracy", "flat", "offence", null, "test"));
            b.Add(new StatRecord("fork", "flag", "offence", null, "test"));
            _reg = b.Build();
            _str = _reg.GetIndex("strength");
            _strInc = _reg.GetIndex("strength_inc");
            _life = _reg.GetIndex("life");
            _lifeInc = _reg.GetIndex("life_inc");
            _accuracy = _reg.GetIndex("accuracy");
            _fork = _reg.GetIndex("fork");
        }

        [Test]
        public void AddPer_StoresEntry()
        {
            var stats = new StatCollection(_reg);
            stats.AddPer(_life, 1f, _str, 2f, Base);

            var per = stats.PerEntriesFor(_life);
            Assert.That(per, Has.Count.EqualTo(1));
            Assert.That(per[0].StatIndex, Is.EqualTo(_life));
            Assert.That(per[0].Value, Is.EqualTo(1f));
            Assert.That(per[0].PerStatIndex, Is.EqualTo(_str));
            Assert.That(per[0].PerAmount, Is.EqualTo(2f));
            Assert.That(per[0].Source, Is.EqualTo(Base));
            Assert.That(stats.PerEntryCount, Is.EqualTo(1));
            Assert.That(stats.EntryCount, Is.EqualTo(0));
        }

        [Test]
        public void AddPer_ById()
        {
            var stats = new StatCollection(_reg);
            stats.AddPer("life", 1f, "strength", 2f, Base);

            Assert.That(stats.PerEntriesFor(_life), Has.Count.EqualTo(1));
        }

        [Test]
        public void SumAndHas_IgnorePerEntries()
        {
            var stats = new StatCollection(_reg);
            stats.AddPer(_life, 1f, _str, 2f, Base);

            Assert.That(stats.Sum(_life), Is.EqualTo(0f));
            Assert.That(stats.Has(_life), Is.False);
        }

        [TestCase(25f, 10f, 5f, 10f)]  // two whole steps
        [TestCase(30f, 10f, 5f, 15f)]  // exactly three steps
        [TestCase(9f, 10f, 5f, 0f)]    // below one step
        [TestCase(7f, 2f, 1f, 3f)]     // +1 per 2
        [TestCase(0f, 2f, 1f, 0f)]
        [TestCase(1.65f, 0.05f, 1f, 33f)]  // float noise: 1.6499999 / 0.05 must still be 33 steps
        [TestCase(0.3f, 0.1f, 2f, 6f)]     // 0.3f / 0.1f is 2.9999998 in float
        public void Evaluate_CountsWholeSteps(float perValue, float perAmount, float value, float expected)
        {
            var entry = new PerEntry(_life, value, _str, perAmount, Base);
            Assert.That(entry.Evaluate(perValue), Is.EqualTo(expected));
        }

        [Test]
        public void Target_CanBeIncreased()
        {
            var stats = new StatCollection(_reg);
            stats.AddPer(_lifeInc, 1f, _str, 10f, Base);

            Assert.That(stats.PerEntriesFor(_lifeInc), Has.Count.EqualTo(1));
        }

        [Test]
        public void Offence_CanReadAttributesAndDefences()
        {
            var stats = new StatCollection(_reg);
            stats.AddPer(_accuracy, 2f, _str, 1f, Base);
            stats.AddPer(_accuracy, 1f, _life, 100f, Base);

            Assert.That(stats.PerEntriesFor(_accuracy), Has.Count.EqualTo(2));
        }

        [Test]
        public void Target_Flag_Throws()
        {
            var stats = new StatCollection(_reg);
            var ex = Assert.Throws<ArgumentException>(() => stats.AddPer(_fork, 1f, _str, 10f, Base));
            Assert.That(ex.Message, Does.Contain("flag"));
        }

        [Test]
        public void PerStat_NotFlat_Throws()
        {
            var stats = new StatCollection(_reg);
            var ex = Assert.Throws<ArgumentException>(() => stats.AddPer(_life, 1f, _strInc, 10f, Base));
            Assert.That(ex.Message, Does.Contain("must be a flat stat"));
        }

        [Test]
        public void PerStat_SameStage_Throws()
        {
            var stats = new StatCollection(_reg);
            var ex = Assert.Throws<ArgumentException>(() => stats.AddPer(_lifeInc, 1f, _life, 10f, Base));
            Assert.That(ex.Message, Does.Contain("stage before"));
        }

        [Test]
        public void PerStat_LaterStage_Throws()
        {
            var stats = new StatCollection(_reg);
            var ex = Assert.Throws<ArgumentException>(() => stats.AddPer(_str, 1f, _life, 10f, Base));
            Assert.That(ex.Message, Does.Contain("stage before"));
        }

        [TestCase(0f)]
        [TestCase(-2f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void BadPerAmount_Throws(float perAmount)
        {
            var stats = new StatCollection(_reg);
            Assert.Throws<ArgumentOutOfRangeException>(() => stats.AddPer(_life, 1f, _str, perAmount, Base));
        }

        [Test]
        public void NonFiniteValue_Throws()
        {
            var stats = new StatCollection(_reg);
            Assert.Throws<ArgumentException>(() => stats.AddPer(_life, float.NaN, _str, 2f, Base));
        }

        [TestCase(-1)]
        [TestCase(6)]
        public void BadIndex_Throws(int index)
        {
            var stats = new StatCollection(_reg);
            Assert.Throws<ArgumentOutOfRangeException>(() => stats.AddPer(index, 1f, _str, 2f, Base));
            Assert.Throws<ArgumentOutOfRangeException>(() => stats.AddPer(_life, 1f, index, 2f, Base));
            Assert.Throws<ArgumentOutOfRangeException>(() => stats.PerEntriesFor(index));
        }

        [Test]
        public void RemoveSource_RemovesPlainAndPerEntries()
        {
            var stats = new StatCollection(_reg);
            stats.Add(_life, 40f, Ring);
            stats.AddPer(_life, 1f, _str, 10f, Ring);
            stats.AddPer(_life, 1f, _str, 2f, Base);

            int removed = stats.RemoveSource(Ring);

            Assert.That(removed, Is.EqualTo(2));
            Assert.That(stats.EntryCount, Is.EqualTo(0));
            Assert.That(stats.PerEntryCount, Is.EqualTo(1));
            Assert.That(stats.PerEntriesFor(_life)[0].Source, Is.EqualTo(Base));
        }

        [Test]
        public void ContainsSource_SeesPlainAndPerEntries()
        {
            var stats = new StatCollection(_reg);
            stats.Add(_str, 20f, Base);
            var per = new StatSource(StatSourceKind.Passive, 7);
            stats.AddPer(_life, 1f, _str, 2f, per);

            Assert.That(stats.ContainsSource(Base), Is.True);
            Assert.That(stats.ContainsSource(per), Is.True);
            Assert.That(stats.ContainsSource(new StatSource(StatSourceKind.Buff, 1)), Is.False);
        }

        [Test]
        public void Clear_RemovesPerEntries()
        {
            var stats = new StatCollection(_reg);
            stats.AddPer(_life, 1f, _str, 2f, Base);

            stats.Clear();

            Assert.That(stats.PerEntryCount, Is.EqualTo(0));
            Assert.That(stats.PerEntriesFor(_life), Is.Empty);
        }
    }
}