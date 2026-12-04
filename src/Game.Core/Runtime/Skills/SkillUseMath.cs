using System;
using Game.Core.Combat;
using Game.Core.Movement;

namespace Game.Core.Skills
{
    /// <summary>
    /// One skill use in progress, or none: how long it takes, how much is left, whether it has released yet, and the
    /// aim point locked when it started. Blittable. A Unity component mirrors these fields.
    /// </summary>
    public struct SkillUseState
    {
        /// <summary>Seconds left; 0 when idle.</summary>
        public float Remaining;

        /// <summary>The whole use time of the current use, in seconds.</summary>
        public float Duration;

        /// <summary>True once the current use has released.</summary>
        public bool Released;

        /// <summary>The ground point aimed at when the use started.</summary>
        public GroundVector Aim;

        public bool IsBusy => Remaining > 0f;
    }

    /// <summary>What happened in one <see cref="SkillUseMath.Advance"/> step.</summary>
    public readonly struct SkillUseStep
    {
        /// <summary>The use released during this step (exactly once per use).</summary>
        public readonly bool Released;

        /// <summary>The use ended during this step.</summary>
        public readonly bool Finished;

        public SkillUseStep(bool released, bool finished)
        {
            Released = released;
            Finished = finished;
        }
    }

    /// <summary>
    /// The timing of skill uses, shared by client prediction and the server: starting a use (aim locked), counting it
    /// down, the release moment, and the end. Holding the skill starts the next use once the current one ends.
    /// </summary>
    /// <remarks>
    /// <see cref="TryStart"/> and <see cref="Advance"/> use only blittable types, so Burst-compiled systems can call them.
    /// <see cref="UseTime"/> and <see cref="ReleaseFraction"/> run when a skill's numbers are (re)computed.
    /// </remarks>
    public static class SkillUseMath
    {
        /// <summary>
        /// Starts a use if one is wanted, nothing is in progress and the use time is above 0 (finite). The aim is locked
        /// for the whole use. Returns true if a use started.
        /// </summary>
        public static bool TryStart(ref SkillUseState state, bool wantsToUse, GroundVector aim, float useTime)
        {
            if (!wantsToUse || state.IsBusy || !(useTime > 0f) || float.IsInfinity(useTime))
                return false;

            state.Remaining = useTime;
            state.Duration = useTime;
            state.Released = false;
            state.Aim = aim;
            return true;
        }

        /// <summary>
        /// Counts the current use down by <paramref name="deltaTime"/>. It releases once the elapsed time reaches
        /// duration × <paramref name="releaseFraction"/> (a fraction outside (0, 1] counts as 1: release at the end),
        /// and at the latest when it ends. Nothing happens while idle or for a delta time not above 0.
        /// </summary>
        public static SkillUseStep Advance(ref SkillUseState state, float releaseFraction, float deltaTime)
        {
            if (!state.IsBusy || !(deltaTime > 0f))
                return default;

            float fraction = releaseFraction > 0f && releaseFraction <= 1f ? releaseFraction : 1f;

            state.Remaining -= deltaTime;
            bool finished = !(state.Remaining > 0f);
            if (finished)
                state.Remaining = 0f;

            bool released = false;
            if (!state.Released && (finished || state.Duration - state.Remaining >= state.Duration * fraction))
            {
                state.Released = true;
                released = true;
            }
            return new SkillUseStep(released, finished);
        }

        /// <summary>Seconds per use: 1 / uses per second. 0 (can't be used) when that isn't a finite number above 0.</summary>
        public static float UseTime(double usesPerSecond)
        {
            if (!(usesPerSecond > 0.0) || double.IsInfinity(usesPerSecond))
                return 0f;
            float time = (float)(1.0 / usesPerSecond);
            return time > 0f && !float.IsInfinity(time) ? time : 0f;
        }

        /// <summary>
        /// When a skill releases, as a fraction of its use time: its own release_fraction if data gives one, otherwise
        /// the rules' default; 1 (at the end) when neither is there (rules built in code).
        /// </summary>
        public static double ReleaseFraction(SkillDefinition skill, in SkillUseRules rules)
        {
            if (skill == null)
                throw new ArgumentNullException(nameof(skill));
            if (skill.ReleaseFraction > 0.0)
                return skill.ReleaseFraction;
            return rules.IsEmpty ? 1.0 : rules.ReleaseFraction;
        }
    }
}
