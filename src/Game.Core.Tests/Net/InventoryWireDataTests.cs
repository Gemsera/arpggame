using System.Collections.Generic;
using System.Text;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Loot;
using Game.Core.Net;
using NUnit.Framework;

namespace Game.Core.Tests.Net
{
    /// <summary>
    /// Guards the repo's data against the inventory wire limits (<see cref="InventoryWire"/>), so new data can't quietly
    /// make items that can't be sent: ids within <see cref="InventoryWire.MaxIdBytes"/>, tiers with at most
    /// <see cref="InventoryWire.MaxValuesPerMod"/> rolls and indices that fit a byte, and drop mod caps and counts within
    /// <see cref="InventoryWire.MaxMods"/>.
    /// </summary>
    /// <remarks>TODO: when mold data exists, also check that every mold's mod cap is at most InventoryWire.MaxMods.</remarks>
    public class InventoryWireDataTests
    {
        private static GameData RepoData() => GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

        private static void CheckId(List<string> problems, string what, string id)
        {
            int bytes = Encoding.UTF8.GetByteCount(id);
            if (bytes > InventoryWire.MaxIdBytes)
                problems.Add($"{what} '{id}' takes {bytes} bytes (most {InventoryWire.MaxIdBytes}).");
        }

        /// <summary>The highest index with a weight above 0: the largest count or cap that can roll.</summary>
        private static int HighestWeighted(IReadOnlyList<int> weights)
        {
            for (int i = weights.Count - 1; i >= 0; i--)
            {
                if (weights[i] > 0)
                    return i;
            }
            return 0;
        }

        [Test]
        public void RepoData_FitsTheInventoryWireLimits()
        {
            GameData data = RepoData();
            var problems = new List<string>();

            foreach (ItemBaseDefinition b in data.ItemBases.All)
                CheckId(problems, "Item base", b.Id);

            foreach (ModDefinition mod in data.Mods.All)
            {
                CheckId(problems, "Mod", mod.Id);
                if (mod.Tiers.Count > 256)
                    problems.Add($"Mod '{mod.Id}' has {mod.Tiers.Count} tiers (most 256: the tier index is a byte).");
                for (int t = 0; t < mod.Tiers.Count; t++)
                {
                    int rolls = mod.Tiers[t].Rolls.Count;
                    if (rolls > InventoryWire.MaxValuesPerMod)
                        problems.Add($"Mod '{mod.Id}' tier {t} has {rolls} rolls (most {InventoryWire.MaxValuesPerMod}).");
                }
            }

            foreach (ContainerDefinition container in data.Containers.All)
            {
                CheckId(problems, "Container", container.Id);
                foreach (SlotDefinition slot in container.Slots)
                    CheckId(problems, $"Slot in '{container.Id}'", slot.Id);
            }

            Assert.That(data.DropRates.IsEmpty, Is.False, "the repo should have drop rates");
            int maxCap = HighestWeighted(data.DropRates.ModCapWeights);
            if (maxCap > InventoryWire.MaxMods)
                problems.Add($"Drops can roll mod cap {maxCap} (most {InventoryWire.MaxMods}).");
            foreach (MonsterRarity rarity in new[] { MonsterRarity.Normal, MonsterRarity.Magic, MonsterRarity.Rare, MonsterRarity.Unique })
            {
                int maxMods = HighestWeighted(data.DropRates.For(rarity).ModCountWeights);
                if (maxMods > InventoryWire.MaxMods)
                    problems.Add($"{rarity} monsters can drop items with {maxMods} mods (most {InventoryWire.MaxMods}).");
            }

            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }
    }
}
