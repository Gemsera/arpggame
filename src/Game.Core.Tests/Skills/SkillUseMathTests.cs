using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Movement;
using Game.Core.Skills;
using NUnit.Framework;

namespace Game.Core.Tests.Skills
{
    /// <summary>SkillUseMath: starting a use, counting down, the release moment, holding to repeat, and the numbers.</summary>
    public class SkillUseMathTests
    {
        private static readonly GroundVector Aim = new GroundVector(3, 4);

        /// <summary>Advances in fixed steps until the use ends; returns the step index (from 1) where it released.</summary>
        private static int RunToEnd(ref SkillUseState state, float releaseFraction, float deltaTime, out int steps)
        {
            int releasedAt = -1;
            steps = 0;
            while (state.IsBusy && steps < 10000)
            {
                steps++;
                SkillUseStep step = SkillUseMath.Advance(ref state, releaseFraction, deltaTime);
                if (step.Released)
                {
                    Assert.That(releasedAt, Is.EqualTo(-1), "released twice");
                    releasedAt = steps;
                }
            }
            return releasedAt;
        }

        // --- starting ---

        [Test]
        public void TryStart_StartsAUse_AndLocksTheAim()
        {
            var state = new SkillUseState();

            Assert.That(SkillUseMath.TryStart(ref state, true, Aim, 0.8f), Is.True);
            Assert.That(state.IsBusy, Is.True);
            Assert.That(state.Remaining, Is.EqualTo(0.8f));
            Assert.That(state.Duration, Is.EqualTo(0.8f));
            Assert.That(state.Released, Is.False);
            Assert.That(state.Aim, Is.EqualTo(Aim));
        }

        [Test]
        public void TryStart_NotWanted_DoesNothing()
        {
            var state = new SkillUseState();

            Assert.That(SkillUseMath.TryStart(ref state, false, Aim, 0.8f), Is.False);
            Assert.That(state.IsBusy, Is.False);
        }

