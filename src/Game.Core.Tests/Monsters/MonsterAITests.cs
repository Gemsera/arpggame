using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Monsters;
using Game.Core.Movement;
using NUnit.Framework;

namespace Game.Core.Tests.Monsters
{
    /// <summary>MonsterAI: noticing, picking a target, the leash, chasing to the approach distance, and the numbers.</summary>
    public class MonsterAITests
    {
        private const float Tolerance = 1e-5f;

        private static GroundVector V(float x, float z) => new GroundVector(x, z);

        private static readonly MonsterAIRules Rules = new MonsterAIRules(2, 0.9);

        // --- noticing ---

        [Test]
        public void CanNotice_WithinAggroRadius_EdgeIncluded()
        {
            Assert.That(MonsterAI.CanNotice(V(0, 0), V(3, 4), 5f), Is.True);
            Assert.That(MonsterAI.CanNotice(V(0, 0), V(3, 4), 6f), Is.True);
            Assert.That(MonsterAI.CanNotice(V(0, 0), V(3, 4), 4.9f), Is.False);
        }

        [TestCase(0f)]
        [TestCase(-5f)]
        [TestCase(float.NaN)]
        public void CanNotice_WithoutAggroRadius_Never(float aggroRadius)
        {
            Assert.That(MonsterAI.CanNotice(V(0, 0), V(0, 0), aggroRadius), Is.False);
        }

        [Test]
        public void CanNotice_NotFinitePositions_Never()
        {
            Assert.That(MonsterAI.CanNotice(V(0, 0), V(float.NaN, 0), 10f), Is.False);
            Assert.That(MonsterAI.CanNotice(V(float.PositiveInfinity, 0), V(0, 0), 10f), Is.False);
        }

        // --- picking ---

        [Test]
        public void IsBetterTarget_FirstCandidate_AlwaysWins()
        {
            Assert.That(MonsterAI.IsBetterTarget(100f, 7, false, 0f, 0), Is.True);
        }

        [Test]
        public void IsBetterTarget_Closer_Wins()
        {
            Assert.That(MonsterAI.IsBetterTarget(4f, 9, true, 9f, 1), Is.True);
            Assert.That(MonsterAI.IsBetterTarget(9f, 1, true, 4f, 9), Is.False);
        }

        [Test]
        public void IsBetterTarget_Tie_GoesToTheLowerKey()
        {
            Assert.That(MonsterAI.IsBetterTarget(4f, 2, true, 4f, 5), Is.True);
            Assert.That(MonsterAI.IsBetterTarget(4f, 5, true, 4f, 2), Is.False);
            Assert.That(MonsterAI.IsBetterTarget(4f, 5, true, 4f, 5), Is.False);
        }

        // --- leash ---

