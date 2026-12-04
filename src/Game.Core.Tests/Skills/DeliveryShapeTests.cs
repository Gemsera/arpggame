using System;
using System.Runtime.CompilerServices;
using Game.Core.Data;
using Game.Core.Skills;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Skills
{
    /// <summary>The delivery object in skill data: melee and projectile numbers, their checks, and the shape on compiled skills.</summary>
    public class DeliveryShapeTests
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

        private static DataLoadException Fails(string delivery, bool attack = true)
            => Assert.Throws<DataLoadException>(() => Load(attack
                ? TestSkills.Attack("zap", delivery: delivery)
                : TestSkills.Spell("zap", delivery: delivery)))!;

        // --- loading ---

        [Test]
        public void Melee_LoadsItsNumbers()
        {
            SkillDefinition s = Load(TestSkills.Attack("strike", delivery: "{'type': 'melee', 'range': 1.8, 'arc_degrees': 100}"));

            Assert.That(s.Delivery, Is.EqualTo(SkillDelivery.Melee));
            Assert.That(s.Shape.Type, Is.EqualTo(SkillDelivery.Melee));
            Assert.That(s.Shape.MeleeRange, Is.EqualTo(1.8));
            Assert.That(s.Shape.MeleeArcDegrees, Is.EqualTo(100.0));
            Assert.That(s.Shape.ProjectileSpeed, Is.EqualTo(0.0));
            Assert.That(s.Shape.ProjectileRadius, Is.EqualTo(0.0));
            Assert.That(s.Shape.ProjectileMaxDistance, Is.EqualTo(0.0));
            Assert.That(s.Shape.Reach, Is.EqualTo(1.8));
        }

        [Test]
        public void Projectile_LoadsItsNumbers()
        {
            SkillDefinition s = Load(TestSkills.Spell("bolt", delivery: "{'type': 'projectile', 'speed': 14, 'radius': 0.35, 'max_distance': 20}"));

            Assert.That(s.Delivery, Is.EqualTo(SkillDelivery.Projectile));
            Assert.That(s.Shape.ProjectileSpeed, Is.EqualTo(14.0));
            Assert.That(s.Shape.ProjectileRadius, Is.EqualTo(0.35));
            Assert.That(s.Shape.ProjectileMaxDistance, Is.EqualTo(20.0));
            Assert.That(s.Shape.MeleeRange, Is.EqualTo(0.0));
            Assert.That(s.Shape.MeleeArcDegrees, Is.EqualTo(0.0));
            Assert.That(s.Shape.Reach, Is.EqualTo(20.0));
        }

        [Test]
        public void Melee_FullCircle_IsAllowed()
        {
            Assert.That(Load(TestSkills.Attack("spin", delivery: "{'type': 'melee', 'range': 2, 'arc_degrees': 360}")).Shape.MeleeArcDegrees,
                        Is.EqualTo(360.0));
        }

        [Test]
        public void AnAttack_CanBeAProjectile_AndASpellMelee()
        {
            // Delivery doesn't depend on attack or spell: bows shoot, and a spell can strike in front.
            Assert.That(Load(TestSkills.Attack("shot", delivery: TestSkills.Projectile)).Delivery, Is.EqualTo(SkillDelivery.Projectile));
            Assert.That(Load(TestSkills.Spell("smite", delivery: TestSkills.Melee)).Delivery, Is.EqualTo(SkillDelivery.Melee));
        }

        // --- errors ---

        [TestCase("'melee'", "'delivery' must be an object with a 'type'")]
        [TestCase("5", "'delivery' must be an object with a 'type'")]
        [TestCase("[]", "'delivery' must be an object with a 'type'")]
        [TestCase("{'range': 1, 'arc_degrees': 90}", "'delivery.type' must be \"melee\" or \"projectile\"")]
        [TestCase("{'type': 'beam', 'range': 1, 'arc_degrees': 90}", "'delivery.type' must be \"melee\" or \"projectile\"")]
        [TestCase("{'type': 'Melee', 'range': 1, 'arc_degrees': 90}", "'delivery.type' must be \"melee\" or \"projectile\"")]
        [TestCase("{'type': 'melee', 'arc_degrees': 90}", "'delivery' is missing 'range'")]
        [TestCase("{'type': 'melee', 'range': 1}", "'delivery' is missing 'arc_degrees'")]
        [TestCase("{'type': 'melee', 'range': 0, 'arc_degrees': 90}", "'delivery.range' must be a finite number greater than 0")]
        [TestCase("{'type': 'melee', 'range': -1, 'arc_degrees': 90}", "'delivery.range' must be a finite number greater than 0")]
        [TestCase("{'type': 'melee', 'range': '1', 'arc_degrees': 90}", "'delivery.range' must be a finite number greater than 0")]
        [TestCase("{'type': 'melee', 'range': 1, 'arc_degrees': 0}", "'delivery.arc_degrees' must be a finite number greater than 0")]
        [TestCase("{'type': 'melee', 'range': 1, 'arc_degrees': 361}", "'delivery.arc_degrees' must be at most 360")]
        [TestCase("{'type': 'melee', 'range': 1, 'arc_degrees': 90, 'speed': 10}", "'speed' is for projectile delivery, not melee")]
        [TestCase("{'type': 'melee', 'range': 1, 'arc_degrees': 90, 'width': 2}", "unknown property 'width'")]
        public void BadMelee_IsReported(string delivery, string expected)
        {
            DataLoadException e = Fails(delivery);

            Assert.That(e.Errors, Has.Count.EqualTo(1), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain(expected));
        }

        [TestCase("{'type': 'projectile', 'radius': 0.5, 'max_distance': 20}", "'delivery' is missing 'speed'")]
        [TestCase("{'type': 'projectile', 'speed': 10, 'max_distance': 20}", "'delivery' is missing 'radius'")]
        [TestCase("{'type': 'projectile', 'speed': 10, 'radius': 0.5}", "'delivery' is missing 'max_distance'")]
        [TestCase("{'type': 'projectile', 'speed': 0, 'radius': 0.5, 'max_distance': 20}", "'delivery.speed' must be a finite number greater than 0")]
        [TestCase("{'type': 'projectile', 'speed': 10, 'radius': -0.5, 'max_distance': 20}", "'delivery.radius' must be a finite number greater than 0")]
        [TestCase("{'type': 'projectile', 'speed': 10, 'radius': 0.5, 'max_distance': 0}", "'delivery.max_distance' must be a finite number greater than 0")]
        [TestCase("{'type': 'projectile', 'speed': 10, 'radius': 0.5, 'max_distance': 20, 'range': 1}", "'range' is for melee delivery, not projectile")]
        [TestCase("{'type': 'projectile', 'speed': 10, 'radius': 0.5, 'max_distance': 20, 'arc_degrees': 90}", "'arc_degrees' is for melee delivery, not projectile")]
        public void BadProjectile_IsReported(string delivery, string expected)
        {
            DataLoadException e = Fails(delivery, attack: false);

            Assert.That(e.Errors, Has.Count.EqualTo(1), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain(expected));
        }

        [Test]
        public void EveryMissingNumber_IsReportedAtOnce()
        {
            DataLoadException e = Fails("{'type': 'projectile'}", attack: false);

            Assert.That(e.Errors, Has.Count.EqualTo(3));
        }

        // --- the struct ---

        [Test]
        public void Factories_CheckTheirNumbers()
        {
            Assert.That(DeliveryShape.Melee(1, 360).Type, Is.EqualTo(SkillDelivery.Melee));
            Assert.Throws<ArgumentOutOfRangeException>(() => DeliveryShape.Melee(0, 90));
            Assert.Throws<ArgumentOutOfRangeException>(() => DeliveryShape.Melee(double.PositiveInfinity, 90));
            Assert.Throws<ArgumentOutOfRangeException>(() => DeliveryShape.Melee(1, 360.5));
            Assert.Throws<ArgumentOutOfRangeException>(() => DeliveryShape.Melee(1, double.NaN));
            Assert.That(DeliveryShape.Projectile(1, 1, 1).Type, Is.EqualTo(SkillDelivery.Projectile));
            Assert.Throws<ArgumentOutOfRangeException>(() => DeliveryShape.Projectile(-1, 1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => DeliveryShape.Projectile(1, 0, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => DeliveryShape.Projectile(1, 1, double.NaN));
        }

        [Test]
        public void IsBlittable()
        {
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<DeliveryShape>(), Is.False);
        }

        // --- compiled skills and shipped data ---

        private static GameData RepoData() => GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

        [Test]
        public void CompiledSkills_CarryTheShape_UsableOrNot()
        {
            GameData data = RepoData();
            var compiler = new SkillCompiler(data);
            SkillDefinition strike = data.Skills[data.Skills.GetIndex("heavy_strike")];
            SkillDefinition fireball = data.Skills[data.Skills.GetIndex("fireball")];

            CompiledSkill unusable = compiler.Compile(new StatCollection(data.Stats), strike, 1, SkillBase.None); // no weapon
            CompiledSkill spell = compiler.Compile(new StatCollection(data.Stats), fireball, 1, SkillBase.None);

            Assert.That(unusable.Usable, Is.False);
            Assert.That(unusable.Shape.MeleeRange, Is.EqualTo(strike.Shape.MeleeRange));
            Assert.That(spell.Usable, Is.True);
            Assert.That(spell.Shape.ProjectileSpeed, Is.EqualTo(fireball.Shape.ProjectileSpeed));
            Assert.That(spell.Shape.Type, Is.EqualTo(SkillDelivery.Projectile));
        }

        [Test]
        public void RepoData_BothSkills_HaveAShape()
        {
            GameData data = RepoData();
            SkillDefinition strike = data.Skills[data.Skills.GetIndex("heavy_strike")];
            SkillDefinition fireball = data.Skills[data.Skills.GetIndex("fireball")];

            Assert.That(strike.Shape.Type, Is.EqualTo(SkillDelivery.Melee));
            Assert.That(strike.Shape.MeleeRange, Is.GreaterThan(0.0));
            Assert.That(strike.Shape.MeleeArcDegrees, Is.GreaterThan(0.0).And.LessThanOrEqualTo(360.0));
            Assert.That(fireball.Shape.Type, Is.EqualTo(SkillDelivery.Projectile));
            Assert.That(fireball.Shape.ProjectileSpeed, Is.GreaterThan(0.0));
            Assert.That(fireball.Shape.ProjectileRadius, Is.GreaterThan(0.0));
            Assert.That(fireball.Shape.ProjectileMaxDistance, Is.GreaterThan(0.0));
        }

        [Test]
        public void RepoData_EverySkill_HasAShapeMatchingItsDelivery()
        {
            foreach (SkillDefinition s in RepoData().Skills.All)
            {
                Assert.That(s.Shape.Reach, Is.GreaterThan(0.0), s.Id);
                Assert.That(s.Shape.Type, Is.EqualTo(s.Delivery), s.Id);
            }
        }
    }
}
