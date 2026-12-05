using Game.Core.Skills;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// How combat looks on the client: monster health bars, death effects, damage numbers and ground item labels. Presentation
    /// only; nothing here changes the simulation. Create one with Assets > Create > ARPG > Combat Presentation Settings
    /// and assign it to the scene's <see cref="CombatPresenter"/>. All values are placeholders.
    /// </summary>
    [CreateAssetMenu(menuName = "ARPG/Combat Presentation Settings", fileName = "CombatPresentationSettings")]
    public sealed class CombatPresentationSettings : ScriptableObject
    {
        [Header("Monster health bars")]
        [Tooltip("Bar width and height in world units. The bar always faces the camera.")]
        [SerializeField] private Vector2 barSize = new Vector2(1.2f, 0.18f);

        [Tooltip("How far above the monster's position the bar's centre sits, in world units.")]
        [SerializeField] private float barHeight = 2.2f;

        [Tooltip("Part of the bar's height used by the plate row (bottom), when the monster has plates.")]
        [SerializeField, Range(0.1f, 0.9f)] private float plateRowHeight = 0.35f;

        [Tooltip("Gap between the plate row and the life bar, as a part of the bar's height.")]
        [SerializeField, Range(0f, 0.3f)] private float rowGap = 0.08f;

        [Tooltip("Gap between plate pips, as a part of one pip's width.")]
        [SerializeField, Range(0f, 0.6f)] private float plateGap = 0.15f;

        [SerializeField] private Color lifeColor = new Color(0.78f, 0.12f, 0.10f, 1f);
        [SerializeField] private Color backColor = new Color(0.05f, 0.05f, 0.05f, 0.75f);
        [SerializeField] private Color plateColor = new Color(0.85f, 0.85f, 0.90f, 1f);
        [SerializeField] private Color plateEmptyColor = new Color(0.20f, 0.20f, 0.22f, 0.75f);

        [Header("Death effects")]
        [Tooltip("Most instances of one effect alive at once. When all are playing, the oldest is restarted for the new death.")]
        [SerializeField, Min(1)] private int effectPoolSize = 16;

        [Tooltip("Death effect scale with no overkill.")]
        [SerializeField, Min(0.01f)] private float overkillMinScale = 1f;

        [Tooltip("Death effect scale at (and beyond) the overkill fraction below.")]
        [SerializeField, Min(0.01f)] private float overkillMaxScale = 2f;

        [Tooltip("Overkill as a fraction of the dead target's maximum life that gives the maximum scale (1 = overkill " +
                 "equal to its whole life).")]
        [SerializeField, Min(0f)] private float overkillFractionAtMax = 1f;

        [Header("Damage numbers")]
        [Tooltip("Show numbers for hits the local player deals or takes. PoE has none; whether to keep them is a later call.")]
        [SerializeField] private bool showDamageNumbers = true;

        [Tooltip("How long a number stays, in seconds.")]
        [SerializeField, Min(0.05f)] private float numberLifetime = 0.9f;

        [Tooltip("How high a number starts above the hit position, in world units.")]
        [SerializeField] private float numberStartHeight = 1f;

        [Tooltip("How far a number rises over its life, in world units.")]
        [SerializeField] private float numberRise = 1.2f;

        [Tooltip("Sideways step between numbers from hits on the same spot, in world units.")]
        [SerializeField, Min(0f)] private float numberSideStep = 0.35f;

        [Tooltip("Most numbers on screen; at the cap the oldest is reused.")]
        [SerializeField, Min(1)] private int numberCap = 64;

        [Tooltip("How far past the screen edge (a fraction of the screen) a number still counts as on screen.")]
        [SerializeField, Range(0f, 0.5f)] private float numberScreenMargin = 0.05f;

        [SerializeField, Min(1f)] private float numberFontSize = 22f;

        [Tooltip("Font size for crits and killing blows.")]
        [SerializeField, Min(1f)] private float numberBigFontSize = 34f;

        [SerializeField] private Color physicalColor = new Color(0.92f, 0.90f, 0.85f, 1f);
        [SerializeField] private Color fireColor = new Color(1.00f, 0.55f, 0.15f, 1f);
        [SerializeField] private Color coldColor = new Color(0.55f, 0.80f, 1.00f, 1f);
        [SerializeField] private Color lightningColor = new Color(1.00f, 0.92f, 0.30f, 1f);
        [SerializeField] private Color chaosColor = new Color(0.75f, 0.35f, 0.95f, 1f);

        [Tooltip("Colour of damage the local player takes.")]
        [SerializeField] private Color takenColor = new Color(0.95f, 0.15f, 0.12f, 1f);

        [Tooltip("Colour of Miss and Evade.")]
        [SerializeField] private Color avoidedColor = new Color(0.75f, 0.75f, 0.75f, 1f);

        [Tooltip("Shown when the local player's hit is avoided.")]
        [SerializeField] private string missText = "Miss";

        [Tooltip("Shown when the local player avoids a hit by evasion.")]
        [SerializeField] private string evadeText = "Evade";

        [Header("HUD messages")]
        [Tooltip("How long a short HUD message (Picked up..., Too far, Inventory full) stays, in seconds.")]
        [SerializeField, Min(0.1f)] private float hudMessageSeconds = 2f;

        [Header("Ground item labels")]
        [Tooltip("How far above a ground item its label sits, in world units.")]
        [SerializeField] private float groundLabelHeight = 0.35f;

        [SerializeField, Min(1f)] private float groundLabelFontSize = 14f;

        [Tooltip("Space between stacked labels, in panel units.")]
        [SerializeField, Min(0f)] private float groundLabelGap = 2f;

        [Tooltip("How far past the screen edge (a fraction of the screen) a label still counts as on screen.")]
        [SerializeField, Range(0f, 0.5f)] private float groundLabelScreenMargin = 0.02f;

        public Vector2 BarSize => barSize;
        public float BarHeight => barHeight;
        public float PlateRowHeight => plateRowHeight;
        public float RowGap => rowGap;
        public float PlateGap => plateGap;
        public Color LifeColor => lifeColor;
        public Color BackColor => backColor;
        public Color PlateColor => plateColor;
        public Color PlateEmptyColor => plateEmptyColor;
        public int EffectPoolSize => effectPoolSize;
        public float OverkillMinScale => overkillMinScale;
        public float OverkillMaxScale => overkillMaxScale;
        public float OverkillFractionAtMax => overkillFractionAtMax;
        public float HudMessageSeconds => hudMessageSeconds;
        public float GroundLabelHeight => groundLabelHeight;
        public float GroundLabelFontSize => groundLabelFontSize;
        public float GroundLabelGap => groundLabelGap;
        public float GroundLabelScreenMargin => groundLabelScreenMargin;
        public bool ShowDamageNumbers => showDamageNumbers;
        public float NumberLifetime => numberLifetime;
        public float NumberStartHeight => numberStartHeight;
        public float NumberRise => numberRise;
        public float NumberSideStep => numberSideStep;
        public int NumberCap => numberCap;
        public float NumberScreenMargin => numberScreenMargin;
        public float NumberFontSize => numberFontSize;
        public float NumberBigFontSize => numberBigFontSize;
        public Color TakenColor => takenColor;
        public Color AvoidedColor => avoidedColor;
        public string MissText => missText;
        public string EvadeText => evadeText;

        /// <summary>The colour of damage the local player deals, by its main damage type.</summary>
        public Color DamageTypeColor(DamageType type)
        {
            switch (type)
            {
                case DamageType.Fire: return fireColor;
                case DamageType.Cold: return coldColor;
                case DamageType.Lightning: return lightningColor;
                case DamageType.Chaos: return chaosColor;
                default: return physicalColor;
            }
        }
    }
}
