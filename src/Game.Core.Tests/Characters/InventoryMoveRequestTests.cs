using Game.Core.Characters;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Characters
{
    /// <summary>InventoryMoveRequest: the server's checks on a client's move request, before any move runs.</summary>
    public class InventoryMoveRequestTests
    {
        private const byte Grid = (byte)MoveTargetKind.Grid;
        private const byte Slot = (byte)MoveTargetKind.Slot;
        private const byte Auto = (byte)MoveTargetKind.Auto;

        private InventoryFixture _f = null!;
        private ItemHandleTable _handles = null!;
        private Character _me = null!;
        private Item _mine = null!;
        private uint _mineHandle;

        [SetUp]
        public void SetUp()
        {
            _f = new InventoryFixture();
            _handles = new ItemHandleTable();
            _me = _f.Witch();
            _mine = _f.InBackpack(_me, "life_ring", 0, 0);
            _mineHandle = _handles.GetOrAssign(_mine);
        }

        private MoveOutcome Refusal(bool alive, uint handle, byte kind, int x = 0, int y = 0, string? container = null, string? slot = null)
        {
            bool ok = InventoryMoveRequest.TryResolve(_handles, _me, alive, handle, kind, x, y, container!, slot!,
                                                      out Item item, out _, out MoveOutcome failure);
            Assert.That(ok, Is.False, "the request should be refused");
            Assert.That(item, Is.Null);
            return failure;
        }

        [Test]
        public void ADeadPlayer_IsRefused()
        {
            Assert.That(Refusal(false, _mineHandle, Grid, 3, 3), Is.EqualTo(MoveOutcome.Dead));
        }

        [Test]
        public void AnUnknownHandle_IsNotFound()
        {
            Assert.That(Refusal(true, 0, Grid), Is.EqualTo(MoveOutcome.NotFound));
            Assert.That(Refusal(true, 999, Grid), Is.EqualTo(MoveOutcome.NotFound));
        }

        [Test]
        public void AnotherPlayersItem_IsNotFound()
        {
            Character other = _f.Witch();
            Item theirs = _f.InBackpack(other, "life_ring", 0, 0);
            Item theirsEquipped = _f.Equipped(other, "str_ring", _f.Ring1);

            Assert.That(Refusal(true, _handles.GetOrAssign(theirs), Grid, 5, 0), Is.EqualTo(MoveOutcome.NotFound));
            Assert.That(Refusal(true, _handles.GetOrAssign(theirsEquipped), Auto), Is.EqualTo(MoveOutcome.NotFound));
        }

        [Test]
        public void AGroundItemsHandle_IsNotFound()
        {
            Item onTheGround = _f.New("life_ring"); // held by no character

            Assert.That(Refusal(true, _handles.GetOrAssign(onTheGround), Slot, container: "equipment", slot: "ring_1"),
                        Is.EqualTo(MoveOutcome.NotFound));
        }

        [Test]
        public void AReleasedHandle_IsNotFound()
        {
            _handles.Release(_mine);
            Assert.That(Refusal(true, _mineHandle, Grid, 1, 1), Is.EqualTo(MoveOutcome.NotFound));
        }

        [Test]
        public void ACellOutsideTheGrid_IsBadTarget()
        {
            Assert.That(Refusal(true, _mineHandle, Grid, 12, 0), Is.EqualTo(MoveOutcome.BadTarget));
            Assert.That(Refusal(true, _mineHandle, Grid, 0, 5), Is.EqualTo(MoveOutcome.BadTarget));
            Assert.That(Refusal(true, _mineHandle, Grid, -1, 0), Is.EqualTo(MoveOutcome.BadTarget));
            Assert.That(Refusal(true, _mineHandle, Grid, 0, int.MinValue), Is.EqualTo(MoveOutcome.BadTarget));
        }

        [Test]
        public void AnUnknownSlotOrContainer_IsBadTarget()
        {
            Assert.That(Refusal(true, _mineHandle, Slot, container: "equipment", slot: "belt"), Is.EqualTo(MoveOutcome.BadTarget));
            Assert.That(Refusal(true, _mineHandle, Slot, container: "stash", slot: "ring_1"), Is.EqualTo(MoveOutcome.BadTarget));
            Assert.That(Refusal(true, _mineHandle, Slot, container: null, slot: null), Is.EqualTo(MoveOutcome.BadTarget));
        }

        [Test]
        public void AnUnknownTargetKind_IsBadTarget()
        {
            Assert.That(Refusal(true, _mineHandle, 0), Is.EqualTo(MoveOutcome.BadTarget));
            Assert.That(Refusal(true, _mineHandle, 4), Is.EqualTo(MoveOutcome.BadTarget));
            Assert.That(Refusal(true, _mineHandle, 255), Is.EqualTo(MoveOutcome.BadTarget));
        }

        [Test]
        public void GoodRequests_ResolveToTheItemAndTarget()
        {
            Item equipped = _f.Equipped(_me, "str_ring", _f.Ring2);
            uint equippedHandle = _handles.GetOrAssign(equipped);

            Assert.That(InventoryMoveRequest.TryResolve(_handles, _me, true, _mineHandle, Grid, 11, 4, null!, null!,
                                                        out Item a, out MoveTarget ta, out _), Is.True);
            Assert.That(a, Is.SameAs(_mine));
            Assert.That(ta, Is.EqualTo(MoveTarget.Grid(11, 4)));

            Assert.That(InventoryMoveRequest.TryResolve(_handles, _me, true, _mineHandle, Slot, 0, 0, "equipment", "ring_1",
                                                        out Item b, out MoveTarget tb, out _), Is.True);
            Assert.That(b, Is.SameAs(_mine));
            Assert.That(tb, Is.EqualTo(MoveTarget.InSlot(_f.Ring1)));

            Assert.That(InventoryMoveRequest.TryResolve(_handles, _me, true, equippedHandle, Auto, 0, 0, null!, null!,
                                                        out Item d, out MoveTarget td, out _), Is.True);
            Assert.That(d, Is.SameAs(equipped));
            Assert.That(td, Is.EqualTo(MoveTarget.Auto));
        }
    }
}
