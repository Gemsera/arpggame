using System;
using System.Collections.Generic;

namespace Game.Presentation
{
    /// <summary>A rectangle of backpack cells: top-left (X, Y), width × height.</summary>
    public readonly struct GridRect : IEquatable<GridRect>
    {
        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }

        public GridRect(int x, int y, int width, int height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public bool Overlaps(GridRect o) => X < o.X + o.Width && o.X < X + Width && Y < o.Y + o.Height && o.Y < Y + Height;

        public bool Contains(int x, int y) => x >= X && x < X + Width && y >= Y && y < Y + Height;

        public bool Equals(GridRect o) => X == o.X && Y == o.Y && Width == o.Width && Height == o.Height;
        public override bool Equals(object obj) => obj is GridRect o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(X, Y, Width, Height);
        public override string ToString() => $"({X}, {Y}) {Width}x{Height}";
    }

    /// <summary>What placing a held item at a spot would do, for the green/red highlight.</summary>
    public enum PlacementCheck : byte
    {
        /// <summary>Every cell is free (cells the held item itself covers count as free): green.</summary>
        Free,

        /// <summary>Another item covers a cell: red.</summary>
        Occupied,

        /// <summary>The item sticks out of the grid. A guard: targets are clamped, so it only happens for items bigger than the grid.</summary>
        OutOfBounds,
    }

    /// <summary>
    /// The backpack panel's arithmetic, without UI: pixels to cells, where a held item lands (centred under the pointer and
    /// clamped to the grid), and whether that spot is free.
    /// </summary>
    public static class InventoryLayoutMath
    {
        /// <summary>The cell under a point in the grid element's own coordinates; false outside the grid.</summary>
        public static bool CellAt(float localX, float localY, float cellSize, int gridWidth, int gridHeight, out int x, out int y)
        {
            x = (int)Math.Floor(localX / cellSize);
            y = (int)Math.Floor(localY / cellSize);
            return x >= 0 && y >= 0 && x < gridWidth && y < gridHeight;
        }

        /// <summary>
        /// The top-left cell for a held item of size width × height with the pointer over (pointerX, pointerY): the item
        /// is centred on the pointer's cell (an even size leans up and left, as PoE does), then moved inside the grid. An
        /// item wider or taller than the grid gets 0 on that axis.
        /// </summary>
        public static void TargetCell(int pointerX, int pointerY, int width, int height, int gridWidth, int gridHeight,
                                      out int x, out int y)
        {
            x = Clamp(pointerX - (width - 1) / 2, 0, gridWidth - width);
            y = Clamp(pointerY - (height - 1) / 2, 0, gridHeight - height);
        }

        /// <summary>
        /// Whether the held item could go to <paramref name="target"/>: inside the grid and overlapping no other item.
        /// <paramref name="others"/> are every backpack item's rectangle except the held item's own, so moving an item over
        /// its own old cells counts as free (InventoryMoves takes it out first, too).
        /// </summary>
        public static PlacementCheck Check(GridRect target, IReadOnlyList<GridRect> others, int gridWidth, int gridHeight)
        {
            if (target.X < 0 || target.Y < 0 || target.X + target.Width > gridWidth || target.Y + target.Height > gridHeight)
                return PlacementCheck.OutOfBounds;
            if (others != null)
            {
                for (int i = 0; i < others.Count; i++)
                {
                    if (others[i].Overlaps(target))
                        return PlacementCheck.Occupied;
                }
            }
            return PlacementCheck.Free;
        }

        private static int Clamp(int v, int min, int max)
        {
            if (max < min)
                return min; // bigger than the grid: stick to the top-left
            return v < min ? min : v > max ? max : v;
        }
    }
}
