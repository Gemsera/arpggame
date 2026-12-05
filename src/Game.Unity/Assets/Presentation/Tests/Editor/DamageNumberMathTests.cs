using NUnit.Framework;

namespace Game.Presentation.Tests
{
    /// <summary>DamageNumberMath: which hits get numbers and what they say, motion, side offsets, on screen.</summary>
    public class DamageNumberMathTests
    {
        private const HitAvoidance Landed = HitAvoidance.None;
        private const HitAvoidance Evaded = HitAvoidance.Evaded;

        // --- who ---

        [Test]
        public void DealtByTheLocalPlayer_IsDealt()
        {
            NumberDecision d = DamageNumberMath.Decide(true, false, false, false, Landed);

            Assert.That(d.Side, Is.EqualTo(NumberSide.Dealt));
            Assert.That(d.Text, Is.EqualTo(NumberText.Amount));
            Assert.That(d.Style, Is.EqualTo(NumberStyle.Normal));
        }

        [Test]
        public void TakenByTheLocalPlayer_IsTaken()
        {
            Assert.That(DamageNumberMath.Decide(false, true, false, false, Landed).Side, Is.EqualTo(NumberSide.Taken));
        }

        [Test]
        public void ASelfHit_IsTaken()
        {
            Assert.That(DamageNumberMath.Decide(true, true, false, false, Landed).Side, Is.EqualTo(NumberSide.Taken));
        }

        [Test]
        public void BetweenOthers_IsHidden()
        {
            NumberDecision d = DamageNumberMath.Decide(false, false, true, true, Landed);

            Assert.That(d.IsShown, Is.False);
            Assert.That(d.Side, Is.EqualTo(NumberSide.Hidden));
            Assert.That(DamageNumberMath.Decide(false, false, false, false, Evaded).IsShown, Is.False);
        }

        [Test]
        public void AKillingBlowOnAGoneTarget_IsStillDealt_AndBig()
        {
            // The target ghost is gone (Entity.Null), so it can't be the local player; only the attacker decides.
            NumberDecision d = DamageNumberMath.Decide(attackerIsLocal: true, targetIsLocal: false, isCrit: false,
                                                       isKill: true, Landed);

            Assert.That(d.Side, Is.EqualTo(NumberSide.Dealt));
            Assert.That(d.Text, Is.EqualTo(NumberText.Amount));
            Assert.That(d.Style, Is.EqualTo(NumberStyle.Big));
        }

        // --- what ---

        [TestCase(true, false, NumberStyle.Big)]
        [TestCase(false, true, NumberStyle.Big)]
        [TestCase(true, true, NumberStyle.Big)]
        [TestCase(false, false, NumberStyle.Normal)]
        public void CritsAndKillingBlows_AreBig(bool crit, bool kill, NumberStyle expected)
        {
            Assert.That(DamageNumberMath.Decide(true, false, crit, kill, Landed).Style, Is.EqualTo(expected));
            Assert.That(DamageNumberMath.Decide(false, true, crit, kill, Landed).Style, Is.EqualTo(expected));
        }

        [Test]
        public void TheLocalPlayersHitAvoided_SaysMiss()
        {
            NumberDecision d = DamageNumberMath.Decide(true, false, false, false, Evaded);

            Assert.That(d.Side, Is.EqualTo(NumberSide.Dealt));
            Assert.That(d.Text, Is.EqualTo(NumberText.Miss));
            Assert.That(d.Style, Is.EqualTo(NumberStyle.Normal));
        }

        [Test]
        public void AHitTheLocalPlayerAvoids_SaysEvade()
        {
            NumberDecision d = DamageNumberMath.Decide(false, true, false, false, Evaded);

            Assert.That(d.Side, Is.EqualTo(NumberSide.Taken));
            Assert.That(d.Text, Is.EqualTo(NumberText.Evade));
        }

        [Test]
        public void AnAvoidedHit_IsNeverBig()
        {
            Assert.That(DamageNumberMath.Decide(true, false, true, false, Evaded).Style, Is.EqualTo(NumberStyle.Normal));
        }

        [Test]
        public void Total_SumsAsDoubles_AndIgnoresBadAmounts()
        {
            Assert.That(DamageNumberMath.Total(1.5f, 2.25f, 0f, 0f, 4f), Is.EqualTo(7.75));
            Assert.That(DamageNumberMath.Total(-3f, float.NaN, 2f, 0f, 0f), Is.EqualTo(2.0));
            Assert.That(DamageNumberMath.Total(0.1f, 0.1f, 0f, 0f, 0f), Is.EqualTo((double)0.1f + (double)0.1f));
        }

