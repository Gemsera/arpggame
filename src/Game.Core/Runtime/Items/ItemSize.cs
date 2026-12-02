using System;
using Newtonsoft.Json.Linq;

namespace Game.Core.Items
{
    /// <summary>An item's footprint in inventory cells: width × height, each 1 or more.</summary>
    public readonly struct ItemSize : IEquatable<ItemSize>
    {
        public int Width { get; }
        public int Height { get; }

        public ItemSize(int width, int height)
        {
            if (width < 1)
                throw new ArgumentOutOfRangeException(nameof(width), width, "Width must be 1 or more.");
            if (height < 1)
                throw new ArgumentOutOfRangeException(nameof(height), height, "Height must be 1 or more.");
            Width = width;
            Height = height;
        }

        public bool Equals(ItemSize other) => Width == other.Width && Height == other.Height;

        public override bool Equals(object obj) => obj is ItemSize other && Equals(other);

        public override int GetHashCode() => (Width * 397) ^ Height;

        public static bool operator ==(ItemSize a, ItemSize b) => a.Equals(b);

        public static bool operator !=(ItemSize a, ItemSize b) => !a.Equals(b);

        public override string ToString() => $"{Width}x{Height}";
    }

    /// <summary>Reads a [width, height] pair; shared by inventory, item classes and item bases.</summary>
    internal static class ItemSizeJson
    {
        /// <summary>True for an array of exactly two whole numbers, each 1 to int.MaxValue.</summary>
        public static bool TryRead(JToken token, out ItemSize size)
        {
            size = default;
            if (!(token is JArray array) || array.Count != 2)
                return false;
            if (!TryReadPart(array[0], out int width) || !TryReadPart(array[1], out int height))
                return false;
            size = new ItemSize(width, height);
            return true;
        }

        private static bool TryReadPart(JToken t, out int value)
        {
            value = 0;
            if (t.Type != JTokenType.Integer || (long)t < 1 || (long)t > int.MaxValue)
                return false;
            value = (int)(long)t;
            return true;
        }
    }
}
