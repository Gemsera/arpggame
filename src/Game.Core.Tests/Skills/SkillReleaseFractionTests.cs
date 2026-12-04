using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Skills;
using NUnit.Framework;

namespace Game.Core.Tests.Skills
{
    /// <summary>release_fraction in skill data: optional, above 0 and at most 1.</summary>
    public class SkillReleaseFractionTests
    {
        private static SkillRegistry Load(string extra) => TestData.Load(new Dictionary<string, string>
        {
            ["tags"] = "{'tags': ['spell', 'projectile']}",
            ["skills"] = TestSkills.File(TestSkills.Skill("bolt", TestSkills.SpellTags, TestSkills.Projectile, extra: extra)),
        }).Skills;

        [TestCase(", 'release_fraction': 0.35", 0.35)]
        [TestCase(", 'release_fraction': 1", 1.0)]
        [TestCase("", 0.0)]
        public void Loads(string extra, double expected)
        {
            Assert.That(Load(extra)[0].ReleaseFraction, Is.EqualTo(expected));
        }

        [TestCase(", 'release_fraction': 0")]
        [TestCase(", 'release_fraction': -0.2")]
        [TestCase(", 'release_fraction': 1.01")]
        [TestCase(", 'release_fraction': '0.5'")]
        [TestCase(", 'release_fraction': [0.5]")]
        public void BadReleaseFraction_IsReported(string extra)
        {
            var e = Assert.Throws<DataLoadException>(() => Load(extra));

            Assert.That(e!.Message, Does.StartWith("Skill data"));
            Assert.That(e.Errors, Has.Count.EqualTo(1), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain("skill 'bolt': 'release_fraction' must be a number above 0 and at most 1"));
        }

        [Test]
        public void RepoData_ReleaseFractions_AreUnsetOrInRange()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            foreach (SkillDefinition skill in data.Skills.All)
                Assert.That(skill.ReleaseFraction, Is.EqualTo(0.0).Or.InRange(double.Epsilon, 1.0), skill.Id);
        }
    }
}
