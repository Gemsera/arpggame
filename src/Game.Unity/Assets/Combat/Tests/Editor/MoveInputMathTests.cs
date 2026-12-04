using Game.Core.Movement;
using NUnit.Framework;
using Unity.Mathematics;

namespace Game.Combat.Tests
{
    /// <summary>MoveInputMath: stick to a camera-relative world direction.</summary>
    public class MoveInputMathTests
    {
        private const float Tolerance = 1e-5f;

        private static void AssertDirection(PlayerMoveInput input, float x, float z)
        {
            Assert.That(input.Kind, Is.EqualTo(MoveIntentKind.Direction));
            Assert.That(input.Value.x, Is.EqualTo(x).Within(Tolerance), "x");
            Assert.That(input.Value.y, Is.EqualTo(z).Within(Tolerance), "z");
        }

        [Test]
        public void Yaw0_UpIsPlusZ_RightIsPlusX()
        {
            AssertDirection(MoveInputMath.FromStick(new float2(0, 1), 0f), 0, 1);
            AssertDirection(MoveInputMath.FromStick(new float2(1, 0), 0f), 1, 0);
        }

        [Test]
        public void Yaw90_UpIsPlusX_RightIsMinusZ()
        {
            AssertDirection(MoveInputMath.FromStick(new float2(0, 1), 90f), 1, 0);
            AssertDirection(MoveInputMath.FromStick(new float2(1, 0), 90f), 0, -1);
        }

        [Test]
        public void Yaw45_UpIsDiagonal()
        {
            float h = math.sqrt(0.5f);
            AssertDirection(MoveInputMath.FromStick(new float2(0, 1), 45f), h, h);
        }

        [Test]
        public void Diagonal_IsClampedToLengthOne()
        {
            PlayerMoveInput input = MoveInputMath.FromStick(new float2(1, 1), 0f);

            Assert.That(math.length(input.Value), Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void PartialStick_KeepsItsLength()
        {
            PlayerMoveInput input = MoveInputMath.FromStick(new float2(0, 0.5f), 0f);

            AssertDirection(input, 0, 0.5f);
        }

        [Test]
        public void Released_GivesNoIntent()
        {
            PlayerMoveInput input = MoveInputMath.FromStick(float2.zero, 30f);

            Assert.That(input.Kind, Is.EqualTo(MoveIntentKind.None));
            Assert.That(input.Value, Is.EqualTo(float2.zero));
        }

        [Test]
        public void NotFiniteStick_GivesNoIntent()
        {
            Assert.That(MoveInputMath.FromStick(new float2(float.NaN, 1), 0f).Kind, Is.EqualTo(MoveIntentKind.None));
        }

        [Test]
        public void NotFiniteYaw_CountsAsZero()
        {
            AssertDirection(MoveInputMath.FromStick(new float2(0, 1), float.NaN), 0, 1);
        }
    }
}
