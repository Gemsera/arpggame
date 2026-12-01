using System;
using System.Collections.Generic;
using Game.Core.Data;

namespace Game.Core.Items
{
    /// <summary>
    /// Rolls mods onto items. Picking is two steps:
    /// 1. A mod, weighted by its spawn weight on the item's base, among mods whose sources
    ///    include an allowed source and that have at least one tier the item can take.
    /// 2. A tier of that mod, weighted by tier weight, among tiers the item can take
    ///    (level ≤ item level, weight above 0, and allowed by the item's legality rules).
    /// So how often a mod appears doesn't depend on how many tiers it has.
    /// Values: whole-number bounds roll whole numbers; decimal bounds roll in steps of 0.01.
    /// Candidates are visited in registry order, so a seed always gives the same result.
    /// </summary>
    public static class ModRoller
    {
        /// <summary>
        /// Rolls one mod that could be added to the item. Returns false if no mod can be
        /// added (full cap, no candidates). Doesn't change the item.
        /// </summary>
        public static bool TryRollMod(Item item, ModRegistry mods, ModSources sources, GameRandom random,
                                      out RolledMod rolled)
        {
            CheckArgs(item, mods, random);
            return TryRoll(item, mods, sources, random, replaceIndex: -1, excludeModIndex: -1, out rolled);
        }

        /// <summary>
        /// Rolls a mod that could replace the mod at <paramref name="index"/> (its group and
        /// categories are freed first). The current mod can come up again. Doesn't change the item.
        /// </summary>
        public static bool TryRollReplacement(Item item, int index, ModRegistry mods, ModSources sources,
                                              GameRandom random, out RolledMod rolled)
        {
            CheckArgs(item, mods, random);
            CheckPosition(item, index);
            return TryRoll(item, mods, sources, random, replaceIndex: index, excludeModIndex: -1, out rolled);
        }

        /// <summary>
        /// Like <see cref="TryRollReplacement"/>, but never rolls the mod currently at
        /// <paramref name="index"/>. Returns false if no other mod fits there.
        /// </summary>
        public static bool TryRollDifferentReplacement(Item item, int index, ModRegistry mods, ModSources sources,
                                                       GameRandom random, out RolledMod rolled)
        {
            CheckArgs(item, mods, random);
            CheckPosition(item, index);
            return TryRoll(item, mods, sources, random, index, item.Mods[index].ModIndex, out rolled);
        }

        /// <summary>
        /// True if some mod other than the one at <paramref name="index"/> could replace it.
        /// Uses no randomness and doesn't change the item.
        /// </summary>
        public static bool HasDifferentReplacement(Item item, int index, ModRegistry mods, ModSources sources)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (mods == null)
                throw new ArgumentNullException(nameof(mods));
            CheckPosition(item, index);

            var candidates = new List<int>();
            var weights = new List<long>();
            CollectCandidates(item, mods, sources, index, item.Mods[index].ModIndex, candidates, weights);
            return candidates.Count > 0;
        }