        [Test]
        public void TheShownAmount_IsRoundedDownOnce()
        {
            // 4.96 + 4.96 = 9.92 → "9.9" (rounding each first would give 4.9 + 4.9 = 9.8)
            double total = DamageNumberMath.Total(4.96f, 4.96f, 0f, 0f, 0f);

            Assert.That(PresentationMath.FormatAmount(total), Is.EqualTo("9.9"));
        }

        // --- motion ---

        [Test]
        public void Motion_StartsAtTheBottom_FullyVisible()
        {
            DamageNumberMath.Motion(0f, 1f, 2f, out float risen, out float alpha);

            Assert.That(risen, Is.EqualTo(0f));
            Assert.That(alpha, Is.EqualTo(1f));
        }

        [Test]
        public void Motion_RisesWithEaseOut_AndFadesAfter60Percent()
        {
            DamageNumberMath.Motion(0.5f, 1f, 2f, out float half, out float alphaHalf);
            DamageNumberMath.Motion(0.8f, 1f, 2f, out _, out float alpha80);
            DamageNumberMath.Motion(1f, 1f, 2f, out float end, out float alphaEnd);

            Assert.That(half, Is.EqualTo(1.5f).Within(1e-5f)); // 2 × (1 - 0.5²)
            Assert.That(alphaHalf, Is.EqualTo(1f));
            Assert.That(alpha80, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(end, Is.EqualTo(2f).Within(1e-5f));
            Assert.That(alphaEnd, Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void Motion_PastTheEndOrNoLifetime_StaysAtTheEnd()
        {
            DamageNumberMath.Motion(5f, 1f, 2f, out float late, out float lateAlpha);
            DamageNumberMath.Motion(0f, 0f, 2f, out float none, out float noneAlpha);

            Assert.That(late, Is.EqualTo(2f).Within(1e-5f));
            Assert.That(lateAlpha, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(none, Is.EqualTo(2f).Within(1e-5f));
            Assert.That(noneAlpha, Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void IsExpired_AtTheLifetime()
        {
            Assert.That(DamageNumberMath.IsExpired(0.89f, 0.9f), Is.False);
            Assert.That(DamageNumberMath.IsExpired(0.9f, 0.9f), Is.True);
            Assert.That(DamageNumberMath.IsExpired(float.NaN, 0.9f), Is.True);
        }

        // --- side offset ---

        [Test]
        public void SideOffset_GoesMiddleRightLeft()
        {
            float[] expected = { 0f, 0.5f, -0.5f, 0f, 0.5f, -0.5f };
            for (int i = 0; i < expected.Length; i++)
                Assert.That(DamageNumberMath.SideOffset(i, 0.5f), Is.EqualTo(expected[i]), i.ToString());
        }

        [Test]
        public void SideOffset_NegativeSequence_StaysInTheSamePattern()
        {
            Assert.That(DamageNumberMath.SideOffset(-1, 0.5f), Is.EqualTo(-0.5f)); // like 2
            Assert.That(DamageNumberMath.SideOffset(-2, 0.5f), Is.EqualTo(0.5f));  // like 1
            Assert.That(DamageNumberMath.SideOffset(int.MinValue, 1f), Is.EqualTo(1f)); // int.MinValue % 3 == -2, like 1
        }

        // --- on screen ---

        [TestCase(0.5f, 0.5f, 10f, 0f, true)]
        [TestCase(0f, 1f, 10f, 0f, true)]      // on the edge
        [TestCase(1.03f, 0.5f, 10f, 0.05f, true)] // inside the margin
        [TestCase(1.1f, 0.5f, 10f, 0.05f, false)] // off to the right
        [TestCase(0.5f, -0.2f, 10f, 0.05f, false)] // below
        [TestCase(0.5f, 0.5f, -1f, 0.05f, false)]  // behind the camera
        [TestCase(0.5f, 0.5f, 0f, 0.05f, false)]   // at the camera
        [TestCase(0.5f, 0.5f, float.NaN, 0f, false)]
        public void IsOnScreen(float x, float y, float z, float margin, bool expected)
        {
            Assert.That(DamageNumberMath.IsOnScreen(x, y, z, margin), Is.EqualTo(expected));
        }
    }
}
