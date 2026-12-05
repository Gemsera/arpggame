using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Characters;
using Game.Core.Items;
using Game.Core.Net;
using Game.Core.Tests.Characters;
using NUnit.Framework;

namespace Game.Core.Tests.Net
{
    /// <summary>InventoryWire: every message kind round-trips, the biggest allowed item fits, bad input is refused without throwing.</summary>
    public class InventoryWireTests
    {
        private readonly byte[] _buffer = new byte[InventoryWire.MaxPayload];

        private byte[] Encode(InventoryMessage m)
        {
            Assert.That(InventoryWire.TryEncode(m, _buffer, out int length, out string error), Is.True, error);
            return _buffer.Take(length).ToArray();
        }

        private static InventoryMessage Decode(byte[] bytes)
        {
            Assert.That(InventoryWire.TryDecode(bytes, bytes.Length, out InventoryMessage m, out string error), Is.True, error);
            return m;
        }

        private static string DecodeError(byte[] bytes)
        {
            Assert.That(InventoryWire.TryDecode(bytes, bytes.Length, out InventoryMessage m, out string error), Is.False,
                        "the bytes should be refused");
            Assert.That(m, Is.Null);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
            return error;
        }

        private static string Id(char c, int bytes) => new string(c, bytes);

        private static ModSnapshot Mod(string id, int tier, params RolledValue[] values) => new ModSnapshot(id, tier, values);

        private static ItemSnapshot RareRing() => new ItemSnapshot("coral_ring", 30, 5, true, ItemRarity.Rare, new List<ModSnapshot>
        {
            Mod("flat_life", 1, new RolledValue(25)),
            Mod("added_fire", 0, new RolledValue(2, 4)),
            Mod("life_and_strength", 0, new RolledValue(7), new RolledValue(15.5f)),
        });

        /// <summary>The largest item the limits allow: every limit at its maximum.</summary>
        private static ItemSnapshot BiggestItem()
        {
            var mods = new List<ModSnapshot>();
            for (int i = 0; i < InventoryWire.MaxMods; i++)
            {
                var values = Enumerable.Range(0, InventoryWire.MaxValuesPerMod).Select(k => new RolledValue(k, k + 0.5f)).ToArray();
                mods.Add(new ModSnapshot(Id((char)('a' + i), InventoryWire.MaxIdBytes), 255, values));
            }
            return new ItemSnapshot(Id('b', InventoryWire.MaxIdBytes), int.MaxValue, 255, true, ItemRarity.Rare, mods);
        }

        // --- round trips ---

        [Test]
        public void Reset_RoundTrips_InOneByte()
        {
            byte[] bytes = Encode(InventoryMessage.Reset());
            Assert.That(bytes, Is.EqualTo(new byte[] { (byte)InventoryMessageKind.Reset }));
            Assert.That(Decode(bytes).Kind, Is.EqualTo(InventoryMessageKind.Reset));
        }

        [Test]
        public void ItemData_RoundTrips()
        {
            InventoryMessage m = Decode(Encode(InventoryMessage.ItemData(4000000000u, RareRing())));

            Assert.That(m.Kind, Is.EqualTo(InventoryMessageKind.ItemData));
            Assert.That(m.Handle, Is.EqualTo(4000000000u));
            ItemSnapshot s = m.Snapshot;
            Assert.That(s.Format, Is.EqualTo(ItemSnapshot.CurrentFormat));
            Assert.That(s.BaseId, Is.EqualTo("coral_ring"));
            Assert.That(s.ItemLevel, Is.EqualTo(30));
            Assert.That(s.ModCap, Is.EqualTo(5));
            Assert.That(s.IsIdentified, Is.True);
            Assert.That(s.Rarity, Is.EqualTo(ItemRarity.Rare));
            Assert.That(s.Mods.Select(x => x.ModId), Is.EqualTo(new[] { "flat_life", "added_fire", "life_and_strength" }));
            Assert.That(s.Mods[0].TierIndex, Is.EqualTo(1));
            Assert.That(s.Mods[1].Values[0].Low, Is.EqualTo(2f));
            Assert.That(s.Mods[1].Values[0].High, Is.EqualTo(4f));
            Assert.That(s.Mods[2].Values[1].Low, Is.EqualTo(15.5f));
            Assert.That(s.Children, Is.Empty);
        }

