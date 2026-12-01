using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;

namespace Game.Core.Crafting
{
    /// <summary>Action orbs. Each hits one mod: a random one, or one a resonator targets.</summary>
    public enum Orb : byte
    {
        /// <summary>Removes the mod.</summary>
        Strip,
        /// <summary>Rerolls the mod's values within its tier.</summary>
        Polish,
        /// <summary>
        /// Replaces the mod with a different forge mod. If no different mod fits, the same mod
        /// stays at its tier with new values.
        /// </summary>
        Reroll,
    }

    public enum CraftOutcome : byte
    {
        /// <summary>The orb did what it does.</summary>
        Changed,
        /// <summary>The orb was used up with no change (e.g. a failed temper).</summary>
        Failed,
        /// <summary>The mod lost a tier (temper).</summary>
        Dropped,
    }

    /// <summary>What one orb use did. The orb is consumed whatever the outcome.</summary>
    public sealed class CraftResult
    {
        public Orb Orb { get; }
        public CraftOutcome Outcome { get; }

        /// <summary>Position of the mod the orb hit, before the change.</summary>
        public int ModPosition { get; }

        public RolledMod OldMod { get; }

        /// <summary>The mod now at <see cref="ModPosition"/>; null if it was removed.</summary>
        public RolledMod NewMod { get; }

        /// <summary>
        /// True if a mod crafting can't roll (no forge source: drop-only or sear-only) was removed
        /// or replaced. It is gone for good.
        /// </summary>
        public bool LostUncraftableMod { get; }

        internal CraftResult(Orb orb, CraftOutcome outcome, int modPosition, RolledMod oldMod, RolledMod newMod,
                             bool lostUncraftableMod)
        {
            Orb = orb;
            Outcome = outcome;
            ModPosition = modPosition;
            OldMod = oldMod;
            NewMod = newMod;
            LostUncraftableMod = lostUncraftableMod;
        }
    }

    /// <summary>
    /// Uses action orbs on items, on the server, with a seeded random generator.
    /// Rules for every orb: the item must be identified and have a mod the orb can hit.
    /// <see cref="CanApply"/> is a preview that changes nothing; a refused use doesn't consume
    /// the orb, an allowed one always does (removing it from the inventory is the caller's job).
    /// Pass a target position to hit a specific mod (resonators), or null for a random one.
    /// </summary>
    public static class OrbCrafting
    {
        public static bool CanApply(Item item, Orb orb, ModRegistry mods, int? target, out string reason)
        {
            CheckArgs(item, mods);
            reason = Check(item, orb, mods, target);
            return reason == null;
        }

        /// <summary>
        /// Preview for warnings: true if this use could remove or replace a mod crafting can't roll.
        /// With a random target, true if any mod the orb could hit is one.
        /// </summary>
        public static bool CouldLoseUncraftableMod(Item item, Orb orb, ModRegistry mods, int? target)
        {
            CheckArgs(item, mods);
            if (Check(item, orb, mods, target) != null)
                return false;

            foreach (int position in Targets(item, orb, mods, target))
            {
                if (WouldRemoveMod(item, orb, mods, position) && !IsCraftable(mods[item.Mods[position].ModIndex]))
                    return true;
            }
            return false;
        }

