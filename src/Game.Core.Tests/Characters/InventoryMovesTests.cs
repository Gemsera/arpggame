using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Characters
{
    /// <summary>InventoryMoves: backpack and slot moves, displaced items, refusals that change nothing.</summary>
    public class InventoryMovesTests
    {
        private InventoryFixture _f = null!;

        [SetUp]
        public void SetUp() => _f = new InventoryFixture();

        private static void AssertUnchanged(Character c, Dictionary<Item, string> before)
            => Assert.That(InventoryFixture.Places(c), Is.EquivalentTo(before));

        private static (int X, int Y) Pos(Character c, Item item)
        {
            Assert.That(c.Inventory.TryGetPosition(item, out int x, out int y), Is.True, "item should be in the backpack");
            return (x, y);
        }

        // --- backpack to backpack ---

        [Test]
        public void GridToGrid_MovesTheItem()
        {
            Character c = _f.Witch();
            Item ring = _f.InBackpack(c, "life_ring", 0, 0);

            MoveResult r = InventoryMoves.Move(c, ring, MoveTarget.Grid(5, 3));

            Assert.That(r.Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(Pos(c, ring), Is.EqualTo((5, 3)));
            Assert.That(c.Inventory.Count, Is.EqualTo(1));
        }

        [Test]
        public void GridToGrid_SameSpot_IsNoChange()
        {
            Character c = _f.Witch();
            Item ring = _f.InBackpack(c, "life_ring", 2, 2);
            int version = c.Inventory.Version;

            Assert.That(InventoryMoves.Move(c, ring, MoveTarget.Grid(2, 2)).Outcome, Is.EqualTo(MoveOutcome.NoChange));
            Assert.That(c.Inventory.Version, Is.EqualTo(version));
        }

        [Test]
        public void GridToGrid_OverlappingItsOwnCells_Moves()
        {
            Character c = _f.Witch();
            Item vest = _f.InBackpack(c, "plain_vest", 0, 0); // 2x3

            Assert.That(InventoryMoves.Move(c, vest, MoveTarget.Grid(1, 1)).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(Pos(c, vest), Is.EqualTo((1, 1)));
        }

        [Test]
        public void GridToGrid_OntoAnotherItem_IsCellsOccupied_AndChangesNothing()
        {
            Character c = _f.Witch();
            Item vest = _f.InBackpack(c, "plain_vest", 0, 0);
            _f.InBackpack(c, "life_ring", 5, 1);
            var before = InventoryFixture.Places(c);

            Assert.That(InventoryMoves.Move(c, vest, MoveTarget.Grid(4, 0)).Outcome, Is.EqualTo(MoveOutcome.CellsOccupied));
            AssertUnchanged(c, before);
        }

        [Test]
        public void GridToGrid_StickingOutOfTheGrid_IsBadTarget()
        {
            Character c = _f.Witch();
            Item vest = _f.InBackpack(c, "plain_vest", 0, 0); // 2x3 in a 12x5 grid
            var before = InventoryFixture.Places(c);

            Assert.That(InventoryMoves.Move(c, vest, MoveTarget.Grid(11, 0)).Outcome, Is.EqualTo(MoveOutcome.BadTarget));
            Assert.That(InventoryMoves.Move(c, vest, MoveTarget.Grid(0, 3)).Outcome, Is.EqualTo(MoveOutcome.BadTarget));
            Assert.That(InventoryMoves.Move(c, vest, MoveTarget.Grid(-1, 0)).Outcome, Is.EqualTo(MoveOutcome.BadTarget));
            AssertUnchanged(c, before);
        }

        // --- backpack to slot ---

        [Test]
        public void GridToSlot_EquipsTheItem_AndFreesItsCells()
        {
            Character c = _f.Witch();
            Item ring = _f.InBackpack(c, "life_ring", 3, 1);

            MoveResult r = InventoryMoves.Move(c, ring, MoveTarget.InSlot(_f.Ring1));

            Assert.That(r.Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(c.GetItem(_f.Ring1), Is.SameAs(ring));
            Assert.That(c.Inventory.Contains(ring), Is.False);
            Assert.That(c.Stats.Get("life"), Is.EqualTo(55));
        }

        [Test]
        public void GridToSlot_WrongClass_IsSlotDoesNotAccept_AndChangesNothing()
        {
            Character c = _f.Witch();
            Item ring = _f.InBackpack(c, "life_ring", 0, 0);
            var before = InventoryFixture.Places(c);

            Assert.That(InventoryMoves.Move(c, ring, MoveTarget.InSlot(_f.Body)).Outcome, Is.EqualTo(MoveOutcome.SlotDoesNotAccept));
            AssertUnchanged(c, before);
        }

        [Test]
        public void GridToSlot_UnmetRequirements_IsRefusedWithTheUnmetList_AndChangesNothing()
        {
            Character c = _f.Witch();
            Item vest = _f.InBackpack(c, "str_vest", 0, 0);
            var before = InventoryFixture.Places(c);

            MoveResult r = InventoryMoves.Move(c, vest, MoveTarget.InSlot(_f.Body));

            Assert.That(r.Outcome, Is.EqualTo(MoveOutcome.RequirementsNotMet));
            Assert.That(r.Unmet, Has.Count.EqualTo(1));
            Assert.That(r.Unmet[0].Kind, Is.EqualTo(RequirementKind.Strength));
            Assert.That(r.Unmet[0].Required, Is.EqualTo(30));
            Assert.That(r.Unmet[0].Actual, Is.EqualTo(20));
            AssertUnchanged(c, before);
        }

        [Test]
        public void GridToSlot_TheReplacedItem_GoesIntoTheFreedCells()
        {
            Character c = _f.Witch();
            Item old = _f.Equipped(c, "plain_vest", _f.Body);
            _f.InBackpack(c, "life_ring", 0, 0);
            Item vest = _f.InBackpack(c, "level_vest", 6, 1);
            c.SetLevel(10);

            Assert.That(InventoryMoves.Move(c, vest, MoveTarget.InSlot(_f.Body)).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(c.GetItem(_f.Body), Is.SameAs(vest));
            Assert.That(Pos(c, old), Is.EqualTo((6, 1)), "same size, so it takes the freed cells, not the first free spot");
        }

        [Test]
        public void GridToSlot_AReplacedItemTooBigForTheFreedCells_GoesToTheFirstFreeSpot()
        {
            Character c = _f.Witch();
            Item great = _f.Equipped(c, "great_sword", _f.Main);  // 2x4
            Item sword = _f.InBackpack(c, "short_sword", 11, 0);  // 1x3 at the right edge

            Assert.That(InventoryMoves.Move(c, sword, MoveTarget.InSlot(_f.Main)).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(c.GetItem(_f.Main), Is.SameAs(sword));
            Assert.That(Pos(c, great), Is.EqualTo((0, 0)));
        }

        [Test]
        public void GridToSlot_TwoHander_PushesOutBothHands_IntoTheBackpack()
        {
            Character c = _f.Witch();
            Item main = _f.Equipped(c, "short_sword", _f.Main);
            Item off = _f.Equipped(c, "short_sword", _f.Off);
            Item great = _f.InBackpack(c, "great_sword", 4, 0);

            Assert.That(InventoryMoves.Move(c, great, MoveTarget.InSlot(_f.Main)).Outcome, Is.EqualTo(MoveOutcome.Moved));

            Assert.That(c.GetItem(_f.Main), Is.SameAs(great));
            Assert.That(c.GetItem(_f.Off), Is.Null);
            Assert.That(c.GetSlot(_f.Off).BlockedBy, Is.EqualTo(_f.Main));
            Assert.That(Pos(c, main), Is.EqualTo((4, 0)), "the slot's own item first, into the freed cells");
            Assert.That(c.Inventory.Contains(off), Is.True);
            Assert.That(c.Inventory.Count, Is.EqualTo(2));
        }

        [Test]
        public void GridToSlot_NoRoomForThePushedOutItem_IsNoRoom_AndChangesNothing()
        {
            Character c = _f.Witch();
            _f.Equipped(c, "great_sword", _f.Main);           // 2x4 must come out
            Item sword = _f.InBackpack(c, "short_sword", 0, 0); // frees only 1x3
            _f.FillWithRings(c);
            var before = InventoryFixture.Places(c);

            Assert.That(InventoryMoves.Move(c, sword, MoveTarget.InSlot(_f.Main)).Outcome, Is.EqualTo(MoveOutcome.NoRoom));
            AssertUnchanged(c, before);
        }

        [Test]
        public void GridToSlot_ACharm_GoesIntoTheCharmContainer()
        {
            Character c = _f.Witch();
            Item charm = _f.InBackpack(c, "life_charm", 0, 0);

            Assert.That(InventoryMoves.Move(c, charm, MoveTarget.InSlot(_f.Charm1)).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(c.GetItem(_f.Charm1), Is.SameAs(charm));
            Assert.That(c.Stats.Get("life"), Is.EqualTo(50), "charms give no character stats");
        }

        // --- slot to backpack ---

        [Test]
        public void SlotToGrid_Unequips_IntoTheCell()
        {
            Character c = _f.Witch();
            Item ring = _f.Equipped(c, "life_ring", _f.Ring1);

            Assert.That(InventoryMoves.Move(c, ring, MoveTarget.Grid(7, 4)).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(c.GetItem(_f.Ring1), Is.Null);
            Assert.That(Pos(c, ring), Is.EqualTo((7, 4)));
            Assert.That(c.Stats.Get("life"), Is.EqualTo(50));
        }

        [Test]
        public void SlotToGrid_OccupiedCells_IsCellsOccupied_AndChangesNothing()
        {
            Character c = _f.Witch();
            Item vest = _f.Equipped(c, "plain_vest", _f.Body);
            _f.InBackpack(c, "life_ring", 1, 2);
            var before = InventoryFixture.Places(c);

            Assert.That(InventoryMoves.Move(c, vest, MoveTarget.Grid(0, 0)).Outcome, Is.EqualTo(MoveOutcome.CellsOccupied));
            Assert.That(InventoryMoves.Move(c, vest, MoveTarget.Grid(11, 0)).Outcome, Is.EqualTo(MoveOutcome.BadTarget));
            AssertUnchanged(c, before);
        }

        /// <summary>needy_ring equipped while a str_ring helped, then the str_ring taken off: needy_ring is inactive.</summary>
        private Item InactiveNeedyRing(Character c)
        {
            Item str = _f.Equipped(c, "str_ring", _f.Ring2);
            Item needy = _f.Equipped(c, "needy_ring", _f.Ring1);
            Assert.That(InventoryMoves.Move(c, str, MoveTarget.Grid(11, 4)).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(c.GetSlot(_f.Ring1).IsActive, Is.False, "setup: needy_ring should be inactive");
            return needy;
        }

        [Test]
        public void SlotToGrid_AnInactiveItem_CanBeTakenOff()
        {
            Character c = _f.Witch();
            Item needy = InactiveNeedyRing(c);

            Assert.That(InventoryMoves.Move(c, needy, MoveTarget.Grid(0, 0)).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(c.GetItem(_f.Ring1), Is.Null);
            Assert.That(Pos(c, needy), Is.EqualTo((0, 0)));
        }

        [Test]
        public void Auto_AnInactiveItem_CanBeTakenOff()
        {
            Character c = _f.Witch();
            Item needy = InactiveNeedyRing(c); // the str_ring sits at (11, 4)

            Assert.That(InventoryMoves.Move(c, needy, MoveTarget.Auto).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(c.GetItem(_f.Ring1), Is.Null);
            Assert.That(Pos(c, needy), Is.EqualTo((0, 0)));
        }

        [Test]
        public void SlotToSlot_AnInactiveItem_MayMove_AndStaysInactive()
        {
            Character c = _f.Witch();
            Item needy = InactiveNeedyRing(c);

            Assert.That(InventoryMoves.Move(c, needy, MoveTarget.InSlot(_f.Ring2)).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(c.GetItem(_f.Ring2), Is.SameAs(needy));
            Assert.That(c.GetSlot(_f.Ring2).IsActive, Is.False);
        }

        // --- slot to slot ---

        [Test]
        public void SlotToSlot_SwapsTwoRings()
        {
            Character c = _f.Witch();
            Item a = _f.Equipped(c, "life_ring", _f.Ring1);
            Item b = _f.Equipped(c, "str_ring", _f.Ring2);

            Assert.That(InventoryMoves.Move(c, a, MoveTarget.InSlot(_f.Ring2)).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(c.GetItem(_f.Ring1), Is.SameAs(b));
            Assert.That(c.GetItem(_f.Ring2), Is.SameAs(a));
        }

        [Test]
        public void SlotToSlot_IntoAnEmptySlot_Moves()
        {
            Character c = _f.Witch();
            Item a = _f.Equipped(c, "life_ring", _f.Ring1);

            Assert.That(InventoryMoves.Move(c, a, MoveTarget.InSlot(_f.Ring2)).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(c.GetItem(_f.Ring1), Is.Null);
            Assert.That(c.GetItem(_f.Ring2), Is.SameAs(a));
        }

        [Test]
        public void SlotToSlot_SameSlot_IsNoChange()
        {
            Character c = _f.Witch();
            Item a = _f.Equipped(c, "life_ring", _f.Ring1);
            int version = c.Version;

            Assert.That(InventoryMoves.Move(c, a, MoveTarget.InSlot(_f.Ring1)).Outcome, Is.EqualTo(MoveOutcome.NoChange));
            Assert.That(c.Version, Is.EqualTo(version));
        }

        [Test]
        public void SlotToSlot_WrongClass_IsSlotDoesNotAccept()
        {
            Character c = _f.Witch();
            Item a = _f.Equipped(c, "life_ring", _f.Ring1);
            var before = InventoryFixture.Places(c);

            Assert.That(InventoryMoves.Move(c, a, MoveTarget.InSlot(_f.Body)).Outcome, Is.EqualTo(MoveOutcome.SlotDoesNotAccept));
            AssertUnchanged(c, before);
        }

        [Test]
        public void SlotToSlot_OneHandersSwapHands()
        {
            Character c = _f.Witch();
            Item main = _f.Equipped(c, "short_sword", _f.Main);
            Item off = _f.Equipped(c, "short_sword", _f.Off);

            Assert.That(InventoryMoves.Move(c, main, MoveTarget.InSlot(_f.Off)).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(c.GetItem(_f.Main), Is.SameAs(off));
            Assert.That(c.GetItem(_f.Off), Is.SameAs(main));
        }

        [Test]
        public void SlotToSlot_MainOffSwap_WithATwoHander_IsRefused_AndNeverDuplicates()
        {
            Character c = _f.Witch();
            Item great = _f.Equipped(c, "great_sword", _f.Main);
            var before = InventoryFixture.Places(c);

            MoveOutcome outcome = InventoryMoves.Move(c, great, MoveTarget.InSlot(_f.Off)).Outcome;

            Assert.That(outcome, Is.EqualTo(MoveOutcome.SlotDoesNotAccept).Or.EqualTo(MoveOutcome.NoChange));
            AssertUnchanged(c, before);
            int copies = 0;
            foreach (SlotStatus s in c.Slots)
            {
                if (ReferenceEquals(s.Item, great))
                    copies++;
            }
            Assert.That(copies, Is.EqualTo(1));
        }

        // --- auto (ctrl+click) ---

        [Test]
        public void Auto_FromTheBackpack_FillsEmptySlotsFirst_ThenReplacesTheFirst()
        {
            Character c = _f.Witch();
            Item a = _f.InBackpack(c, "life_ring", 0, 0);
            Item b = _f.InBackpack(c, "life_ring", 1, 0);
            Item d = _f.InBackpack(c, "life_ring", 2, 0);

            Assert.That(InventoryMoves.Move(c, a, MoveTarget.Auto).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(InventoryMoves.Move(c, b, MoveTarget.Auto).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(c.GetItem(_f.Ring1), Is.SameAs(a));
            Assert.That(c.GetItem(_f.Ring2), Is.SameAs(b));

            Assert.That(InventoryMoves.Move(c, d, MoveTarget.Auto).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(c.GetItem(_f.Ring1), Is.SameAs(d));
            Assert.That(Pos(c, a), Is.EqualTo((2, 0)));
        }

        [Test]
        public void Auto_FromTheBackpack_SkipsABlockedSlot_AndReplacesTheTwoHander()
        {
            Character c = _f.Witch();
            Item great = _f.Equipped(c, "great_sword", _f.Main);
            Item sword = _f.InBackpack(c, "short_sword", 0, 0);

            Assert.That(InventoryMoves.Move(c, sword, MoveTarget.Auto).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(c.GetItem(_f.Main), Is.SameAs(sword), "the off hand is blocked, so the main hand is replaced");
            Assert.That(c.GetItem(_f.Off), Is.Null);
            Assert.That(c.Inventory.Contains(great), Is.True);
        }

        [Test]
        public void Auto_FromASlot_GoesToTheFirstFreeSpot()
        {
            Character c = _f.Witch();
            _f.InBackpack(c, "life_ring", 0, 0);
            Item ring = _f.Equipped(c, "str_ring", _f.Ring1);

            Assert.That(InventoryMoves.Move(c, ring, MoveTarget.Auto).Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(Pos(c, ring), Is.EqualTo((0, 1)));
            Assert.That(c.GetItem(_f.Ring1), Is.Null);
        }

        [Test]
        public void Auto_FromASlot_FullBackpack_IsNoRoom_AndChangesNothing()
        {
            Character c = _f.Witch();
            Item ring = _f.Equipped(c, "str_ring", _f.Ring1);
            _f.FillWithRings(c);
            var before = InventoryFixture.Places(c);

            Assert.That(InventoryMoves.Move(c, ring, MoveTarget.Auto).Outcome, Is.EqualTo(MoveOutcome.NoRoom));
            AssertUnchanged(c, before);
        }

        // --- not held ---

        [Test]
        public void AnItemTheCharacterDoesNotHold_IsNotFound()
        {
            Character c = _f.Witch();
            Character other = _f.Witch();
            Item theirs = _f.InBackpack(other, "life_ring", 0, 0);
            Item loose = _f.New("life_ring");

            Assert.That(InventoryMoves.Move(c, theirs, MoveTarget.Grid(0, 0)).Outcome, Is.EqualTo(MoveOutcome.NotFound));
            Assert.That(InventoryMoves.Move(c, loose, MoveTarget.InSlot(_f.Ring1)).Outcome, Is.EqualTo(MoveOutcome.NotFound));
            Assert.That(c.Inventory.Count, Is.EqualTo(0));
            Assert.That(other.Inventory.Contains(theirs), Is.True);
        }
    }
}