        [Test]
        public void ItemData_OfAnUnidentifiedItem_RoundTripsWithoutMods()
        {
            var hidden = new ItemSnapshot("coral_ring", 12, 4, false, ItemRarity.Magic, new List<ModSnapshot>());

            ItemSnapshot s = Decode(Encode(InventoryMessage.ItemData(7, hidden))).Snapshot;

            Assert.That(s.IsIdentified, Is.False);
            Assert.That(s.Rarity, Is.EqualTo(ItemRarity.Magic));
            Assert.That(s.Mods, Is.Empty);
        }

        [Test]
        public void ItemPlaced_InTheGridAndInASlot_RoundTrips()
        {
            InventoryMessage grid = Decode(Encode(InventoryMessage.PlacedInGrid(9, 11, 4)));
            InventoryMessage slot = Decode(Encode(InventoryMessage.PlacedInSlot(10, "equipment", "ring_1", true)));

            Assert.That(grid.Kind, Is.EqualTo(InventoryMessageKind.ItemPlaced));
            Assert.That(grid.LocationKind, Is.EqualTo(ItemLocationKind.Grid));
            Assert.That((grid.Handle, grid.X, grid.Y, grid.IsInactive), Is.EqualTo((9u, 11, 4, false)));
            Assert.That(slot.LocationKind, Is.EqualTo(ItemLocationKind.Slot));
            Assert.That((slot.Handle, slot.ContainerId, slot.SlotId, slot.IsInactive), Is.EqualTo((10u, "equipment", "ring_1", true)));
        }

        [Test]
        public void ItemGone_RoundTrips()
        {
            InventoryMessage m = Decode(Encode(InventoryMessage.Gone(uint.MaxValue)));
            Assert.That(m.Kind, Is.EqualTo(InventoryMessageKind.ItemGone));
            Assert.That(m.Handle, Is.EqualTo(uint.MaxValue));
        }

        [Test]
        public void MoveResult_RoundTrips_WithItsUnmetRequirements()
        {
            var unmet = new[]
            {
                new UnmetRequirement(RequirementKind.Level, 10, 9),
                new UnmetRequirement(RequirementKind.Strength, 30, 20.5),
            };

            InventoryMessage m = Decode(Encode(InventoryMessage.MoveResult(65535, 42, MoveOutcome.RequirementsNotMet, unmet)));
            InventoryMessage ok = Decode(Encode(InventoryMessage.MoveResult(1, 42, MoveOutcome.Moved)));

            Assert.That(m.Kind, Is.EqualTo(InventoryMessageKind.MoveResult));
            Assert.That((m.Sequence, m.Handle, m.Outcome), Is.EqualTo(((ushort)65535, 42u, MoveOutcome.RequirementsNotMet)));
            Assert.That(m.Unmet, Has.Count.EqualTo(2));
            Assert.That((m.Unmet[1].Kind, m.Unmet[1].Required, m.Unmet[1].Actual), Is.EqualTo((RequirementKind.Strength, 30, 20.5)));
            Assert.That(ok.Outcome, Is.EqualTo(MoveOutcome.Moved));
            Assert.That(ok.Unmet, Is.Empty);
        }

        // --- limits ---

        [Test]
        public void TheBiggestAllowedItem_FitsInOnePayload_AndRoundTrips()
        {
            byte[] bytes = Encode(InventoryMessage.ItemData(uint.MaxValue, BiggestItem()));

            Assert.That(bytes.Length, Is.LessThanOrEqualTo(InventoryWire.MaxPayload));
            TestContext.WriteLine($"Biggest item: {bytes.Length} of {InventoryWire.MaxPayload} bytes.");
            ItemSnapshot s = Decode(bytes).Snapshot;
            Assert.That(s.Mods, Has.Count.EqualTo(InventoryWire.MaxMods));
            Assert.That(s.Mods[11].ModId, Is.EqualTo(Id('l', InventoryWire.MaxIdBytes)));
            Assert.That(s.Mods[11].Values[2].High, Is.EqualTo(2.5f));
        }

