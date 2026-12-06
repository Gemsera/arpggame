using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Loot;
using Game.Core.Tests.Dev;
using NUnit.Framework;

namespace Game.Core.Tests.Loot
{
    /// <summary>
    /// LootGenerator.RollItem (one item of a chosen base), and the refactor it needed: drops must roll exactly as before.
    /// </summary>
    public class LootGeneratorRollItemTests
    {
        private GameData _data = null!;

        [SetUp]
        public void SetUp() => _data = DevTestData.Load();

        private Item Roll(string baseId, ItemRarity rarity, ulong seed, int itemLevel = 20, bool unid = false)
            => LootGenerator.RollItem(DevTestData.Base(_data, baseId), itemLevel, rarity, _data, new GameRandom(seed), unid);

        // --- RollItem ---

        [Test]
        public void Normal_HasNoMods_AndIsIdentified()
        {
            for (ulong seed = 0; seed < 20; seed++)
            {
                Item item = Roll("life_ring", ItemRarity.Normal, seed);
                Assert.That(item.Mods, Is.Empty);
                Assert.That(item.Rarity, Is.EqualTo(ItemRarity.Normal));
                Assert.That(item.IsIdentified, Is.True);
            }
        }

        [Test]
        public void Magic_HasOneOrTwoMods_AndBothHappen()
        {
            var counts = new HashSet<int>();
            for (ulong seed = 0; seed < 200; seed++)
            {
                Item item = Roll("life_ring", ItemRarity.Magic, seed);
                Assert.That(item.Mods.Count, Is.InRange(1, 2));
                Assert.That(item.Rarity, Is.EqualTo(ItemRarity.Magic));
                Assert.That(item.ModCap, Is.GreaterThanOrEqualTo(item.Mods.Count));
                counts.Add(item.Mods.Count);
            }
            Assert.That(counts, Is.EquivalentTo(new[] { 1, 2 }));
        }

        [Test]
        public void Rare_HasThreeUpToTheDropRatesMost_AndEachCountHappens()
        {
            var counts = new HashSet<int>();
            for (ulong seed = 0; seed < 400; seed++)
            {
                Item item = Roll("life_ring", ItemRarity.Rare, seed);
                Assert.That(item.Mods.Count, Is.InRange(3, 6));
                Assert.That(item.Rarity, Is.EqualTo(ItemRarity.Rare));
                Assert.That(item.ModCap, Is.GreaterThanOrEqualTo(item.Mods.Count));
                counts.Add(item.Mods.Count);
            }
            Assert.That(counts, Is.EquivalentTo(new[] { 3, 4, 5, 6 }));
        }

        [Test]
        public void Unid_MakesAnItemWithModsUnidentified_ButNotANormalOne()
        {
            Assert.That(Roll("life_ring", ItemRarity.Rare, 1, unid: true).IsIdentified, Is.False);
            Assert.That(Roll("life_ring", ItemRarity.Normal, 1, unid: true).IsIdentified, Is.True, "nothing to hide");
        }

        [Test]
        public void ABaseWithNoPossibleMods_ComesOutWithFewerThanAsked()
        {
            Item vest = Roll("plain_vest", ItemRarity.Rare, 3); // the six mods only spawn on rings

            Assert.That(vest.Mods, Is.Empty);
            Assert.That(vest.Rarity, Is.EqualTo(ItemRarity.Normal));
        }

        [Test]
        public void TheItemLevel_IsTheOneAskedFor_AndTheSameSeedGivesTheSameItem()
        {
            Item a = Roll("life_ring", ItemRarity.Rare, 77, itemLevel: 42);
            Item b = Roll("life_ring", ItemRarity.Rare, 77, itemLevel: 42);

            Assert.That(a.ItemLevel, Is.EqualTo(42));
            Assert.That(Describe(a), Is.EqualTo(Describe(b)));
        }

        [Test]
        public void BadArguments_Throw()
        {
            ItemBaseDefinition ring = DevTestData.Base(_data, "life_ring");
            Assert.Throws<ArgumentOutOfRangeException>(() => LootGenerator.RollItem(ring, 0, ItemRarity.Normal, _data, new GameRandom(1)));
            Assert.Throws<ArgumentNullException>(() => LootGenerator.RollItem(null!, 1, ItemRarity.Normal, _data, new GameRandom(1)));
            Assert.Throws<ArgumentNullException>(() => LootGenerator.RollItem(ring, 1, ItemRarity.Normal, null!, new GameRandom(1)));
            Assert.Throws<ArgumentNullException>(() => LootGenerator.RollItem(ring, 1, ItemRarity.Normal, _data, null!));
        }

        // --- the refactor: drops roll exactly as before ---

