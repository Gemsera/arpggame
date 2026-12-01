using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    public class StatRegistryBuilderTests
    {
        private static StatRecord R(string id, string kind = "flat", string stage = "defences",
                                    string target = null, string source = "test.json")
            => new StatRecord(id, kind, stage, target, source);

        private static StatRegistry Build(params StatRecord[] records)
        {
            var builder = new StatRegistryBuilder();
            foreach (StatRecord r in records)
                builder.Add(r);
            return builder.Build();
        }

        private static DataLoadException BuildFails(params StatRecord[] records)
            => Assert.Throws<DataLoadException>(() => Build(records));

        [Test]
        public void Indices_FollowOrdinalIdOrder_NotInputOrder()
        {
            StatRegistry reg = Build(R("life"), R("armour"), R("evasion"));

            Assert.That(reg.Count, Is.EqualTo(3));
            Assert.That(reg.GetIndex("armour"), Is.EqualTo(0));
            Assert.That(reg.GetIndex("evasion"), Is.EqualTo(1));
            Assert.That(reg.GetIndex("life"), Is.EqualTo(2));
            Assert.That(reg[2].Index, Is.EqualTo(2));
        }

        [Test]
        public void Definition_HasParsedKindAndStage()
        {
            StatRegistry reg = Build(R("strength", "flat", "attributes"), R("projectiles_fork", "flag", "offence"));

            StatDefinition str = reg[reg.GetIndex("strength")];
            Assert.That(str.Kind, Is.EqualTo(StatKind.Flat));
            Assert.That(str.Stage, Is.EqualTo(StatStage.Attributes));
            Assert.That(str.HasTarget, Is.False);

            StatDefinition fork = reg[reg.GetIndex("projectiles_fork")];
            Assert.That(fork.Kind, Is.EqualTo(StatKind.Flag));
            Assert.That(fork.Stage, Is.EqualTo(StatStage.Offence));
        }

        [TestCase("increased")]
        [TestCase("more")]
        public void ScalingStat_LinksToTargetIndex(string kind)
        {
            StatRegistry reg = Build(R("armour_scale", kind, target: "armour"), R("armour"));

            StatDefinition scale = reg[reg.GetIndex("armour_scale")];
            Assert.That(scale.HasTarget, Is.True);
            Assert.That(scale.TargetIndex, Is.EqualTo(reg.GetIndex("armour")));
        }

        [Test]
        public void Lookup_UnknownId()
        {
            StatRegistry reg = Build(R("life"));

            Assert.That(reg.TryGetIndex("mana", out _), Is.False);
            Assert.That(reg.TryGetIndex(null, out _), Is.False);
            Assert.Throws<KeyNotFoundException>(() => reg.GetIndex("mana"));
        }

        [Test]
        public void Empty_BuildsEmptyRegistry()
        {
            Assert.That(Build().Count, Is.EqualTo(0));
        }

        [Test]
        public void Duplicate_ReportsBothSources()
        {
            var ex = BuildFails(R("life", source: "a.json"), R("life", source: "b.json"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("b.json").And.Contain("a.json").And.Contain("duplicate"));
        }

        [TestCase("")]
        [TestCase("Life")]
        [TestCase("fire damage")]
        [TestCase("life-regen")]
        public void InvalidId_Fails(string id)
        {
            var ex = BuildFails(R(id));
            Assert.That(ex.Errors[0], Does.Contain("invalid stat id"));
        }

        [TestCase("Flat")]
        [TestCase("additive")]
        public void UnknownKind_Fails(string kind)
        {
            var ex = BuildFails(R("life", kind));
            Assert.That(ex.Errors[0], Does.Contain("unknown kind"));
        }

        [TestCase("defense")]
        public void UnknownStage_Fails(string stage)
        {
            var ex = BuildFails(R("life", stage: stage));
            Assert.That(ex.Errors[0], Does.Contain("unknown stage"));
        }

        [TestCase("increased")]
        [TestCase("more")]
        public void ScalingStat_WithoutTarget_Fails(string kind)
        {
            var ex = BuildFails(R("life_scale", kind));
            Assert.That(ex.Errors[0], Does.Contain("need a target"));
        }

        [TestCase("flat")]
        [TestCase("flag")]
        public void NonScalingStat_WithTarget_Fails(string kind)
        {
            var ex = BuildFails(R("life"), R("other", kind, target: "life"));
            Assert.That(ex.Errors[0], Does.Contain("can't have a target"));
        }

        [Test]
        public void UnknownTarget_Fails()
        {
            var ex = BuildFails(R("life_inc", "increased", target: "lfe"));
            Assert.That(ex.Errors[0], Does.Contain("unknown target 'lfe'"));
        }

        [Test]
        public void TargetNotFlat_Fails()
        {
            var ex = BuildFails(
                R("life"),
                R("life_inc", "increased", target: "life"),
                R("life_inc_more", "more", target: "life_inc"));
            Assert.That(ex.Errors[0], Does.Contain("must be a flat stat"));
        }

        [Test]
        public void TargetInOtherStage_Fails()
        {
            var ex = BuildFails(R("strength", stage: "attributes"), R("strength_inc", "increased", "defences", "strength"));
            Assert.That(ex.Errors[0], Does.Contain("stage Attributes"));
        }

        [Test]
        public void CollectsAllErrors_NotJustFirst()
        {
            var ex = BuildFails(R("BAD"), R("life", "nope"), R("armour_inc", "increased", target: "armour"));
            Assert.That(ex.Errors, Has.Count.EqualTo(3));
        }
    }
}