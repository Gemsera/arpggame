using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// How combat looks on the client: monster health bars and death effects (damage numbers come in U6b-2). Presentation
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
    }
}
