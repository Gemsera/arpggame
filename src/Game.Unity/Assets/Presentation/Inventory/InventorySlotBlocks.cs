using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;

namespace Game.Presentation
{
    /// <summary>
    /// Which equipment slots the client shows as blocked, from data: the same rule Game.Core's Character uses. An item in
    /// a slot blocks every slot that slot's <see cref="SlotDefinition.Blocks"/> lists for a tag the item's base has (a
    /// two-hander in the main hand blocks the off hand). Slots are named by ids, as the mirror knows them.
    /// </summary>
    public static class InventorySlotBlocks
    {
        /// <summary>An equipped item as the mirror knows it: its slot and its base id.</summary>
        public readonly struct Equipped
        {
            public string ContainerId { get; }
            public string SlotId { get; }
            public string BaseId { get; }

            public Equipped(string containerId, string slotId, string baseId)
            {
                ContainerId = containerId;
                SlotId = slotId;
                BaseId = baseId;
            }
        }

        /// <summary>
        /// Fills <paramref name="blocked"/> with "container/slot" for every blocked slot. Unknown containers, slots or bases
        /// block nothing.
        /// </summary>
        public static void Find(GameData data, IEnumerable<Equipped> equipped, HashSet<string> blocked)
        {
            blocked.Clear();
            if (data == null || equipped == null)
                return;
            foreach (Equipped e in equipped)
            {
                if (!data.Containers.TryGetIndex(e.ContainerId, out int c))
                    continue;
                ContainerDefinition container = data.Containers[c];
                if (!container.TryGetSlotIndex(e.SlotId, out int s))
                    continue;
                if (e.BaseId == null || !data.ItemBases.TryGetIndex(e.BaseId, out int b))
                    continue;
                ItemBaseDefinition itemBase = data.ItemBases[b];
                foreach (SlotBlock block in container.Slots[s].Blocks)
                {
                    if (itemBase.Tags.Contains(block.ItemTagIndex))
                        blocked.Add(Key(container.Id, container.Slots[block.SlotIndex].Id));
                }
            }
        }

        /// <summary>"equipment/off_hand".</summary>
        public static string Key(string containerId, string slotId) => containerId + "/" + slotId;
    }
}
