using System;
using Game.Core.Characters;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Characters
{
    /// <summary>Character.PreviewEquip, Character.SwapSlots and Character.TryFindSlotOf.</summary>
    public class CharacterPreviewAndSwapTests
    {
        private InventoryFixture _f = null!;

        [SetUp]
        public void SetUp() => _f = new InventoryFixture();

        // --- PreviewEquip ---

        [Test]
        public void PreviewEquip_GivesWhatEquipWould_AndChangesNothing()
        {
            Character c = _f.Witch();
            Item main = _f.Equipped(c, "short_sword", _f.Main);
            Item off = _f.Equipped(c, "short_sword", _f.Off);
            Item great = _f.New("great_sword");
            int version = c.Version;
            int rebuilds = c.RebuildCount;

            EquipResult preview = c.PreviewEquip(_f.Main, great);

            Assert.That(preview.Succeeded, Is.True);
            Assert.That(preview.Displaced, Has.Count.EqualTo(2));
            Assert.That(preview.Displaced[0].Item, Is.SameAs(main));
            Assert.That(preview.Displaced[1].Item, Is.SameAs(off));
            Assert.That(c.Version, Is.EqualTo(version));
            Assert.That(c.RebuildCount, Is.EqualTo(rebuilds));
            Assert.That(c.GetItem(_f.Main), Is.SameAs(main));
            Assert.That(c.GetItem(_f.Off), Is.SameAs(off));

            EquipResult real = c.Equip(_f.Main, great);
            Assert.That(real.Succeeded, Is.True);
            Assert.That(real.Displaced, Has.Count.EqualTo(2));
        }

        [Test]
        public void PreviewEquip_Refusals_MatchEquip()
        {
            Character c = _f.Witch();
            Item vest = _f.New("str_vest");
            Item ring = _f.Equipped(c, "life_ring", _f.Ring1);

            EquipResult unmet = c.PreviewEquip(_f.Body, vest);
            Assert.That(unmet.Failure, Is.EqualTo(EquipFailure.RequirementsNotMet));
            Assert.That(unmet.Unmet, Has.Count.EqualTo(1));
            Assert.That(c.PreviewEquip(_f.Ring1, vest).Failure, Is.EqualTo(EquipFailure.SlotDoesNotAccept));
            Assert.That(c.PreviewEquip(_f.Ring2, ring).Failure, Is.EqualTo(EquipFailure.AlreadyEquipped));
            Assert.That(c.GetItem(_f.Body), Is.Null);
        }

        // --- TryFindSlotOf ---

        [Test]
        public void TryFindSlotOf_FindsEquippedItemsOnly()
        {
            Character c = _f.Witch();
            Item ring = _f.Equipped(c, "life_ring", _f.Ring2);

            Assert.That(c.TryFindSlotOf(ring, out SlotRef slot), Is.True);
            Assert.That(slot, Is.EqualTo(_f.Ring2));
            Assert.That(c.TryFindSlotOf(_f.New("life_ring"), out _), Is.False);
            Assert.Throws<ArgumentNullException>(() => c.TryFindSlotOf(null!, out _));
        }

        // --- SwapSlots ---

        [Test]
        public void SwapSlots_SwapsTwoItems_AndBumpsTheVersion()
        {
            Character c = _f.Witch();
            Item a = _f.Equipped(c, "life_ring", _f.Ring1);
            Item b = _f.Equipped(c, "str_ring", _f.Ring2);
            int version = c.Version;

            EquipResult r = c.SwapSlots(_f.Ring1, _f.Ring2);

            Assert.That(r.Succeeded, Is.True);
            Assert.That(r.Displaced, Is.Empty);
            Assert.That(c.GetItem(_f.Ring1), Is.SameAs(b));
            Assert.That(c.GetItem(_f.Ring2), Is.SameAs(a));
            Assert.That(c.Version, Is.GreaterThan(version));
            Assert.That(c.Stats.Get("strength"), Is.EqualTo(30));
        }

        [Test]
        public void SwapSlots_IntoAnEmptySlot_Moves()
        {
            Character c = _f.Witch();
            Item a = _f.Equipped(c, "life_ring", _f.Ring1);

            Assert.That(c.SwapSlots(_f.Ring1, _f.Ring2).Succeeded, Is.True);
            Assert.That(c.GetItem(_f.Ring1), Is.Null);
            Assert.That(c.GetItem(_f.Ring2), Is.SameAs(a));
        }

        [Test]
        public void SwapSlots_TargetDoesNotAccept_IsRefused()
        {
            Character c = _f.Witch();
            Item great = _f.Equipped(c, "great_sword", _f.Main);
            int version = c.Version;

            Assert.That(c.SwapSlots(_f.Main, _f.Off).Failure, Is.EqualTo(EquipFailure.SlotDoesNotAccept));
            Assert.That(c.GetItem(_f.Main), Is.SameAs(great));
            Assert.That(c.GetItem(_f.Off), Is.Null);
            Assert.That(c.Version, Is.EqualTo(version));
        }

        [Test]
        public void SwapSlots_SourceDoesNotAcceptTheOtherItem_IsRefused()
        {
            var f = InventoryFixture.WithSpareWeaponSlot();
            Character c = f.Witch();
            SlotRef spare = f.Data.Containers.FindSlot("equipment", "spare");
            Item off = f.Equipped(c, "short_sword", f.Off);
            Item great = f.Equipped(c, "great_sword", spare);

            // The off hand's sword could go to the spare slot, but the two-hander can't come back to the off hand.
            Assert.That(c.SwapSlots(f.Off, spare).Failure, Is.EqualTo(EquipFailure.SlotDoesNotAccept));
            Assert.That(c.GetItem(f.Off), Is.SameAs(off));
            Assert.That(c.GetItem(spare), Is.SameAs(great));
        }

        [Test]
        public void SwapSlots_ATwoHanderLandingWhereItBlocksAFullSlot_IsBlocked()
        {
            var f = InventoryFixture.WithSpareWeaponSlot();
            Character c = f.Witch();
            SlotRef spare = f.Data.Containers.FindSlot("equipment", "spare");
            Item main = f.Equipped(c, "short_sword", f.Main);
            Item off = f.Equipped(c, "short_sword", f.Off);
            Item great = f.Equipped(c, "great_sword", spare);
            int version = c.Version;

            Assert.That(c.SwapSlots(spare, f.Main).Failure, Is.EqualTo(EquipFailure.Blocked));
            Assert.That(c.GetItem(f.Main), Is.SameAs(main));
            Assert.That(c.GetItem(f.Off), Is.SameAs(off));
            Assert.That(c.GetItem(spare), Is.SameAs(great));
            Assert.That(c.Version, Is.EqualTo(version));

            // With the off hand empty, the same swap works and the off hand shows as blocked.
            c.Unequip(f.Off);
            Assert.That(c.SwapSlots(spare, f.Main).Succeeded, Is.True);
            Assert.That(c.GetItem(f.Main), Is.SameAs(great));
            Assert.That(c.GetItem(spare), Is.SameAs(main));
            Assert.That(c.GetSlot(f.Off).BlockedBy, Is.EqualTo(f.Main));
        }

        /// <summary>needy_ring equipped in ring_1 while a str_ring helped, then the str_ring taken off: needy_ring is inactive.</summary>
        private Item InactiveNeedyRing(Character c)
        {
            _f.Equipped(c, "str_ring", _f.Ring2);
            Item needy = _f.Equipped(c, "needy_ring", _f.Ring1); // 30 strength with the str_ring
            c.Unequip(_f.Ring2);                                 // 20 strength now
            Assert.That(c.GetSlot(_f.Ring1).IsActive, Is.False, "setup: needy_ring should be inactive");
            return needy;
        }

        [Test]
        public void SwapSlots_AnInactiveItem_MayMoveToAnEmptySlot_AndStaysInactive()
        {
            Character c = _f.Witch();
            Item needy = InactiveNeedyRing(c);

            EquipResult r = c.SwapSlots(_f.Ring1, _f.Ring2);

            Assert.That(r.Succeeded, Is.True);
            Assert.That(c.GetItem(_f.Ring1), Is.Null);
            Assert.That(c.GetItem(_f.Ring2), Is.SameAs(needy));
            Assert.That(c.GetSlot(_f.Ring2).IsActive, Is.False);
        }

        [Test]
        public void SwapSlots_AnActiveItem_MaySwapWithAnInactiveOne()
        {
            Character c = _f.Witch();
            Item needy = InactiveNeedyRing(c);
            Item life = _f.Equipped(c, "life_ring", _f.Ring2);

            EquipResult r = c.SwapSlots(_f.Ring2, _f.Ring1);

            Assert.That(r.Succeeded, Is.True);
            Assert.That(c.GetItem(_f.Ring1), Is.SameAs(life));
            Assert.That(c.GetItem(_f.Ring2), Is.SameAs(needy));
            Assert.That(c.GetSlot(_f.Ring1).IsActive, Is.True);
            Assert.That(c.GetSlot(_f.Ring2).IsActive, Is.False);
            Assert.That(c.Stats.Get("life"), Is.EqualTo(55));
        }

        [Test]
        public void SwapSlots_AnActiveItemTheSwapWouldSwitchOff_IsRefused_AndChangesNothing()
        {
            var f = InventoryFixture.WithRingPouch();
            Character c = f.Witch();
            SlotRef pouch = f.Data.Containers.FindSlot("pouch", "pouch_1");
            Item str = f.Equipped(c, "str_ring", f.Ring1);  // 30 strength
            Item needy = f.Equipped(c, "needy_ring", pouch); // checked like a charm: active with 30 strength
            Assert.That(c.GetSlot(pouch).IsActive, Is.True, "setup: needy_ring should be active");
            int version = c.Version;

            // The str_ring would land in the pouch (no character stats), leaving needy_ring in ring_1 with 20 strength.
            EquipResult r = c.SwapSlots(pouch, f.Ring1);

            Assert.That(r.Failure, Is.EqualTo(EquipFailure.RequirementsNotMet));
            Assert.That(r.Unmet, Has.Count.EqualTo(1));
            Assert.That(r.Unmet[0].Kind, Is.EqualTo(RequirementKind.Strength));
            Assert.That(r.Unmet[0].Required, Is.EqualTo(30));
            Assert.That(r.Unmet[0].Actual, Is.EqualTo(20));
            Assert.That(c.GetItem(f.Ring1), Is.SameAs(str));
            Assert.That(c.GetItem(pouch), Is.SameAs(needy));
            Assert.That(c.GetSlot(pouch).IsActive, Is.True);
            Assert.That(c.Version, Is.EqualTo(version));
        }

        [Test]
        public void SwapSlots_KeepsNoticingCraftsOnTheMovedItems()
        {
            Character c = _f.Witch();
            Item ring = _f.Equipped(c, "life_ring", _f.Ring1);
            Assert.That(c.SwapSlots(_f.Ring1, _f.Ring2).Succeeded, Is.True);
            int version = c.Version;

            ring.AddMod(new RolledMod(_f.Data.Mods.GetIndex("flat_life"), 0, new RolledValue(12)));

            Assert.That(c.Version, Is.GreaterThan(version), "the swapped slot's seen revision moved with the item");
            Assert.That(c.Stats.Get("life"), Is.EqualTo(50 + 5 + 12));
        }

        [Test]
        public void SwapSlots_BadArguments_Throw()
        {
            Character c = _f.Witch();
            _f.Equipped(c, "life_ring", _f.Ring1);

            Assert.Throws<ArgumentException>(() => c.SwapSlots(_f.Ring1, _f.Ring1));
            Assert.Throws<ArgumentException>(() => c.SwapSlots(_f.Ring2, _f.Ring1), "empty source");
            Assert.Throws<ArgumentOutOfRangeException>(() => c.SwapSlots(_f.Ring1, new SlotRef(9, 0)));
        }
    }
}
