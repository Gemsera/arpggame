using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Items;
using Game.Core.Net;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    /// <summary>InventoryCursor: picking up, sending, and every way a pending move settles.</summary>
    public class InventoryCursorTests
    {
        private InventoryMirror _mirror;
        private InventoryCursor _cursor;

        private static readonly CursorLocation Start = CursorLocation.Grid(0, 0);

        [SetUp]
        public void SetUp()
        {
            _mirror = new InventoryMirror();
            _cursor = new InventoryCursor();
            Add(7, Start);
        }

        // The mirror can't build items without game data; that only leaves Entry.Item null, which the cursor ignores.
        private void Add(uint handle, CursorLocation at)
        {
            _mirror.Apply(InventoryMessage.ItemData(handle, new ItemSnapshot("ring", 1, 0, true, ItemRarity.Normal,
                                                                            new List<ModSnapshot>())), null);
            Place(handle, at);
        }

        private void Place(uint handle, CursorLocation at)
        {
            InventoryMessage m = at.Kind == ItemLocationKind.Grid
                ? InventoryMessage.PlacedInGrid(handle, at.X, at.Y)
                : InventoryMessage.PlacedInSlot(handle, at.ContainerId, at.SlotId, false);
            _mirror.Apply(m, null);
        }

        private CursorRequest PickAndSendToRing(double now = 0)
        {
            Assert.That(_cursor.Pick(7, Start, _mirror.ResetCount), Is.True);
            return _cursor.Send(MoveTargetKind.Slot, -1, -1, "equipment", "ring_1", now);
        }

        private static InventoryMessage Result(CursorRequest r, MoveOutcome outcome, params UnmetRequirement[] unmet)
            => InventoryMessage.MoveResult(r.Sequence, r.Handle, outcome, unmet);

        // --- holding ---

        [Test]
        public void Pick_HoldsTheItem_AndCancelPutsItBack()
        {
            Assert.That(_cursor.Pick(7, Start, 0), Is.True);
            Assert.That((_cursor.State, _cursor.Handle, _cursor.From), Is.EqualTo((CursorState.Holding, 7u, Start)));
            Assert.That(_cursor.Pick(8, Start, 0), Is.False, "one item at a time");

            Assert.That(_cursor.Cancel(), Is.True);
            Assert.That(_cursor.IsEmpty, Is.True);
            Assert.That(_cursor.Cancel(), Is.False);
        }

        [Test]
        public void Send_GivesARequest_WithANewSequence()
        {
            CursorRequest first = PickAndSendToRing();
            Assert.That(_cursor.State, Is.EqualTo(CursorState.Pending));
            Assert.That((first.Handle, first.TargetKind, first.ContainerId, first.SlotId),
                        Is.EqualTo((7u, MoveTargetKind.Slot, "equipment", "ring_1")));

            _cursor.OnMoveResult(Result(first, MoveOutcome.NoChange));
            CursorRequest second = PickAndSendToRing();
            Assert.That(second.Sequence, Is.Not.EqualTo(first.Sequence));
        }

        [Test]
        public void APendingMove_CannotBeCancelled()
        {
            PickAndSendToRing();
            Assert.That(_cursor.Cancel(), Is.False);
            Assert.That(_cursor.State, Is.EqualTo(CursorState.Pending));
        }

        // --- closing the panel (the system calls Cancel, which only affects Holding) ---

        [Test]
        public void ClosingThePanel_WhileHolding_PutsTheItemBack()
        {
            _cursor.Pick(7, Start, 0);
            _cursor.Cancel(); // what InventoryPanelSystem.Close does
            Assert.That(_cursor.IsEmpty, Is.True);
        }

        [Test]
        public void ClosingThePanel_WhilePending_KeepsSettling()
        {
            CursorRequest r = PickAndSendToRing();
            _cursor.Cancel(); // panel closed

            Assert.That(_cursor.State, Is.EqualTo(CursorState.Pending));
            _cursor.OnMoveResult(Result(r, MoveOutcome.Moved));
            Place(7, CursorLocation.Slot("equipment", "ring_1"));
            Assert.That(_cursor.Update(_mirror, 0.1), Is.EqualTo(CursorUpdate.Settled));
            Assert.That(_cursor.IsEmpty, Is.True);
        }

        // --- settling ---

        [Test]
        public void Moved_ThenPlacement_Settles()
        {
            CursorRequest r = PickAndSendToRing();

            Assert.That(_cursor.OnMoveResult(Result(r, MoveOutcome.Moved)), Is.Null);
            Assert.That(_cursor.Update(_mirror, 0.1), Is.EqualTo(CursorUpdate.None), "the placement hasn't arrived");
            Assert.That(_cursor.State, Is.EqualTo(CursorState.Pending));

            Place(7, CursorLocation.Slot("equipment", "ring_1"));
            Assert.That(_cursor.Update(_mirror, 0.2), Is.EqualTo(CursorUpdate.Settled));
        }

        [Test]
        public void Placement_ThenMoved_Settles()
        {
            CursorRequest r = PickAndSendToRing();

            Place(7, CursorLocation.Slot("equipment", "ring_1"));
            Assert.That(_cursor.Update(_mirror, 0.1), Is.EqualTo(CursorUpdate.None), "the result hasn't arrived");

            _cursor.OnMoveResult(Result(r, MoveOutcome.Moved));
            Assert.That(_cursor.Update(_mirror, 0.2), Is.EqualTo(CursorUpdate.Settled));
        }

        [Test]
        public void ARefusal_SettlesAtOnce_AndIsReturnedForItsMessage()
        {
            CursorRequest r = PickAndSendToRing();
            var unmet = new UnmetRequirement(RequirementKind.Strength, 30, 20);

            InventoryMessage refused = _cursor.OnMoveResult(Result(r, MoveOutcome.RequirementsNotMet, unmet));

            Assert.That(refused, Is.Not.Null);
            Assert.That(refused.Outcome, Is.EqualTo(MoveOutcome.RequirementsNotMet));
            Assert.That(_cursor.IsEmpty, Is.True);
        }

        [Test]
        public void NoChange_SettlesWithoutAMessage()
        {
            CursorRequest r = PickAndSendToRing();
            Assert.That(_cursor.OnMoveResult(Result(r, MoveOutcome.NoChange)), Is.Null);
            Assert.That(_cursor.IsEmpty, Is.True);
        }

        [Test]
        public void ResultsForAnotherSequenceOrHandle_AreIgnored()
        {
            CursorRequest r = PickAndSendToRing();

            _cursor.OnMoveResult(InventoryMessage.MoveResult((ushort)(r.Sequence + 1), 7, MoveOutcome.NoRoom));
            _cursor.OnMoveResult(InventoryMessage.MoveResult(r.Sequence, 8, MoveOutcome.NoRoom));

            Assert.That(_cursor.State, Is.EqualTo(CursorState.Pending));
        }

        [Test]
        public void NoAnswer_TimesOut()
        {
            PickAndSendToRing(now: 10);

            Assert.That(_cursor.Update(_mirror, 10 + InventoryCursor.PendingTimeoutSeconds - 0.01), Is.EqualTo(CursorUpdate.None));
            Assert.That(_cursor.Update(_mirror, 10 + InventoryCursor.PendingTimeoutSeconds), Is.EqualTo(CursorUpdate.TimedOut));
            Assert.That(_cursor.IsEmpty, Is.True);
        }

        [Test]
        public void TheItemGoing_ClearsTheCursor_WhileHoldingAndWhilePending()
        {
            _cursor.Pick(7, Start, _mirror.ResetCount);
            _mirror.Apply(InventoryMessage.Gone(7), null);
            Assert.That(_cursor.Update(_mirror, 0), Is.EqualTo(CursorUpdate.Cleared));

            Add(7, Start);
            PickAndSendToRing();
            _mirror.Apply(InventoryMessage.Gone(7), null);
            Assert.That(_cursor.Update(_mirror, 0), Is.EqualTo(CursorUpdate.Cleared));
            Assert.That(_cursor.IsEmpty, Is.True);
        }

        [Test]
        public void AReset_ClearsTheCursor_WhileHoldingAndWhilePending()
        {
            _cursor.Pick(7, Start, _mirror.ResetCount);
            _mirror.Apply(InventoryMessage.Reset(), null);
            Add(7, Start); // the full send brings the same handle back
            Assert.That(_cursor.Update(_mirror, 0), Is.EqualTo(CursorUpdate.Cleared));

            PickAndSendToRing();
            _mirror.Apply(InventoryMessage.Reset(), null);
            Add(7, Start);
            Assert.That(_cursor.Update(_mirror, 0), Is.EqualTo(CursorUpdate.Cleared));
        }

        [Test]
        public void SendDirect_GoesStraightToPending_OnlyFromEmpty()
        {
            CursorRequest? r = _cursor.SendDirect(7, Start, MoveTargetKind.Auto, _mirror.ResetCount, 0);

            Assert.That(r.HasValue, Is.True);
            Assert.That(r.Value.TargetKind, Is.EqualTo(MoveTargetKind.Auto));
            Assert.That(_cursor.State, Is.EqualTo(CursorState.Pending));
            Assert.That(_cursor.SendDirect(7, Start, MoveTargetKind.Auto, 0, 0).HasValue, Is.False);
        }

        [Test]
        public void Send_WithoutAHeldItem_Throws()
        {
            Assert.Throws<System.InvalidOperationException>(() => _cursor.Send(MoveTargetKind.Grid, 0, 0, null, null, 0));
        }
    }
}
