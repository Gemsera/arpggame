using System;
using Game.Core.Data;
using Game.Core.Skills;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Skills
{
    /// <summary>max_targets on melee delivery: optional, a whole number of 1 or more, default 1; not for projectiles.</summary>
    public class MeleeMaxTargetsTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private static readonly TagRegistry SkillTags = TagDataLoader.Load(new[]
            { new DataFile("tags/core.json", J("{'tags': ['attack', 'spell', 'melee', 'projectile', 'physical']}")) });

        private static readonly TagRegistry ItemTags = TagDataLoader.Load(new[]
            { new DataFile("item_tags/core.json", J("{'tags': ['melee_weapon']}")) }, "Item tag");

        private static readonly StatRegistry Stats = StatDataLoader.Load(new[] { new DataFile("stats/core.json", J("{'stats': [" +
            "{'id': 'base_cast_time', 'kind': 'flat', 'stage': 'offence', 'decimals': 2, 'skill': true}]}")) });

        private static SkillDefinition Load(string skill)
            => SkillLoader.Load(new[] { new DataFile("skills/a.json", J(TestSkills.File(skill))) }, Stats, SkillTags, ItemTags)[0];

        private static string Melee(string maxTargets)
            => "{'type': 'melee', 'range': 1.8, 'arc_degrees': 100" + (maxTargets != null ? ", 'max_targets': " + maxTargets : "") + "}";

        [TestCase(null, 1)]
        [TestCase("1", 1)]
        [TestCase("3", 3)]
        public void MaxTargets_Loads_DefaultingToOne(string? maxTargets, int expected)
        {
            Assert.That(Load(TestSkills.Attack("cleave", delivery: Melee(maxTargets))).Shape.MeleeMaxTargets, Is.EqualTo(expected));
        }

        [TestCase("0")]
        [TestCase("-2")]
        [TestCase("1.5")]
        [TestCase("'3'")]
        [TestCase("3000000000")]
        public void BadMaxTargets_IsReported(string maxTargets)
        {
            var e = Assert.Throws<DataLoadException>(() => Load(TestSkills.Attack("cleave", delivery: Melee(maxTargets))));

            Assert.That(e!.Errors, Has.Count.EqualTo(1), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain("skill 'cleave': 'delivery.max_targets' must be a whole number, 1 or more"));
        }

        [Test]
        public void MaxTargets_OnAProjectile_IsRefused()
        {
            var e = Assert.Throws<DataLoadException>(() => Load(TestSkills.Spell("bolt",
                delivery: "{'type': 'projectile', 'speed': 10, 'radius': 0.5, 'max_distance': 20, 'max_targets': 2}")));

            Assert.That(e!.Errors, Has.Count.EqualTo(1));
            Assert.That(e.Errors[0], Does.Contain("'max_targets' is for melee delivery, not projectile"));
        }

        [Test]
        public void Projectile_HasNoMaxTargets()
        {
            Assert.That(Load(TestSkills.Spell("bolt")).Shape.MeleeMaxTargets, Is.EqualTo(0));
        }

        [Test]
        public void MeleeFactory_ChecksMaxTargets()
        {
            Assert.That(DeliveryShape.Melee(1.5, 90).MeleeMaxTargets, Is.EqualTo(1));
            Assert.That(DeliveryShape.Melee(1.5, 90, 4).MeleeMaxTargets, Is.EqualTo(4));
            Assert.Throws<ArgumentOutOfRangeException>(() => DeliveryShape.Melee(1.5, 90, 0));
        }

        [Test]
        public void CompiledSkill_CarriesMaxTargets()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            foreach (SkillDefinition skill in data.Skills.All)
            {
                if (skill.Delivery == SkillDelivery.Melee)
                    Assert.That(skill.Shape.MeleeMaxTargets, Is.GreaterThanOrEqualTo(1), skill.Id);
            }
        }
    }
}