        [Test]
        public void Drops_RollExactlyAsBeforeTheRefactor_ForTheSameSeeds()
        {
            int compared = 0;
            foreach (MonsterRarity rarity in new[] { MonsterRarity.Normal, MonsterRarity.Magic, MonsterRarity.Rare })
            {
                foreach ((int quantity, int rarityBonus) in new[] { (0, 0), (50, 50), (100, 0) })
                {
                    for (ulong seed = 0; seed < 100; seed++)
                    {
                        foreach (int level in new[] { 1, 35 })
                        {
                            var request = new LootRequest(level, rarity, seed, quantity, rarityBonus);
                            List<string> now = LootGenerator.Roll(request, _data).Select(Describe).ToList();
                            List<string> before = ReferenceRoll(request, _data).Select(Describe).ToList();
                            Assert.That(now, Is.EqualTo(before), $"{rarity}, seed {seed}, level {level}, q {quantity}, r {rarityBonus}");
                            compared += now.Count;
                        }
                    }
                }
            }
            Assert.That(compared, Is.GreaterThan(500), "the comparison should cover many items");
        }

        /// <summary>Everything that defines an item: base, level, cap, identified, and each mod's index, tier and values.</summary>
        private static string Describe(Item item)
            => $"{item.Base.Id} il{item.ItemLevel} cap{item.ModCap} id{item.IsIdentified} [" +
               string.Join(";", item.Mods.Select(m => $"{m.ModIndex}/{m.TierIndex}/" +
                                                      string.Join(",", m.Values.Select(v => $"{v.Low}-{v.High}")))) + "]";

        // A verbatim copy of LootGenerator.Roll and its helpers as they were before RollItem was added (commit 3d2d767).
        // Don't change it to match new behaviour: it is the "before" side of the comparison above.
        // It guards only the RollItem refactor (drops must roll the same after sharing MakeItem). The next time the drop
        // rules change on purpose, delete this copy together with Drops_RollExactlyAsBeforeTheRefactor_ForTheSameSeeds.

        private static IReadOnlyList<Item> ReferenceRoll(LootRequest request, GameData data)
        {
            DropRates rates = data.DropRates;
            MonsterDropRates monster = rates.For(request.MonsterRarity);
            var random = new GameRandom(request.Seed);
            var items = new List<Item>();

            int count = RefRollItemCount(monster.Items, request.QuantityBonus, rates.MaxQuantityBonus, random);
            for (int i = 0; i < count; i++)
            {
                Item item = RefRollGear(request, data, monster, random);
                if (item == null)
                    break;
                items.Add(item);
            }
            return items;
        }

        private static int RefRollItemCount(float items, int quantityBonus, int maxQuantityBonus, GameRandom random)
        {
            double factor = Math.Max(0.0, 1.0 + Math.Min(quantityBonus, maxQuantityBonus) / 100.0);
            double expected = items * factor;
            int whole = (int)Math.Floor(expected);
            double fraction = expected - whole;
            return whole + (random.NextFloat() < fraction ? 1 : 0);
        }

        private static Item RefRollGear(LootRequest request, GameData data, MonsterDropRates monster, GameRandom random)
        {
            ItemBaseDefinition itemBase = RefRollBase(data.ItemBases, request.ItemLevel, random);
            if (itemBase == null)
                return null!;

            int modCount = RefRollModCount(monster.ModCountWeights, request.RarityBonus, data.DropRates.MaxRarityBonus, random);
            int modCap = RefRollModCap(data.DropRates.ModCapWeights, modCount, random);

            var item = new Item(itemBase, request.ItemLevel, modCap, data.Mods, data.ModCategories);
            ModRoller.AddRandomMods(item, modCount, data.Mods, ModSources.Drop, random);
            if (item.Mods.Count > 0)
                item.MarkUnidentified();
            return item;
        }

        private static ItemBaseDefinition RefRollBase(ItemBaseRegistry bases, int itemLevel, GameRandom random)
        {
            var weights = new long[bases.Count];
            for (int b = 0; b < weights.Length; b++)
                weights[b] = bases[b].DropLevel <= itemLevel ? bases[b].DropWeight : 0;

            int pick = random.PickWeighted(weights);
            return pick < 0 ? null! : bases[pick];
        }

        private static int RefRollModCount(IReadOnlyList<int> weights, int rarityBonus, int maxRarityBonus, GameRandom random)
        {
            double factor = Math.Max(0.0, 1.0 + Math.Min(rarityBonus, maxRarityBonus) / 100.0);
            var scaled = new long[weights.Count];
            for (int c = 0; c < scaled.Length; c++)
                scaled[c] = c == 0 ? weights[c] : (long)Math.Round(weights[c] * factor);

            int pick = random.PickWeighted(scaled);
            return pick < 0 ? 0 : pick;
        }

        private static int RefRollModCap(IReadOnlyList<int> weights, int modCount, GameRandom random)
        {
            var allowed = new long[weights.Count];
            for (int c = 0; c < allowed.Length; c++)
                allowed[c] = c >= modCount ? weights[c] : 0;

            int pick = random.PickWeighted(allowed);
            return pick < 0 ? modCount : pick;
        }
    }
}
