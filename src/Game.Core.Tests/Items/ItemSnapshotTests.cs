using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    /// <summary>ItemSnapshot: items as ids, hidden mods for unidentified items, and every build error at once.</summary>
    public class ItemSnapshotTests
    {
        private static string Mod(string id, string tag, string tiers)
            => "{'id': '" + id + "', 'sources': ['forge'], 'spawn': [{'tag': '" + tag + "', 'weight': 1000}], 'tiers': [" + tiers + "]}";

        internal static readonly Dictionary<string, string> Folders = new Dictionary<string, string>
        {
            ["stats"] = "{'stats': [" +
                "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'fire', 'kind': 'range', 'stage': 'offence'}," +
                "{'id': 'local_armour', 'kind': 'flat', 'stage': 'defences', 'local': true, 'global_target': 'armour'}," +
                "{'id': 'local_armour_inc', 'kind': 'increased', 'stage': 'defences', 'target': 'local_armour', 'local': true}]}",
            ["item_tags"] = "{'tags': ['ring', 'armour']}",
            ["item_classes"] = "{'classes': [" +
                "{'id': 'ring', 'size': [1, 1]}," +
                "{'id': 'body_armour', 'size': [2, 3], 'properties': ['local_armour']}]}",
            ["item_bases"] = "{'bases': [" +
                "{'id': 'coral_ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1, 'implicits': [{'stat': 'life', 'value': 20}]}," +
                "{'id': 'plate_vest', 'class': 'body_armour', 'tags': ['armour'], 'drop_level': 1," +
                " 'requirements': {'level': 10, 'strength': 30}, 'properties': {'local_armour': 100}}]}",
            ["mods"] = "{'mods': [" + string.Join(",",
                Mod("flat_life", "ring",
                    "{'level': 1, 'grants': [{'stat': 'life', 'roll': [10, 19]}]}," +
                    "{'level': 10, 'grants': [{'stat': 'life', 'roll': [20, 29]}]}"),
                Mod("added_fire", "ring", "{'level': 1, 'grants': [{'stat': 'fire', 'min': [1, 2], 'max': [3, 4]}]}"),
                Mod("life_and_strength", "ring",
                    "{'level': 1, 'grants': [{'stat': 'life', 'roll': [5, 9]}, {'stat': 'strength', 'roll': [10, 20]}]}"),
                Mod("inc_armour", "armour", "{'level': 1, 'grants': [{'stat': 'local_armour_inc', 'roll': [1, 100]}]}")) + "]}",
        };

        private GameData _data = null!;

        [SetUp]
        public void SetUp() => _data = TestData.Load(Folders);

        private Item New(string baseId, int itemLevel = 30, int modCap = 6)
            => new Item(_data.ItemBases[_data.ItemBases.GetIndex(baseId)], itemLevel, modCap, _data.Mods, _data.ModCategories);

        private RolledMod Rolled(string mod, int tier, params RolledValue[] values)
            => new RolledMod(_data.Mods.GetIndex(mod), tier, values);

        private Item RareRing()
        {
            Item ring = New("coral_ring", 30, 5);
            ring.AddMod(Rolled("flat_life", 1, new RolledValue(25)));
            ring.AddMod(Rolled("added_fire", 0, new RolledValue(2, 4)));
            ring.AddMod(Rolled("life_and_strength", 0, new RolledValue(7), new RolledValue(15)));
            return ring;
        }

        private static ItemSnapshot Snapshot(string baseId, int itemLevel = 30, int modCap = 6, bool identified = true,
                                             ItemRarity rarity = ItemRarity.Normal, List<ModSnapshot>? mods = null,
                                             List<ItemSnapshot>? children = null, byte format = ItemSnapshot.CurrentFormat)
            => new ItemSnapshot(baseId, itemLevel, modCap, identified, rarity, mods ?? new List<ModSnapshot>(), children, format);

        private static ModSnapshot M(string id, int tier, params RolledValue[] values) => new ModSnapshot(id, tier, values);

        // --- From ---

        [Test]
        public void From_AnIdentifiedItem_CarriesEverything_AsIds()
        {
            ItemSnapshot s = ItemSnapshot.From(RareRing(), _data.Mods);

            Assert.That(s.Format, Is.EqualTo(ItemSnapshot.CurrentFormat));
            Assert.That(s.BaseId, Is.EqualTo("coral_ring"));
            Assert.That(s.ItemLevel, Is.EqualTo(30));
            Assert.That(s.ModCap, Is.EqualTo(5));
            Assert.That(s.IsIdentified, Is.True);
            Assert.That(s.Rarity, Is.EqualTo(ItemRarity.Rare));
            Assert.That(s.Mods, Has.Count.EqualTo(3));
            Assert.That(s.Mods[0].ModId, Is.EqualTo("flat_life"));
            Assert.That(s.Mods[0].TierIndex, Is.EqualTo(1));
            Assert.That(s.Mods[1].Values[0].High, Is.EqualTo(4f));
            Assert.That(s.Mods[2].Values, Has.Count.EqualTo(2));
            Assert.That(s.Children, Is.Empty);
        }

        [Test]
        public void From_AnUnidentifiedItem_HidesItsMods_ButKeepsItsRarity()
        {
            Item ring = RareRing();
            ring.MarkUnidentified();

            ItemSnapshot s = ItemSnapshot.From(ring, _data.Mods);

            Assert.That(s.IsIdentified, Is.False);
            Assert.That(s.Mods, Is.Empty);
            Assert.That(s.Rarity, Is.EqualTo(ItemRarity.Rare));
            Assert.That(s.ModCap, Is.EqualTo(5));
        }

        // --- TryBuild ---

        [Test]
        public void TryBuild_RoundTripsAnIdentifiedItem()
        {
            Item original = RareRing();

            Assert.That(ItemSnapshot.From(original, _data.Mods).TryBuild(_data, out Item built, out var errors), Is.True,
                        string.Join("; ", errors));

            Assert.That(built.Base, Is.SameAs(original.Base));
            Assert.That(built.ItemLevel, Is.EqualTo(30));
            Assert.That(built.ModCap, Is.EqualTo(5));
            Assert.That(built.IsIdentified, Is.True);
            Assert.That(built.Rarity, Is.EqualTo(ItemRarity.Rare));
            Assert.That(ItemText.Lines(built, _data.Mods), Is.EqualTo(ItemText.Lines(original, _data.Mods)));
        }

        [Test]
        public void TryBuild_AnUnidentifiedSnapshot_GivesAnUnidentifiedItemWithoutMods()
        {
            Item vest = New("plate_vest");
            vest.AddMod(Rolled("inc_armour", 0, new RolledValue(50)));
            vest.MarkUnidentified();

            Assert.That(ItemSnapshot.From(vest, _data.Mods).TryBuild(_data, out Item built, out _), Is.True);

            Assert.That(built.IsIdentified, Is.False);
            Assert.That(built.Mods, Is.Empty);
            Assert.That(built.Properties[0].Min, Is.EqualTo(100f), "base armour only: the local increase stays on the server");
        }

        [Test]
        public void TryBuild_ReportsEveryProblemAtOnce()
        {
            ItemSnapshot s = Snapshot("no_such_ring", itemLevel: 0, modCap: 1, rarity: ItemRarity.Rare,
                                      mods: new List<ModSnapshot>
                                      {
                                          M("no_such_mod", 0, new RolledValue(1)),
                                          M("flat_life", 5, new RolledValue(1)),
                                          M("life_and_strength", 0, new RolledValue(7)),
                                      });

            Assert.That(s.TryBuild(_data, out Item item, out IReadOnlyList<string> errors), Is.False);
            Assert.That(item, Is.Null);
            Assert.That(errors, Has.Some.Contains("no_such_ring"));
            Assert.That(errors, Has.Some.Contains("Item level"));
            Assert.That(errors, Has.Some.Contains("exceed the mod cap"));
            Assert.That(errors, Has.Some.Contains("no_such_mod"));
            Assert.That(errors, Has.Some.Contains("tier index 5"));
            Assert.That(errors, Has.Some.Contains("1 value(s)"));
            Assert.That(errors, Has.Count.EqualTo(6), string.Join("\n", errors));
        }

        [Test]
        public void TryBuild_ARarityThatDoesNotMatchAnIdentifiedItem_IsAnError()
        {
            ItemSnapshot s = Snapshot("coral_ring", rarity: ItemRarity.Rare,
                                      mods: new List<ModSnapshot> { M("flat_life", 0, new RolledValue(12)) });

            Assert.That(s.TryBuild(_data, out _, out var errors), Is.False);
            Assert.That(errors, Has.One.Contains("Rarity"));
        }

        [Test]
        public void TryBuild_ModsTheItemCannotHold_AreErrors()
        {
            ItemSnapshot s = Snapshot("coral_ring", itemLevel: 5, rarity: ItemRarity.Magic,
                                      mods: new List<ModSnapshot>
                                      {
                                          M("flat_life", 1, new RolledValue(25)),   // tier level 10 > item level 5
                                          M("inc_armour", 0, new RolledValue(50)),  // can't spawn on a ring
                                      });

            Assert.That(s.TryBuild(_data, out Item item, out var errors), Is.False);
            Assert.That(item, Is.Null);
            Assert.That(errors, Has.Count.EqualTo(2), string.Join("\n", errors));
            Assert.That(errors[0], Does.StartWith("Mod 0:"));
            Assert.That(errors[1], Does.StartWith("Mod 1:"));
        }

        [Test]
        public void TryBuild_AValueOutsideItsRoll_IsAnError()
        {
            ItemSnapshot s = Snapshot("coral_ring", rarity: ItemRarity.Magic,
                                      mods: new List<ModSnapshot> { M("flat_life", 0, new RolledValue(99)) });

            Assert.That(s.TryBuild(_data, out _, out var errors), Is.False);
            Assert.That(errors, Has.One.StartsWith("Mod 0:"));
        }

        [Test]
        public void TryBuild_AnotherFormatOrSocketedChildren_AreRefusedForNow()
        {
            ItemSnapshot child = Snapshot("coral_ring");

            Assert.That(Snapshot("coral_ring", format: 2).TryBuild(_data, out _, out var formatErrors), Is.False);
            Assert.That(formatErrors, Has.One.Contains("format 2"));
            Assert.That(Snapshot("coral_ring", children: new List<ItemSnapshot> { child }).TryBuild(_data, out _, out var childErrors),
                        Is.False);
            Assert.That(childErrors, Has.One.Contains("socket"));
        }

        [Test]
        public void RarityFor_AgreesWithItemRarity()
        {
            var mods = new[]
            {
                Rolled("flat_life", 0, new RolledValue(12)),
                Rolled("added_fire", 0, new RolledValue(1, 3)),
                Rolled("life_and_strength", 0, new RolledValue(6), new RolledValue(11)),
            };
            for (int count = 0; count <= mods.Length; count++)
            {
                Item ring = New("coral_ring");
                for (int i = 0; i < count; i++)
                    ring.AddMod(mods[i]);
                Assert.That(ItemSnapshot.RarityFor(count), Is.EqualTo(ring.Rarity), $"{count} mod(s)");
            }
        }
    }
}
