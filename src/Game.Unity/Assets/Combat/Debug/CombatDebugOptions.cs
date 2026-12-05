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

        [Tooltip("Log every hit and miss on the server: who, whom, damage per type, life and plates left. Off by default.")]
        [SerializeField] private bool logHits;

        [Tooltip("Log the hit and death events each client receives, with the resolved death effects. Off by default.")]
        [SerializeField] private bool logClientEvents;

        [Tooltip("Draw each melee swing's range and arc for a moment (Scene view, or Game view with Gizmos on).")]
        [SerializeField] private bool drawMeleeArcs = true;

        [Tooltip("How long a drawn melee arc stays visible, in seconds.")]
        [SerializeField, Min(0.02f)] private float meleeArcSeconds = 0.3f;

        [Tooltip("Server: roll each monster's loot this many extra times (new seeds from the loot stream), to see more " +
                 "drops while testing. 0 = normal drops. Leaves the drop rate data alone.")]
        [SerializeField, Min(0)] private int extraLootRolls;

        [Tooltip("Log every loot pile on the server: the monster, and each item's base, rarity and mod count. Off by default.")]
        [SerializeField] private bool logLoot;

        [Tooltip("Log inventory traffic: server moves and syncs, and each client's copy of its inventory after every " +
                 "change. Off by default.")]
        [SerializeField] private bool logInventory;

        /// <summary>The enabled options, if any.</summary>
        public static CombatDebugOptions Active { get; private set; }


        /// <summary>Off unless an enabled CombatDebugOptions turns it on.</summary>
        public static bool LogHits => Active != null && Active.logHits;

        /// <summary>Off unless an enabled CombatDebugOptions turns it on.</summary>
        public static bool LogClientEvents => Active != null && Active.logClientEvents;

        /// <summary>On unless an enabled CombatDebugOptions turns it off.</summary>
        public static bool DrawMeleeArcs => Active == null || Active.drawMeleeArcs;

        public static float MeleeArcSeconds => Active != null ? Active.meleeArcSeconds : 0.3f;

        /// <summary>0 unless an enabled CombatDebugOptions sets it.</summary>
        public static int ExtraLootRolls => Active != null ? Active.extraLootRolls : 0;

        /// <summary>Off unless an enabled CombatDebugOptions turns it on.</summary>
        public static bool LogLoot => Active != null && Active.logLoot;

        /// <summary>Off unless an enabled CombatDebugOptions turns it on.</summary>
        public static bool LogInventory => Active != null && Active.logInventory;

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
