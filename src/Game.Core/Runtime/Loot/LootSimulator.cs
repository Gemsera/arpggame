using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;

namespace Game.Core.Loot
{
    /// <summary>Totals from simulating many kills of one monster rarity. Every item counts once in each breakdown.</summary>
    public sealed class LootReport
    {
        private readonly int[] _byRarity = new int[3];
        private readonly SortedDictionary<int, int> _modCounts = new SortedDictionary<int, int>();
        private readonly SortedDictionary<int, int> _modCaps = new SortedDictionary<int, int>();
        private readonly Dictionary<string, int> _bases = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _mods = new Dictionary<string, int>(StringComparer.Ordinal);

        public MonsterRarity MonsterRarity { get; }
        public int ItemLevel { get; }
        public int Kills { get; }
        public int Items { get; private set; }
        public int Unidentified { get; private set; }

        /// <summary>Items per rarity label; index with (int)ItemRarity.</summary>
        public IReadOnlyList<int> ByRarity => _byRarity;

        /// <summary>Items per actual mod count.</summary>
        public IReadOnlyDictionary<int, int> ModCounts => _modCounts;

        /// <summary>Items per mod cap.</summary>
        public IReadOnlyDictionary<int, int> ModCaps => _modCaps;

        /// <summary>Items per base id.</summary>
        public IReadOnlyDictionary<string, int> Bases => _bases;

        /// <summary>Items carrying each mod id.</summary>
        public IReadOnlyDictionary<string, int> Mods => _mods;

        internal LootReport(MonsterRarity monsterRarity, int itemLevel, int kills)
        {
            MonsterRarity = monsterRarity;
            ItemLevel = itemLevel;
            Kills = kills;
        }

        internal void Add(Item item, ModRegistry mods)
        {
            Items++;
            if (!item.IsIdentified)
                Unidentified++;
            _byRarity[(int)item.Rarity]++;
            Increment(_modCounts, item.Mods.Count);
            Increment(_modCaps, item.ModCap);
            Increment(_bases, item.Base.Id);
            foreach (RolledMod mod in item.Mods)
                Increment(_mods, mods[mod.ModIndex].Id);
        }

        private static void Increment<TKey>(IDictionary<TKey, int> counts, TKey key)
        {
            counts.TryGetValue(key, out int n);
            counts[key] = n + 1;
        }
    }

    /// <summary>
    /// Rolls many kills offline to see what the drop data produces. Kill i uses seed
    /// firstSeed + i, so a run is reproducible and matches <see cref="LootGenerator"/> exactly.
    /// </summary>
    public static class LootSimulator
    {
        public static LootReport Run(GameData data, MonsterRarity monsterRarity, int itemLevel, int kills,
                                     ulong firstSeed = 0, int quantityBonus = 0, int rarityBonus = 0)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));
            if (kills < 0)
                throw new ArgumentOutOfRangeException(nameof(kills), kills, "Can't be negative.");

            var report = new LootReport(monsterRarity, itemLevel, kills);
            for (int k = 0; k < kills; k++)
            {
                var request = new LootRequest(itemLevel, monsterRarity, unchecked(firstSeed + (ulong)k), quantityBonus, rarityBonus);
                foreach (Item item in LootGenerator.Roll(request, data))
                    report.Add(item, data.Mods);
            }
            return report;
        }
    }
}