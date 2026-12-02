using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    public class StatMultiTargetTests
    {
        private const float Tol = 1e-4f;

        private static readonly StatSource Base = new StatSource(StatSourceKind.Base, 0);
        private static readonly StatSource Gear = new StatSource(StatSourceKind.Item, 1);
        private static readonly StatSource Node = new StatSource(StatSourceKind.Passive, 1);

        private static string J(string s) => s.Replace('\'', '"');

        private TagRegistry _tags;
        private StatRegistry _reg;
        private StatCompiler _compiler;

        [SetUp]
        public void SetUp()
        {
            _tags = TagDataLoader.Load(new[] { new DataFile("tags.json", "{\"tags\": [\"spell\"]}") });

            var b = new StatRegistryBuilder(_tags);
            // 2 decimals, so scaled values such as 5.2 and 10.56 survive the compiler's rounding.
            b.Add(Decimals2("fire", "range"));
            b.Add(Decimals2("cold", "range"));
            b.Add(Single("accuracy", "flat"));
            b.Add(Single("fire_inc", "increased", "fire"));
            b.Add(Multi("elemental_inc", "increased", "fire", "cold"));
            b.Add(Multi("elemental_more", "more", "fire", "cold"));
            b.Add(StatRecord.WithTargets("spell_elemental_inc", "increased", "offence",
                                         new[] { "fire", "cold" }, new[] { "spell" }, "test"));
            b.Add(Multi("mixed_inc", "increased", "fire", "accuracy"));
            _reg = b.Build();
            _compiler = new StatCompiler(_reg);
        }

        private static StatRecord Single(string id, string kind, string target = null)
            => new StatRecord(id, kind, "offence", target, "test");

        private static StatRecord Decimals2(string id, string kind)
            => StatRecord.WithTargets(id, kind, "offence", null, null, "test", decimals: 2);

        private static StatRecord Multi(string id, string kind, params string[] targets)
            => StatRecord.WithTargets(id, kind, "offence", targets, null, "test");

        private int I(string id) => _reg.GetIndex(id);

        private StatCollection FireAndCold()
        {
            var s = new StatCollection(_reg);
            s.AddRange(I("fire"), 10f, 20f, Base);
            s.AddRange(I("cold"), 4f, 8f, Base);
            return s;
        }

        // --- record ---

        [Test]
        public void Record_SingleTarget_IsListOfOne()
        {
            var r = new StatRecord("a", "increased", "offence", "b", "test");
            Assert.That(r.Targets, Is.EqualTo(new[] { "b" }));
            Assert.That(r.Target, Is.EqualTo("b"));
        }

        [TestCase("")]
        [TestCase("")]
        public void Record_NoTarget_IsEmpty(string target)
        {
            var r = new StatRecord("a", "flat", "offence", target, "test");
            Assert.That(r.Targets, Is.Empty);
            Assert.That(r.Target, Is.Null);
        }

        // --- builder ---

        [Test]
        public void Builder_LinksAllTargets_InOrder()
        {
            StatDefinition def = _reg[I("elemental_inc")];
            Assert.That(def.TargetIndices, Is.EqualTo(new[] { I("fire"), I("cold") }));
            Assert.That(def.TargetIndex, Is.EqualTo(I("fire")));
            Assert.That(def.HasTarget, Is.True);
        }

        [Test]
        public void Builder_NonScalingStat_HasNoTargets()
        {
            Assert.That(_reg[I("accuracy")].TargetIndices, Is.Empty);
            Assert.That(_reg[I("accuracy")].TargetIndex, Is.EqualTo(StatDefinition.NoTarget));
            Assert.That(_reg[I("accuracy")].HasTarget, Is.False);
        }

        private static DataLoadException BuildFails(params StatRecord[] records)
        {
            var b = new StatRegistryBuilder();
            foreach (StatRecord r in records)
                b.Add(r);
            return Assert.Throws<DataLoadException>(() => b.Build());
        }

        [Test]
        public void Builder_OneUnknownTarget_ReportsIt()
        {
            var ex = BuildFails(Single("fire", "range"), Multi("ele", "increased", "fire", "cld"));
            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("unknown target 'cld'"));
        }

        [Test]
        public void Builder_DuplicateTarget_Fails()
        {
            var ex = BuildFails(Single("fire", "range"), Multi("ele", "increased", "fire", "fire"));
            Assert.That(ex.Errors[0], Does.Contain("listed twice"));
        }

        [Test]
        public void Builder_EachTargetChecked_ForKindAndStage()
        {
            var ex = BuildFails(
                Single("fire", "range"),
                new StatRecord("strength", "flat", "attributes", null, "test"),
                Single("fork", "flag"),
                Multi("ele", "increased", "fire", "strength", "fork"));

            Assert.That(ex.Errors, Has.Count.EqualTo(2));
            Assert.That(ex.Errors, Has.Some.Contains("'strength' is in stage Attributes"));
            Assert.That(ex.Errors, Has.Some.Contains("'fork' must be a flat stat"));
        }

        [Test]
        public void Builder_EmptyTargetList_NeedsATarget()
        {
            var ex = BuildFails(Single("fire", "range"), Multi("ele", "increased"));
            Assert.That(ex.Errors[0], Does.Contain("need a target"));
        }

        [Test]
        public void Builder_NonScalingStat_WithTargets_Fails()
        {
            var ex = BuildFails(Single("fire", "range"), Multi("other", "flat", "fire"));
            Assert.That(ex.Errors[0], Does.Contain("can't have a target"));
        }

        // --- reader ---

        private static IReadOnlyList<StatRecord> Read(string json) => StatJsonReader.Read(J(json), "stats.json");

        [Test]
        public void Reader_TargetArray()
        {
            var records = Read("{'stats': [{'id': 'ele', 'kind': 'increased', 'stage': 'offence', 'target': ['fire', 'cold']}]}");
            Assert.That(records[0].Targets, Is.EqualTo(new[] { "fire", "cold" }));
        }

        [Test]
        public void Reader_TargetString_StillWorks()
        {
            var records = Read("{'stats': [{'id': 'f', 'kind': 'increased', 'stage': 'offence', 'target': 'fire'}]}");
            Assert.That(records[0].Targets, Is.EqualTo(new[] { "fire" }));
        }

        [TestCase("1")]
        [TestCase("['fire', 2]")]
        [TestCase("{}")]
        public void Reader_BadTarget_Fails(string target)
        {
            var ex = Assert.Throws<DataLoadException>(() =>
                Read("{'stats': [{'id': 'ele', 'kind': 'increased', 'stage': 'offence', 'target': " + target + "}]}"));
            Assert.That(ex.Errors[0], Does.Contain("'target' must be a string or an array of strings"));
        }

        [Test]
        public void Loader_EndToEnd()
        {
            StatRegistry reg = StatDataLoader.Load(new[]
            {
                new DataFile("stats/a.json", J(
                    "{'stats': [" +
                    "{'id': 'fire', 'kind': 'range', 'stage': 'offence'}," +
                    "{'id': 'cold', 'kind': 'range', 'stage': 'offence'}," +
                    "{'id': 'ele', 'kind': 'increased', 'stage': 'offence', 'target': ['fire', 'cold']}]}")),
            });

            Assert.That(reg[reg.GetIndex("ele")].TargetIndices,
                        Is.EqualTo(new[] { reg.GetIndex("fire"), reg.GetIndex("cold") }));
        }

        // --- compiler ---

        [Test]
        public void Increased_AppliesToEveryTarget()
        {
            var s = FireAndCold();
            s.Add(I("elemental_inc"), 50f, Node);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c.Min(I("fire")), Is.EqualTo(15f).Within(Tol));
            Assert.That(c.Max(I("fire")), Is.EqualTo(30f).Within(Tol));
            Assert.That(c.Min(I("cold")), Is.EqualTo(6f).Within(Tol));
            Assert.That(c.Max(I("cold")), Is.EqualTo(12f).Within(Tol));
        }

        [Test]
        public void Increased_SumsWithSingleTargetIncreased()
        {
            // fire: 10-20 × (1 + 0.5 + 0.3); cold: 4-8 × (1 + 0.3)
            var s = FireAndCold();
            s.Add(I("fire_inc"), 50f, Gear);
            s.Add(I("elemental_inc"), 30f, Node);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c.Min(I("fire")), Is.EqualTo(18f).Within(Tol));
            Assert.That(c.Min(I("cold")), Is.EqualTo(5.2f).Within(Tol));
        }

        [Test]
        public void More_AppliesToEveryTarget()
        {
            var s = FireAndCold();
            s.Add(I("elemental_more"), 20f, Gear);
            s.Add(I("elemental_more"), 10f, Node);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c.Max(I("fire")), Is.EqualTo(26.4f).Within(Tol));
            Assert.That(c.Max(I("cold")), Is.EqualTo(10.56f).Within(Tol));
            Assert.That(c[I("elemental_more")], Is.EqualTo(32f).Within(Tol));
        }

        [Test]
        public void MultiTarget_Requires_FollowsContext()
        {
            var s = FireAndCold();
            s.Add(I("spell_elemental_inc"), 100f, Node);

            Assert.That(_compiler.Compile(s).Min(I("cold")), Is.EqualTo(4f).Within(Tol));
            Assert.That(_compiler.Compile(s, _tags.ToSet("spell")).Min(I("cold")), Is.EqualTo(8f).Within(Tol));
        }

        [Test]
        public void MixedFlatAndRangeTargets()
        {
            var s = FireAndCold();
            s.Add(I("accuracy"), 100f, Base);
            s.Add(I("mixed_inc"), 50f, Node);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c[I("accuracy")], Is.EqualTo(150f).Within(Tol));
            Assert.That(c.Max(I("fire")), Is.EqualTo(30f).Within(Tol));
            Assert.That(c.Max(I("cold")), Is.EqualTo(8f).Within(Tol));
        }
    }
}