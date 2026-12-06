using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;

namespace Game.Core.Loot
{
    /// <summary>What a death asks the loot system to roll. Modifier systems change it before rolling.</summary>
    public readonly struct LootRequest
    {
        /// <summary>The monster's level; dropped items get it as their item level (1 or higher).</summary>
        public int ItemLevel { get; }
        public MonsterRarity MonsterRarity { get; }
        /// <summary>Increased item quantity in % (capped by the drop rates; below -100 drops nothing).</summary>
        public int QuantityBonus { get; }
        /// <summary>Increased item rarity in % (capped by the drop rates).</summary>
        public int RarityBonus { get; }
        /// <summary>Seed for every roll; the same request and seed always give the same loot.</summary>
        public ulong Seed { get; }

        public LootRequest(int itemLevel, MonsterRarity monsterRarity, ulong seed, int quantityBonus = 0, int rarityBonus = 0)
        {
            ItemLevel = itemLevel;
            MonsterRarity = monsterRarity;
            Seed = seed;
            QuantityBonus = quantityBonus;
            RarityBonus = rarityBonus;
        }
    }

    /// <summary>
    /// Rolls gear drops on the server from data, in this order, from one seeded generator:
    /// 1. Item count: expected items × (1 + quantity bonus / 100), as the whole part plus a
    ///    chance for the fraction.
    /// 2. Category: gear only for now.
    /// 3. Base: weighted by drop weight among bases whose drop level ≤ item level.
    /// 4. Mod count: weighted by the monster rarity's weights; the rarity bonus multiplies the
    ///    weight of every count of 1 or more by (1 + bonus / 100).
    /// 5. Mod cap: weighted by the mod cap weights, never below the mod count.
    /// 6. Mods: rolled from mods that can drop. If fewer fit than rolled, the item keeps what fit.
    /// Items with mods drop unidentified. Bonuses are capped by the drop rates.
    /// </summary>
    public static class LootGenerator
    {
        public static IReadOnlyList<Item> Roll(LootRequest request, GameData data)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));
            if (data.DropRates.IsEmpty)
                throw new InvalidOperationException("No drop rates were loaded.");
            if (request.ItemLevel < 1)
                throw new ArgumentOutOfRangeException(nameof(request), request.ItemLevel, "Item level must be 1 or higher.");

            DropRates rates = data.DropRates;
            MonsterDropRates monster = rates.For(request.MonsterRarity);
            var random = new GameRandom(request.Seed);
            var items = new List<Item>();

            int count = RollItemCount(monster.Items, request.QuantityBonus, rates.MaxQuantityBonus, random);
            for (int i = 0; i < count; i++)
            {
                Item item = RollGear(request, data, monster, random);
                if (item == null)
                    break; // no base can drop at this item level
                items.Add(item);
            }
            return items;
        }

        private static int RollItemCount(float items, int quantityBonus, int maxQuantityBonus, GameRandom random)
        {
            double factor = Math.Max(0.0, 1.0 + Math.Min(quantityBonus, maxQuantityBonus) / 100.0);
            double expected = items * factor;
            int whole = (int)Math.Floor(expected);
            double fraction = expected - whole;
            return whole + (random.NextFloat() < fraction ? 1 : 0);
        }

        /// <summary>Most mods <see cref="RollItem"/> asks for on a rare when no drop rates are loaded.</summary>
        public const int FallbackMaxRareMods = 6;

        /// <summary>
        /// Rolls one item of a chosen base, the way a drop is rolled once its base is picked: the same mod cap rule and
        /// the same mod rolling (<see cref="ModRoller"/>, drop mods only). For tools such as the dev console.
        /// </summary>
        /// <remarks>
        /// The rarity decides how many mods are asked for: Normal 0, Magic 1 or 2, Rare 3 up to the most mods any monster
        /// can drop with (and that a mod cap can hold) in the drop rates, or <see cref="FallbackMaxRareMods"/> without drop
        /// rates. A base with too few possible mods gets fewer, so the item's <see cref="Item.Rarity"/> can come out lower
        /// than asked. Unlike a drop, the item stays identified unless <paramref name="unidentified"/> is set (and it has
        /// mods). Draws from <paramref name="random"/> only; the same seed gives the same item.
        /// </remarks>
        /// <exception cref="ArgumentOutOfRangeException">The item level is below 1.</exception>
        public static Item RollItem(ItemBaseDefinition itemBase, int itemLevel, ItemRarity rarity, GameData data,
                                    GameRandom random, bool unidentified = false)
        {
            if (itemBase == null)
                throw new ArgumentNullException(nameof(itemBase));
            if (data == null)
                throw new ArgumentNullException(nameof(data));
            if (random == null)
                throw new ArgumentNullException(nameof(random));
            if (itemLevel < 1)
                throw new ArgumentOutOfRangeException(nameof(itemLevel), itemLevel, "Item level must be 1 or higher.");

            int modCount;
            switch (rarity)
            {
                case ItemRarity.Normal:
                    modCount = 0;
                    break;
                case ItemRarity.Magic:
                    modCount = random.NextInt(1, 2);
                    break;
                default:
                    int max = Math.Max(3, MaxRareMods(data.DropRates));
                    modCount = random.NextInt(3, max);
                    break;
            }
            int modCap = data.DropRates.IsEmpty ? modCount : RollModCap(data.DropRates.ModCapWeights, modCount, random);

            Item item = MakeItem(itemBase, itemLevel, modCount, modCap, data, random);
            if (unidentified && item.Mods.Count > 0)
                item.MarkUnidentified();
            return item;
        }

        private static Item RollGear(LootRequest request, GameData data, MonsterDropRates monster, GameRandom random)
        {
            ItemBaseDefinition itemBase = RollBase(data.ItemBases, request.ItemLevel, random);
            if (itemBase == null)
                return null;

            int modCount = RollModCount(monster.ModCountWeights, request.RarityBonus, data.DropRates.MaxRarityBonus, random);
            int modCap = RollModCap(data.DropRates.ModCapWeights, modCount, random);

            Item item = MakeItem(itemBase, request.ItemLevel, modCount, modCap, data, random);
            if (item.Mods.Count > 0)
                item.MarkUnidentified();
            return item;
        }

        /// <summary>A new item with up to <paramref name="modCount"/> random drop mods. Shared by drops and RollItem.</summary>
        private static Item MakeItem(ItemBaseDefinition itemBase, int itemLevel, int modCount, int modCap, GameData data,
                                     GameRandom random)
        {
            var item = new Item(itemBase, itemLevel, modCap, data.Mods, data.ModCategories);
            ModRoller.AddRandomMods(item, modCount, data.Mods, ModSources.Drop, random);
            return item;
        }

        /// <summary>The most mods a drop can have: the highest weighted mod count of any monster rarity, within the highest weighted cap.</summary>
        private static int MaxRareMods(DropRates rates)
        {
            if (rates.IsEmpty)
                return FallbackMaxRareMods;
            int count = 0;
            foreach (MonsterRarity monster in new[] { MonsterRarity.Normal, MonsterRarity.Magic, MonsterRarity.Rare, MonsterRarity.Unique })
                count = Math.Max(count, HighestWeighted(rates.For(monster).ModCountWeights));
            return Math.Min(count, HighestWeighted(rates.ModCapWeights));
        }

        private static int HighestWeighted(IReadOnlyList<int> weights)
        {
            for (int i = weights.Count - 1; i >= 0; i--)
            {
                if (weights[i] > 0)
                    return i;
            }
            return 0;
        }

        private static ItemBaseDefinition RollBase(ItemBaseRegistry bases, int itemLevel, GameRandom random)
        {
            var weights = new long[bases.Count];
            for (int b = 0; b < weights.Length; b++)
                weights[b] = bases[b].DropLevel <= itemLevel ? bases[b].DropWeight : 0;

            int pick = random.PickWeighted(weights);
            return pick < 0 ? null : bases[pick];
        }

        /// <summary>Option A: every count of 1 or more is multiplied by the same rarity factor.</summary>
        private static int RollModCount(IReadOnlyList<int> weights, int rarityBonus, int maxRarityBonus, GameRandom random)
        {
            double factor = Math.Max(0.0, 1.0 + Math.Min(rarityBonus, maxRarityBonus) / 100.0);
            var scaled = new long[weights.Count];
            for (int c = 0; c < scaled.Length; c++)
                scaled[c] = c == 0 ? weights[c] : (long)Math.Round(weights[c] * factor);

            int pick = random.PickWeighted(scaled);
            return pick < 0 ? 0 : pick;
        }

        private static int RollModCap(IReadOnlyList<int> weights, int modCount, GameRandom random)
        {
            var allowed = new long[weights.Count];
            for (int c = 0; c < allowed.Length; c++)
                allowed[c] = c >= modCount ? weights[c] : 0;

            int pick = random.PickWeighted(allowed);
            return pick < 0 ? modCount : pick;
        }
    }
}