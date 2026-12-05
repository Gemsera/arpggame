using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Development switches for combat, set in the Inspector (also during Play Mode). Put one on any GameObject in the
    /// combat scene; without one, the defaults below apply. Not for gameplay settings.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatDebugOptions : MonoBehaviour
    {
        [Tooltip("Log every skill release on the server. Floods the Console with many monsters; off by default. " +
                 "Goes away once hit events exist (U5).")]
        [SerializeField] private bool logSkillReleases;

        [Tooltip("Log every hit and miss on the server: who, whom, damage per type, life and plates left. Off by default.")]
        [SerializeField] private bool logHits;

        [Tooltip("Draw each melee swing's range and arc for a moment (Scene view, or Game view with Gizmos on).")]
        [SerializeField] private bool drawMeleeArcs = true;

        [Tooltip("How long a drawn melee arc stays visible, in seconds.")]
        [SerializeField, Min(0.02f)] private float meleeArcSeconds = 0.3f;

        /// <summary>The enabled options, if any.</summary>
        public static CombatDebugOptions Active { get; private set; }

        /// <summary>Off unless an enabled CombatDebugOptions turns it on.</summary>
        public static bool LogSkillReleases => Active != null && Active.logSkillReleases;

        /// <summary>Off unless an enabled CombatDebugOptions turns it on.</summary>
        public static bool LogHits => Active != null && Active.logHits;

        /// <summary>On unless an enabled CombatDebugOptions turns it off.</summary>
        public static bool DrawMeleeArcs => Active == null || Active.drawMeleeArcs;

        public static float MeleeArcSeconds => Active != null ? Active.meleeArcSeconds : 0.3f;

        private void OnEnable() => Active = this;

        private void OnDisable()
        {
            if (Active == this)
                Active = null;
        }

        // With domain reload off, statics survive between play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlayMode() => Active = null;
    }
}
