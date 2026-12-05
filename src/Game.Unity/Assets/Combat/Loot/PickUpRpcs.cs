using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;

namespace Game.Combat
{
    /// <summary>
    /// Client to server: "pick up this ground item". The client can put any entity here, so the server checks it
    /// (<see cref="Game.Core.Loot.PickUpRules"/>) before anything else.
    /// </summary>
    public struct PickUpRequestRpc : IRpcCommand
    {
        /// <summary>The ground item ghost; arrives as Entity.Null on the server if it is already gone there.</summary>
        public Entity Item;
    }

    /// <summary>
    /// Server to the requesting client only: what happened to its pick-up request. Sent for PickedUp, TooFar,
    /// InventoryFull and Gone; Dead and NotAGroundItem get no answer.
    /// </summary>
    public struct PickUpResultRpc : IRpcCommand
    {
        /// <summary>Game.Core's PickUpResult as a byte.</summary>
        public byte Result;

        /// <summary>The item's base id, when picked up (for the HUD message); empty otherwise.</summary>
        public FixedString64Bytes BaseId;
    }
}
