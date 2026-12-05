using System;
using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Characters
{
    /// <summary>
    /// Shared data for the inventory move, request and delta tests: a 12 × 5 backpack, an equipment container with
    /// hands (a two-hander blocks the off hand), a body slot and two rings, and a charms container. A witch has 20 of
    /// every attribute; str_ring gives +10 strength (the only attribute grant that counts), needy_ring and str_vest need
    /// 30 strength, level_vest needs level 10, late_charm needs level 5.
    /// </summary>
    internal sealed class InventoryFixture
    {
        private static string Base(string id, string itemClass, string tags, string extra = "")
            => "{'id': '" + id + "', 'class': '" + itemClass + "', 'tags': [" + tags + "], 'drop_level': 1" +
               (extra == "" ? "" : ", " + extra) + "}";

        public static readonly Dictionary<string, string> Folders = new Dictionary<string, string>
        {
            ["stats"] = "{'stats': [" +
                "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'dexterity', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'intelligence', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'local_armour', 'kind': 'flat', 'stage': 'defences', 'local': true, 'global_target': 'armour'}]}",
            ["characters"] = "{'grants': [" +
                "{'stat': 'strength', 'value': 20}, {'stat': 'dexterity', 'value': 20}, {'stat': 'intelligence', 'value': 20}," +
                "{'stat': 'life', 'value': 50}]}",
            ["character_classes"] = "{'classes': [{'id': 'witch'}]}",
            ["item_tags"] = "{'tags': ['ring', 'armour', 'weapon', 'one_hand', 'two_hand', 'charm']}",
            ["item_classes"] = "{'classes': [" +
                "{'id': 'ring', 'size': [1, 1]}, {'id': 'body_armour', 'size': [2, 3], 'properties': ['local_armour']}," +
                "{'id': 'sword', 'size': [1, 3]}, {'id': 'great_sword', 'size': [2, 4]}, {'id': 'charm', 'size': [1, 1]}]}",
            ["item_bases"] = "{'bases': [" + string.Join(",",
                Base("life_ring", "ring", "'ring'", "'implicits': [{'stat': 'life', 'value': 5}]"),
                Base("str_ring", "ring", "'ring'", "'implicits': [{'stat': 'strength', 'value': 10}]"),
                Base("needy_ring", "ring", "'ring'", "'requirements': {'strength': 30}"),
                Base("str_vest", "body_armour", "'armour'", "'requirements': {'strength': 30}, 'properties': {'local_armour': 100}"),
                Base("level_vest", "body_armour", "'armour'", "'requirements': {'level': 10}"),
                Base("plain_vest", "body_armour", "'armour'"),
                Base("short_sword", "sword", "'weapon', 'one_hand'"),
                Base("great_sword", "great_sword", "'weapon', 'two_hand'"),
                Base("life_charm", "charm", "'charm'", "'implicits': [{'stat': 'life', 'value': 100}]"),
                Base("late_charm", "charm", "'charm'", "'requirements': {'level': 5}")) + "]}",
            ["mods"] = "{'mods': [{'id': 'flat_life', 'sources': ['forge'], 'spawn': [{'tag': 'ring', 'weight': 1000}]," +
                " 'tiers': [{'level': 1, 'grants': [{'stat': 'life', 'roll': [10, 19]}]}]}]}",
            ["containers"] = "{'containers': [" +
                "{'id': 'equipment', 'stats': 'character', 'display_order': 0, 'slots': [" +
                "{'id': 'main_hand', 'role': 'main_hand', 'accepts': ['sword', 'great_sword'], 'blocks': [{'slot': 'off_hand', 'when_tag': 'two_hand'}]}," +
                "{'id': 'off_hand', 'accepts': ['sword']}," +
                "{'id': 'body_armour', 'accepts': ['body_armour']}," +
                "{'id': 'ring_1', 'accepts': ['ring']}," +
                "{'id': 'ring_2', 'accepts': ['ring']}]}," +
                "{'id': 'charms', 'stats': 'none', 'display_order': 1, 'slots': [{'id': 'charm_1', 'accepts': ['charm']}, {'id': 'charm_2', 'accepts': ['charm']}]}]}",
        };

        /// <summary>Every base id, for random picks.</summary>
        public static readonly string[] BaseIds =
        {
            "life_ring", "str_ring", "needy_ring", "str_vest", "level_vest", "plain_vest",
            "short_sword", "great_sword", "life_charm", "late_charm",
        };

        public GameData Data { get; }
        public SlotRef Main { get; }
        public SlotRef Off { get; }
        public SlotRef Body { get; }
        public SlotRef Ring1 { get; }
        public SlotRef Ring2 { get; }
        public SlotRef Charm1 { get; }
        public SlotRef Charm2 { get; }

        public InventoryFixture() : this(Folders)
        {
        }

        private InventoryFixture(Dictionary<string, string> folders)
        {
            Data = TestData.Load(folders);
            Main = Data.Containers.FindSlot("equipment", "main_hand");
            Off = Data.Containers.FindSlot("equipment", "off_hand");
            Body = Data.Containers.FindSlot("equipment", "body_armour");
            Ring1 = Data.Containers.FindSlot("equipment", "ring_1");
            Ring2 = Data.Containers.FindSlot("equipment", "ring_2");
            Charm1 = Data.Containers.FindSlot("charms", "charm_1");
            Charm2 = Data.Containers.FindSlot("charms", "charm_2");
        }

        /// <summary>
        /// The same data plus an equipment slot "spare" that takes swords and great swords and blocks nothing, so
        /// slot-to-slot moves can bring a two-hander to the main hand (for the Blocked and accept-both-ways cases).
        /// </summary>
        public static InventoryFixture WithSpareWeaponSlot()
        {
            var folders = new Dictionary<string, string>(Folders);
            folders["containers"] = Folders["containers"].Replace(
                "{'id': 'off_hand', 'accepts': ['sword']},",
                "{'id': 'off_hand', 'accepts': ['sword']}, {'id': 'spare', 'accepts': ['sword', 'great_sword']},");
            Assert.That(folders["containers"], Does.Contain("spare"), "the fixture text changed; update the replace");
            return new InventoryFixture(folders);
        }

        /// <summary>
        /// The same data plus a container "pouch" (no character stats, like charms) with one slot "pouch_1" that takes
        /// rings, so a swap can move an attribute ring to where it stops counting.
        /// </summary>
        public static InventoryFixture WithRingPouch()
        {
            var folders = new Dictionary<string, string>(Folders);
            const string last = "{'id': 'charm_2', 'accepts': ['charm']}]}";
            folders["containers"] = Folders["containers"].Replace(
                last, last + ", {'id': 'pouch', 'stats': 'none', 'display_order': 2, 'slots': [{'id': 'pouch_1', 'accepts': ['ring']}]}");
            Assert.That(folders["containers"], Does.Contain("pouch_1"), "the fixture text changed; update the replace");
            return new InventoryFixture(folders);
        }

        public Character Witch(int level = 1) => new Character(Data, "witch", level);

        public Item New(string baseId)
            => new Item(Data.ItemBases[Data.ItemBases.GetIndex(baseId)], 1, 6, Data.Mods, Data.ModCategories);

        /// <summary>A new item placed in the backpack at (x, y); fails the test if it doesn't fit.</summary>
        public Item InBackpack(Character c, string baseId, int x, int y)
        {
            Item item = New(baseId);
            Assert.That(c.Inventory.TryPlace(item, x, y), Is.True, $"{baseId} should fit at ({x}, {y})");
            return item;
        }

        /// <summary>A new item equipped in the slot; fails the test if the equip is refused.</summary>
        public Item Equipped(Character c, string baseId, SlotRef slot)
        {
            Item item = New(baseId);
            EquipResult r = c.Equip(slot, item);
            Assert.That(r.Succeeded, Is.True, $"{baseId} should equip ({r.Failure})");
            return item;
        }

        /// <summary>Fills every free backpack cell with new life rings; returns them.</summary>
        public List<Item> FillWithRings(Character c)
        {
            var rings = new List<Item>();
            while (true)
            {
                Item ring = New("life_ring");
                if (!c.Inventory.TryAutoPlace(ring, out _, out _))
                    return rings;
                rings.Add(ring);
            }
        }

        /// <summary>Where every held item is, by reference: "grid x,y" or the slot description. For "nothing changed" checks.</summary>
        public static Dictionary<Item, string> Places(Character c)
        {
            var places = new Dictionary<Item, string>();
            foreach (GridPlacement<Item> p in c.Inventory.Items)
                places.Add(p.Item, $"grid {p.X},{p.Y}");
            foreach (SlotStatus s in c.Slots)
            {
                if (s.Item != null)
                    places.Add(s.Item, "slot " + c.Data.Containers.Describe(s.Slot));
            }
            return places;
        }
    }
}
