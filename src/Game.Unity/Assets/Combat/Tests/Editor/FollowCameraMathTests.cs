using NUnit.Framework;
using Unity.Mathematics;

namespace Game.Combat.Tests
{
    /// <summary>FollowCameraMath: camera position and rotation from pitch, yaw and distance.</summary>
    public class FollowCameraMathTests
    {
        private const float Tolerance = 1e-4f;

        private static void AssertNear(float3 actual, float3 expected)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance), "x");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance), "y");
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(Tolerance), "z");
        }

        private static readonly float Leg = 20f * math.sqrt(0.5f); // 20 units at 45°

        [Test]
        public void Pitch45Yaw0_SitsBehindAndAbove()
        {
            CameraPose pose = FollowCameraMath.Pose(float3.zero, 45f, 0f, 20f);

            AssertNear(pose.Position, new float3(0f, Leg, -Leg));
        }

        [Test]
        public void Yaw90_SitsOnTheMinusXSide()
        {
            CameraPose pose = FollowCameraMath.Pose(float3.zero, 45f, 90f, 20f);

            AssertNear(pose.Position, new float3(-Leg, Leg, 0f));
        }

        [Test]
        public void Position_IsRelativeToTheLookAtPoint()
        {
            var lookAt = new float3(5f, 1f, -3f);

            CameraPose pose = FollowCameraMath.Pose(lookAt, 45f, 0f, 20f);

            AssertNear(pose.Position, lookAt + new float3(0f, Leg, -Leg));
        }

        [TestCase(45f, 0f)]
        [TestCase(60f, 135f)]
        [TestCase(30f, -70f)]
        public void Rotation_LooksAtTheLookAtPoint(float pitch, float yaw)
        {
            var lookAt = new float3(2f, 1f, 4f);

            CameraPose pose = FollowCameraMath.Pose(lookAt, pitch, yaw, 15f);

            float3 forward = math.mul(pose.Rotation, new float3(0f, 0f, 1f));
            AssertNear(forward, math.normalize(lookAt - pose.Position));
            Assert.That(math.distance(pose.Position, lookAt), Is.EqualTo(15f).Within(Tolerance));
        }

        [Test]
        public void Rotation_HasNoRoll()
        {
            CameraPose pose = FollowCameraMath.Pose(float3.zero, 45f, 30f, 20f);

            float3 right = math.mul(pose.Rotation, new float3(1f, 0f, 0f));
            Assert.That(right.y, Is.EqualTo(0f).Within(Tolerance));
        }
    }
}
