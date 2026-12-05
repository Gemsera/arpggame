using NUnit.Framework;

namespace Game.Combat.Tests
{
    /// <summary>RespawnTiming: the respawn delay in ticks, when it is due, and the countdown.</summary>
    public class RespawnTimingTests
    {
        [TestCase(3.0, 60, 180u)]
        [TestCase(3.0, 30, 90u)]
        [TestCase(0.01, 60, 1u)]   // a part tick rounds up
        [TestCase(1.5, 60, 90u)]
        [TestCase(0.0, 60, 0u)]
        [TestCase(-2.0, 60, 0u)]
        public void DelayTicks_RoundsUp(double seconds, int rate, uint expected)
        {
            Assert.That(RespawnTiming.DelayTicks(seconds, rate), Is.EqualTo(expected));
        }

        [Test]
        public void DelayTicks_NoRate_UsesTheDefault()
        {
            Assert.That(RespawnTiming.DelayTicks(1.0, 0), Is.EqualTo((uint)RespawnTiming.DefaultTickRate));
            Assert.That(RespawnTiming.DelayTicks(1.0, -5), Is.EqualTo((uint)RespawnTiming.DefaultTickRate));
        }

        [Test]
        public void DelayTicks_NotFinite_IsZero()
        {
            Assert.That(RespawnTiming.DelayTicks(double.NaN, 60), Is.EqualTo(0u));
            Assert.That(RespawnTiming.DelayTicks(double.PositiveInfinity, 60), Is.EqualTo(0u));
        }

        [Test]
        public void IsDue_AtTheDelayTick_NotBefore()
        {
            Assert.That(RespawnTiming.IsDue(179, 3.0, 60), Is.False);
            Assert.That(RespawnTiming.IsDue(180, 3.0, 60), Is.True);
            Assert.That(RespawnTiming.IsDue(500, 3.0, 60), Is.True);
        }

        [Test]
        public void IsDue_NegativeTicks_IsNotDue()
        {
            Assert.That(RespawnTiming.IsDue(-1, 3.0, 60), Is.False);
        }

        [Test]
        public void RemainingSeconds_CountsDownToZero()
        {
            Assert.That(RespawnTiming.RemainingSeconds(0, 3.0, 60), Is.EqualTo(3f).Within(1e-5f));
            Assert.That(RespawnTiming.RemainingSeconds(60, 3.0, 60), Is.EqualTo(2f).Within(1e-5f));
            Assert.That(RespawnTiming.RemainingSeconds(179, 3.0, 60), Is.EqualTo(1f / 60f).Within(1e-5f));
            Assert.That(RespawnTiming.RemainingSeconds(180, 3.0, 60), Is.EqualTo(0f));
            Assert.That(RespawnTiming.RemainingSeconds(400, 3.0, 60), Is.EqualTo(0f));
        }

        [Test]
        public void RemainingSeconds_ClientBehindTheDeathTick_ShowsTheFullDelay()
        {
            Assert.That(RespawnTiming.RemainingSeconds(-4, 3.0, 60), Is.EqualTo(3f).Within(1e-5f));
        }
    }
}