        public static CraftResult Apply(Item item, Orb orb, ModRegistry mods, GameRandom random, int? target = null)
        {
            CheckArgs(item, mods);
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            string reason = Check(item, orb, mods, target);
            if (reason != null)
                throw new InvalidOperationException(reason);

            List<int> targets = Targets(item, orb, mods, target);
            int position = targets[random.NextInt(targets.Count)];
            RolledMod old = item.Mods[position];

            switch (orb)
            {
                case Orb.Strip:
                    {
                        item.RemoveModAt(position);
                        return new CraftResult(orb, CraftOutcome.Changed, position, old, null,
                                               !IsCraftable(mods[old.ModIndex]));
                    }
                case Orb.Polish:
                    {
                        RolledMod polished = ModRoller.RollValues(mods, old.ModIndex, old.TierIndex, random);
                        item.ReplaceModAt(position, polished);
                        return new CraftResult(orb, CraftOutcome.Changed, position, old, polished, false);
                    }
                case Orb.Reroll:
                    {
                        if (ModRoller.TryRollDifferentReplacement(item, position, mods, ModSources.Forge, random, out RolledMod rerolled))
                        {
                            item.ReplaceModAt(position, rerolled);
                            return new CraftResult(orb, CraftOutcome.Changed, position, old, rerolled,
                                                   !IsCraftable(mods[old.ModIndex]));
                        }

                        // Nothing else fits: same mod and tier, new values.
                        RolledMod same = ModRoller.RollValues(mods, old.ModIndex, old.TierIndex, random);
                        item.ReplaceModAt(position, same);
                        return new CraftResult(orb, CraftOutcome.Changed, position, old, same, false);
                    }
                default:
                    throw new ArgumentOutOfRangeException(nameof(orb), orb, "Unknown orb.");
            }
        }

        /// <summary>Null if the orb can be used; otherwise why not.</summary>
        private static string Check(Item item, Orb orb, ModRegistry mods, int? target)
        {
            if (!item.IsIdentified)
                return "Identify the item first.";
            if (item.Mods.Count == 0)
                return "The item has no mods.";

            if (target.HasValue)
            {
                if (target.Value < 0 || target.Value >= item.Mods.Count)
                    return $"There's no mod at position {target.Value}.";
                if (!CanHit(item, orb, mods, target.Value))
                    return $"{orb} can't change '{mods[item.Mods[target.Value].ModIndex].Id}'.";
                return null;
            }

            return Targets(item, orb, mods, null).Count == 0 ? $"No mod on the item can be changed by {orb}." : null;
        }

        /// <summary>Positions the orb could hit: just the target, or every mod it can change.</summary>
        private static List<int> Targets(Item item, Orb orb, ModRegistry mods, int? target)
        {
            var positions = new List<int>();
            if (target.HasValue)
            {
                positions.Add(target.Value);
                return positions;
            }
            for (int i = 0; i < item.Mods.Count; i++)
            {
                if (CanHit(item, orb, mods, i))
                    positions.Add(i);
            }
            return positions;
        }

        private static bool CanHit(Item item, Orb orb, ModRegistry mods, int position)
        {
            switch (orb)
            {
                case Orb.Strip:
                    return true;
                case Orb.Polish:
                    return HasRollRange(mods, item.Mods[position]);
                case Orb.Reroll:
                    return ModRoller.HasDifferentReplacement(item, position, mods, ModSources.Forge)
                        || HasRollRange(mods, item.Mods[position]);
                default:
                    return false;
            }
        }

        /// <summary>True if any value of the mod's tier can roll to something else.</summary>
        private static bool HasRollRange(ModRegistry mods, RolledMod mod)
        {
            foreach (StatRoll roll in mods[mod.ModIndex].Tiers[mod.TierIndex].Rolls)
            {
                if (roll.LowFrom < roll.LowTo || (roll.IsRange && roll.HighFrom < roll.HighTo))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// True if using the orb at this position takes the mod off the item (strip, or a reroll
        /// that lands on a different mod), so an uncraftable mod there would be lost.
        /// </summary>
        private static bool WouldRemoveMod(Item item, Orb orb, ModRegistry mods, int position)
        {
            switch (orb)
            {
                case Orb.Strip:
                    return true;
                case Orb.Reroll:
                    return ModRoller.HasDifferentReplacement(item, position, mods, ModSources.Forge);
                default:
                    return false;
            }
        }

        private static bool IsCraftable(ModDefinition mod) => (mod.Sources & ModSources.Forge) != 0;

        private static void CheckArgs(Item item, ModRegistry mods)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (mods == null)
                throw new ArgumentNullException(nameof(mods));
        }
    }
}