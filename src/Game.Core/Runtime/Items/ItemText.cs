using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core.Stats;

namespace Game.Core.Items
{
    /// <summary>
    /// Plain display text for items, using base, mod and stat ids as names. Formatting only:
    /// real names, stat descriptions and localization come later as their own layer.
    /// </summary>
    /// <remarks>
    /// Tiers read "tier 2/3": 1-based from the lowest tier, out of the mod's tier count, so the
    /// highest tier has the highest number (not PoE's "T1 is best"). An unidentified item shows its
    /// title, requirements, properties and implicits, but its mods only as "unidentified".
    /// </remarks>
    public static class ItemText
    {
        /// <summary>The line shown instead of an unidentified item's mods.</summary>
        public const string UnidentifiedLine = "unidentified";

        /// <summary>"iron_ring (Rare)", or "iron_ring (Rare, unidentified)".</summary>
        public static string Title(Item item)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            return item.IsIdentified
                ? $"{item.Base.Id} ({item.Rarity})"
                : $"{item.Base.Id} ({item.Rarity}, unidentified)";
        }

        /// <summary>
        /// "requires level 10, 30 strength, 20 intelligence"; an empty string when the item has none.
        /// </summary>
        public static string Requirements(ItemRequirements requirements)
        {
            var parts = new List<string>(4);
            if (requirements.Level > 0)
                parts.Add($"level {requirements.Level}");
            if (requirements.Strength > 0)
                parts.Add($"{requirements.Strength} strength");
            if (requirements.Dexterity > 0)
                parts.Add($"{requirements.Dexterity} dexterity");
            if (requirements.Intelligence > 0)
                parts.Add($"{requirements.Intelligence} intelligence");
            return parts.Count == 0 ? "" : "requires " + string.Join(", ", parts);
        }

        /// <summary>"needs 30 strength, has 20" or "needs level 10, has 9".</summary>
        public static string Unmet(UnmetRequirement unmet)
        {
            string actual = StatText.Number(unmet.Actual);
            return unmet.Kind == RequirementKind.Level
                ? $"needs level {unmet.Required}, has {actual}"
                : $"needs {unmet.Required} {unmet.Kind.ToString().ToLowerInvariant()}, has {actual}";
        }

        /// <summary>
        /// The item's final properties: "local_armour: 120 (modified)", "local_physical_damage: 13–26".
        /// "(modified)" marks values that implicits or mods changed.
        /// </summary>
        public static IReadOnlyList<string> Properties(Item item, StatRegistry stats)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));

            var lines = new List<string>(item.Properties.Count);
            foreach (ItemProperty p in item.Properties)
            {
                StatDefinition def = stats[p.StatIndex];
                string value = def.Kind == StatKind.Range
                    ? StatText.Range(def, StatFormula.Widen(p.Min), StatFormula.Widen(p.Max))
                    : StatText.Amount(def, StatFormula.Widen(p.Min));
                lines.Add(p.IsModified ? $"{def.Id}: {value} (modified)" : $"{def.Id}: {value}");
            }
            return lines;
        }

        /// <summary>The base's implicits, one line per grant: "maximum_life: 20".</summary>
        public static IReadOnlyList<string> Implicits(Item item, StatRegistry stats)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));

            var lines = new List<string>(item.Base.Implicits.Count);
            foreach (StatGrant grant in item.Base.Implicits)
                lines.Add(StatText.Grant(stats, grant));
            return lines;
        }

        /// <summary>
        /// One line per mod, in item order: "flat_life tier 2/3: 15", "added_fire tier 1/1: 2–3",
        /// "life_and_armour tier 1/1: 6, 15". An unidentified item gives just <see cref="UnidentifiedLine"/>;
        /// an item with no mods gives none.
        /// </summary>
        public static IReadOnlyList<string> Mods(Item item, ModRegistry mods)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (mods == null)
                throw new ArgumentNullException(nameof(mods));

            if (item.Mods.Count == 0)
                return Array.Empty<string>();
            if (!item.IsIdentified)
                return new[] { UnidentifiedLine };

            var lines = new List<string>(item.Mods.Count);
            for (int i = 0; i < item.Mods.Count; i++)
                lines.Add(Mod(item.Mods[i], mods));
            return lines;
        }

        /// <summary>One rolled mod: "flat_life tier 2/3: 15". Doesn't check identification.</summary>
        public static string Mod(RolledMod mod, ModRegistry mods)
        {
            if (mod == null)
                throw new ArgumentNullException(nameof(mod));
            if (mods == null)
                throw new ArgumentNullException(nameof(mods));

            ModDefinition def = mods[mod.ModIndex];
            ModTier tier = def.Tiers[mod.TierIndex];
            var values = new string[tier.Rolls.Count];
            for (int k = 0; k < values.Length; k++)
            {
                StatRoll roll = tier.Rolls[k];
                StatDefinition stat = mods.Stats[roll.StatIndex];
                RolledValue v = mod.Values[k];
                values[k] = roll.IsRange
                    ? StatText.Range(stat, StatFormula.Widen(v.Low), StatFormula.Widen(v.High))
                    : StatText.Value(stat, StatFormula.Widen(v.Low));
            }
            return $"{def.Id} {Tier(mod.TierIndex, def.Tiers.Count)}: {string.Join(", ", values)}";
        }

        /// <summary>"tier 2/3" for tier index 1 of 3: 1-based from the lowest, so higher numbers are better.</summary>
        public static string Tier(int tierIndex, int tierCount)
            => string.Format(CultureInfo.InvariantCulture, "tier {0}/{1}", tierIndex + 1, tierCount);

        /// <summary>
        /// Every line of a simple tooltip: title, item level, requirements (if any), properties,
        /// implicits, then mods.
        /// </summary>
        public static IReadOnlyList<string> Lines(Item item, ModRegistry mods)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (mods == null)
                throw new ArgumentNullException(nameof(mods));

            var lines = new List<string> { Title(item), $"item level {item.ItemLevel}" };
            string requirements = Requirements(item.Base.Requirements);
            if (requirements.Length > 0)
                lines.Add(requirements);
            lines.AddRange(Properties(item, mods.Stats));
            lines.AddRange(Implicits(item, mods.Stats));
            lines.AddRange(Mods(item, mods));
            return lines;
        }
    }
}
