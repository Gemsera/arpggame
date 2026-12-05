using Game.Core.Items;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>What a ground item's label shows: its text and colour.</summary>
    public readonly struct GroundLabel
    {
        public string Text { get; }
        public Color Color { get; }

        public GroundLabel(string text, Color color)
        {
            Text = text;
            Color = color;
        }

        public override string ToString() => $"{Text} {Color}";
    }

    /// <summary>
    /// Decides a ground item's label from what clients know about it: its base and rarity. The one place for this, so the
    /// item filter (colours, sounds, hiding) can replace it later without touching anything else.
    /// </summary>
    public static class GroundLabelStyle
    {
        /// <summary>Normal items: white.</summary>
        public static readonly Color Normal = new Color32(255, 255, 255, 255);

        /// <summary>Magic items: blue.</summary>
        public static readonly Color Magic = new Color32(136, 136, 255, 255);

        /// <summary>Rare items: yellow.</summary>
        public static readonly Color Rare = new Color32(255, 255, 119, 255);

        /// <summary>
        /// The label for an item: the base id as text (bases have no display names yet; dropped items with mods are
        /// unidentified, so the base is all PoE would name anyway), coloured by rarity (white, blue, yellow, as in PoE). An empty id shows "?" and an
        /// unknown rarity counts as normal.
        /// </summary>
        public static GroundLabel For(string baseId, ItemRarity rarity)
        {
            string text = string.IsNullOrEmpty(baseId) ? "?" : baseId;
            Color color;
            switch (rarity)
            {
                case ItemRarity.Magic: color = Magic; break;
                case ItemRarity.Rare: color = Rare; break;
                default: color = Normal; break;
            }
            return new GroundLabel(text, color);
        }
    }
}
