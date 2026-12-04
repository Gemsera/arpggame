using NUnit.Framework;
using Unity.Mathematics;

namespace Game.Combat.Tests
{
    /// <summary>FacingMath: rotations that face ground directions, and turning directions.</summary>
    public class FacingMathTests
    {
        private const float Tolerance = 1e-5f;

        private static void AssertNear(float2 actual, float x, float z)
        {
            Assert.That(actual.x, Is.EqualTo(x).Within(Tolerance), "x");
            Assert.That(actual.y, Is.EqualTo(z).Within(Tolerance), "z");
        }

        [TestCase(0f, 1f)]
        [TestCase(1f, 0f)]
        [TestCase(-1f, 0f)]
        [TestCase(0f, -1f)]
        [TestCase(3f, 4f)]
        public void TryFace_FacesTheDirection(float x, float z)
        {
            Assert.That(FacingMath.TryFace(new float2(x, z), out quaternion rotation), Is.True);

            float2 expected = math.normalize(new float2(x, z));
            AssertNear(FacingMath.Forward(rotation), expected.x, expected.y);
        }

        [Test]
        public void TryFace_PlusZ_IsNoRotation()
        {
            FacingMath.TryFace(new float2(0f, 2f), out quaternion rotation);

            float3 forward = math.mul(rotation, new float3(0f, 0f, 1f));
            Assert.That(forward.z, Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void TryFace_KeepsTheRotationUpright()
        {
            FacingMath.TryFace(new float2(1f, 1f), out quaternion rotation);

            float3 up = math.mul(rotation, new float3(0f, 1f, 0f));
            Assert.That(up.y, Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void TryFace_ZeroOrNotFinite_HasNoFacing()
        {
            Assert.That(FacingMath.TryFace(float2.zero, out _), Is.False);
            Assert.That(FacingMath.TryFace(new float2(float.NaN, 1f), out _), Is.False);
        }

        [Test]
        public void Toward_FacesTheTarget_OrKeepsTheCurrentRotation()
        {
            quaternion current = quaternion.RotateY(1f);

            AssertNear(FacingMath.Forward(FacingMath.Toward(current, new float3(1f, 5f, 1f), new float2(1f, 4f))), 0f, 1f);
            Assert.That(FacingMath.Toward(current, new float3(1f, 5f, 1f), new float2(1f, 1f)), Is.EqualTo(current));
        }

        [Test]
        public void Turn_PositiveDegrees_GoFromPlusZTowardPlusX()
        {
            AssertNear(FacingMath.Turn(new float2(0f, 1f), 90f), 1f, 0f);
            AssertNear(FacingMath.Turn(new float2(0f, 1f), -90f), -1f, 0f);
            AssertNear(FacingMath.Turn(new float2(1f, 0f), 90f), 0f, -1f);
        }

        [Test]
        public void Turn_MatchesTryFace()
        {
            FacingMath.TryFace(FacingMath.Turn(new float2(0f, 1f), 30f), out quaternion rotation);

            AssertNear(FacingMath.Forward(rotation), math.sin(math.radians(30f)), math.cos(math.radians(30f)));
        }
    }
}