        [Test]
        public void TheBiggestMoveResultAndPlacement_Fit()
        {
            var unmet = Enumerable.Range(0, InventoryWire.MaxUnmet)
                                  .Select(i => new UnmetRequirement(RequirementKind.Intelligence, int.MaxValue, double.MaxValue)).ToArray();
            Assert.That(Encode(InventoryMessage.MoveResult(1, 1, MoveOutcome.RequirementsNotMet, unmet)).Length,
                        Is.LessThanOrEqualTo(InventoryWire.MaxPayload));
            Assert.That(Encode(InventoryMessage.PlacedInSlot(1, Id('c', 48), Id('s', 48), true)).Length,
                        Is.LessThanOrEqualTo(InventoryWire.MaxPayload));
        }

        [Test]
        public void MessagesOverALimit_AreRefusedWithAReason()
        {
            var tooManyMods = new ItemSnapshot("ring", 1, 20, true, ItemRarity.Rare,
                Enumerable.Range(0, InventoryWire.MaxMods + 1).Select(i => Mod("m" + i, 0, new RolledValue(1))).ToList());
            var tooManyValues = new ItemSnapshot("ring", 1, 1, true, ItemRarity.Magic,
                new List<ModSnapshot> { Mod("m", 0, new RolledValue(1), new RolledValue(2), new RolledValue(3), new RolledValue(4)) });
            var longId = new ItemSnapshot(Id('x', InventoryWire.MaxIdBytes + 1), 1, 0, true, ItemRarity.Normal, new List<ModSnapshot>());
            var longUtf8 = new ItemSnapshot(new string('é', 25), 1, 0, true, ItemRarity.Normal, new List<ModSnapshot>()); // 50 bytes
            var bigCap = new ItemSnapshot("ring", 1, 256, true, ItemRarity.Normal, new List<ModSnapshot>());
            var child = new ItemSnapshot("ring", 1, 0, true, ItemRarity.Normal, new List<ModSnapshot>(),
                new List<ItemSnapshot> { new ItemSnapshot("gem", 1, 0, true, ItemRarity.Normal, new List<ModSnapshot>()) });
            var unmet = Enumerable.Range(0, InventoryWire.MaxUnmet + 1).Select(i => new UnmetRequirement(RequirementKind.Level, 1, 0)).ToArray();

            var cases = new (InventoryMessage Message, string Expect)[]
            {
                (InventoryMessage.ItemData(1, tooManyMods), "mods"),
                (InventoryMessage.ItemData(1, tooManyValues), "values"),
                (InventoryMessage.ItemData(1, longId), "bytes"),
                (InventoryMessage.ItemData(1, longUtf8), "bytes"),
                (InventoryMessage.ItemData(1, bigCap), "mod cap"),
                (InventoryMessage.ItemData(1, child), "socket"),
                (InventoryMessage.MoveResult(1, 1, MoveOutcome.RequirementsNotMet, unmet), "unmet"),
                (InventoryMessage.PlacedInSlot(1, "equipment", Id('s', 49), false), "slot id"),
                (InventoryMessage.PlacedInGrid(1, 40000, 0), "16 bits"),
            };
            foreach ((InventoryMessage message, string expect) in cases)
            {
                Assert.That(InventoryWire.TryEncode(message, _buffer, out int length, out string error), Is.False, message.ToString());
                Assert.That(length, Is.Zero);
                Assert.That(error, Does.Contain(expect), message.ToString());
            }
        }

        // --- malformed input ---

