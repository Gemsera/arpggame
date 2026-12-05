using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;

namespace Game.Core.Loot
{
    /// <summary>What one death drops: its items and the angle that turns its pile (<see cref="DropScatter"/>).</summary>
    public readonly struct LootPile
    {
        public IReadOnlyList<Item> Items { get; }

        /// <summary>Radians, from 0 up to 2π; pass to <see cref="DropScatter"/> so piles don't all look the same.</summary>
        public double StartAngle { get; }

        public LootPile(IReadOnlyList<Item> items, double startAngle)
        {
            Items = items ?? Array.Empty<Item>();
            StartAngle = startAngle;
        }

        /// <summary>
        /// Rolls a death's loot with <see cref="LootGenerator"/>: one request at the monster's level and rarity, plus
        /// <paramref name="extraRolls"/> more of the same request (a development option), each with its own seed. Every
        /// seed and the pile's start angle come from <paramref name="loot"/>, the server's loot stream, so rolling loot
        /// never moves any other stream (combat rolls stay as they were).
        /// </summary>
        /// <param name="itemLevel">The monster's level; 1 or higher.</param>
        /// <param name="extraRolls">Extra rolls; negative counts as 0.</param>
        public static LootPile Roll(GameData data, int itemLevel, MonsterRarity rarity, int extraRolls, ref RandomState loot)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            var items = new List<Item>();
            int rolls = 1 + Math.Max(extraRolls, 0);
            for (int i = 0; i < rolls; i++)
                items.AddRange(LootGenerator.Roll(new LootRequest(itemLevel, rarity, loot.NextULong()), data));
            double angle = loot.NextDouble() * 2.0 * Math.PI;
            return new LootPile(items, angle);
        }
    }
}
