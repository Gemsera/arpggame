using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    /// <summary>Containers and slots from data/containers: reading, linking, errors, and the shipped data.</summary>
    public class ContainerLoaderTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private static DataFile F(string path, string containersJson) => new DataFile(path, J("{'containers': [" + containersJson + "]}"));

        private static readonly ItemClassRegistry Classes = ItemClassLoader.Load(
            new[] { new DataFile("item_classes/core.json", J("{'classes': [" +
                "{'id': 'ring', 'size': [1, 1]}, {'id': 'sword', 'size': [1, 3]}, " +
                "{'id': 'great_sword', 'size': [2, 4]}, {'id': 'charm', 'size': [1, 1]}]}")) },
            InventorySettingsLoader.Load(Array.Empty<DataFile>()),
            StatDataLoader.Load(Array.Empty<DataFile>()));

        private static readonly TagRegistry ItemTags =
            TagDataLoader.Load(new[] { new DataFile("item_tags/core.json", "{\"tags\": [\"one_hand\", \"two_hand\"]}") }, "Item tag");

        // main_hand blocks off_hand, which is listed after it.
        private const string Hands =
            "{'id': 'equipment', 'stats': 'character', 'slots': [" +
            "{'id': 'main_hand', 'accepts': ['great_sword', 'sword'], 'blocks': [{'slot': 'off_hand', 'when_tag': 'two_hand'}]}," +
            "{'id': 'off_hand', 'accepts': ['sword']}," +
            "{'id': 'ring_1', 'accepts': ['ring']}]}";

        private const string Charms =
            "{'id': 'charms', 'stats': 'none', 'slots': [{'id': 'charm_1', 'accepts': ['charm']}]}";

        private static ContainerRegistry Load(params DataFile[] files) => ContainerLoader.Load(files, Classes, ItemTags);

        private static DataLoadException LoadFails(params DataFile[] files)
            => Assert.Throws<DataLoadException>(() => Load(files));

        /// <summary>One container with one slot, with the given extra text inside the slot.</summary>
        private static string OneSlot(string slotExtra)
            => "{'id': 'c', 'stats': 'character', 'slots': [{'id': 's', 'accepts': ['ring']" + slotExtra + "}]}";

        // --- loading ---

        [Test]
        public void LoadsContainers_InOrdinalIdOrder_AcrossFiles()
        {
            ContainerRegistry reg = Load(F("containers/b.json", Hands), F("containers/a.json", Charms));

            Assert.That(reg.Count, Is.EqualTo(2));
            Assert.That(reg[0].Id, Is.EqualTo("charms"));
            Assert.That(reg[1].Id, Is.EqualTo("equipment"));
            Assert.That(reg[1].Index, Is.EqualTo(1));
            Assert.That(reg.GetIndex("equipment"), Is.EqualTo(1));
            Assert.That(reg.All, Has.Count.EqualTo(2));
        }

        [Test]
        public void Slots_KeepDataOrder()
        {
            ContainerDefinition equipment = Load(F("containers/a.json", Hands))[0];

            Assert.That(equipment.Slots, Has.Count.EqualTo(3));
            Assert.That(equipment.Slots[0].Id, Is.EqualTo("main_hand"));
            Assert.That(equipment.Slots[1].Id, Is.EqualTo("off_hand"));
            Assert.That(equipment.Slots[2].Id, Is.EqualTo("ring_1"));
            Assert.That(equipment.Slots[2].Index, Is.EqualTo(2));
            Assert.That(equipment.GetSlotIndex("off_hand"), Is.EqualTo(1));
        }

        [Test]
        public void Stats_AreRead()
        {
            ContainerRegistry reg = Load(F("containers/a.json", Hands + "," + Charms));

            Assert.That(reg[reg.GetIndex("equipment")].Stats, Is.EqualTo(ContainerStats.Character));
            Assert.That(reg[reg.GetIndex("charms")].Stats, Is.EqualTo(ContainerStats.None));
        }

        [Test]
        public void Accepts_AreClassIndices_InIndexOrder()
        {
            SlotDefinition mainHand = Load(F("containers/a.json", Hands))[0].Slots[0];

            int sword = Classes.GetIndex("sword");
            int greatSword = Classes.GetIndex("great_sword");
            Assert.That(mainHand.AcceptedClasses, Is.EqualTo(new[] { greatSword, sword }));
            Assert.That(mainHand.Accepts(sword), Is.True);
            Assert.That(mainHand.Accepts(Classes.GetIndex("ring")), Is.False);
        }

        [Test]
        public void Blocks_AreLinked_EvenToLaterSlots()
        {
            ContainerDefinition equipment = Load(F("containers/a.json", Hands))[0];

            SlotDefinition mainHand = equipment.Slots[0];
            Assert.That(mainHand.Blocks, Has.Count.EqualTo(1));
            Assert.That(mainHand.Blocks[0].SlotIndex, Is.EqualTo(equipment.GetSlotIndex("off_hand")));
            Assert.That(mainHand.Blocks[0].ItemTagIndex, Is.EqualTo(ItemTags.GetIndex("two_hand")));
            Assert.That(equipment.Slots[1].Blocks, Is.Empty);
        }

        [Test]
        public void NoFiles_GiveAnEmptyRegistry()
        {
            Assert.That(Load().Count, Is.EqualTo(0));
        }

        // --- display order ---

        /// <summary>A one-slot ring container with the given id and extra container text.</summary>
        private static string Ring(string id, string extra = "")
            => "{'id': '" + id + "', 'stats': 'none'" + extra + ", 'slots': [{'id': 's', 'accepts': ['ring']}]}";

        [Test]
        public void DisplayOrder_IsRead_AndDefaultsToZero()
        {
            ContainerRegistry reg = Load(F("containers/a.json",
                Ring("bag", ", 'display_order': 5") + "," + Ring("pouch") + "," + Ring("sack", ", 'display_order': null") + "," +
                Ring("tray", ", 'display_order': -2")));

            Assert.That(reg[reg.GetIndex("bag")].DisplayOrder, Is.EqualTo(5));
            Assert.That(reg[reg.GetIndex("pouch")].DisplayOrder, Is.EqualTo(0));
            Assert.That(reg[reg.GetIndex("sack")].DisplayOrder, Is.EqualTo(0));
            Assert.That(reg[reg.GetIndex("tray")].DisplayOrder, Is.EqualTo(-2));
        }

        [Test]
        public void InDisplayOrder_SortsByDisplayOrder_ThenId_AndLeavesIndicesAlone()
        {
            ContainerRegistry reg = Load(F("containers/a.json",
                Ring("equipment", ", 'display_order': 0") + "," +
                Ring("charms", ", 'display_order': 1") + "," +
                Ring("potions", ", 'display_order': 1") + "," +
                Ring("bank", ", 'display_order': 9") + "," +
                Ring("aaa", ", 'display_order': 1")));

            var shown = new List<string>();
            foreach (ContainerDefinition c in reg.InDisplayOrder)
                shown.Add(c.Id);
            Assert.That(shown, Is.EqualTo(new[] { "equipment", "aaa", "charms", "potions", "bank" }));

            // Indices are still ordinal id order.
            Assert.That(reg[0].Id, Is.EqualTo("aaa"));
            Assert.That(reg[1].Id, Is.EqualTo("bank"));
            Assert.That(reg.GetIndex("equipment"), Is.EqualTo(3));
            Assert.That(reg.InDisplayOrder[0].Index, Is.EqualTo(3));
        }

        [Test]
        public void InDisplayOrder_WithoutDisplayOrders_IsIdOrder()
        {
            ContainerRegistry reg = Load(F("containers/a.json", Hands + "," + Charms));

            Assert.That(reg.InDisplayOrder, Is.EqualTo(reg.All));
        }

        [Test]
        public void InDisplayOrder_EmptyRegistry_IsEmpty()
        {
            Assert.That(Load().InDisplayOrder, Is.Empty);
        }

        [TestCase("'first'")]
        [TestCase("1.5")]
        [TestCase("true")]
        [TestCase("[1]")]
        [TestCase("3000000000")]
        [TestCase("99999999999999999999999")]
        public void BadDisplayOrder_Fails(string value)
        {
            var ex = LoadFails(F("containers/a.json", Ring("bag", ", 'display_order': " + value)));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("containers/a.json:")
                .And.Contain("container 'bag': 'display_order' must be a whole number"));
        }

        // --- roles ---

        [Test]
        public void Role_IsRead_AndFoundByTheRegistry()
        {
            ContainerRegistry reg = Load(F("containers/a.json",
                "{'id': 'equipment', 'stats': 'character', 'slots': [" +
                "{'id': 'main_hand', 'accepts': ['sword'], 'role': 'main_hand'}," +
                "{'id': 'off_hand', 'accepts': ['sword']}]}"));

            SlotRef main = reg.FindSlot("equipment", "main_hand");
            Assert.That(reg[main].Role, Is.EqualTo(SlotRoles.MainHand));
            Assert.That(reg[reg.FindSlot("equipment", "off_hand")].Role, Is.Null);
            Assert.That(reg.TryFindSlotWithRole(SlotRoles.MainHand, out SlotRef found), Is.True);
            Assert.That(found, Is.EqualTo(main));
            Assert.That(reg.TryFindSlotWithRole("off_hand", out _), Is.False);
            Assert.That(reg.TryFindSlotWithRole(null!, out _), Is.False);
        }

        [Test]
        public void NoRoles_FindsNothing()
        {
            Assert.That(Load(F("containers/a.json", Hands)).TryFindSlotWithRole(SlotRoles.MainHand, out _), Is.False);
        }

        [TestCase(", 'role': 1")]
        [TestCase(", 'role': 'Main Hand'")]
        [TestCase(", 'role': ''")]
        public void BadRole_Fails(string slotExtra)
        {
            var ex = LoadFails(F("containers/a.json", OneSlot(slotExtra)));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("containers/a.json:")
                .And.Contain("container 'c': slot 's': 'role' must be an id"));
        }

        [Test]
        public void SameRoleTwiceInOneContainer_Fails()
        {
            var ex = LoadFails(F("containers/a.json",
                "{'id': 'c', 'stats': 'character', 'slots': [" +
                "{'id': 'a', 'accepts': ['sword'], 'role': 'main_hand'}," +
                "{'id': 'b', 'accepts': ['sword'], 'role': 'main_hand'}]}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("container 'c': slot 'b': role 'main_hand' is already on container 'c': slot 'a'"));
        }

        [Test]
        public void SameRoleInTwoContainers_Fails()
        {
            var ex = LoadFails(
                F("containers/a.json", "{'id': 'c', 'stats': 'character', 'slots': [{'id': 'a', 'accepts': ['sword'], 'role': 'main_hand'}]}"),
                F("containers/b.json", "{'id': 'd', 'stats': 'character', 'slots': [{'id': 'b', 'accepts': ['sword'], 'role': 'main_hand'}]}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("containers/b.json:")
                .And.Contain("role 'main_hand' is already on container 'c': slot 'a' (containers/a.json:"));
        }

        // --- registry lookups ---

        [Test]
        public void FindSlot_ById()
        {
            ContainerRegistry reg = Load(F("containers/a.json", Hands + "," + Charms));

            SlotRef ring = reg.FindSlot("equipment", "ring_1");
            Assert.That(ring, Is.EqualTo(new SlotRef(reg.GetIndex("equipment"), 2)));
            Assert.That(reg[ring].Id, Is.EqualTo("ring_1"));
            Assert.That(reg.Describe(ring), Is.EqualTo("equipment/ring_1"));
            Assert.That(reg.TryFindSlot("equipment", "ring_9", out _), Is.False);
            Assert.That(reg.TryFindSlot("bank", "ring_1", out _), Is.False);
            Assert.That(reg.TryFindSlot(null, null, out _), Is.False);
            Assert.Throws<KeyNotFoundException>(() => reg.FindSlot("equipment", "ring_9"));
            Assert.Throws<KeyNotFoundException>(() => reg[0].GetSlotIndex("nope"));
            Assert.Throws<KeyNotFoundException>(() => reg.GetIndex("bank"));
        }

        [Test]
        public void SlotOutsideTheRegistry_IsRefused()
        {
            ContainerRegistry reg = Load(F("containers/a.json", Charms));
            var outside = new SlotRef(0, 5);

            Assert.That(reg.Contains(outside), Is.False);
            Assert.That(reg.Contains(new SlotRef(1, 0)), Is.False);
            Assert.That(reg.Describe(outside), Is.EqualTo("0/5"));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = reg[outside]);
        }

        // --- errors ---

        [TestCase("{'id': 'c', 'stats': 'character', 'slots': [{'id': 's', 'accepts': ['ring']}], 'size': 3}",
                  "unknown property 'size'")]
        [TestCase("{'stats': 'character', 'slots': [{'id': 's', 'accepts': ['ring']}]}", "missing 'id'")]
        [TestCase("{'id': 'Gear', 'stats': 'character', 'slots': [{'id': 's', 'accepts': ['ring']}]}",
                  "invalid container id 'Gear'")]
        [TestCase("{'id': 'c', 'slots': [{'id': 's', 'accepts': ['ring']}]}",
                  "container 'c': 'stats' must be \"character\" or \"none\"")]
        [TestCase("{'id': 'c', 'stats': 'scoped', 'slots': [{'id': 's', 'accepts': ['ring']}]}",
                  "container 'c': 'stats' must be \"character\" or \"none\"")]
        [TestCase("{'id': 'c', 'stats': 'character'}", "container 'c': 'slots' must be a non-empty array")]
        [TestCase("{'id': 'c', 'stats': 'character', 'slots': []}", "container 'c': 'slots' must be a non-empty array")]
        [TestCase("{'id': 'c', 'stats': 'character', 'slots': ['s']}", "container 'c': each slot must be an object")]
        [TestCase("{'id': 'c', 'stats': 'character', 'slots': [{'accepts': ['ring']}]}",
                  "container 'c': slot is missing 'id'")]
        [TestCase("{'id': 'c', 'stats': 'character', 'slots': [{'id': 'Ring', 'accepts': ['ring']}]}",
                  "container 'c': invalid slot id 'Ring'")]
        [TestCase("{'id': 'c', 'stats': 'character', 'slots': [{'id': 's', 'accepts': ['ring']}, {'id': 's', 'accepts': ['ring']}]}",
                  "container 'c': slot 's' is listed twice")]
        [TestCase("{'id': 'c', 'stats': 'character', 'slots': [{'id': 's'}]}",
                  "container 'c': slot 's': 'accepts' must be a non-empty array of item class ids")]
        [TestCase("{'id': 'c', 'stats': 'character', 'slots': [{'id': 's', 'accepts': []}]}",
                  "container 'c': slot 's': 'accepts' must be a non-empty array of item class ids")]
        [TestCase("{'id': 'c', 'stats': 'character', 'slots': [{'id': 's', 'accepts': [1]}]}",
                  "container 'c': slot 's': 'accepts' must be a non-empty array of item class ids")]
        [TestCase("{'id': 'c', 'stats': 'character', 'slots': [{'id': 's', 'accepts': ['shield']}]}",
                  "container 'c': slot 's': unknown item class 'shield' in accepts")]
        [TestCase("{'id': 'c', 'stats': 'character', 'slots': [{'id': 's', 'accepts': ['ring', 'ring']}]}",
                  "container 'c': slot 's': item class 'ring' is listed twice in accepts")]
        public void BadContainerOrSlot_Fails(string entry, string expected)
        {
            var ex = LoadFails(F("containers/a.json", entry));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("containers/a.json:").And.Contain(expected));
        }

        [TestCase(", 'size': 1", "unknown property 'size'")]
        [TestCase(", 'blocks': {'slot': 's', 'when_tag': 'two_hand'}", "slot 's': 'blocks' must be an array")]
        [TestCase(", 'blocks': ['s']", "slot 's': each block must be an object")]
        [TestCase(", 'blocks': [{'slot': 's', 'when_tag': 'two_hand', 'always': true}]", "unknown property 'always'")]
        [TestCase(", 'blocks': [{'when_tag': 'two_hand'}]", "slot 's': block is missing 'slot'")]
        [TestCase(", 'blocks': [{'slot': 'off_hand', 'when_tag': 'two_hand'}]", "slot 's': blocks unknown slot 'off_hand'")]
        [TestCase(", 'blocks': [{'slot': 's', 'when_tag': 'two_hand'}]", "slot 's': a slot can't block itself")]
        [TestCase(", 'blocks': [{'slot': 's'}]", "slot 's': block is missing 'when_tag'")]
        public void BadSlotProperty_Fails(string slotExtra, string expected)
        {
            var ex = LoadFails(F("containers/a.json", OneSlot(slotExtra)));

            Assert.That(ex.Errors, Has.Some.Contain(expected));
            Assert.That(ex.Errors, Has.All.StartWith("containers/a.json:"));
        }

        [Test]
        public void BlockWithUnknownTag_Fails()
        {
            var ex = LoadFails(F("containers/a.json",
                "{'id': 'c', 'stats': 'character', 'slots': [" +
                "{'id': 'a', 'accepts': ['sword'], 'blocks': [{'slot': 'b', 'when_tag': 'heavy'}]}," +
                "{'id': 'b', 'accepts': ['sword']}]}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("container 'c': slot 'a': unknown item tag 'heavy' in blocks"));
        }

        [Test]
        public void DuplicateBlock_Fails()
        {
            var ex = LoadFails(F("containers/a.json",
                "{'id': 'c', 'stats': 'character', 'slots': [" +
                "{'id': 'a', 'accepts': ['sword'], 'blocks': [{'slot': 'b', 'when_tag': 'two_hand'}, {'slot': 'b', 'when_tag': 'two_hand'}]}," +
                "{'id': 'b', 'accepts': ['sword']}]}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("block of 'b' when 'two_hand' is listed twice"));
        }

        [Test]
        public void BlockOfABrokenSlot_ReportsOnlyTheBrokenSlot()
        {
            var ex = LoadFails(F("containers/a.json",
                "{'id': 'c', 'stats': 'character', 'slots': [" +
                "{'id': 'a', 'accepts': ['sword'], 'blocks': [{'slot': 'b', 'when_tag': 'two_hand'}]}," +
                "{'id': 'b', 'accepts': ['shield']}]}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("slot 'b': unknown item class 'shield'"));
        }

        [Test]
        public void SameSlotBlockedByTwoTags_Loads()
        {
            ContainerRegistry reg = Load(F("containers/a.json",
                "{'id': 'c', 'stats': 'character', 'slots': [" +
                "{'id': 'a', 'accepts': ['sword'], 'blocks': [{'slot': 'b', 'when_tag': 'two_hand'}, {'slot': 'b', 'when_tag': 'one_hand'}]}," +
                "{'id': 'b', 'accepts': ['sword']}]}"));

            Assert.That(reg[0].Slots[0].Blocks, Has.Count.EqualTo(2));
        }

        [Test]
        public void DuplicateContainer_AcrossFiles_NamesTheFirst()
        {
            var ex = LoadFails(F("containers/b.json", Charms), F("containers/a.json", Charms));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("containers/b.json:")
                .And.Contain("duplicate container 'charms' (first defined in containers/a.json:"));
        }

        [TestCase("[]", "root must be an object with a 'containers' array")]
        [TestCase("{'containers': [], 'extra': 1}", "unknown property 'extra'")]
        [TestCase("{'containers': {}}", "'containers' must be an array")]
        [TestCase("{'containers': [1]}", "each container must be an object")]
        public void BadRoot_Fails(string json, string expected)
        {
            var ex = LoadFails(new DataFile("containers/a.json", J(json)));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain(expected));
        }

        [Test]
        public void ReportsEveryErrorFromEveryFile()
        {
            var ex = LoadFails(
                F("containers/a.json", "{'id': 'x', 'stats': 'nope', 'slots': [{'id': 's', 'accepts': ['shield']}]}"),
                F("containers/b.json", "{'id': 'y', 'stats': 'none', 'slots': [{'id': 's', 'accepts': ['ring'], 'blocks': [{'slot': 'q', 'when_tag': 'two_hand'}]}]}"));

            Assert.That(ex.Message, Does.StartWith("Container data"));
            Assert.That(ex.Errors, Has.Count.EqualTo(3));
            Assert.That(ex.Errors[0], Does.StartWith("containers/a.json").And.Contain("'stats' must be"));
            Assert.That(ex.Errors[1], Does.StartWith("containers/a.json").And.Contain("unknown item class 'shield'"));
            Assert.That(ex.Errors[2], Does.StartWith("containers/b.json").And.Contain("blocks unknown slot 'q'"));
        }

        [Test]
        public void NullArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => ContainerLoader.Load(null, Classes, ItemTags));
            Assert.Throws<ArgumentNullException>(() => ContainerLoader.Load(Array.Empty<DataFile>(), null, ItemTags));
            Assert.Throws<ArgumentNullException>(() => ContainerLoader.Load(Array.Empty<DataFile>(), Classes, null));
        }

        // --- shipped data ---

        /// <summary>
        /// Item classes that have no slot yet, each with the reason. Remove a class from this list
        /// when a slot accepts it; the test fails until you do, so the list can't go stale.
        /// </summary>
        private static readonly Dictionary<string, string> ClassesWithoutASlot = new Dictionary<string, string>
        {
            ["gem_cluster"] = "goes in the skill window, which isn't built yet",
        };

        [Test]
        public void RepoData_EveryItemClassHasASlot_ExceptTheListedOnes()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            var problems = new List<string>();
            foreach (string listed in ClassesWithoutASlot.Keys)
            {
                if (!data.ItemClasses.TryGetIndex(listed, out _))
                    problems.Add($"'{listed}' is listed as having no slot but isn't an item class.");
            }

            foreach (ItemClassDefinition c in data.ItemClasses.All)
            {
                bool hasSlot = HasSlot(data.Containers, c.Index);
                bool listed = ClassesWithoutASlot.ContainsKey(c.Id);
                if (!hasSlot && !listed)
                    problems.Add($"item class '{c.Id}' has no slot; add one in data/containers or list it here with a reason.");
                else if (hasSlot && listed)
                    problems.Add($"item class '{c.Id}' has a slot now; remove it from ClassesWithoutASlot.");
            }

            Assert.That(problems, Is.Empty);
        }

        [Test]
        public void RepoData_NoBlockedSlotAcceptsAnItemThatWouldBlockIt()
        {
            // A two-hander must never fit the off hand it blocks: nothing would push it out.
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            var problems = new List<string>();
            foreach (ContainerDefinition container in data.Containers.All)
            foreach (SlotDefinition slot in container.Slots)
            foreach (SlotBlock block in slot.Blocks)
            {
                SlotDefinition blocked = container.Slots[block.SlotIndex];
                foreach (ItemBaseDefinition b in data.ItemBases.All)
                {
                    if (b.Tags.Contains(block.ItemTagIndex) && blocked.Accepts(b.ClassIndex))
                        problems.Add($"'{container.Id}/{blocked.Id}' accepts '{b.Id}', but its '{data.ItemTags[block.ItemTagIndex]}' tag " +
                                     $"blocks that slot from '{container.Id}/{slot.Id}'.");
                }
            }

            Assert.That(problems, Is.Empty);
        }

        [Test]
        public void RepoData_MainHandRole_IsTheEquipmentMainHand()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            Assert.That(data.Containers.TryFindSlotWithRole(SlotRoles.MainHand, out SlotRef main), Is.True);
            Assert.That(data.Containers.Describe(main), Is.EqualTo("equipment/main_hand"));
        }

        [Test]
        public void RepoData_EquipmentIsListedBeforeCharms()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            var shown = new List<string>();
            foreach (ContainerDefinition c in data.Containers.InDisplayOrder)
                shown.Add(c.Id);
            Assert.That(shown.IndexOf("equipment"), Is.LessThan(shown.IndexOf("charms")));
        }

        private static bool HasSlot(ContainerRegistry containers, int itemClassIndex)
        {
            foreach (ContainerDefinition container in containers.All)
            foreach (SlotDefinition slot in container.Slots)
            {
                if (slot.Accepts(itemClassIndex))
                    return true;
            }
            return false;
        }
    }
}
