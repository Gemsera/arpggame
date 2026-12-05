using System;
using System.Collections.Generic;
using Game.Core.Stats;

namespace Game.Core.Items
{
    /// <summary>What a tooltip line is, so a UI can pick its style (colours) without parsing text.</summary>
    public enum TooltipLineKind : byte
    {
        /// <summary>"iron_ring (Rare)": coloured by the item's rarity.</summary>
        Title,

        /// <summary>An equipped item that gives nothing: "inactive: requirements not met".</summary>
        Inactive,

        ItemLevel,

        /// <summary>One requirement the character meets (or nothing to compare with).</summary>
        RequirementMet,

        /// <summary>One requirement the character doesn't meet: shown red.</summary>
        RequirementUnmet,

        Property,

        /// <summary>A property implicits or mods changed: shown as modified.</summary>
        ModifiedProperty,

        Implicit,
        Mod,

        /// <summary>Stands in for an unidentified item's mods.</summary>
        Unidentified,
    }

    /// <summary>One tooltip line: its kind and its text.</summary>
    public readonly struct TooltipLine
    {
        public TooltipLineKind Kind { get; }
        public string Text { get; }

        public TooltipLine(TooltipLineKind kind, string text)
        {
            Kind = kind;
            Text = text ?? throw new ArgumentNullException(nameof(text));
        }

        public override string ToString() => $"{Kind}: {Text}";
    }

    /// <summary>
    /// What requirements are compared against: the character's level and compiled (rounded down) attributes. On the
    /// client these come from the owner-only attributes the server replicates.
    /// </summary>
    public readonly struct CharacterAttributes
    {
        public int Level { get; }
        public int Strength { get; }
        public int Dexterity { get; }
        public int Intelligence { get; }

        public CharacterAttributes(int level, int strength, int dexterity, int intelligence)
        {
            Level = level;
            Strength = strength;
            Dexterity = dexterity;
            Intelligence = intelligence;
        }
    }

    /// <summary>
    /// The minimal item tooltip as structured lines, in order: title, inactive (equipped items that give nothing),
    /// item level, one line per requirement (met or unmet), properties, implicits, then mods or "unidentified".
    /// Text uses ids as names, like <see cref="ItemText"/>; real names come later.
    /// </summary>
    /// <remarks>
    /// The rarity is passed in rather than read from the item: a client's copy of an unidentified item has no mods
    /// (the server doesn't send them), so it would derive Normal; the rarity comes from the snapshot instead.
    /// Properties come from the item as it is, so on the client an unidentified item shows base and implicit values only.
    /// <para>
    /// Requirements compare against the given attributes. For an equipped item those already exclude it when it is
    /// inactive (an inactive item adds nothing), which matches what the requirement check used.
    /// </para>
    /// </remarks>
    public static class ItemTooltip
    {
        public const string InactiveLine = "inactive: requirements not met";

        /// <param name="item">The item (on the client, built from its snapshot).</param>
        /// <param name="rarity">The rarity to show (the snapshot's).</param>
        /// <param name="mods">The mod registry the item was made with.</param>
        /// <param name="character">What to compare requirements with; null shows every requirement as met.</param>
        /// <param name="inactive">True for an equipped item that gives nothing.</param>
        public static IReadOnlyList<TooltipLine> Lines(Item item, ItemRarity rarity, ModRegistry mods,
                                                       CharacterAttributes? character = null, bool inactive = false)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (mods == null)
                throw new ArgumentNullException(nameof(mods));

            var lines = new List<TooltipLine>();
            lines.Add(new TooltipLine(TooltipLineKind.Title, Title(item, rarity)));
            if (inactive)
                lines.Add(new TooltipLine(TooltipLineKind.Inactive, InactiveLine));
            lines.Add(new TooltipLine(TooltipLineKind.ItemLevel, $"item level {item.ItemLevel}"));

            ItemRequirements req = item.Base.Requirements;
            AddRequirement(lines, req.Level, character?.Level, $"requires level {req.Level}");
            AddRequirement(lines, req.Strength, character?.Strength, $"requires {req.Strength} strength");
            AddRequirement(lines, req.Dexterity, character?.Dexterity, $"requires {req.Dexterity} dexterity");
            AddRequirement(lines, req.Intelligence, character?.Intelligence, $"requires {req.Intelligence} intelligence");

            StatRegistry stats = mods.Stats;
            foreach (ItemProperty p in item.Properties)
            {
                StatDefinition def = stats[p.StatIndex];
                string value = def.Kind == StatKind.Range
                    ? StatText.Range(def, StatFormula.Widen(p.Min), StatFormula.Widen(p.Max))
                    : StatText.Amount(def, StatFormula.Widen(p.Min));
                lines.Add(new TooltipLine(p.IsModified ? TooltipLineKind.ModifiedProperty : TooltipLineKind.Property,
                                          $"{def.Id}: {value}"));
            }

            foreach (StatGrant grant in item.Base.Implicits)
                lines.Add(new TooltipLine(TooltipLineKind.Implicit, StatText.Grant(stats, grant)));

            if (!item.IsIdentified)
            {
                if (rarity != ItemRarity.Normal || item.Mods.Count > 0)
                    lines.Add(new TooltipLine(TooltipLineKind.Unidentified, ItemText.UnidentifiedLine));
            }
            else
            {
                foreach (RolledMod mod in item.Mods)
                    lines.Add(new TooltipLine(TooltipLineKind.Mod, ItemText.Mod(mod, mods)));
            }
            return lines;
        }

        /// <summary>"iron_ring (Rare)", or "iron_ring (Rare, unidentified)", with the given rarity.</summary>
        public static string Title(Item item, ItemRarity rarity)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            return item.IsIdentified ? $"{item.Base.Id} ({rarity})" : $"{item.Base.Id} ({rarity}, unidentified)";
        }

        private static void AddRequirement(List<TooltipLine> lines, int required, int? have, string text)
        {
            if (required <= 0)
                return;
            bool met = !have.HasValue || have.Value >= required;
            lines.Add(new TooltipLine(met ? TooltipLineKind.RequirementMet : TooltipLineKind.RequirementUnmet, text));
        }
    }
}
