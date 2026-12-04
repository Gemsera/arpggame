using Game.Core.Movement;
using Game.Core.Skills;
using NUnit.Framework;

namespace Game.Core.Tests.Skills
{
    /// <summary>ProjectileMath: launch direction, straight steps, the clamped last step, and spent projectiles.</summary>
    public class ProjectileMathTests
    {
        private const float Tolerance = 1e-5f;

        private static GroundVector V(float x, float z) => new GroundVector(x, z);

        private static void AssertNear(GroundVector actual, float x, float z)
        {
            Assert.That(actual.X, Is.EqualTo(x).Within(Tolerance), "X");
            Assert.That(actual.Z, Is.EqualTo(z).Within(Tolerance), "Z");
        }

        // --- launch direction ---

        [Test]
        public void LaunchDirection_PointsAtTheAim_NormalizedToOne()
        {
            AssertNear(ProjectileMath.LaunchDirection(V(1, 1), V(4, 5), V(0, 1)), 0.6f, 0.8f);
        }

        [Test]
        public void LaunchDirection_AimOnTheCaster_UsesTheFacing()
        {
            AssertNear(ProjectileMath.LaunchDirection(V(1, 1), V(1, 1), V(-2, 0)), -1f, 0f);
        }

        [Test]
        public void LaunchDirection_NoAimNoFacing_IsPlusZ()
        {
            AssertNear(ProjectileMath.LaunchDirection(V(1, 1), V(float.NaN, 0), V(0, 0)), 0f, 1f);
        }

        // --- steps ---

        [Test]
        public void Step_MovesSpeedTimesDeltaTime_AndUsesUpDistance()
        {
            ProjectileStep step = ProjectileMath.Step(V(0, 0), V(0, 1), 14f, 20f, 0.5f);

            AssertNear(step.Position, 0f, 7f);
            Assert.That(step.Remaining, Is.EqualTo(13f).Within(Tolerance));
            Assert.That(step.Expired, Is.False);
        }

        [Test]
        public void Step_LastStep_StopsExactlyAtTheMaximumDistance()
        {
            ProjectileStep step = ProjectileMath.Step(V(0, 0), V(1, 0), 14f, 3f, 0.5f); // could go 7, only 3 left

            AssertNear(step.Position, 3f, 0f);
            Assert.That(step.Remaining, Is.EqualTo(0f));
            Assert.That(step.Expired, Is.True);
        }

        [Test]
        public void Flight_CoversExactlyTheMaximumDistance()
        {
            GroundVector position = V(2, 3);
            float remaining = 20f;
            int steps = 0;
            bool expired = false;
            while (!expired && steps < 1000)
            {
                ProjectileStep step = ProjectileMath.Step(position, V(0.6f, 0.8f), 14f, remaining, 1f / 60f);
                position = step.Position;
                remaining = step.Remaining;
                expired = step.Expired;
                steps++;
            }

            Assert.That(expired, Is.True);
            Assert.That(position.X, Is.EqualTo(2f + 12f).Within(1e-3f)); // float rounding over ~86 steps
            Assert.That(position.Z, Is.EqualTo(3f + 16f).Within(1e-3f));
            Assert.That(steps, Is.InRange(85, 87)); // 20 / 14 s at 60 ticks per second
        }

        [TestCase(0f, 14f)]
        [TestCase(-1f, 14f)]
        [TestCase(float.NaN, 14f)]
        [TestCase(20f, 0f)]
        [TestCase(20f, -3f)]
        [TestCase(20f, float.NaN)]
        [TestCase(20f, float.PositiveInfinity)]
        public void Step_NothingLeft_OrNoSpeed_IsSpentWithoutMoving(float remaining, float speed)
        {
            ProjectileStep step = ProjectileMath.Step(V(1, 1), V(0, 1), speed, remaining, 0.1f);

            Assert.That(step.Expired, Is.True);
            Assert.That(step.Position, Is.EqualTo(V(1, 1)));
            Assert.That(step.Remaining, Is.EqualTo(0f));
        }

        [Test]
        public void Step_BadDirectionOrPosition_IsSpent()
        {
            Assert.That(ProjectileMath.Step(V(1, 1), V(0, 0), 14f, 20f, 0.1f).Expired, Is.True);
            Assert.That(ProjectileMath.Step(V(1, 1), V(float.NaN, 1), 14f, 20f, 0.1f).Expired, Is.True);
            Assert.That(ProjectileMath.Step(V(float.NaN, 1), V(0, 1), 14f, 20f, 0.1f).Expired, Is.True);
        }

        [TestCase(0f)]
        [TestCase(-0.1f)]
        [TestCase(float.NaN)]
        public void Step_BadDeltaTime_ChangesNothing(float deltaTime)
        {
            ProjectileStep step = ProjectileMath.Step(V(1, 1), V(0, 1), 14f, 20f, deltaTime);

            Assert.That(step.Expired, Is.False);
            Assert.That(step.Position, Is.EqualTo(V(1, 1)));
            Assert.That(step.Remaining, Is.EqualTo(20f));
        }
    }
}
