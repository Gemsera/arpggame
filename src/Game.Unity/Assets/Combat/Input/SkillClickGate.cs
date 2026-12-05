using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Lets presentation tell input "the pointer is over something clickable", without Game.Combat knowing about the UI:
    /// presentation registers checks (screen position, y up, as the Input System gives it), and
    /// <see cref="PlayerInputSystem"/> asks before it uses a skill.
    /// </summary>
    public static class UiPointerGate
    {
        private static readonly List<Func<Vector2, bool>> Checks = new List<Func<Vector2, bool>>();

        public static void Register(Func<Vector2, bool> check)
        {
            if (check != null && !Checks.Contains(check))
                Checks.Add(check);
        }

        public static void Unregister(Func<Vector2, bool> check) => Checks.Remove(check);

        /// <summary>True when any registered check says the pointer is over clickable UI.</summary>
        public static bool IsOverClickable(Vector2 screenPosition)
        {
            for (int i = 0; i < Checks.Count; i++)
            {
                if (Checks[i](screenPosition))
                    return true;
            }
            return false;
        }

        // With domain reload off, statics survive between play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlayMode() => Checks.Clear();
    }

    /// <summary>
    /// Whether a held attack uses the skill, so a click on UI (a ground label) never also attacks: a press that starts
    /// over clickable UI doesn't use the skill until the button is released, even if the pointer then leaves the UI. A
    /// press that starts elsewhere keeps attacking when the pointer passes over UI, as in PoE.
    /// </summary>
    public static class SkillClickGate
    {
        /// <param name="held">The attack button is down this frame.</param>
        /// <param name="pressedThisFrame">It went down this frame.</param>
        /// <param name="pointerOverUi">The pointer is over clickable UI (only matters on the frame of the press).</param>
        /// <param name="pressStartedOnUi">Kept between frames by the caller: the current press began over UI.</param>
        public static bool UseSkill(bool held, bool pressedThisFrame, bool pointerOverUi, ref bool pressStartedOnUi)
        {
            if (pressedThisFrame)
                pressStartedOnUi = pointerOverUi;
            if (!held)
            {
                pressStartedOnUi = false;
                return false;
            }
            return !pressStartedOnUi;
        }
    }
}
