using System;
using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Characters
{
    /// <summary>Character: class and level, equipping through containers, requirements, and compiled stats.</summary>
    public class CharacterTests
    {
        private static string Base(string id, string itemClass, string tags, string extra = "")
            => "{'id': '" + id + "', 'class': '" + itemClass + "', 'tags': [" + tags + "], 'drop_level': 1" +
               (extra == "" ? "" : ", " + extra) + "}";

        private static readonly Dictionary<string, string> Folders = new Dictionary<string, string>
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
                "{'stat': 'life', 'value': 50}, {'stat': 'life', 'value': 1, 'per': {'stat': 'strength', 'amount': 2}}]}",
            ["character_classes"] = "{'classes': [" +
                "{'id': 'warrior', 'grants': [{'stat': 'strength', 'value': 10}]}, {'id': 'witch'}]}",
            ["item_tags"] = "{'tags': ['ring', 'armour', 'weapon', 'one_hand', 'two_hand', 'charm']}",
            ["item_classes"] = "{'classes': [" +
                "{'id': 'ring', 'size': [1, 1]}, {'id': 'body_armour', 'size': [2, 3], 'properties': ['local_armour']}," +
                "{'id': 'sword', 'size': [1, 3]}, {'id': 'great_sword', 'size': [2, 4]}, {'id': 'charm', 'size': [1, 1]}]}",
            ["item_bases"] = "{'bases': [" + string.Join(",",
                Base("life_ring", "ring", "'ring'", "'implicits': [{'stat': 'life', 'value': 5}]"),
                Base("str_ring", "ring", "'ring'", "'implicits': [{'stat': 'strength', 'value': 10}]"),
                Base("needy_ring", "ring", "'ring'", "'requirements': {'strength': 30}, 'implicits': [{'stat': 'life', 'value': 7}]"),
                Base("str_vest", "body_armour", "'armour'",
                     "'requirements': {'strength': 30}, 'properties': {'local_armour': 100}, 'implicits': [{'stat': 'life', 'value': 40}]"),
                Base("level_vest", "body_armour", "'armour'", "'requirements': {'level': 10}"),
                Base("short_sword", "sword", "'weapon', 'one_hand'"),
                Base("great_sword", "great_sword", "'weapon', 'two_hand'"),
                Base("life_charm", "charm", "'charm'", "'implicits': [{'stat': 'life', 'value': 100}]"),
                Base("str_charm", "charm", "'charm'", "'implicits': [{'stat': 'strength', 'value': 50}]"),
                Base("late_charm", "charm", "'charm'", "'requirements': {'level': 5}")) + "]}",
            ["containers"] = "{'containers': [" +
                "{'id': 'equipment', 'stats': 'character', 'slots': [" +
                "{'id': 'main_hand', 'accepts': ['sword', 'great_sword'], 'blocks': [{'slot': 'off_hand', 'when_tag': 'two_hand'}]}," +
                "{'id': 'off_hand', 'accepts': ['sword']}," +
                "{'id': 'body_armour', 'accepts': ['body_armour']}," +
                "{'id': 'ring_1', 'accepts': ['ring']}," +
                "{'id': 'ring_2', 'accepts': ['ring']}]}," +
                "{'id': 'charms', 'stats': 'none', 'slots': [{'id': 'charm_1', 'accepts': ['charm']}, {'id': 'charm_2', 'accepts': ['charm']}]}]}",
        };

        private static readonly StatSource Debug = new StatSource(StatSourceKind.Buff, 9999);

        private GameData _data;
        private SlotRef _main, _off, _body, _ring1, _ring2, _charm1, _charm2;

        [SetUp]
        public void SetUp()
        {
            _data = TestData.Load(Folders);
            _main = _data.Containers.FindSlot("equipment", "main_hand");
            _off = _data.Containers.FindSlot("equipment", "off_hand");
            _body = _data.Containers.FindSlot("equipment", "body_armour");
            _ring1 = _data.Containers.FindSlot("equipment", "ring_1");
            _ring2 = _data.Containers.FindSlot("equipment", "ring_2");
            _charm1 = _data.Containers.FindSlot("charms", "charm_1");
            _charm2 = _data.Containers.FindSlot("charms", "charm_2");
        }

        private Character Witch(int level = 1) => new Character(_data, "witch", level);

        private Item NewItem(string baseId)
            => new Item(_data.ItemBases[_data.ItemBases.GetIndex(baseId)], 1, 6, _data.Mods, _data.ModCategories);

        private static double Get(Character c, string stat) => c.Stats.Get(stat);

        // --- creating ---

        [Test]
        public void New_HasClassLevelAndBaseStats()
        {
            var warrior = new Character(_data, "warrior", 3);

            Assert.That(warrior.ClassId, Is.EqualTo("warrior"));
            Assert.That(warrior.ClassIndex, Is.EqualTo(_data.CharacterClasses.GetIndex("warrior")));
            Assert.That(warrior.Level, Is.EqualTo(3));
            Assert.That(warrior.Version, Is.EqualTo(0));
            // strength 20 + 10 (class); life 50 + floor(30 / 2)
            Assert.That(Get(warrior, "strength"), Is.EqualTo(30f));
            Assert.That(Get(warrior, "life"), Is.EqualTo(65f));
            Assert.That(Get(Witch(), "strength"), Is.EqualTo(20f));
        }

        [Test]
        public void New_EverySlotIsEmpty_InContainerThenSlotOrder()
        {
            Character c = Witch();

            Assert.That(c.Slots, Has.Count.EqualTo(7));
            Assert.That(c.Slots, Has.All.Matches<SlotStatus>(s => s.IsEmpty && !s.IsActive && s.BlockedBy == null));
            // charms sorts before equipment
            Assert.That(c.Slots[0].Container.Id, Is.EqualTo("charms"));
            Assert.That(c.Slots[0].Definition.Id, Is.EqualTo("charm_1"));
            Assert.That(c.Slots[2].Definition.Id, Is.EqualTo("main_hand"));
            Assert.That(c.Slots[6].Slot, Is.EqualTo(_ring2));
            Assert.That(c.GetSlot(_ring1).Slot, Is.EqualTo(_ring1));
        }

        [Test]
        public void New_BadArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => _ = new Character(null, "witch", 1));
            Assert.Throws<ArgumentException>(() => _ = new Character(_data, "scion", 1));
            Assert.Throws<ArgumentException>(() => _ = new Character(_data, null, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new Character(_data, "witch", 0));
        }

        [Test]
        public void TryFindSlot_ById()
        {
            Assert.That(Witch().TryFindSlot("equipment", "ring_2", out SlotRef slot), Is.True);
            Assert.That(slot, Is.EqualTo(_ring2));
            Assert.That(Witch().TryFindSlot("equipment", "belt", out _), Is.False);
        }

        // --- equipping ---

        [Test]
        public void Equip_PutsTheItemIn_AndItsStatsCount()
        {
            Character c = Witch();
            Item ring = NewItem("life_ring");

            EquipResult r = c.Equip(_ring1, ring);

            Assert.That(r.Succeeded, Is.True);
            Assert.That(r.Failure, Is.EqualTo(EquipFailure.None));
            Assert.That(r.Displaced, Is.Empty);
            Assert.That(r.Unmet, Is.Empty);
            Assert.That(c.GetItem(_ring1), Is.SameAs(ring));
            Assert.That(c.GetSlot(_ring1).IsActive, Is.True);
            Assert.That(Get(c, "life"), Is.EqualTo(65f)); // 50 + 10 + 5
        }

        [Test]
        public void Equip_ArmourProperty_BecomesCharacterArmour()
        {
            var warrior = new Character(_data, "warrior", 1);

            warrior.Equip(_body, NewItem("str_vest"));

            Assert.That(Get(warrior, "armour"), Is.EqualTo(100f));
        }

        [Test]
        public void Equip_WrongClass_IsRefused_AndChangesNothing()
        {
            Character c = Witch();

            EquipResult r = c.Equip(_ring1, NewItem("short_sword"));

            Assert.That(r.Succeeded, Is.False);
            Assert.That(r.Failure, Is.EqualTo(EquipFailure.SlotDoesNotAccept));
            Assert.That(c.GetItem(_ring1), Is.Null);
            Assert.That(c.Version, Is.EqualTo(0));
        }

        [Test]
        public void Equip_SameItemTwice_IsRefused()
        {
            Character c = Witch();
            Item ring = NewItem("life_ring");
            c.Equip(_ring1, ring);

            Assert.That(c.Equip(_ring2, ring).Failure, Is.EqualTo(EquipFailure.AlreadyEquipped));
            Assert.That(c.Equip(_ring1, ring).Failure, Is.EqualTo(EquipFailure.AlreadyEquipped));
            Assert.That(c.GetItem(_ring2), Is.Null);
        }

        [Test]
        public void Equip_ReplacesAndReturnsTheOldItem()
        {
            Character c = Witch();
            Item first = NewItem("life_ring");
            Item second = NewItem("str_ring");
            c.Equip(_ring1, first);

            EquipResult r = c.Equip(_ring1, second);

            Assert.That(r.Succeeded, Is.True);
            Assert.That(r.Displaced, Has.Count.EqualTo(1));
            Assert.That(r.Displaced[0].Slot, Is.EqualTo(_ring1));
            Assert.That(r.Displaced[0].Item, Is.SameAs(first));
            Assert.That(c.GetItem(_ring1), Is.SameAs(second));
        }

        [Test]
        public void Equip_BadArguments_Throw()
        {
            Character c = Witch();
            GameData other = TestData.Load(Folders);
            Item foreign = new Item(other.ItemBases[other.ItemBases.GetIndex("life_ring")], 1, 6, other.Mods, other.ModCategories);

            Assert.Throws<ArgumentNullException>(() => c.Equip(_ring1, null));
            Assert.Throws<ArgumentException>(() => c.Equip(_ring1, foreign));
            Assert.Throws<ArgumentOutOfRangeException>(() => c.Equip(new SlotRef(0, 9), NewItem("life_ring")));
            Assert.Throws<ArgumentOutOfRangeException>(() => c.Equip(new SlotRef(5, 0), NewItem("life_ring")));
        }

        // --- requirements on equip ---

        [Test]
        public void Equip_UnmetRequirements_IsRefused_WithTheUnmetList()
        {
            Character c = Witch(); // 20 strength

            EquipResult r = c.Equip(_body, NewItem("str_vest"));

            Assert.That(r.Failure, Is.EqualTo(EquipFailure.RequirementsNotMet));
            Assert.That(r.Unmet, Has.Count.EqualTo(1));
            Assert.That(r.Unmet[0].Kind, Is.EqualTo(RequirementKind.Strength));
            Assert.That(r.Unmet[0].Required, Is.EqualTo(30));
            Assert.That(r.Unmet[0].Actual, Is.EqualTo(20f));
            Assert.That(r.Displaced, Is.Empty);
            Assert.That(c.GetItem(_body), Is.Null);
            Assert.That(c.Version, Is.EqualTo(0));
        }

        [Test]
        public void Equip_LevelRequirement_IsChecked()
        {
            Character c = Witch(9);

            Assert.That(c.Equip(_body, NewItem("level_vest")).Unmet[0].Kind, Is.EqualTo(RequirementKind.Level));

            c.SetLevel(10);
            Assert.That(c.Equip(_body, NewItem("level_vest")).Succeeded, Is.True);
        }

        [Test]
        public void Equip_OtherItemsCountTowardTheRequirement()
        {
            Character c = Witch();
            c.Equip(_ring1, NewItem("str_ring")); // 30 strength

            Assert.That(c.Equip(_body, NewItem("str_vest")).Succeeded, Is.True);
            Assert.That(c.GetSlot(_body).IsActive, Is.True);
        }

        [Test]
        public void Equip_TheReplacedItemDoesNotCount()
        {
            // Swapping ring A (+10 str) for ring B (needs 30 str) checks B without A's stats.
            Character c = Witch();
            c.Equip(_ring1, NewItem("str_ring"));

            EquipResult swap = c.Equip(_ring1, NewItem("needy_ring"));
            Assert.That(swap.Failure, Is.EqualTo(EquipFailure.RequirementsNotMet));
            Assert.That(swap.Unmet[0].Actual, Is.EqualTo(20f));

            Assert.That(c.Equip(_ring2, NewItem("needy_ring")).Succeeded, Is.True);
        }

        [Test]
        public void Equip_ItemNeverCountsTowardItsOwnRequirement()
        {
            // A 30-strength ring that itself gives the 10 missing strength still can't go on.
            GameData data = TestData.Load(new Dictionary<string, string>(Folders)
            {
                ["item_bases"] = "{'bases': [" + Base("self_ring", "ring", "'ring'",
                    "'requirements': {'strength': 30}, 'implicits': [{'stat': 'strength', 'value': 10}]") + "]}",
            });
            var c = new Character(data, "witch", 1);
            Item ring = new Item(data.ItemBases[0], 1, 6, data.Mods, data.ModCategories);

            Assert.That(c.Equip(data.Containers.FindSlot("equipment", "ring_1"), ring).Failure,
                        Is.EqualTo(EquipFailure.RequirementsNotMet));
        }

        // --- items going inactive ---

        [Test]
        public void RemovingAnItem_MakesItemsThatNeededIt_Inactive_ButEquipped()
        {
            Character c = Witch();
            Item ring = NewItem("str_ring");
            Item vest = NewItem("str_vest");
            c.Equip(_ring1, ring);
            c.Equip(_body, vest);
            Assert.That(Get(c, "armour"), Is.EqualTo(100f));

            Assert.That(c.Unequip(_ring1), Is.SameAs(ring));

            SlotStatus body = c.GetSlot(_body);
            Assert.That(body.Item, Is.SameAs(vest));
            Assert.That(body.IsActive, Is.False);
            Assert.That(body.Reason, Is.EqualTo(InactiveReason.Requirements));
            Assert.That(body.Unmet, Has.Count.EqualTo(1));
            Assert.That(body.Unmet[0].Actual, Is.EqualTo(20f));
            Assert.That(Get(c, "armour"), Is.EqualTo(0f));
            Assert.That(Get(c, "life"), Is.EqualTo(60f)); // the vest's +40 life is gone too

            c.Equip(_ring1, ring);
            Assert.That(c.GetSlot(_body).IsActive, Is.True);
            Assert.That(Get(c, "life"), Is.EqualTo(105f)); // 50 + 15 + 40
        }

        [Test]
        public void Equip_MayMakeOtherItemsInactive()
        {
            Character c = Witch();
            c.Equip(_ring1, NewItem("str_ring"));
            c.Equip(_body, NewItem("str_vest"));

            EquipResult r = c.Equip(_ring1, NewItem("life_ring"));

            Assert.That(r.Succeeded, Is.True);
            Assert.That(c.GetSlot(_body).IsActive, Is.False);
        }

        [Test]
        public void LoweringTheLevel_MakesItemsInactive()
        {
            Character c = Witch(10);
            c.Equip(_body, NewItem("level_vest"));

            c.SetLevel(9);

            Assert.That(c.GetSlot(_body).IsActive, Is.False);
            Assert.That(c.GetSlot(_body).Unmet[0].Kind, Is.EqualTo(RequirementKind.Level));
        }

        // --- two-handers ---

        [Test]
        public void TwoHander_PushesOutTheOffHand()
        {
            Character c = Witch();
            Item offHand = NewItem("short_sword");
            Item twoHander = NewItem("great_sword");
            c.Equip(_off, offHand);

            EquipResult r = c.Equip(_main, twoHander);

            Assert.That(r.Succeeded, Is.True);
            Assert.That(r.Displaced, Has.Count.EqualTo(1));
            Assert.That(r.Displaced[0].Slot, Is.EqualTo(_off));
            Assert.That(r.Displaced[0].Item, Is.SameAs(offHand));
            Assert.That(c.GetItem(_off), Is.Null);
            Assert.That(c.GetSlot(_off).BlockedBy, Is.EqualTo(_main));
            Assert.That(c.GetSlot(_main).BlockedBy, Is.Null);
        }

        [Test]
        public void TwoHander_ReplacingAOneHander_PushesOutBoth_TheSlotsOwnItemFirst()
        {
            Character c = Witch();
            Item mainHand = NewItem("short_sword");
            Item offHand = NewItem("short_sword");
            c.Equip(_main, mainHand);
            c.Equip(_off, offHand);

            EquipResult r = c.Equip(_main, NewItem("great_sword"));

            Assert.That(r.Displaced, Has.Count.EqualTo(2));
            Assert.That(r.Displaced[0].Item, Is.SameAs(mainHand));
            Assert.That(r.Displaced[1].Item, Is.SameAs(offHand));
        }

        [Test]
        public void OffHand_PushesOutTheTwoHander()
        {
            Character c = Witch();
            Item twoHander = NewItem("great_sword");
            Item offHand = NewItem("short_sword");
            c.Equip(_main, twoHander);

            EquipResult r = c.Equip(_off, offHand);

            Assert.That(r.Succeeded, Is.True);
            Assert.That(r.Displaced, Has.Count.EqualTo(1));
            Assert.That(r.Displaced[0].Slot, Is.EqualTo(_main));
            Assert.That(r.Displaced[0].Item, Is.SameAs(twoHander));
            Assert.That(c.GetItem(_main), Is.Null);
            Assert.That(c.GetItem(_off), Is.SameAs(offHand));
            Assert.That(c.GetSlot(_off).BlockedBy, Is.Null);
        }

        [Test]
        public void OneHander_InTheMainHand_LeavesTheOffHandAlone()
        {
            Character c = Witch();
            Item offHand = NewItem("short_sword");
            c.Equip(_off, offHand);

            EquipResult r = c.Equip(_main, NewItem("short_sword"));

            Assert.That(r.Displaced, Is.Empty);
            Assert.That(c.GetItem(_off), Is.SameAs(offHand));
        }

        // --- charms (container stats "none") ---

        [Test]
        public void Charms_AreActive_ButGiveNoCharacterStats()
        {
            Character c = Witch();

            Assert.That(c.Equip(_charm1, NewItem("life_charm")).Succeeded, Is.True);
            Assert.That(c.GetSlot(_charm1).IsActive, Is.True);
            Assert.That(Get(c, "life"), Is.EqualTo(60f));
        }

        [Test]
        public void Charms_NeverHelpMeetARequirement()
        {
            Character c = Witch();
            c.Equip(_charm1, NewItem("str_charm")); // +50 strength, but only for the charm

            Assert.That(c.Equip(_body, NewItem("str_vest")).Failure, Is.EqualTo(EquipFailure.RequirementsNotMet));
        }

        [Test]
        public void Charms_RequirementsAreChecked()
        {
            Character c = Witch(4);

            Assert.That(c.Equip(_charm2, NewItem("late_charm")).Unmet[0].Kind, Is.EqualTo(RequirementKind.Level));
        }

        // --- extra stat sources ---

        [Test]
        public void StatSource_AddsStats_AndCountsForRequirements()
        {
            Character c = Witch();
            int str = _data.Stats.GetIndex("strength");

            c.SetStatSource(Debug, new[] { StatGrant.Plain(str, 100f) });
            Assert.That(Get(c, "strength"), Is.EqualTo(120f));
            Assert.That(c.Equip(_body, NewItem("str_vest")).Succeeded, Is.True);

            Assert.That(c.RemoveStatSource(Debug), Is.True);
            Assert.That(Get(c, "strength"), Is.EqualTo(20f));
            Assert.That(c.GetSlot(_body).IsActive, Is.False);
            Assert.That(c.RemoveStatSource(Debug), Is.False);
        }

        [Test]
        public void StatSource_SetAgain_ReplacesItsGrants()
        {
            Character c = Witch();
            int str = _data.Stats.GetIndex("strength");

            c.SetStatSource(Debug, new[] { StatGrant.Plain(str, 100f) });
            c.SetStatSource(Debug, new[] { StatGrant.Plain(str, 5f) });

            Assert.That(Get(c, "strength"), Is.EqualTo(25f));
        }

        [Test]
        public void StatSource_ReservedKindsAndBadGrants_Throw()
        {
            Character c = Witch();
            int str = _data.Stats.GetIndex("strength");
            int localArmour = _data.Stats.GetIndex("local_armour");
            var grants = new[] { StatGrant.Plain(str, 1f) };

            Assert.Throws<ArgumentException>(() => c.SetStatSource(new StatSource(StatSourceKind.Base, 7), grants));
            Assert.Throws<ArgumentException>(() => c.SetStatSource(_ring1.ToStatSource(), grants));
            Assert.Throws<ArgumentNullException>(() => c.SetStatSource(Debug, null));
            Assert.Throws<ArgumentException>(() => c.SetStatSource(Debug, new[] { StatGrant.Plain(localArmour, 1f) }));
            Assert.That(c.Version, Is.EqualTo(0));
        }

        // --- versions ---

        [Test]
        public void Version_GoesUpOnEveryChange_AndOnlyThen()
        {
            Character c = Witch();
            Item ring = NewItem("life_ring");

            c.Equip(_ring1, ring);
            Assert.That(c.Version, Is.EqualTo(1));
            c.Equip(_ring1, NewItem("short_sword")); // refused
            Assert.That(c.Version, Is.EqualTo(1));
            c.Unequip(_ring2); // empty
            Assert.That(c.Version, Is.EqualTo(1));
            c.Unequip(_ring1);
            Assert.That(c.Version, Is.EqualTo(2));
            c.SetLevel(1); // unchanged
            Assert.That(c.Version, Is.EqualTo(2));
            c.SetLevel(2);
            Assert.That(c.Version, Is.EqualTo(3));
            c.SetStatSource(Debug, Array.Empty<StatGrant>());
            Assert.That(c.Version, Is.EqualTo(4));
            c.Invalidate();
            Assert.That(c.Version, Is.EqualTo(5));
        }

        [Test]
        public void SeveralChanges_AreSeenAtTheNextRead()
        {
            Character c = Witch();
            c.Equip(_ring1, NewItem("life_ring"));
            c.Equip(_ring2, NewItem("life_ring"));
            c.SetLevel(5);

            Assert.That(Get(c, "life"), Is.EqualTo(70f)); // 50 + 10 + 5 + 5
        }

        [Test]
        public void SetLevel_BelowOne_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Witch().SetLevel(0));
        }

        [Test]
        public void SlotOutsideTheContainers_Throws()
        {
            Character c = Witch();
            var outside = new SlotRef(9, 0);

            Assert.Throws<ArgumentOutOfRangeException>(() => c.GetSlot(outside));
            Assert.Throws<ArgumentOutOfRangeException>(() => c.GetItem(outside));
            Assert.Throws<ArgumentOutOfRangeException>(() => c.Unequip(outside));
        }

        // --- shipped data ---

        [Test]
        public void RepoData_EveryClass_CanWearTheStartingGear()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());
            string[][] gear =
            {
                new[] { "main_hand", "rusted_hatchet" },
                new[] { "body_armour", "shabby_jerkin" },
                new[] { "ring_1", "iron_ring" },
                new[] { "ring_2", "coral_ring" },
                new[] { "belt", "leather_belt" },
            };

            foreach (var cls in data.CharacterClasses.All)
            {
                var c = new Character(data, cls.Id, 1);
                foreach (string[] g in gear)
                {
                    var item = new Item(data.ItemBases[data.ItemBases.GetIndex(g[1])], 1, 6, data.Mods, data.ModCategories);
                    EquipResult r = c.Equip(data.Containers.FindSlot("equipment", g[0]), item);
                    Assert.That(r.Succeeded, Is.True, $"{cls.Id}: {g[1]} in {g[0]}: {r.Failure}");
                }

                Assert.That(c.Slots, Has.Some.Matches<SlotStatus>(s => s.Item != null));
                Assert.That(c.Stats.Get("maximum_life"), Is.GreaterThan(0f), cls.Id);
            }
        }
    }
}
