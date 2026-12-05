using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    /// <summary>LabelStacking: overlapping labels stack upward in a fixed order that small movements don't change.</summary>
    public class LabelStackingTests
    {
        private const float W = 80f;
        private const float H = 20f;
        private const float Gap = 2f;

        private static List<float> Stack(params LabelBox[] boxes)
        {
            var bottoms = new List<float>();
            LabelStacking.Stack(boxes, Gap, bottoms);
            return bottoms;
        }

        private static LabelBox Box(ulong order, float x, float bottom) => new LabelBox(order, x, bottom, W, H);

        [Test]
        public void ALabelAlone_StaysWhereItWants()
        {
            Assert.That(Stack(Box(1, 100, 300)), Is.EqualTo(new[] { 300f }));
        }

        [Test]
        public void LabelsApart_DontMove()
        {
            List<float> b = Stack(Box(1, 100, 300), Box(2, 300, 300), Box(3, 100, 100));

            Assert.That(b, Is.EqualTo(new[] { 300f, 300f, 100f }));
        }

        [Test]
        public void TheLaterLabel_MovesAboveTheEarlierOne()
        {
            List<float> b = Stack(Box(1, 100, 300), Box(2, 110, 305));

            Assert.That(b[0], Is.EqualTo(300f));
            Assert.That(b[1], Is.EqualTo(300f - H - Gap));
        }

        [Test]
        public void TheOrderDecides_NotTheInputPosition()
        {
            // The same two labels given in the other order: the lower Order still keeps its spot.
            List<float> b = Stack(Box(2, 110, 305), Box(1, 100, 300));

            Assert.That(b[1], Is.EqualTo(300f));
            Assert.That(b[0], Is.EqualTo(300f - H - Gap));
        }

        [Test]
        public void ThreeOnOneSpot_FormAColumn()
        {
            List<float> b = Stack(Box(1, 100, 300), Box(2, 100, 300), Box(3, 100, 300));

            Assert.That(b, Is.EqualTo(new[] { 300f, 300f - (H + Gap), 300f - 2 * (H + Gap) }));
        }

        [Test]
        public void SmallMovements_KeepTheSameStack()
        {
            // Label 2 starts a little below label 1, then a little above it (as the camera moves): label 1 stays at the
            // bottom both times, so they never swap.
            List<float> before = Stack(Box(1, 100, 300), Box(2, 104, 303));
            List<float> after = Stack(Box(1, 101, 301), Box(2, 103, 298));

            Assert.That(before[1], Is.LessThan(before[0]));
            Assert.That(after[1], Is.LessThan(after[0]));
            Assert.That(before[0], Is.EqualTo(300f));
            Assert.That(after[0], Is.EqualTo(301f));
        }

        [Test]
        public void ManyFrames_OfJitter_NeverSwap()
        {
            var rng = new System.Random(5);
            for (int frame = 0; frame < 200; frame++)
            {
                float jx = (float)rng.NextDouble() * 6f - 3f;
                float jy = (float)rng.NextDouble() * 6f - 3f;
                List<float> b = Stack(Box(7, 200 + jx, 400 + jy), Box(3, 200 - jx, 400 - jy), Box(5, 200, 400));

                // Order 3 is lowest on screen (largest bottom), then 5, then 7.
                Assert.That(b[1], Is.GreaterThan(b[2]), $"frame {frame}");
                Assert.That(b[2], Is.GreaterThan(b[0]), $"frame {frame}");
            }
        }

        [Test]
        public void ALabelPushedIntoAnother_MovesAgain_AndNothingOverlaps()
        {
            // 1 sits at 300 and 2 at 270 (clear of each other). 3 wants 300: pushed above 1 to 278, which overlaps 2,
            // so it goes above 2 as well, to 270 - 20 - 2 = 248.
            var boxes = new[] { Box(1, 100, 300), Box(2, 100, 270), Box(3, 100, 300) };
            var b = new List<float>();
            LabelStacking.Stack(boxes, Gap, b);

            Assert.That(b, Is.EqualTo(new[] { 300f, 270f, 248f }));
            for (int i = 0; i < boxes.Length; i++)
            {
                for (int j = i + 1; j < boxes.Length; j++)
                    Assert.That(LabelStacking.Overlaps(boxes[i], b[i], boxes[j], b[j]), Is.False, $"{i} and {j}");
            }
        }

        [Test]
        public void TouchingEdges_DontCountAsOverlap()
        {
            LabelBox a = Box(1, 100, 300);
            LabelBox above = Box(2, 100, 280);   // its bottom is a's top
            LabelBox beside = Box(3, 180, 300);  // its left edge is a's right edge

            Assert.That(LabelStacking.Overlaps(a, 300, above, 280), Is.False);
            Assert.That(LabelStacking.Overlaps(a, 300, beside, 300), Is.False);
        }

        [Test]
        public void NoLabels_GiveNoBottoms()
        {
            var bottoms = new List<float> { 1f, 2f };
            LabelStacking.Stack(new LabelBox[0], Gap, bottoms);

            Assert.That(bottoms, Is.Empty);
        }
    }
}
