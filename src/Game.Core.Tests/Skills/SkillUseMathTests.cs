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
        public void TryStartAndAdvance_Holding_StartsTheNextUseAfterTheCurrentOneEnds()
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

        // --- ticking: held uses chain without a gap ---

        /// <summary>Holds the skill for <paramref name="ticks"/> ticks; returns the releases and when the last one happened.</summary>
        private static int Hold(float useTime, float releaseFraction, float deltaTime, int ticks, out double lastReleaseTime)
        {
            var state = new SkillUseState();
            int releases = 0;
            lastReleaseTime = 0.0;
            for (int tick = 1; tick <= ticks; tick++)
            {
                SkillUseTick t = SkillUseMath.Tick(ref state, true, Aim, useTime, releaseFraction, deltaTime);
                if (t.Releases > 0)
                {
                    releases += t.Releases;
                    lastReleaseTime = tick * (double)deltaTime;
                }
            }
            return releases;
        }

        [TestCase(7.0)]
        [TestCase(10.0)]
        [TestCase(12.0)]
        [TestCase(23.5)]
        [TestCase(45.0)]
        public void HeldUses_TakeNOverUsesPerSecond_AtAnyTickRate(double usesPerSecond)
        {
            const float deltaTime = 1f / 60f;
            const int ticks = 60 * 60; // a minute
            float useTime = SkillUseMath.UseTime(usesPerSecond);

            int uses = Hold(useTime, 1f, deltaTime, ticks, out double lastReleaseTime); // release = end of each use

            double seconds = ticks * (double)deltaTime;
            Assert.That(uses, Is.InRange((int)Math.Floor(seconds * usesPerSecond) - 1, (int)Math.Floor(seconds * usesPerSecond)));
            // The Nth use ends at N / uses per second, give or take the tick it falls in.
            Assert.That(lastReleaseTime, Is.EqualTo(uses / usesPerSecond).Within(deltaTime + 1e-4));
        }

        [Test]
        public void HeldUses_FasterThanTheTick_ReleaseSeveralTimesPerTick()
        {
            const float deltaTime = 1f / 60f;
            var state = new SkillUseState();

            SkillUseTick tick = SkillUseMath.Tick(ref state, true, Aim, 0.005f, 0.5f, deltaTime); // 200 uses per second

            Assert.That(tick.Started, Is.InRange(3, 4));
            Assert.That(tick.Releases, Is.InRange(3, 4));
            Assert.That(Hold(0.005f, 0.5f, deltaTime, 60, out _), Is.InRange(199, 201));
        }

        [Test]
        public void HeldUses_AbsurdlyFast_AreCappedPerTick()
        {
            var state = new SkillUseState();

            SkillUseTick tick = SkillUseMath.Tick(ref state, true, Aim, 1e-6f, 0.5f, 1f / 60f);

            Assert.That(tick.Started, Is.EqualTo(SkillUseMath.MaxUsesPerTick));
        }

        [Test]
        public void Tick_ReleasedUse_CarriesItsLeftoverIntoTheNext()
        {
            var state = new SkillUseState();
            SkillUseMath.Tick(ref state, true, Aim, 0.25f, 1f, 0.2f); // 0.05 left

            SkillUseTick tick = SkillUseMath.Tick(ref state, true, Aim, 0.25f, 1f, 0.2f); // ends after 0.05, next gets 0.15

            Assert.That(tick.Releases, Is.EqualTo(1));
            Assert.That(tick.Started, Is.EqualTo(1));
            Assert.That(state.Remaining, Is.EqualTo(0.1f).Within(1e-6f));
        }

        [Test]
        public void Tick_LetGo_FinishesTheCurrentUse_ButStartsNoNewOne()
        {
            var state = new SkillUseState();
            SkillUseMath.Tick(ref state, true, Aim, 0.25f, 1f, 0.2f);

            SkillUseTick tick = SkillUseMath.Tick(ref state, false, Aim, 0.25f, 1f, 0.2f);

            Assert.That(tick.Releases, Is.EqualTo(1));
            Assert.That(tick.Started, Is.EqualTo(0));
            Assert.That(state.IsBusy, Is.False);
        }

        [Test]
        public void Tick_NotWanted_OrNoUseTime_OrBadDeltaTime_DoesNothing()
        {
            var state = new SkillUseState();

            Assert.That(SkillUseMath.Tick(ref state, false, Aim, 0.5f, 0.5f, 0.1f).Started, Is.EqualTo(0));
            Assert.That(SkillUseMath.Tick(ref state, true, Aim, 0f, 0.5f, 0.1f).Started, Is.EqualTo(0));
            Assert.That(SkillUseMath.Tick(ref state, true, Aim, 0.5f, 0.5f, 0f).Started, Is.EqualTo(0));
            Assert.That(SkillUseMath.Tick(ref state, true, Aim, 0.5f, 0.5f, float.NaN).Started, Is.EqualTo(0));
            Assert.That(state.IsBusy, Is.False);
        }

        [Test]
        public void Tick_StartedUse_LocksTheAim()
        {
            var state = new SkillUseState();

            SkillUseMath.Tick(ref state, true, Aim, 0.5f, 0.5f, 0.1f);
            SkillUseMath.Tick(ref state, true, new GroundVector(9, 9), 0.5f, 0.5f, 0.1f);

            Assert.That(state.Aim, Is.EqualTo(Aim));
        }

        [Test]
        public void Advance_Finishing_ReportsTheLeftover()
        {
            var state = new SkillUseState();
            SkillUseMath.TryStart(ref state, true, Aim, 0.3f);

            SkillUseStep step = SkillUseMath.Advance(ref state, 0.5f, 0.5f);

            Assert.That(step.Finished, Is.True);
            Assert.That(step.Leftover, Is.EqualTo(0.2f).Within(1e-6f));
            Assert.That(SkillUseMath.Advance(ref state, 0.5f, 0.1f).Leftover, Is.EqualTo(0f));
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
