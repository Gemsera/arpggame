using Unity.Entities;
using Unity.NetCode;

namespace Game.Combat
{
    /// <summary>
    /// An item lying on the ground, replicated to every client: which base it is and its rarity, nothing more.
    /// </summary>
    /// <remarks>
    /// Rule: only the base and the rarity ever reach clients for an item on the ground. The rolled mods (and everything
    /// else about the item) stay on the server, in <see cref="GroundItemRoster"/>, until the item is in a player's
    /// inventory. A ground label needs no more: dropped items with mods are unidentified, so PoE would show only the base
    /// name too. The ghost uses Static optimization (Ghost Authoring): it never changes after spawning, so the server
    /// stops sending it once the clients have it.
    /// </remarks>
    public struct GroundItem : IComponentData
    {
        /// <summary>The item base's index in the game data's item bases (the same data on server and clients).</summary>
        [GhostField] public ushort BaseIndex;

        /// <summary>Game.Core's ItemRarity as a byte: normal, magic, rare.</summary>
        [GhostField] public byte Rarity;
    }

    /// <summary>The ground item ghost prefab, from <see cref="GroundItemSettingsAuthoring"/> in the combat subscene.</summary>
    public struct GroundItemPrefab : IComponentData
    {
        /// <summary>The baked ground item ghost prefab; Entity.Null if none was assigned.</summary>
        public Entity Prefab;
    }
}
