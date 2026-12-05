using System;
using System.Collections.Generic;
using Game.Core.Data;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    /// <summary>InventorySlotBlocks: blocked slots worked out from data, the same rule as Game.Core's Character.</summary>
    public class InventorySlotBlocksTests
    {
        private static readonly Dictionary<string, string> Folders = new Dictionary<string, string>
        {
            [GameDataLoader.StatsFolder] = "{'stats': [{'id': 'life', 'kind': 'flat', 'stage': 'defences'}]}",
            [GameDataLoader.ItemTagsFolder] = "{'tags': ['weapon', 'one_hand', 'two_hand']}",
            [GameDataLoader.ItemClassesFolder] = "{'classes': [{'id': 'sword', 'size': [1, 3]}, {'id': 'great_sword', 'size': [2, 4]}]}",
            [GameDataLoader.ItemBasesFolder] = "{'bases': [" +
                "{'id': 'short_sword', 'class': 'sword', 'tags': ['weapon', 'one_hand'], 'drop_level': 1}," +
                "{'id': 'great_sword', 'class': 'great_sword', 'tags': ['weapon', 'two_hand'], 'drop_level': 1}]}",
            [GameDataLoader.InventoryFolder] = "{'grid': [12, 5]}",
            [GameDataLoader.ContainersFolder] = "{'containers': [{'id': 'equipment', 'stats': 'character', 'slots': [" +
                "{'id': 'main_hand', 'accepts': ['sword', 'great_sword'], 'blocks': [{'slot': 'off_hand', 'when_tag': 'two_hand'}]}," +
                "{'id': 'off_hand', 'accepts': ['sword']}]}]}",
        };

        private GameData _data;
        private readonly HashSet<string> _blocked = new HashSet<string>();

        [SetUp]
        public void SetUp()
        {
            _data = GameDataLoader.Load(folder =>
                Folders.TryGetValue(folder, out string json)
                    ? new[] { new DataFile(folder + "/core.json", json.Replace('\'', '"')) }
                    : Array.Empty<DataFile>());
        }

        private static InventorySlotBlocks.Equipped In(string slot, string baseId) => new InventorySlotBlocks.Equipped("equipment", slot, baseId);

        [Test]
        public void ATwoHanderInTheMainHand_BlocksTheOffHand()
        {
            InventorySlotBlocks.Find(_data, new[] { In("main_hand", "great_sword") }, _blocked);
            Assert.That(_blocked, Is.EquivalentTo(new[] { "equipment/off_hand" }));
        }

        [Test]
        public void AOneHander_BlocksNothing()
        {
            InventorySlotBlocks.Find(_data, new[] { In("main_hand", "short_sword"), In("off_hand", "short_sword") }, _blocked);
            Assert.That(_blocked, Is.Empty);
        }

        [Test]
        public void UnknownSlotsBasesAndContainers_BlockNothing_AndNeverThrow()
        {
            InventorySlotBlocks.Find(_data, new[]
            {
                In("belt", "great_sword"),
                In("main_hand", "no_such_base"),
                new InventorySlotBlocks.Equipped("stash", "main_hand", "great_sword"),
                In("main_hand", null),
            }, _blocked);
            Assert.That(_blocked, Is.Empty);
            InventorySlotBlocks.Find(null, null, _blocked);
            Assert.That(_blocked, Is.Empty);
        }
    }
}