        [Test]
        public void EveryTruncation_IsRefused_NeverThrows()
        {
            foreach (InventoryMessage m in new[]
                     {
                         InventoryMessage.ItemData(5, RareRing()),
                         InventoryMessage.PlacedInSlot(5, "equipment", "ring_1", false),
                         InventoryMessage.PlacedInGrid(5, 3, 2),
                         InventoryMessage.Gone(5),
                         InventoryMessage.MoveResult(3, 5, MoveOutcome.RequirementsNotMet,
                                                     new[] { new UnmetRequirement(RequirementKind.Strength, 30, 20) }),
                     })
            {
                byte[] full = Encode(m);
                for (int length = 0; length < full.Length; length++)
                {
                    Assert.That(InventoryWire.TryDecode(full, length, out InventoryMessage decoded, out string error), Is.False,
                                $"{m} cut to {length} of {full.Length} bytes");
                    Assert.That(decoded, Is.Null);
                    Assert.That(error, Is.Not.Empty);
                }
            }
        }

        [Test]
        public void LeftoverBytes_AreRefused()
        {
            byte[] bytes = Encode(InventoryMessage.Gone(1)).Concat(new byte[] { 0 }).ToArray();
            Assert.That(DecodeError(bytes), Does.Contain("left over"));
        }

        [Test]
        public void UnknownKindsAndBadValues_AreRefused()
        {
            Assert.That(DecodeError(new byte[] { 0 }), Does.Contain("kind"));
            Assert.That(DecodeError(new byte[] { 6 }), Does.Contain("kind"));
            Assert.That(DecodeError(new byte[] { 3, 1, 0, 0, 0, 9 }), Does.Contain("location kind"));
            Assert.That(DecodeError(new byte[] { 3, 1, 0, 0, 0, 1, 0, 0, 0, 0, 2 }), Does.Contain("boolean"));
            Assert.That(DecodeError(new byte[] { 5, 1, 0, 1, 0, 0, 0, 200, 0 }), Does.Contain("outcome"));
            Assert.That(DecodeError(new byte[] { 5, 1, 0, 1, 0, 0, 0, 6, 9 }), Does.Contain("unmet"));
            Assert.That(DecodeError(new byte[] { 3, 1, 0, 0, 0, 0 }), Does.Contain("location kind"), "0 is no location kind");
            // MoveResult, outcome RequirementsNotMet, one unmet requirement of kind 99
            Assert.That(DecodeError(new byte[] { 5, 1, 0, 1, 0, 0, 0, 6, 1, 99, 30, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }),
                        Does.Contain("requirement kind"));
        }

        // --- every enum member travels (a member added later that the wire can't carry fails here) ---

        [Test]
        public void EveryMoveOutcome_RoundTrips()
        {
            foreach (MoveOutcome outcome in Enum.GetValues(typeof(MoveOutcome)))
            {
                InventoryMessage m = Decode(Encode(InventoryMessage.MoveResult(7, 3, outcome)));
                Assert.That(m.Outcome, Is.EqualTo(outcome), outcome.ToString());
            }
        }

        [Test]
        public void EveryRequirementKind_RoundTrips()
        {
            foreach (RequirementKind kind in Enum.GetValues(typeof(RequirementKind)))
            {
                var unmet = new[] { new UnmetRequirement(kind, 12, 3) };
                InventoryMessage m = Decode(Encode(InventoryMessage.MoveResult(7, 3, MoveOutcome.RequirementsNotMet, unmet)));
                Assert.That(m.Unmet.Single().Kind, Is.EqualTo(kind), kind.ToString());
            }
        }

        [Test]
        public void EveryItemRarity_RoundTrips()
        {
            foreach (ItemRarity rarity in Enum.GetValues(typeof(ItemRarity)))
            {
                // Unidentified, so no mod count has to match the rarity.
                var s = new ItemSnapshot("coral_ring", 1, 6, false, rarity, new List<ModSnapshot>());
                InventoryMessage m = Decode(Encode(InventoryMessage.ItemData(5, s)));
                Assert.That(m.Snapshot.Rarity, Is.EqualTo(rarity), rarity.ToString());
            }
        }