        /// <summary>Adds up to <paramref name="count"/> random mods; returns how many were added.</summary>
        public static int AddRandomMods(Item item, int count, ModRegistry mods, ModSources sources, GameRandom random)
        {
            CheckArgs(item, mods, random);
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count), count, "Can't be negative.");

            int added = 0;
            while (added < count && TryRoll(item, mods, sources, random, -1, -1, out RolledMod rolled))
            {
                item.AddMod(rolled);
                added++;
            }
            return added;
        }

        /// <summary>Rolls values for every grant of one tier.</summary>
        public static RolledMod RollValues(ModRegistry mods, int modIndex, int tierIndex, GameRandom random)
        {
            if (mods == null)
                throw new ArgumentNullException(nameof(mods));
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            ModTier tier = mods[modIndex].Tiers[tierIndex];
            var values = new RolledValue[tier.Rolls.Count];
            for (int k = 0; k < values.Length; k++)
            {
                StatRoll roll = tier.Rolls[k];
                float low = RollValue(roll.LowFrom, roll.LowTo, random);
                float high = roll.IsRange ? RollValue(roll.HighFrom, roll.HighTo, random) : 0f;
                values[k] = new RolledValue(low, high);
            }
            return new RolledMod(modIndex, tierIndex, values);
        }

        /// <summary>
        /// A value in [from, to]: whole numbers if both bounds are whole, otherwise steps of 0.01.
        /// </summary>
        public static float RollValue(float from, float to, GameRandom random)
        {
            if (random == null)
                throw new ArgumentNullException(nameof(random));
            if (from > to)
                throw new ArgumentException($"from ({from}) is greater than to ({to}).");
            if (from == to)
                return from;

            if (IsWhole(from) && IsWhole(to))
                return random.NextInt((int)from, (int)to);

            int a = (int)MathF.Ceiling(from * 100f - 0.0001f);
            int b = (int)MathF.Floor(to * 100f + 0.0001f);
            float value = random.NextInt(a, Math.Max(a, b)) / 100f;
            return Math.Min(Math.Max(value, from), to);
        }

        private static bool TryRoll(Item item, ModRegistry mods, ModSources sources, GameRandom random,
                                    int replaceIndex, int excludeModIndex, out RolledMod rolled)
        {
            rolled = null;
            if (replaceIndex < 0 && item.Mods.Count >= item.ModCap)
                return false;

            var candidates = new List<int>();
            var weights = new List<long>();
            CollectCandidates(item, mods, sources, replaceIndex, excludeModIndex, candidates, weights);

            int pick = random.PickWeighted(weights);
            if (pick < 0)
                return false;

            int modIndex = candidates[pick];
            ModDefinition chosen = mods[modIndex];
            var tierWeights = new long[chosen.Tiers.Count];
            for (int t = 0; t < tierWeights.Length; t++)
                tierWeights[t] = IsAllowed(item, chosen, modIndex, t, replaceIndex) ? chosen.Tiers[t].Weight : 0;

            int tierIndex = random.PickWeighted(tierWeights);
            rolled = RollValues(mods, modIndex, tierIndex, random);
            return true;
        }

        /// <summary>Mods that could be added (or put at replaceIndex), with their spawn weights, in registry order.</summary>
        private static void CollectCandidates(Item item, ModRegistry mods, ModSources sources, int replaceIndex,
                                              int excludeModIndex, List<int> candidates, List<long> weights)
        {
            for (int m = 0; m < mods.Count; m++)
            {
                if (m == excludeModIndex)
                    continue;
                ModDefinition def = mods[m];
                if ((def.Sources & sources) == 0)
                    continue;
                int spawn = def.SpawnWeightFor(item.Base.Tags);
                if (spawn <= 0 || !HasAllowedTier(item, def, m, replaceIndex))
                    continue;
                candidates.Add(m);
                weights.Add(spawn);
            }
        }

        private static bool HasAllowedTier(Item item, ModDefinition def, int modIndex, int replaceIndex)
        {
            for (int t = 0; t < def.Tiers.Count; t++)
            {
                if (IsAllowed(item, def, modIndex, t, replaceIndex))
                    return true;
            }
            return false;
        }

        private static bool IsAllowed(Item item, ModDefinition def, int modIndex, int tierIndex, int replaceIndex)
        {
            if (def.Tiers[tierIndex].Weight <= 0)
                return false;
            return replaceIndex < 0
                ? item.CanAdd(modIndex, tierIndex, out _)
                : item.CanReplace(replaceIndex, modIndex, tierIndex, out _);
        }

        private static bool IsWhole(float f) => f == MathF.Floor(f) && f >= int.MinValue && f <= int.MaxValue;

        private static void CheckPosition(Item item, int index)
        {
            if ((uint)index >= (uint)item.Mods.Count)
                throw new ArgumentOutOfRangeException(nameof(index), index, $"The item has {item.Mods.Count} mod(s).");
        }

        private static void CheckArgs(Item item, ModRegistry mods, GameRandom random)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (mods == null)
                throw new ArgumentNullException(nameof(mods));
            if (random == null)
                throw new ArgumentNullException(nameof(random));
        }
    }
}