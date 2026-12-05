using System;
using System.Collections.Generic;

namespace Game.Core.Items
{
    /// <summary>
    /// A character's backpack: a grid of cells (size from data/inventory) where items sit by their top-left cell, each
    /// covering its base's size, never overlapping. Items in here don't count toward the character's stats; only
    /// equipped items do. The placement rules are <see cref="GridLayout{T}"/>'s.
    /// </summary>
    /// <remarks>
    /// <see cref="TryAutoPlace"/> fills like PoE: column by column from the left, top-down in each column. The grid
    /// doesn't know about equipment: moving an item between the two (and keeping it in only one) is the caller's job.
    /// </remarks>
    public sealed class InventoryGrid
    {
        private readonly GridLayout<Item> _layout;

        /// <param name="width">Columns, 0 or more.</param>
        /// <param name="height">Rows, 0 or more.</param>
        public InventoryGrid(int width, int height)
        {
            _layout = new GridLayout<Item>(width, height);
        }

        /// <summary>
        /// A grid of the size the settings give; empty settings (no inventory file) give a 0 × 0 grid where nothing fits.
        /// </summary>
        public static InventoryGrid For(InventorySettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));
            return settings.IsEmpty ? new InventoryGrid(0, 0) : new InventoryGrid(settings.GridWidth, settings.GridHeight);
        }

        public int Width => _layout.Width;
        public int Height => _layout.Height;

        /// <summary>How many items are in the grid.</summary>
        public int Count => _layout.Count;

        /// <summary>Goes up by one on every change; a view can compare it to know when to refresh.</summary>
        public int Version => _layout.Version;

        /// <summary>Every item with its position, in the order they were put in.</summary>
        public IReadOnlyList<GridPlacement<Item>> Items => _layout.Placements;

        /// <summary>Whether the item would fit with its top-left cell at (x, y) (not counting the item itself).</summary>
        public bool CanPlace(Item item, int x, int y) => _layout.IsFree(SizeOf(item), x, y);

        /// <summary>Puts the item at (x, y). False (nothing changes) if it's already in, or the spot isn't free.</summary>
        public bool TryPlace(Item item, int x, int y) => _layout.TryPlace(item, SizeOf(item), x, y);

        /// <summary>
        /// Puts the item in the first spot where it fits (column by column from the left, top-down). False (nothing
        /// changes) if it's already in or there's no room; then x and y are -1.
        /// </summary>
        public bool TryAutoPlace(Item item, out int x, out int y) => _layout.TryAutoPlace(item, SizeOf(item), out x, out y);

        /// <summary>Whether there is a spot for the item right now.</summary>
        public bool HasRoomFor(Item item) => _layout.TryFindSpace(SizeOf(item), out _, out _);

        /// <summary>Takes the item out. False if it isn't in the grid.</summary>
        public bool Remove(Item item) => _layout.Remove(item);

        /// <summary>The item covering a cell; null for an empty cell or one outside the grid.</summary>
        public Item ItemAt(int x, int y) => _layout.At(x, y);

        public bool Contains(Item item) => _layout.Contains(item);

        /// <summary>The item's top-left cell; false if it isn't in the grid.</summary>
        public bool TryGetPosition(Item item, out int x, out int y)
        {
            if (_layout.TryGetPlacement(item, out GridPlacement<Item> p))
            {
                x = p.X;
                y = p.Y;
                return true;
            }
            x = -1;
            y = -1;
            return false;
        }

        private static ItemSize SizeOf(Item item)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            return item.Base.Size;
        }
    }
}