        [Test]
        public void ShouldDrop_BeyondTheLeash_EdgeKeeps()
        {
            Assert.That(MonsterAI.ShouldDrop(V(0, 0), V(3, 4), 5f), Is.False);
            Assert.That(MonsterAI.ShouldDrop(V(0, 0), V(3, 4.1f), 5f), Is.True);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        public void ShouldDrop_NoLeash_NeverDrops(float leash)
        {
            Assert.That(MonsterAI.ShouldDrop(V(0, 0), V(1000, 1000), leash), Is.False);
        }

        [Test]
        public void ShouldDrop_NotFinitePositions_Drops()
        {
            Assert.That(MonsterAI.ShouldDrop(V(0, 0), V(float.NaN, 0), 5f), Is.True);
        }

        // --- chasing ---

        [Test]
        public void ChaseIntent_WalksToTheApproachPoint_ShortOfTheTarget()
        {
            MoveIntent intent = MonsterAI.ChaseIntent(V(0, 0), V(0, 10), 4f);

            Assert.That(intent.Kind, Is.EqualTo(MoveIntentKind.Target));
            Assert.That(intent.Value.X, Is.EqualTo(0f).Within(Tolerance));
            Assert.That(intent.Value.Z, Is.EqualTo(6f).Within(Tolerance));
        }

        [Test]
        public void ChaseIntent_Diagonal_StopsOnTheLine()
        {
            MoveIntent intent = MonsterAI.ChaseIntent(V(0, 0), V(6, 8), 5f); // 10 away, stop 5 short

            Assert.That(intent.Value.X, Is.EqualTo(3f).Within(Tolerance));
            Assert.That(intent.Value.Z, Is.EqualTo(4f).Within(Tolerance));
        }

        [Test]
        public void ChaseIntent_AtOrInsideTheApproachDistance_Stands()
        {
            Assert.That(MonsterAI.ChaseIntent(V(0, 0), V(0, 4), 4f).Kind, Is.EqualTo(MoveIntentKind.None));
            Assert.That(MonsterAI.ChaseIntent(V(0, 0), V(0, 2), 4f).Kind, Is.EqualTo(MoveIntentKind.None));
        }

        [Test]
        public void ChaseIntent_NoApproachDistance_WalksRightUp()
        {
            MoveIntent intent = MonsterAI.ChaseIntent(V(0, 0), V(0, 10), 0f);

            Assert.That(intent.Kind, Is.EqualTo(MoveIntentKind.Target));
            Assert.That(intent.Value, Is.EqualTo(V(0, 10)));
        }

        [Test]
        public void ChaseIntent_NotFinite_Stands()
        {
            Assert.That(MonsterAI.ChaseIntent(V(0, 0), V(float.NaN, 1), 1f).Kind, Is.EqualTo(MoveIntentKind.None));
        }

        [Test]
        public void ChaseThenStep_ArrivesAtTheApproachDistance_AndStops()
        {
            // The AI and movement together, as the server runs them each tick: speed 3, 0.5 s per step.
            GroundVector self = V(0, 0);
            GroundVector target = V(0, 20);
            for (int tick = 0; tick < 40; tick++)
                self = GroundMotion.Step(self, MonsterAI.ChaseIntent(self, target, 18f), 3f, 0.5f);

            Assert.That(self.Z, Is.EqualTo(2f).Within(Tolerance));
            Assert.That(MonsterAI.ChaseIntent(self, target, 18f).Kind, Is.EqualTo(MoveIntentKind.None));
            Assert.That(MonsterAI.InReach(self, target, 20f), Is.True);
        }

        [Test]
        public void InReach_EdgeIncluded_NoReachNever()
        {
            Assert.That(MonsterAI.InReach(V(0, 0), V(3, 4), 5f), Is.True);
            Assert.That(MonsterAI.InReach(V(0, 0), V(3, 4), 4.9f), Is.False);
            Assert.That(MonsterAI.InReach(V(0, 0), V(0, 0), 0f), Is.False);
        }

        // --- numbers ---

        [Test]
        public void ApproachDistance_IsReachTimesTheFraction()
        {
            Assert.That(MonsterAI.ApproachDistance(20.0, Rules), Is.EqualTo(18.0).Within(1e-9));
        }

        [Test]
        public void ApproachDistance_EmptyRules_IsTheFullReach_NoReachIsZero()
        {
            Assert.That(MonsterAI.ApproachDistance(20.0, default), Is.EqualTo(20.0));
            Assert.That(MonsterAI.ApproachDistance(0.0, Rules), Is.EqualTo(0.0));
            Assert.That(MonsterAI.ApproachDistance(double.NaN, Rules), Is.EqualTo(0.0));
        }

        private static GameData Load(string monsters) => TestData.Load(new Dictionary<string, string>
        {
            ["tags"] = "{'tags': ['spell', 'projectile']}",
            ["stats"] = "{'stats': [" +
                "{'id': 'maximum_life', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'base_cast_time', 'kind': 'flat', 'stage': 'offence', 'decimals': 2, 'skill': true}]}",
            ["skills"] = TestSkills.File(TestSkills.Spell("bolt", stats: "{'stat': 'base_cast_time', 'value': 1}")),
            ["monster_levels"] = "{'columns': ['life', 'damage'], 'levels': [{'level': 1, 'life': 1, 'damage': 1}]}",
            ["monsters"] = "{'monsters': [" + monsters + "]}",
        });

        [Test]
        public void LeashRadius_OwnDeaggroRadius_Wins()
        {
            MonsterDefinition imp = Load("{'id': 'imp', 'aggro_radius': 10, 'deaggro_radius': 15}").Monsters[0];

            Assert.That(MonsterAI.LeashRadius(imp, Rules), Is.EqualTo(15.0));
        }

        [Test]
        public void LeashRadius_WithoutOne_IsAggroTimesTheMultiplier()
        {
            MonsterDefinition imp = Load("{'id': 'imp', 'aggro_radius': 10}").Monsters[0];

            Assert.That(MonsterAI.LeashRadius(imp, Rules), Is.EqualTo(20.0));
            Assert.That(MonsterAI.LeashRadius(imp, default), Is.EqualTo(0.0)); // no rules: never drops
        }

        [Test]
        public void LeashRadius_NoAggro_IsZero()
        {
            MonsterDefinition dummy = Load("{'id': 'dummy'}").Monsters[0];

            Assert.That(MonsterAI.LeashRadius(dummy, Rules), Is.EqualTo(0.0));
        }

        [Test]
        public void Reach_IsTheFirstSkillsReach_ZeroWithoutSkills()
        {
            GameData data = Load("{'id': 'imp', 'skills': [{'skill': 'bolt', 'level': 1}]}, {'id': 'dummy'}");

            Assert.That(MonsterAI.Reach(data.Monsters[data.Monsters.GetIndex("imp")]), Is.EqualTo(20.0)); // projectile max_distance
            Assert.That(MonsterAI.Reach(data.Monsters[data.Monsters.GetIndex("dummy")]), Is.EqualTo(0.0));
        }

        [Test]
        public void Numbers_NullDefinition_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => MonsterAI.LeashRadius(null!, Rules));
            Assert.Throws<ArgumentNullException>(() => MonsterAI.Reach(null!));
        }

        [Test]
        public void RepoData_EveryAggroingMonster_HasALeashAtLeastItsAggroRadius_AndApproachesInsideItsReach()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());
            MonsterAIRules rules = data.CombatRules.MonsterAI;

            foreach (MonsterDefinition def in data.Monsters.All)
            {
                if (!def.Aggroes)
                    continue;
                Assert.That(MonsterAI.LeashRadius(def, rules), Is.GreaterThanOrEqualTo(def.AggroRadius), def.Id);
                double reach = MonsterAI.Reach(def);
                Assert.That(MonsterAI.ApproachDistance(reach, rules), Is.GreaterThan(0.0).And.LessThanOrEqualTo(reach), def.Id);
            }
        }
    }
}
