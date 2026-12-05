using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Net;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    /// <summary>InventoryMirror: the client's copy of its inventory, built only from the server's messages.</summary>
    public class InventoryMirrorTests
    {
        // A small data set of its own, so the tests don't depend on the repo's data or the editor's data loading.
        private static readonly Dictionary<string, string> Folders = new Dictionary<string, string>
        {
            [GameDataLoader.StatsFolder] = "{'stats': [{'id': 'life', 'kind': 'flat', 'stage': 'defences'}]}",
            [GameDataLoader.ItemTagsFolder] = "{'tags': ['ring']}",
            [GameDataLoader.ItemClassesFolder] = "{'classes': [{'id': 'ring', 'size': [1, 1]}]}",
            [GameDataLoader.ItemBasesFolder] = "{'bases': [{'id': 'coral_ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1}]}",
            [GameDataLoader.InventoryFolder] = "{'grid': [12, 5]}",
            [GameDataLoader.ModsFolder] = "{'mods': [{'id': 'flat_life', 'sources': ['forge'], " +
                                          "'spawn': [{'tag': 'ring', 'weight': 1000}], " +
                                          "'tiers': [{'level': 1, 'grants': [{'stat': 'life', 'roll': [10, 19]}]}]}]}",
        };

        private GameData _data;
        private InventoryMirror _mirror;

        [SetUp]
        public void SetUp()
        {
            _data = GameDataLoader.Load(folder =>
                Folders.TryGetValue(folder, out string json)
                    ? new[] { new DataFile(folder + "/core.json", json.Replace('\'', '"')) }
                    : Array.Empty<DataFile>());
            _mirror = new InventoryMirror();
        }

        private static ItemSnapshot Ring(bool identified = true)
            => identified
                ? new ItemSnapshot("coral_ring", 10, 4, true, ItemRarity.Magic,
                                   new List<ModSnapshot> { new ModSnapshot("flat_life", 0, new[] { new RolledValue(12) }) })
                : new ItemSnapshot("coral_ring", 10, 4, false, ItemRarity.Magic, new List<ModSnapshot>());

        private void ApplyClean(InventoryMessage m) => Assert.That(_mirror.Apply(m, _data), Is.Null, m.ToString());

        [Test]
        public void DataThenPlacement_GivesABuiltPlacedItem()
        {
            ApplyClean(InventoryMessage.ItemData(7, Ring()));
            ApplyClean(InventoryMessage.PlacedInGrid(7, 3, 2));

            Assert.That(_mirror.TryGet(7, out InventoryMirror.Entry e), Is.True);
            Assert.That(e.Item, Is.Not.Null);
            Assert.That(e.Item.Rarity, Is.EqualTo(ItemRarity.Magic));
            Assert.That(e.IsPlaced, Is.True);
            Assert.That((e.LocationKind, e.X, e.Y), Is.EqualTo((ItemLocationKind.Grid, 3, 2)));
        }

        [Test]
        public void ASlotPlacement_KeepsTheIds_AndTheInactiveFlag()
        {
            ApplyClean(InventoryMessage.ItemData(7, Ring()));
            ApplyClean(InventoryMessage.PlacedInSlot(7, "equipment", "ring_1", true));

            _mirror.TryGet(7, out InventoryMirror.Entry e);
            Assert.That((e.LocationKind, e.ContainerId, e.SlotId, e.IsInactive),
                        Is.EqualTo((ItemLocationKind.Slot, "equipment", "ring_1", true)));
        }

        [Test]
        public void AnUnidentifiedItem_IsBuiltWithoutMods_AndKeepsItsRarityInTheSnapshot()
        {
            ApplyClean(InventoryMessage.ItemData(3, Ring(identified: false)));

            _mirror.TryGet(3, out InventoryMirror.Entry e);
            Assert.That(e.Item.IsIdentified, Is.False);
            Assert.That(e.Item.Mods, Is.Empty);
            Assert.That(e.Snapshot.Rarity, Is.EqualTo(ItemRarity.Magic));
            Assert.That(_mirror.Describe(), Does.Contain("(Magic, unidentified)").And.Not.Contain("flat_life"));
        }

        [Test]
        public void APlacementForAnUnknownHandle_IsReportedAndIgnored()
        {
            string problem = _mirror.Apply(InventoryMessage.PlacedInGrid(99, 0, 0), _data);

            Assert.That(problem, Does.Contain("#99"));
            Assert.That(_mirror.Count, Is.Zero);
        }

        [Test]
        public void Gone_RemovesTheItem_AndAnUnknownGoneIsReported()
        {
            ApplyClean(InventoryMessage.ItemData(7, Ring()));

            ApplyClean(InventoryMessage.Gone(7));
            Assert.That(_mirror.Count, Is.Zero);
            Assert.That(_mirror.Apply(InventoryMessage.Gone(7), _data), Does.Contain("#7"));
        }

        [Test]
        public void Reset_ClearsEverything_AndCountsResets()
        {
            ApplyClean(InventoryMessage.ItemData(7, Ring()));
            ApplyClean(InventoryMessage.MoveResult(1, 7, MoveOutcome.Moved));

            ApplyClean(InventoryMessage.Reset());

            Assert.That(_mirror.Count, Is.Zero);
            Assert.That(_mirror.ResetCount, Is.EqualTo(1));
            Assert.That(_mirror.TryTakeMoveResult(out _), Is.False, "a Reset drops waiting move results");
        }

        [Test]
        public void ASnapshotTheDataCannotBuild_IsKept_WithNoItem_AndReported()
        {
            var unknown = new ItemSnapshot("no_such_ring", 1, 0, true, ItemRarity.Normal, new List<ModSnapshot>());

            string problem = _mirror.Apply(InventoryMessage.ItemData(5, unknown), _data);

            Assert.That(problem, Does.Contain("no_such_ring"));
            Assert.That(_mirror.TryGet(5, out InventoryMirror.Entry e), Is.True);
            Assert.That(e.Item, Is.Null);
            Assert.That(_mirror.Describe(), Does.Contain("not built"));
        }

        [Test]
        public void NewDataForAHandle_ReplacesTheItem_AndKeepsItsPlace()
        {
            ApplyClean(InventoryMessage.ItemData(7, Ring(identified: false)));
            ApplyClean(InventoryMessage.PlacedInGrid(7, 1, 1));
            _mirror.TryGet(7, out InventoryMirror.Entry e);
            int entryVersion = e.Version;

            ApplyClean(InventoryMessage.ItemData(7, Ring())); // identified now

            Assert.That(e.Item.IsIdentified, Is.True);
            Assert.That(e.Item.Mods, Has.Count.EqualTo(1));
            Assert.That((e.X, e.Y), Is.EqualTo((1, 1)));
            Assert.That(e.Version, Is.GreaterThan(entryVersion));
        }

        [Test]
        public void MoveResults_AreQueuedInOrder_AndCapped()
        {
            for (int i = 0; i < InventoryMirror.MaxQueuedResults + 3; i++)
                ApplyClean(InventoryMessage.MoveResult((ushort)i, 1, MoveOutcome.NoChange));

            var sequences = new List<ushort>();
            while (_mirror.TryTakeMoveResult(out InventoryMessage r))
                sequences.Add(r.Sequence);

            Assert.That(sequences, Has.Count.EqualTo(InventoryMirror.MaxQueuedResults));
            Assert.That(sequences.First(), Is.EqualTo(3), "the oldest are dropped");
            Assert.That(sequences, Is.Ordered);
        }

        [Test]
        public void Version_GoesUpOnItemChanges_ButNotOnMoveResults()
        {
            int v0 = _mirror.Version;
            ApplyClean(InventoryMessage.ItemData(7, Ring()));
            int v1 = _mirror.Version;
            ApplyClean(InventoryMessage.MoveResult(1, 7, MoveOutcome.Moved));

            Assert.That(v1, Is.GreaterThan(v0));
            Assert.That(_mirror.Version, Is.EqualTo(v1));
        }

        [Test]
        public void WithoutGameData_ItemsStayUnbuilt_AndItIsReported()
        {
            string problem = _mirror.Apply(InventoryMessage.ItemData(7, Ring()), null);

            Assert.That(problem, Does.Contain("no game data"));
            _mirror.TryGet(7, out InventoryMirror.Entry e);
            Assert.That(e.Item, Is.Null);
        }
    }
}
