using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Loot;
using Game.Core.Monsters;
using Game.Core.Movement;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Movement
{
    /// <summary>GroundMotion: direction and target steps, untrusted intents, and speed from the movement_speed stat.</summary>
    public class GroundMotionTests
    {
        private const float Tolerance = 1e-5f;

        private static GroundVector V(float x, float z) => new GroundVector(x, z);

        private static void AssertNear(GroundVector actual, float x, float z)
        {
            Assert.That(actual.X, Is.EqualTo(x).Within(Tolerance), "X");
            Assert.That(actual.Z, Is.EqualTo(z).Within(Tolerance), "Z");
        }

        // --- direction ---

        [Test]
        public void Direction_MovesSpeedTimesDeltaTime()
        {
            GroundVector next = GroundMotion.Step(V(1, 2), MoveIntent.Toward(V(0, 1)), 4f, 0.5f);

            AssertNear(next, 1, 4);
        }

        [Test]
        public void Direction_LongerThanOne_IsClampedToFullSpeed()
        {
            GroundVector next = GroundMotion.Step(V(0, 0), MoveIntent.Toward(V(1, 1)), 4f, 1f);

            Assert.That(next.Length, Is.EqualTo(4f).Within(Tolerance));
            AssertNear(next, 4f / MathF.Sqrt(2f), 4f / MathF.Sqrt(2f));
        }

        [Test]
        public void Direction_ShorterThanOne_MovesProportionallySlower()
        {
            GroundVector next = GroundMotion.Step(V(0, 0), MoveIntent.Toward(V(0.5f, 0)), 4f, 1f);

            AssertNear(next, 2, 0);
        }

        [Test]
        public void Direction_Huge_IsStillClampedToFullSpeed()
        {
            GroundVector next = GroundMotion.Step(V(0, 0), MoveIntent.Toward(V(float.MaxValue, float.MaxValue)), 4f, 1f);

            AssertNear(next, 4f / MathF.Sqrt(2f), 4f / MathF.Sqrt(2f));
        }

        [TestCase(float.NaN, 0f)]
        [TestCase(0f, float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity, 1f)]
        public void Direction_NotFinite_DoesntMove(float x, float z)
        {
            GroundVector next = GroundMotion.Step(V(3, 3), MoveIntent.Toward(V(x, z)), 4f, 1f);

            AssertNear(next, 3, 3);
        }

        [Test]
        public void None_DoesntMove()
        {
            Assert.That(GroundMotion.Step(V(3, 3), MoveIntent.None, 4f, 1f), Is.EqualTo(V(3, 3)));
        }

        [Test]
        public void UnknownKind_DoesntMove()
        {
            var intent = new MoveIntent((MoveIntentKind)200, V(1, 0));

            Assert.That(GroundMotion.Step(V(3, 3), intent, 4f, 1f), Is.EqualTo(V(3, 3)));
        }

        [TestCase(0f, 1f)]
        [TestCase(-4f, 1f)]
        [TestCase(float.NaN, 1f)]
        [TestCase(float.PositiveInfinity, 1f)]
        [TestCase(4f, 0f)]
        [TestCase(4f, -1f)]
        [TestCase(4f, float.NaN)]
        [TestCase(float.MaxValue, float.MaxValue)]
        public void BadSpeedOrDeltaTime_DoesntMove(float speed, float deltaTime)
        {
            Assert.That(GroundMotion.Step(V(3, 3), MoveIntent.Toward(V(1, 0)), speed, deltaTime), Is.EqualTo(V(3, 3)));
        }

        [Test]
        public void NotFinitePosition_IsReturnedUnchanged()
        {
            GroundVector next = GroundMotion.Step(V(float.NaN, 0), MoveIntent.Toward(V(1, 0)), 4f, 1f);

            Assert.That(float.IsNaN(next.X), Is.True);
        }

        // --- target ---

        [Test]
        public void Target_MovesInAStraightLine_AtSpeed()
        {
            GroundVector next = GroundMotion.Step(V(0, 0), MoveIntent.To(V(3, 4)), 4f, 0.5f); // 2 of 5 units

            AssertNear(next, 1.2f, 1.6f);
        }

        [Test]
        public void Target_InReach_IsReachedExactly_NotOvershot()
        {
            GroundVector next = GroundMotion.Step(V(0, 0), MoveIntent.To(V(3, 4)), 4f, 2f); // could go 8, only 5 needed

            Assert.That(next, Is.EqualTo(V(3, 4)));
        }

        [Test]
        public void Target_Reached_StaysThere()
        {
            Assert.That(GroundMotion.Step(V(3, 4), MoveIntent.To(V(3, 4)), 4f, 1f), Is.EqualTo(V(3, 4)));
        }

        [Test]
        public void Target_SeveralSteps_ArriveAndStop()
        {
            GroundVector position = V(0, 0);
            for (int i = 0; i < 10; i++)
                position = GroundMotion.Step(position, MoveIntent.To(V(0, 10)), 4f, 1f);

            Assert.That(position, Is.EqualTo(V(0, 10)));
        }

        [Test]
        public void Target_NotFinite_DoesntMove()
        {
            Assert.That(GroundMotion.Step(V(3, 3), MoveIntent.To(V(float.NaN, 1)), 4f, 1f), Is.EqualTo(V(3, 3)));
        }

        [Test]
        public void Target_TooFarToMeasure_DoesntMove()
        {
            GroundVector next = GroundMotion.Step(V(-float.MaxValue, 0), MoveIntent.To(V(float.MaxValue, 0)), 4f, 1f);

            Assert.That(next, Is.EqualTo(V(-float.MaxValue, 0)));
        }

        // --- clamp ---

        [Test]
        public void ClampDirection_KeepsShortDirections_AndNormalizesLongOnes()
        {
            Assert.That(GroundMotion.ClampDirection(V(0.3f, 0.4f)), Is.EqualTo(V(0.3f, 0.4f)));
            AssertNear(GroundMotion.ClampDirection(V(3, 4)), 0.6f, 0.8f);
            Assert.That(GroundMotion.ClampDirection(V(float.NaN, 1)), Is.EqualTo(GroundVector.Zero));
        }

        // --- speed from stats ---

        private static readonly StatSource Buff = new StatSource(StatSourceKind.Buff, 1);

        private static GameData LoadWithMovement() => TestData.Load(new Dictionary<string, string>
        {
            ["stats"] = "{'stats': [" +
                "{'id': 'movement_speed', 'kind': 'flat', 'stage': 'defences', 'decimals': 2}," +
                "{'id': 'movement_speed_increased_percent', 'kind': 'increased', 'stage': 'defences', 'target': 'movement_speed'}]}",
            ["monster_levels"] = "{'columns': ['life', 'damage'], 'levels': [{'level': 1, 'life': 1, 'damage': 1}]}",
            ["monsters"] = "{'monsters': [{'id': 'imp', 'stats': [{'stat': 'movement_speed', 'value': 3}]}]}",
        });

        [Test]
        public void SpeedFrom_ReadsMovementSpeed()
        {
            GameData data = LoadWithMovement();
            var imp = new Monster(data, "imp", 1, MonsterRarity.Normal);

            Assert.That(GroundMotion.SpeedFrom(imp.Stats, CombatStatIndices.Create(data.Stats)), Is.EqualTo(3f));
        }

        [Test]
        public void SpeedFrom_IncludesIncreasedMovementSpeed()
        {
            GameData data = LoadWithMovement();
            var imp = new Monster(data, "imp", 1, MonsterRarity.Normal);
            imp.SetStatSource(Buff, new[] { StatGrant.Plain(data.Stats.GetIndex("movement_speed_increased_percent"), -50f) });

            Assert.That(GroundMotion.SpeedFrom(imp.Stats, CombatStatIndices.Create(data.Stats)), Is.EqualTo(1.5f));
        }

        [Test]
        public void SpeedFrom_SlowedBelowZero_IsZero()
        {
            GameData data = LoadWithMovement();
            var imp = new Monster(data, "imp", 1, MonsterRarity.Normal);
            imp.SetStatSource(Buff, new[] { StatGrant.Plain(data.Stats.GetIndex("movement_speed_increased_percent"), -150f) });

            Assert.That(GroundMotion.SpeedFrom(imp.Stats, CombatStatIndices.Create(data.Stats)), Is.EqualTo(0f));
        }

        [Test]
        public void SpeedFrom_WithoutTheStat_IsZero()
        {
            GameData data = TestData.Load(new Dictionary<string, string>());

            Assert.That(GroundMotion.SpeedFrom(new CompiledStats(data.Stats), CombatStatIndices.Create(data.Stats)), Is.EqualTo(0f));
        }

        [Test]
        public void SpeedFrom_NullStats_Throws()
        {
            GameData data = LoadWithMovement();

            Assert.Throws<ArgumentNullException>(() => GroundMotion.SpeedFrom(null!, CombatStatIndices.Create(data.Stats)));
        }
    }
}
