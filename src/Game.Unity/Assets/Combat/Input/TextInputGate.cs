using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Lets UI tell input "the player is typing", without Game.Combat knowing about the UI, like <see cref="UiPointerGate"/>:
    /// UI registers checks, and while any says yes, <see cref="PlayerInputSystem"/> writes a neutral command (no movement,
    /// no skill) every tick and other key handlers (the inventory's I and Esc) ignore their keys.
    /// </summary>
    public static class TextInputGate
    {
        private static readonly List<Func<bool>> Checks = new List<Func<bool>>();

        public static void Register(Func<bool> check)
        {
            if (check != null && !Checks.Contains(check))
                Checks.Add(check);
        }

        public static void Unregister(Func<bool> check) => Checks.Remove(check);

        /// <summary>True while any registered check says text input has the keyboard.</summary>
        public static bool IsTyping
        {
            get
            {
                for (int i = 0; i < Checks.Count; i++)
                {
                    if (Checks[i]())
                        return true;
                }
                return false;
            }
        }

        /// <summary>Removes every check. For tests, and for play mode with domain reload off.</summary>
        public static void Clear() => Checks.Clear();

        // With domain reload off, statics survive between play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlayMode() => Clear();
    }
}
