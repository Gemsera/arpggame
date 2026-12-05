using Game.Core.Combat;

namespace Game.Presentation
{
    /// <summary>How a hit was avoided. Only evasion exists now; block and dodge come later.</summary>
    public enum HitAvoidance : byte
    {
        /// <summary>The hit landed.</summary>
        None = 0,

        /// <summary>Accuracy lost to evasion (HitEventRpc.IsHit false).</summary>
        Evaded = 1,
    }

    /// <summary>Whose number it is, from the local player's point of view.</summary>
    public enum NumberSide : byte
    {
        /// <summary>Between others: no number.</summary>
        Hidden = 0,

        /// <summary>The local player dealt it.</summary>
        Dealt = 1,

        /// <summary>The local player took it (or avoided it).</summary>
        Taken = 2,
    }

    /// <summary>What a number says.</summary>
    public enum NumberText : byte
    {
        /// <summary>The damage amount.</summary>
        Amount = 0,

        /// <summary>The local player's hit was avoided ("Miss").</summary>
        Miss = 1,

        /// <summary>The local player avoided a hit ("Evade").</summary>
        Evade = 2,
    }

    /// <summary>A number's size.</summary>
    public enum NumberStyle : byte
    {
        Normal = 0,

        /// <summary>Crits and killing blows.</summary>
        Big = 1,
    }

    /// <summary>What to show for one hit.</summary>
    public readonly struct NumberDecision
    {
        public NumberSide Side { get; }
        public NumberText Text { get; }
        public NumberStyle Style { get; }

        public bool IsShown => Side != NumberSide.Hidden;

        public NumberDecision(NumberSide side, NumberText text, NumberStyle style)
        {
            Side = side;
            Text = text;
            Style = style;
        }

        public override string ToString() => $"{Side} {Text} {Style}";
    }

    /// <summary>
    /// The decisions behind damage numbers, as plain values so they can be tested: whether a hit gets a number and what
    /// it says, how a number moves over its life, and whether a point is on screen. The system does the entity lookups
    /// and passes flags in.
    /// </summary>
    public static class DamageNumberMath
    {
        /// <summary>
        /// The number for a hit. Taken wins over dealt (a self-hit is taken); with neither the hit is hidden. An avoided
        /// hit says "Miss" when the local player dealt it and "Evade" when the local player took it, in the normal size;
        /// a landed hit shows its amount, big for a crit or a killing blow.
        /// </summary>
        public static NumberDecision Decide(bool attackerIsLocal, bool targetIsLocal, bool isCrit, bool isKill,
                                            HitAvoidance avoidance)
        {
            NumberSide side = targetIsLocal ? NumberSide.Taken : attackerIsLocal ? NumberSide.Dealt : NumberSide.Hidden;
            if (side == NumberSide.Hidden)
                return default;

            if (avoidance != HitAvoidance.None)
                return new NumberDecision(side, AvoidedText(side, avoidance), NumberStyle.Normal);

            return new NumberDecision(side, NumberText.Amount, isCrit || isKill ? NumberStyle.Big : NumberStyle.Normal);
        }

        /// <summary>The hit's total damage as received, summed as doubles; negative and NaN amounts count as 0.</summary>
        public static double Total(float physical, float fire, float cold, float lightning, float chaos)
            => new DamageAmounts(physical, fire, cold, lightning, chaos).Total;

        /// <summary>
        /// Where a number is at <paramref name="age"/> seconds: how far it has risen (world units, easing out to
        /// <paramref name="rise"/> at the end of its life) and its opacity (full for the first 60% of its life, then
        /// fading to 0). A lifetime not above 0 counts as already over.
        /// </summary>
        public static void Motion(float age, float lifetime, float rise, out float risen, out float alpha)
        {
            float t = lifetime > 0f ? Clamp01(age / lifetime) : 1f;
            float inv = 1f - t;
            risen = rise * (1f - inv * inv);
            const float fadeStart = 0.6f;
            alpha = t <= fadeStart ? 1f : 1f - (t - fadeStart) / (1f - fadeStart);
        }

        /// <summary>True once a number has lived its lifetime.</summary>
        public static bool IsExpired(float age, float lifetime) => !(age < lifetime);

        /// <summary>
        /// A sideways offset so numbers from hits on the same spot don't cover each other: the 1st, 4th, 7th... number
        /// in the middle, the 2nd, 5th... one step right, the 3rd, 6th... one step left.
        /// </summary>
        public static float SideOffset(int sequence, float step)
        {
            int slot = sequence % 3;
            if (slot < 0)
                slot += 3;
            return slot == 1 ? step : slot == 2 ? -step : 0f;
        }

        /// <summary>
        /// Whether a viewport point (x and y 0 to 1 across the screen, z the distance in front of the camera) is on
        /// screen, allowing <paramref name="margin"/> (a fraction of the screen) past each edge. Behind the camera is
        /// never on screen.
        /// </summary>
        public static bool IsOnScreen(float x, float y, float z, float margin)
        {
            if (!(z > 0f))
                return false;
            float m = margin > 0f ? margin : 0f;
            return x >= -m && x <= 1f + m && y >= -m && y <= 1f + m;
        }

        private static NumberText AvoidedText(NumberSide side, HitAvoidance avoidance)
        {
            // Block and dodge will get their own words here, from the outcome.
            switch (avoidance)
            {
                case HitAvoidance.Evaded:
                default:
                    return side == NumberSide.Taken ? NumberText.Evade : NumberText.Miss;
            }
        }

        private static float Clamp01(float v) => v > 0f ? (v < 1f ? v : 1f) : 0f; // NaN gives 0
    }
}