        [Test]
        public void TryStart_WhileBusy_KeepsTheCurrentUse()
        {
            var state = new SkillUseState();
            SkillUseMath.TryStart(ref state, true, Aim, 0.8f);
            SkillUseMath.Advance(ref state, 0.5f, 0.1f);

            Assert.That(SkillUseMath.TryStart(ref state, true, new GroundVector(9, 9), 0.8f), Is.False);
            Assert.That(state.Aim, Is.EqualTo(Aim));
            Assert.That(state.Remaining, Is.EqualTo(0.7f).Within(1e-6f));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void TryStart_BadUseTime_DoesNothing(float useTime)
        {
            var state = new SkillUseState();

            Assert.That(SkillUseMath.TryStart(ref state, true, Aim, useTime), Is.False);
            Assert.That(state.IsBusy, Is.False);
        }

        // --- advancing ---

        [Test]
        public void Advance_ReleasesAtTheFraction_AndEndsAtTheUseTime()
        {
            var state = new SkillUseState();
            SkillUseMath.TryStart(ref state, true, Aim, 1f);

            int releasedAt = RunToEnd(ref state, 0.5f, 0.1f, out int steps);

            Assert.That(releasedAt, Is.InRange(5, 6)); // 0.5 s in, give or take float rounding
            Assert.That(steps, Is.InRange(10, 11));
            Assert.That(state.IsBusy, Is.False);
            Assert.That(state.Remaining, Is.EqualTo(0f));
        }

        [Test]
        public void Advance_FractionOne_ReleasesOnTheLastStep()
        {
            var state = new SkillUseState();
            SkillUseMath.TryStart(ref state, true, Aim, 1f);

            int releasedAt = RunToEnd(ref state, 1f, 0.25f, out int steps);

            Assert.That(releasedAt, Is.EqualTo(steps));
        }

        [TestCase(0f)]
        [TestCase(-0.5f)]
        [TestCase(1.5f)]
        [TestCase(float.NaN)]
        public void Advance_BadFraction_ReleasesAtTheEnd(float fraction)
        {
            var state = new SkillUseState();
            SkillUseMath.TryStart(ref state, true, Aim, 1f);

            int releasedAt = RunToEnd(ref state, fraction, 0.25f, out int steps);

            Assert.That(releasedAt, Is.EqualTo(steps));
        }

        [Test]
        public void Advance_OneBigStep_ReleasesAndFinishesTogether()
        {
            var state = new SkillUseState();
            SkillUseMath.TryStart(ref state, true, Aim, 0.2f);

            SkillUseStep step = SkillUseMath.Advance(ref state, 0.5f, 1f);

            Assert.That(step.Released, Is.True);
            Assert.That(step.Finished, Is.True);
            Assert.That(state.IsBusy, Is.False);
        }

        [Test]
        public void Advance_Idle_OrBadDeltaTime_DoesNothing()
        {
            var idle = new SkillUseState();
            Assert.That(SkillUseMath.Advance(ref idle, 0.5f, 0.1f).Finished, Is.False);

            var busy = new SkillUseState();
            SkillUseMath.TryStart(ref busy, true, Aim, 1f);
            SkillUseStep step = SkillUseMath.Advance(ref busy, 0.5f, 0f);
            Assert.That(step.Released || step.Finished, Is.False);
            SkillUseMath.Advance(ref busy, 0.5f, float.NaN);
            Assert.That(busy.Remaining, Is.EqualTo(1f));
        }

        [Test]
        public void Holding_StartsTheNextUseAfterTheCurrentOneEnds()
        {
            var state = new SkillUseState();
            int uses = 0, releases = 0;
            for (int tick = 0; tick < 100; tick++) // 100 ticks of 0.05 s = 5 s, holding the whole time
            {
                if (SkillUseMath.TryStart(ref state, true, Aim, 1f))
                    uses++;
                if (SkillUseMath.Advance(ref state, 0.5f, 0.05f).Released)
                    releases++;
            }

            Assert.That(uses, Is.EqualTo(5));
            Assert.That(releases, Is.EqualTo(5));
        }

        [Test]
        public void NewUse_ResetsReleased()
        {
            var state = new SkillUseState();
            SkillUseMath.TryStart(ref state, true, Aim, 0.1f);
            SkillUseMath.Advance(ref state, 0.5f, 1f);
            Assert.That(state.Released, Is.True);

            SkillUseMath.TryStart(ref state, true, Aim, 0.1f);

            Assert.That(state.Released, Is.False);
        }

        // --- numbers ---

        [TestCase(2.0, 0.5f)]
        [TestCase(0.8, 1.25f)]
        public void UseTime_IsOneOverUsesPerSecond(double usesPerSecond, float expected)
        {
            Assert.That(SkillUseMath.UseTime(usesPerSecond), Is.EqualTo(expected).Within(1e-6f));
        }

        [TestCase(0.0)]
        [TestCase(-1.0)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(1e-300)]
        public void UseTime_BadUsesPerSecond_IsZero(double usesPerSecond)
        {
            Assert.That(SkillUseMath.UseTime(usesPerSecond), Is.EqualTo(0f));
        }

        private static SkillRegistry Skills(params string[] skills) => TestData.Load(new Dictionary<string, string>
        {
            ["tags"] = "{'tags': ['spell', 'projectile']}",
            ["skills"] = TestSkills.File(skills),
        }).Skills;

        [Test]
        public void ReleaseFraction_SkillsOwn_WinsOverTheDefault()
        {
            SkillRegistry skills = Skills(TestSkills.Skill("bolt", TestSkills.SpellTags, TestSkills.Projectile, extra: ", 'release_fraction': 0.3"));

            Assert.That(SkillUseMath.ReleaseFraction(skills[0], new SkillUseRules(0.5)), Is.EqualTo(0.3));
        }

        [Test]
        public void ReleaseFraction_WithoutOne_IsTheDefault_OrTheEnd()
        {
            SkillRegistry skills = Skills(TestSkills.Spell("bolt"));

            Assert.That(SkillUseMath.ReleaseFraction(skills[0], new SkillUseRules(0.5)), Is.EqualTo(0.5));
            Assert.That(SkillUseMath.ReleaseFraction(skills[0], default), Is.EqualTo(1.0));
        }

        [Test]
        public void ReleaseFraction_NullSkill_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => SkillUseMath.ReleaseFraction(null!, new SkillUseRules(0.5)));
        }
    }
}