        [Test]
        public void EveryItemLocationKind_RoundTrips()
        {
            foreach (ItemLocationKind kind in Enum.GetValues(typeof(ItemLocationKind)))
            {
                InventoryMessage sent;
                switch (kind)
                {
                    case ItemLocationKind.Grid:
                        sent = InventoryMessage.PlacedInGrid(5, 2, 3);
                        break;
                    case ItemLocationKind.Slot:
                        sent = InventoryMessage.PlacedInSlot(5, "equipment", "ring_1", false);
                        break;
                    default:
                        Assert.Fail($"ItemLocationKind.{kind} has no wire layout: add one to InventoryMessage and InventoryWire.");
                        return;
                }
                Assert.That(Decode(Encode(sent)).LocationKind, Is.EqualTo(kind), kind.ToString());
            }
        }

        [Test]
        public void BadSnapshotBytes_AreRefused()
        {
            byte[] good = Encode(InventoryMessage.ItemData(1, new ItemSnapshot("r", 1, 0, true, ItemRarity.Normal, new List<ModSnapshot>())));
            // kind, handle (4), format, id length, 'r', item level (4), cap, identified, rarity, mod count, children
            Assert.That(good.Length, Is.EqualTo(17));

            byte[] badRarity = (byte[])good.Clone();
            badRarity[14] = 9;
            Assert.That(DecodeError(badRarity), Does.Contain("rarity"));

            byte[] badIdLength = (byte[])good.Clone();
            badIdLength[6] = 200;
            Assert.That(DecodeError(badIdLength), Does.Contain("id"));

            byte[] badUtf8 = (byte[])good.Clone();
            badUtf8[7] = 0xFF;
            Assert.That(DecodeError(badUtf8), Does.Contain("UTF-8"));

            byte[] children = (byte[])good.Clone();
            children[16] = 1;
            Assert.That(DecodeError(children), Does.Contain("socket"));

            byte[] tooManyMods = (byte[])good.Clone();
            tooManyMods[15] = (byte)(InventoryWire.MaxMods + 1);
            Assert.That(DecodeError(tooManyMods), Does.Contain("mods"));
        }

        [Test]
        public void BadArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => InventoryWire.TryEncode(null!, _buffer, out _, out _));
            Assert.Throws<ArgumentException>(() => InventoryWire.TryEncode(InventoryMessage.Reset(), new byte[10], out _, out _));
            Assert.Throws<ArgumentNullException>(() => InventoryWire.TryDecode(null!, 0, out _, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => InventoryWire.TryDecode(new byte[2], 3, out _, out _));
        }

        // --- from a delta ---

        [Test]
        public void FromDelta_GivesGoneThenDataThenPlaced_WithSlotIds_AndHidesUnidentifiedMods()
        {
            var f = new InventoryFixture();
            var handles = new ItemHandleTable();
            Character c = f.Witch();
            Item leaving = f.InBackpack(c, "life_ring", 0, 0);
            InventoryState before = InventoryState.Capture(c, handles);
            uint leavingHandle = handles.GetOrAssign(leaving);

            c.Inventory.Remove(leaving);
            Item ring = f.Equipped(c, "life_ring", f.Ring2);
            ring.AddMod(new RolledMod(f.Data.Mods.GetIndex("flat_life"), 0, new RolledValue(12)));
            ring.MarkUnidentified();
            List<InventoryMessage> messages = InventoryMessage.FromDelta(InventoryDelta.Compute(before, InventoryState.Capture(c, handles)), f.Data);

            Assert.That(messages.Select(m => m.Kind), Is.EqualTo(new[]
            {
                InventoryMessageKind.ItemGone, InventoryMessageKind.ItemData, InventoryMessageKind.ItemPlaced,
            }));
            Assert.That(messages[0].Handle, Is.EqualTo(leavingHandle));
            Assert.That(messages[1].Snapshot.Rarity, Is.EqualTo(ItemRarity.Magic));
            Assert.That(messages[1].Snapshot.Mods, Is.Empty, "unidentified: no mods on the wire");
            Assert.That((messages[2].ContainerId, messages[2].SlotId), Is.EqualTo(("equipment", "ring_2")));
            foreach (InventoryMessage m in messages)
                Encode(m); // every one fits
        }
    }
}
