using System;
using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    public class StatRangeTests
    {
        private const float Tol = 1e-4f;

        private static readonly StatSource Base = new StatSource(StatSourceKind.Base, 0);
        private static readonly StatSource Weapon = new StatSource(StatSourceKind.Item, 1);
        private static readonly StatSource Ring = new StatSource(StatSourceKind.Item, 5);
        private static readonly StatSource Node = new StatSource(StatSourceKind.Passive, 1);

        private TagRegistry _tags;
        private StatRegistry _reg;
        private StatCompiler _compiler;

        [SetUp]
        public void SetUp()
        {
            _tags = TagDataLoader.Load(new[] { new DataFile("tags.json", "{\"tags\": [\"spell\"]}") });

            var b = new StatRegistryBuilder(_tags);
            b.Add(Rec("strength", "flat", "attributes", null));
            b.Add(Rec("fire_damage", "range", "offence", null));
            b.Add(Rec("fire_damage_inc", "increased", "offence", "fire_damage"));
            b.Add(Rec("fire_damage_more", "more", "offence", "fire_damage"));
            b.Add(Rec("spell_fire_damage", "range", "offence", null, "spell"));
            b.Add(Rec("accuracy", "flat", "offence", null));
            b.Add(Rec("fork", "flag", "offence", null));
            _reg = b.Build();
            _compiler = new StatCompiler(_reg);
        }

        private static StatRecord Rec(string id, string kind, string stage, string target, params string[] requires)
            => new StatRecord(id, kind, stage, target, requires, "test");

        private int I(string id) => _reg.GetIndex(id);

        private StatCollection NewStats() => new StatCollection(_reg);

        // --- registry ---

        [Test]
        public void Builder_ParsesRangeKind()
        {
            Assert.That(_reg[I("fire_damage")].Kind, Is.EqualTo(StatKind.Range));
            Assert.That(_reg[I("fire_damage")].HasTarget, Is.False);
        }

        [TestCase("fire_damage_inc")]
        [TestCase("fire_damage_more")]
        public void Builder_ScalingStat_CanTargetRange(string id)
        {
            Assert.That(_reg[I(id)].TargetIndex, Is.EqualTo(I("fire_damage")));
        }

        [Test]
        public void Builder_RangeWithTarget_Fails()
        {
            var b = new StatRegistryBuilder();
            b.Add(new StatRecord("damage", "range", "offence", null, "test"));
            b.Add(new StatRecord("other", "range", "offence", "damage", "test"));

            var ex = Assert.Throws<DataLoadException>(() => b.Build());
            Assert.That(ex.Errors[0], Does.Contain("can't have a target"));
        }

        [Test]
        public void Builder_UnknownKind_ListsRange()
        {
            var b = new StatRegistryBuilder();
            b.Add(new StatRecord("damage", "ranges", "offence", null, "test"));

            var ex = Assert.Throws<DataLoadException>(() => b.Build());
            Assert.That(ex.Errors[0], Does.Contain("flat, range, increased, more, flag"));
        }

        // --- collection ---

        [Test]
        public void AddRange_StoresMinAndMax()
        {
            var s = NewStats();
            s.AddRange(I("fire_damage"), 10f, 20f, Weapon);
            s.AddRange("fire_damage", 2f, 4f, Ring);

            var entries = s.EntriesFor(I("fire_damage"));
            Assert.That(entries[0].Value, Is.EqualTo(10f));
            Assert.That(entries[0].Max, Is.EqualTo(20f));
            Assert.That(s.Sum(I("fire_damage")), Is.EqualTo(12f));
            Assert.That(s.SumMax(I("fire_damage")), Is.EqualTo(24f));
            Assert.That(s.EntryCount, Is.EqualTo(2));
        }

        [Test]
        public void AddRange_EqualMinAndMax_IsAllowed()
        {
            var s = NewStats();
            s.AddRange(I("fire_damage"), 5f, 5f, Weapon);
            Assert.That(s.SumMax(I("fire_damage")), Is.EqualTo(5f));
        }

        [Test]
        public void PlainEntry_MaxEqualsValue()
        {
            var s = NewStats();
            s.Add(I("accuracy"), 50f, Base);

            Assert.That(s.EntriesFor(I("accuracy"))[0].Max, Is.EqualTo(50f));
            Assert.That(s.SumMax(I("accuracy")), Is.EqualTo(50f));
        }

        [Test]
        public void Add_OnRange_Throws()
        {
            var s = NewStats();
            var ex = Assert.Throws<ArgumentException>(() => s.Add(I("fire_damage"), 10f, Weapon));
            Assert.That(ex.Message, Does.Contain("use AddRange"));
        }

        [Test]
        public void AddRange_OnNonRange_Throws()
        {
            var s = NewStats();
            var ex = Assert.Throws<ArgumentException>(() => s.AddRange(I("accuracy"), 1f, 2f, Weapon));
            Assert.That(ex.Message, Does.Contain("isn't a range"));
        }

        [Test]
        public void AddRange_MinAboveMax_Throws()
        {
            var s = NewStats();
            var ex = Assert.Throws<ArgumentException>(() => s.AddRange(I("fire_damage"), 20f, 10f, Weapon));
            Assert.That(ex.Message, Does.Contain("greater than max"));
        }

        [TestCase(float.NaN, 1f)]
        [TestCase(1f, float.PositiveInfinity)]
        public void AddRange_NonFinite_Throws(float min, float max)
        {
            var s = NewStats();
            Assert.Throws<ArgumentException>(() => s.AddRange(I("fire_damage"), min, max, Weapon));
        }

        [Test]
        public void AddPer_TargetRange_Throws()
        {
            var s = NewStats();
            var ex = Assert.Throws<ArgumentException>(() => s.AddPer(I("fire_damage"), 1f, I("strength"), 10f, Node));
            Assert.That(ex.Message, Does.Contain("is a range"));
        }

        [Test]
        public void RemoveSource_RemovesRangeEntries()
        {
            var s = NewStats();
            s.AddRange(I("fire_damage"), 10f, 20f, Weapon);
            s.AddRange(I("fire_damage"), 2f, 4f, Ring);

            Assert.That(s.RemoveSource(Weapon), Is.EqualTo(1));
            Assert.That(s.Sum(I("fire_damage")), Is.EqualTo(2f));
            Assert.That(s.SumMax(I("fire_damage")), Is.EqualTo(4f));
        }

        // --- compiler ---

        [Test]
        public void Compile_SumsBothEnds()
        {
            var s = NewStats();
            s.AddRange(I("fire_damage"), 10f, 20f, Weapon);
            s.AddRange(I("fire_damage"), 2f, 4f, Ring);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c.Min(I("fire_damage")), Is.EqualTo(12f).Within(Tol));
            Assert.That(c.Max(I("fire_damage")), Is.EqualTo(24f).Within(Tol));
            Assert.That(c[I("fire_damage")], Is.EqualTo(12f).Within(Tol));
        }

        [Test]
        public void Compile_IncreasedAndMore_ScaleBothEnds()
        {
            // 10-20 × 1.5 × 1.2 = 18-36
            var s = NewStats();
            s.AddRange(I("fire_damage"), 10f, 20f, Weapon);
            s.Add(I("fire_damage_inc"), 50f, Node);
            s.Add(I("fire_damage_more"), 20f, Ring);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c.Min(I("fire_damage")), Is.EqualTo(18f).Within(Tol));
            Assert.That(c.Max(I("fire_damage")), Is.EqualTo(36f).Within(Tol));
        }

        [Test]
        public void Compile_ClampedFactor_GivesZeroRange()
        {
            var s = NewStats();
            s.AddRange(I("fire_damage"), 10f, 20f, Weapon);
            s.Add(I("fire_damage_inc"), -150f, Node);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c.Min(I("fire_damage")), Is.EqualTo(0f));
            Assert.That(c.Max(I("fire_damage")), Is.EqualTo(0f));
        }

        [Test]
        public void Compile_RangeRequires_FollowsContext()
        {
            var s = NewStats();
            s.AddRange(I("spell_fire_damage"), 5f, 10f, Base);

            CompiledStats sheet = _compiler.Compile(s);
            Assert.That(sheet.Min(I("spell_fire_damage")), Is.EqualTo(0f));
            Assert.That(sheet.Max(I("spell_fire_damage")), Is.EqualTo(0f));

            CompiledStats spell = _compiler.Compile(s, _tags.ToSet("spell"));
            Assert.That(spell.Min(I("spell_fire_damage")), Is.EqualTo(5f).Within(Tol));
            Assert.That(spell.Max(I("spell_fire_damage")), Is.EqualTo(10f).Within(Tol));
        }

        [Test]
        public void MinMax_OnNonRangeStats_GiveTheValue()
        {
            var s = NewStats();
            s.Add(I("accuracy"), 50f, Base);
            s.Add(I("fork"), 1f, Node);
            s.Add(I("fire_damage_inc"), 30f, Node);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c.Min(I("accuracy")), Is.EqualTo(50f).Within(Tol));
            Assert.That(c.Max(I("accuracy")), Is.EqualTo(50f).Within(Tol));
            Assert.That(c.Max(I("fork")), Is.EqualTo(1f));
            Assert.That(c.Max(I("fire_damage_inc")), Is.EqualTo(30f).Within(Tol));
        }

        [Test]
        public void CompileInto_ClearsOldMaximums()
        {
            var first = NewStats();
            first.AddRange(I("fire_damage"), 10f, 20f, Weapon);
            var result = new CompiledStats(_reg);

            _compiler.CompileInto(first, result);
            _compiler.CompileInto(NewStats(), result);

            Assert.That(result.Max(I("fire_damage")), Is.EqualTo(0f));
        }

        [Test]
        public void StatEntry_ToString_ShowsRange()
        {
            Assert.That(new StatEntry(3, 10f, 20f, Weapon).ToString(), Is.EqualTo("#3 10-20 (Item:1)"));
            Assert.That(new StatEntry(3, 10f, Weapon).ToString(), Is.EqualTo("#3 10 (Item:1)"));
        }
    }
}