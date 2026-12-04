using Game.Core.Movement;
using NUnit.Framework;
using Unity.Mathematics;

namespace Game.Combat.Tests
{
    /// <summary>GroundConvert: Unity.Mathematics vectors to and from GroundVector, and input to intent.</summary>
    public class GroundConvertTests
    {
        [Test]
        public void Float3_UsesXAndZ()
        {
            Assert.That(GroundConvert.ToGround(new float3(1f, 2f, 3f)), Is.EqualTo(new GroundVector(1f, 3f)));
        }

        [Test]
        public void Float2_IsXZ()
        {
            Assert.That(GroundConvert.ToGround(new float2(1f, 3f)), Is.EqualTo(new GroundVector(1f, 3f)));
            Assert.That(GroundConvert.ToFloat2(new GroundVector(1f, 3f)), Is.EqualTo(new float2(1f, 3f)));
        }

        [Test]
        public void ToFloat3_PutsTheHeightBack()
        {
            Assert.That(GroundConvert.ToFloat3(new GroundVector(1f, 3f), 7f), Is.EqualTo(new float3(1f, 7f, 3f)));
        }

        [Test]
        public void ToIntent_KeepsKindAndValue()
        {
            var input = new PlayerMoveInput { Kind = MoveIntentKind.Target, Value = new float2(4f, -2f) };

            MoveIntent intent = GroundConvert.ToIntent(input);

            Assert.That(intent.Kind, Is.EqualTo(MoveIntentKind.Target));
            Assert.That(intent.Value, Is.EqualTo(new GroundVector(4f, -2f)));
        }

        [Test]
        public void InputToStep_MovesTheWayTheStickPoints()
        {
            // The whole client path without Play Mode: stick → intent → one step at speed 4 for half a second.
            PlayerMoveInput input = MoveInputMath.FromStick(new float2(0f, 1f), 90f);

            GroundVector next = GroundMotion.Step(GroundConvert.ToGround(float3.zero), GroundConvert.ToIntent(input), 4f, 0.5f);

            Assert.That(next.X, Is.EqualTo(2f).Within(1e-5f));
            Assert.That(next.Z, Is.EqualTo(0f).Within(1e-5f));
        }
    }
}
