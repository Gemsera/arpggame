using System;
using System.Collections.Generic;

namespace Game.Presentation
{
    /// <summary>One label to place: where it wants to be on the panel, its size, and its place in the stacking order.</summary>
    public readonly struct LabelBox
    {
        /// <summary>The fixed stacking order: lower goes first and keeps its spot; ties keep the input order.</summary>
        public ulong Order { get; }

        /// <summary>Horizontal centre, in panel units.</summary>
        public float X { get; }

        /// <summary>The bottom edge it wants (panel y grows downward).</summary>
        public float Bottom { get; }

        public float Width { get; }
        public float Height { get; }

        public LabelBox(ulong order, float x, float bottom, float width, float height)
        {
            Order = order;
            X = x;
            Bottom = bottom;
            Width = width;
            Height = height;
        }
    }

    /// <summary>
    /// Keeps ground labels from covering each other, in a fixed order so a stack doesn't reshuffle while the camera
    /// moves. Labels are placed one by one by <see cref="LabelBox.Order"/> (for ground items: spawn tick, then ghost id):
    /// each sits where it wants unless it would overlap a label already placed, and then moves up to just above it
    /// (again, until it's clear). Where a label ends up therefore depends on the order, not on which one happens to be a
    /// pixel higher this frame, so small position changes never swap two labels.
    /// </summary>
    public static class LabelStacking
    {
        /// <summary>
        /// Works out each label's bottom edge. <paramref name="bottoms"/> gets one value per box, in the boxes' order.
        /// </summary>
        /// <param name="gap">Space kept between stacked labels, in panel units (negative counts as 0).</param>
        public static void Stack(IReadOnlyList<LabelBox> boxes, float gap, List<float> bottoms)
        {
            if (boxes == null)
                throw new ArgumentNullException(nameof(boxes));
            if (bottoms == null)
                throw new ArgumentNullException(nameof(bottoms));
            float g = gap > 0f ? gap : 0f;

            bottoms.Clear();
            for (int i = 0; i < boxes.Count; i++)
                bottoms.Add(boxes[i].Bottom);

            var order = new int[boxes.Count];
            for (int i = 0; i < order.Length; i++)
                order[i] = i;
            Array.Sort(order, (a, b) =>
            {
                int c = boxes[a].Order.CompareTo(boxes[b].Order);
                return c != 0 ? c : a.CompareTo(b);
            });

            for (int n = 0; n < order.Length; n++)
            {
                int i = order[n];
                LabelBox box = boxes[i];
                float bottom = box.Bottom;
                bool moved = true;
                while (moved)
                {
                    moved = false;
                    for (int m = 0; m < n; m++)
                    {
                        int j = order[m];
                        if (!Overlaps(box, bottom, boxes[j], bottoms[j]))
                            continue;
                        bottom = bottoms[j] - boxes[j].Height - g; // just above the placed label
                        moved = true;
                    }
                }
                bottoms[i] = bottom;
            }
        }

        /// <summary>Whether two labels with these bottoms overlap (touching edges don't count).</summary>
        public static bool Overlaps(in LabelBox a, float aBottom, in LabelBox b, float bBottom)
        {
            bool horizontal = Math.Abs(a.X - b.X) < (a.Width + b.Width) * 0.5f;
            float aTop = aBottom - a.Height;
            float bTop = bBottom - b.Height;
            bool vertical = aTop < bBottom && bTop < aBottom;
            return horizontal && vertical;
        }
    }
}
