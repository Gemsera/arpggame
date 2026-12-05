using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Game.Core.Items
{
    /// <summary>Where one thing sits in a <see cref="GridLayout{T}"/>: its top-left cell and its size.</summary>
    public readonly struct GridPlacement<T> where T : class
    {
        public T Item { get; }

        /// <summary>Column of the top-left cell, 0 at the left.</summary>
        public int X { get; }

        /// <summary>Row of the top-left cell, 0 at the top.</summary>
        public int Y { get; }

        public ItemSize Size { get; }

        public GridPlacement(T item, int x, int y, ItemSize size)
        {
            Item = item;
            X = x;
            Y = y;
            Size = size;
        }

        public override string ToString() => $"({X}, {Y}) {Size.Width}x{Size.Height}";
    }

    /// <summary>
    /// A grid of cells where things with a size (width × height in cells) are placed without overlapping, each by its
    /// top-left cell. The rules of an inventory without anything item-specific, so they can be tested with any objects;
    /// <see cref="InventoryGrid"/> is the item version. Things are told apart by reference.
    /// </summary>
    /// <remarks>
    /// <see cref="TryFindSpace"/> searches like PoE fills an inventory: column by column from the left, and in each column
    /// from the top down; the first cell where the size fits wins.
    /// </remarks>
    public sealed class GridLayout<T> where T : class
    {
        private readonly T[] _cells; // [y * Width + x]; null = empty
        private readonly List<GridPlacement<T>> _placements = new List<GridPlacement<T>>();
        private readonly Dictionary<T, int> _indexOf = new Dictionary<T, int>(ByReference.Instance); // into _placements

        /// <param name="width">Columns, 0 or more (0 makes a grid where nothing fits).</param>
        /// <param name="height">Rows, 0 or more.</param>
        public GridLayout(int width, int height)
        {
            if (width < 0)
                throw new ArgumentOutOfRangeException(nameof(width), width, "Width must be 0 or more.");
            if (height < 0)
                throw new ArgumentOutOfRangeException(nameof(height), height, "Height must be 0 or more.");
            Width = width;
            Height = height;
            _cells = new T[width * height];
        }

        public int Width { get; }
        public int Height { get; }

        /// <summary>How many things are placed.</summary>
        public int Count => _placements.Count;

        /// <summary>Goes up by one on every change; a view can compare it to know when to refresh.</summary>
        public int Version { get; private set; }

        /// <summary>Everything placed, in the order it was placed (a removal keeps the others' order).</summary>
        public IReadOnlyList<GridPlacement<T>> Placements => _placements;

        /// <summary>Whether a size placed at (x, y) stays inside the grid.</summary>
        public bool IsInside(ItemSize size, int x, int y)
            => x >= 0 && y >= 0 && x <= Width - size.Width && y <= Height - size.Height;

        /// <summary>Whether a size placed at (x, y) is inside the grid and covers only empty cells.</summary>
        public bool IsFree(ItemSize size, int x, int y)
        {
            if (!IsInside(size, x, y))
                return false;
            for (int cy = y; cy < y + size.Height; cy++)
            {
                for (int cx = x; cx < x + size.Width; cx++)
                {
                    if (_cells[cy * Width + cx] != null)
                        return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Places a thing with its top-left cell at (x, y). False (and nothing changes) when it is already in the grid,
        /// or the spot is outside the grid or not empty.
        /// </summary>
        public bool TryPlace(T item, ItemSize size, int x, int y)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (_indexOf.ContainsKey(item) || !IsFree(size, x, y))
                return false;
            Fill(item, size, x, y);
            _indexOf.Add(item, _placements.Count);
            _placements.Add(new GridPlacement<T>(item, x, y, size));
            Version++;
            return true;
        }

        /// <summary>
        /// The first spot where a size fits, searching column by column from the left and top-down in each column.
        /// False when there is none.
        /// </summary>
        public bool TryFindSpace(ItemSize size, out int x, out int y)
        {
            for (int cx = 0; cx <= Width - size.Width; cx++)
            {
                for (int cy = 0; cy <= Height - size.Height; cy++)
                {
                    if (IsFree(size, cx, cy))
                    {
                        x = cx;
                        y = cy;
                        return true;
                    }
                }
            }
            x = -1;
            y = -1;
            return false;
        }

        /// <summary>
        /// Places a thing at the first spot where it fits (<see cref="TryFindSpace"/>). False (and nothing changes) when
        /// it is already in the grid or there is no room; then x and y are -1.
        /// </summary>
        public bool TryAutoPlace(T item, ItemSize size, out int x, out int y)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (_indexOf.ContainsKey(item) || !TryFindSpace(size, out x, out y))
            {
                x = -1;
                y = -1;
                return false;
            }
            return TryPlace(item, size, x, y);
        }

        /// <summary>Takes a thing out, freeing its cells. False when it isn't in the grid.</summary>
        public bool Remove(T item)
        {
            if (item == null || !_indexOf.TryGetValue(item, out int index))
                return false;
            GridPlacement<T> p = _placements[index];
            Fill(null, p.Size, p.X, p.Y);
            _placements.RemoveAt(index);
            _indexOf.Remove(item);
            for (int i = index; i < _placements.Count; i++)
                _indexOf[_placements[i].Item] = i;
            Version++;
            return true;
        }

        /// <summary>What covers a cell; null for an empty cell or one outside the grid.</summary>
        public T At(int x, int y)
            => x >= 0 && y >= 0 && x < Width && y < Height ? _cells[y * Width + x] : null;

        public bool Contains(T item) => item != null && _indexOf.ContainsKey(item);

        public bool TryGetPlacement(T item, out GridPlacement<T> placement)
        {
            if (item != null && _indexOf.TryGetValue(item, out int index))
            {
                placement = _placements[index];
                return true;
            }
            placement = default;
            return false;
        }

        private void Fill(T value, ItemSize size, int x, int y)
        {
            for (int cy = y; cy < y + size.Height; cy++)
            {
                for (int cx = x; cx < x + size.Width; cx++)
                    _cells[cy * Width + cx] = value;
            }
        }

        private sealed class ByReference : IEqualityComparer<T>
        {
            public static readonly ByReference Instance = new ByReference();

            public bool Equals(T a, T b) => ReferenceEquals(a, b);

            public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
        }
    }
}
