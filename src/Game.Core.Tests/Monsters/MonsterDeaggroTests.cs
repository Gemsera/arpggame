using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Monsters;
using NUnit.Framework;

namespace Game.Core.Tests.Monsters
{
    /// <summary>deaggro_radius in monster data: optional, a finite number above 0, at least aggro_radius, only with aggro.</summary>
    public class MonsterDeaggroTests
    {
        private static GameData Load(string monsters) => TestData.Load(new Dictionary<string, string>
        {
            ["monster_levels"] = "{'columns': ['life', 'damage'], 'levels': [{'level': 1, 'life': 1, 'damage': 1}]}",
            ["monsters"] = "{'monsters': [" + monsters + "]}",
        });

        [Test]
        public void DeaggroRadius_Loads()
        {
            MonsterDefinition imp = Load("{'id': 'imp', 'aggro_radius': 10, 'deaggro_radius': 25.5}").Monsters[0];

            Assert.That(imp.DeaggroRadius, Is.EqualTo(25.5));
        }

        [Test]
        public void DeaggroRadius_EqualToAggro_IsAllowed()
        {
            Assert.That(Load("{'id': 'imp', 'aggro_radius': 10, 'deaggro_radius': 10}").Monsters[0].DeaggroRadius, Is.EqualTo(10.0));
        }

        [Test]
        public void NoDeaggroRadius_IsZero()
        {
            Assert.That(Load("{'id': 'imp', 'aggro_radius': 10}").Monsters[0].DeaggroRadius, Is.EqualTo(0.0));
            Assert.That(Load("{'id': 'dummy'}").Monsters[0].DeaggroRadius, Is.EqualTo(0.0));
        }

        [TestCase("{'id': 'imp', 'aggro_radius': 10, 'deaggro_radius': 0}", "'deaggro_radius' must be a finite number greater than 0")]
        [TestCase("{'id': 'imp', 'aggro_radius': 10, 'deaggro_radius': -5}", "'deaggro_radius' must be a finite number greater than 0")]
        [TestCase("{'id': 'imp', 'aggro_radius': 10, 'deaggro_radius': '20'}", "'deaggro_radius' must be a finite number greater than 0")]
        [TestCase("{'id': 'imp', 'aggro_radius': 10, 'deaggro_radius': 8}", "'deaggro_radius' (8) must be at least its 'aggro_radius' (10)")]
        [TestCase("{'id': 'imp', 'deaggro_radius': 20}", "'deaggro_radius' needs an 'aggro_radius'")]
        public void BadDeaggroRadius_IsReported(string monster, string expected)
        {
            var e = Assert.Throws<DataLoadException>(() => Load(monster));

            Assert.That(e!.Message, Does.StartWith("Monster data"));
            Assert.That(e.Errors, Has.Count.EqualTo(1), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain("monster 'imp': " + expected));
        }

        [Test]
        public void BadAggroRadius_IsReportedOnce_NotAgainForTheDeaggroRadius()
        {
            var e = Assert.Throws<DataLoadException>(() => Load("{'id': 'imp', 'aggro_radius': -1, 'deaggro_radius': 20}"));

            Assert.That(e!.Errors, Has.Count.EqualTo(1), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain("'aggro_radius' must be"));
        }

        [Test]
        public void RepoData_DeaggroRadii_AreAtLeastTheAggroRadii()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            foreach (MonsterDefinition def in data.Monsters.All)
            {
                if (def.DeaggroRadius > 0.0)
                    Assert.That(def.DeaggroRadius, Is.GreaterThanOrEqualTo(def.AggroRadius), def.Id);
            }
        }
    }
}
