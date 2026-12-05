using System;
using Game.Core.Items;
using Game.Core.Movement;

namespace Game.Core.Loot
{
    /// <summary>What happened to a request to pick up a ground item.</summary>
    public enum PickUpResult : byte
    {
        /// <summary>The item is now in the player's inventory.</summary>
        PickedUp = 0,

        /// <summary>No such ground item any more: it was picked up (by anyone) or never existed.</summary>
        Gone = 1,

        /// <summary>The request named something that isn't a ground item (a monster, a player): a bad request.</summary>
        NotAGroundItem = 2,

        /// <summary>The player is dead.</summary>
        Dead = 3,

        /// <summary>The item is farther than the pick-up range, measured on the ground.</summary>
        TooFar = 4,

        /// <summary>No spot in the inventory fits the item; it stays on the ground.</summary>
        InventoryFull = 5,
    }

    /// <summary>
    /// What the server knows about the entity a pick-up request names, gathered before the rules run. The request comes
    /// from a client, so it can name any entity at all.
    /// </summary>
    public readonly struct PickUpTarget
    {
        /// <summary>The entity exists on the server.</summary>
        public bool Exists { get; }

        /// <summary>It has the ground item component.</summary>
        public bool IsGroundItem { get; }

        /// <summary>The item behind it in the ground item roster; null when the roster doesn't know it.</summary>
        public Item Item { get; }

        /// <summary>Where it lies, on the ground (X and Z).</summary>
        public GroundVector Position { get; }

        public PickUpTarget(bool exists, bool isGroundItem, Item item, GroundVector position)
        {
            Exists = exists;
            IsGroundItem = isGroundItem;
            Item = item;
            Position = position;
        }

        /// <summary>A request naming nothing that exists (Entity.Null, or already destroyed).</summary>
        public static PickUpTarget Missing => default;
    }

    /// <summary>
    /// The server's rules for picking up a ground item, checked in this order, the first failure deciding the result:
    /// the named entity exists, is a ground item, and is in the roster (otherwise <see cref="PickUpResult.Gone"/> or
    /// <see cref="PickUpResult.NotAGroundItem"/>); the player is alive; the item is within the pick-up range on the
    /// ground (X and Z only, so height differences don't count); and the inventory has a spot for it. Only then is the
    /// item placed. First come, first served: whoever's request is handled first gets it, and later requests find it
    /// gone.
    /// </summary>
    public static class PickUpRules
    {
        /// <summary>Every rule except the inventory, without changing anything.</summary>
        public static PickUpResult Check(in PickUpTarget target, bool playerAlive, GroundVector playerPosition, double range)
        {
            if (!target.Exists)
                return PickUpResult.Gone;
            if (!target.IsGroundItem)
                return PickUpResult.NotAGroundItem;
            if (target.Item == null)
                return PickUpResult.Gone;
            if (!playerAlive)
                return PickUpResult.Dead;
            if (!InRange(playerPosition, target.Position, range))
                return PickUpResult.TooFar;
            return PickUpResult.PickedUp;
        }

        /// <summary>
        /// Every rule, and on success puts the item in the inventory (first free spot, PoE order). On any other result
        /// nothing changes.
        /// </summary>
        public static PickUpResult TryPickUp(in PickUpTarget target, bool playerAlive, GroundVector playerPosition,
                                             double range, InventoryGrid inventory)
        {
            if (inventory == null)
                throw new ArgumentNullException(nameof(inventory));
            PickUpResult result = Check(target, playerAlive, playerPosition, range);
            if (result != PickUpResult.PickedUp)
                return result;
            return inventory.TryAutoPlace(target.Item, out _, out _) ? PickUpResult.PickedUp : PickUpResult.InventoryFull;
        }

        /// <summary>
        /// Whether two ground points are within <paramref name="range"/> of each other (the edge counts). A range that
        /// isn't a finite number above 0 reaches nothing; neither does a position that isn't finite.
        /// </summary>
        public static bool InRange(GroundVector a, GroundVector b, double range)
        {
            if (!(range > 0.0) || double.IsInfinity(range) || !a.IsFinite || !b.IsFinite)
                return false;
            double dx = (double)a.X - b.X;
            double dz = (double)a.Z - b.Z;
            return dx * dx + dz * dz <= range * range;
        }
    }
}
