using System;
using System.Linq;
using Game.Core.Characters;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Characters
{
    /// <summary>InventoryState and InventoryDelta: what the server sends an owner after each change.</summary>
    public class InventoryDeltaTests
    {
        private InventoryFixture _f = null!;
        private ItemHandleTable _handles = null!;

        [SetUp]
        public void SetUp()
        {
            _f = new InventoryFixture();
            _handles = new ItemHandleTable();
        }

        private InventoryState Capture(Character c) => InventoryState.Capture(c, _handles);

        private uint H(Item item)
        {
            Assert.That(_handles.TryGetHandle(item, out uint h), Is.True, "item should have a handle");
            return h;
        }

        [Test]
        public void Capture_ListsSlotsThenBackpack_AndAssignsHandles()
        {
            Character c = _f.Witch();
            Item pack = _f.InBackpack(c, "life_ring", 3, 2);
            Item ring = _f.Equipped(c, "life_ring", _f.Ring1);

            InventoryState s = Capture(c);

            Assert.That(s.Count, Is.EqualTo(2));
            Assert.That(s.Entries[0].Item, Is.SameAs(ring));
            Assert.That(s.Entries[0].Location, Is.EqualTo(ItemLocation.InSlot(_f.Ring1)));
            Assert.That(s.Entries[0].IsInactive, Is.False);
            Assert.That(s.Entries[1].Item, Is.SameAs(pack));
            Assert.That(s.Entries[1].Location, Is.EqualTo(ItemLocation.Grid(3, 2)));
            Assert.That(_handles.Count, Is.EqualTo(2));
            Assert.That(s.TryGet(H(pack), out InventoryEntry e), Is.True);
            Assert.That(e.Item, Is.SameAs(pack));
        }

        [Test]
        public void FromEmpty_SendsEveryItem_AsDataAndPlacement()
        {
            Character c = _f.Witch();
            _f.InBackpack(c, "life_ring", 0, 0);
            _f.Equipped(c, "short_sword", _f.Main);

            InventoryDelta d = InventoryDelta.Compute(InventoryState.Empty, Capture(c));

            Assert.That(d.Gone, Is.Empty);
            Assert.That(d.Data, Has.Count.EqualTo(2));
            Assert.That(d.Placed, Has.Count.EqualTo(2));
        }

        [Test]
        public void NoChange_IsEmpty()
        {
            Character c = _f.Witch();
            _f.InBackpack(c, "life_ring", 0, 0);
            InventoryState first = Capture(c);

            Assert.That(InventoryDelta.Compute(first, Capture(c)).IsEmpty, Is.True);
        }

        [Test]
        public void AMove_IsOnlyAPlacement_WithTheSameHandle()
        {
            Character c = _f.Witch();
            Item ring = _f.InBackpack(c, "life_ring", 0, 0);
            InventoryState before = Capture(c);
            uint handle = H(ring);

            InventoryMoves.Move(c, ring, MoveTarget.InSlot(_f.Ring2));
            InventoryDelta d = InventoryDelta.Compute(before, Capture(c));

            Assert.That(d.Gone, Is.Empty);
            Assert.That(d.Data, Is.Empty);
            Assert.That(d.Placed, Has.Count.EqualTo(1));
            Assert.That(d.Placed[0].Handle, Is.EqualTo(handle));
            Assert.That(d.Placed[0].Location, Is.EqualTo(ItemLocation.InSlot(_f.Ring2)));
        }

        [Test]
        public void AnotherItemTurningInactive_IsAPlacementForIt()
        {
            Character c = _f.Witch();
            Item str = _f.Equipped(c, "str_ring", _f.Ring2);
            Item needy = _f.Equipped(c, "needy_ring", _f.Ring1);
            InventoryState before = Capture(c);

            InventoryMoves.Move(c, str, MoveTarget.Grid(0, 0)); // needy_ring loses its strength
            InventoryDelta d = InventoryDelta.Compute(before, Capture(c));

            Assert.That(d.Placed.Select(e => e.Item), Is.EquivalentTo(new[] { str, needy }));
            InventoryEntry needyEntry = d.Placed.Single(e => ReferenceEquals(e.Item, needy));
            Assert.That(needyEntry.IsInactive, Is.True);
            Assert.That(needyEntry.Location, Is.EqualTo(ItemLocation.InSlot(_f.Ring1)), "it didn't move");
        }

        [Test]
        public void Crafting_Identifying_AndChangingTheModCap_AreDataChanges()
        {
            Character c = _f.Witch();
            Item ring = _f.InBackpack(c, "life_ring", 0, 0);
            int flatLife = _f.Data.Mods.GetIndex("flat_life");

            InventoryState s0 = Capture(c);
            ring.AddMod(new RolledMod(flatLife, 0, new RolledValue(12)));
            InventoryState s1 = Capture(c);
            ring.MarkUnidentified();
            InventoryState s2 = Capture(c);
            ring.Identify();
            ring.SetModCap(3);
            InventoryState s3 = Capture(c);

            foreach ((InventoryState a, InventoryState b, string what) in new[] { (s0, s1, "craft"), (s1, s2, "unidentify"), (s2, s3, "identify + cap") })
            {
                InventoryDelta d = InventoryDelta.Compute(a, b);
                Assert.That(d.Data, Has.Count.EqualTo(1), what);
                Assert.That(d.Placed, Is.Empty, what);
                Assert.That(d.Gone, Is.Empty, what);
            }
        }

        [Test]
        public void AnItemThatLeaves_IsGone()
        {
            Character c = _f.Witch();
            Item ring = _f.InBackpack(c, "life_ring", 0, 0);
            _f.InBackpack(c, "life_ring", 1, 0);
            InventoryState before = Capture(c);
            uint handle = H(ring);

            c.Inventory.Remove(ring);
            InventoryDelta d = InventoryDelta.Compute(before, Capture(c));

            Assert.That(d.Gone, Is.EqualTo(new[] { handle }));
            Assert.That(d.Data, Is.Empty);
            Assert.That(d.Placed, Is.Empty);
        }

        [Test]
        public void ANewItem_IsInDataAndPlaced()
        {
            Character c = _f.Witch();
            InventoryState before = Capture(c);
            Item ring = _f.InBackpack(c, "life_ring", 4, 4); // picked up

            InventoryDelta d = InventoryDelta.Compute(before, Capture(c));

            Assert.That(d.Data.Single().Item, Is.SameAs(ring));
            Assert.That(d.Placed.Single().Location, Is.EqualTo(ItemLocation.Grid(4, 4)));
        }

        [Test]
        public void NullStates_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => InventoryDelta.Compute(null!, InventoryState.Empty));
            Assert.Throws<ArgumentNullException>(() => InventoryDelta.Compute(InventoryState.Empty, null!));
            Assert.Throws<ArgumentNullException>(() => InventoryState.Capture(null!, _handles));
        }
    }
}
