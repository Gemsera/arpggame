using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    /// <summary>InventoryLayoutMath: cells from pixels, where a held item lands, and whether the spot is free.</summary>
    public class InventoryLayoutMathTests
    {
        private const int W = 12, H = 5;

        [Test]
        public void CellAt_FromLocalPixels()
        {
            Assert.That(InventoryLayoutMath.CellAt(0f, 0f, 40f, W, H, out int x0, out int y0), Is.True);
            Assert.That((x0, y0), Is.EqualTo((0, 0)));
            Assert.That(InventoryLayoutMath.CellAt(79.9f, 41f, 40f, W, H, out int x1, out int y1), Is.True);
            Assert.That((x1, y1), Is.EqualTo((1, 1)));
            Assert.That(InventoryLayoutMath.CellAt(-1f, 10f, 40f, W, H, out _, out _), Is.False);
            Assert.That(InventoryLayoutMath.CellAt(480f, 10f, 40f, W, H, out _, out _), Is.False);
        }

        [TestCase(1, 1, 5, 2, 5, 2)]   // 1x1: the pointer's cell
        [TestCase(2, 3, 5, 2, 5, 1)]   // 2x3: centred, an even width leans left
        [TestCase(2, 4, 5, 0, 5, 0)]   // 2x4 near the top: clamped down to 0
        [TestCase(2, 4, 5, 4, 5, 1)]   // near the bottom: clamped up
        [TestCase(2, 3, 11, 0, 10, 0)] // right edge: clamped left
        [TestCase(2, 3, 0, 4, 0, 2)]   // bottom-left corner
        public void TargetCell_CentresAndClamps(int w, int h, int px, int py, int ex, int ey)
        {
            InventoryLayoutMath.TargetCell(px, py, w, h, W, H, out int x, out int y);
            Assert.That((x, y), Is.EqualTo((ex, ey)));
        }

        [Test]
        public void TargetCell_ForAnItemBiggerThanTheGrid_SticksToTheTopLeft()
        {
            InventoryLayoutMath.TargetCell(3, 3, 2, 6, 4, 5, out int x, out int y);
            Assert.That((x, y), Is.EqualTo((2, 0)));
        }

        [Test]
        public void AnItemMovedOverItsOwnCells_IsFree()
        {
            // A 2x3 item at (0, 0) moved one cell right: its old cells aren't "others".
            var others = new List<GridRect>(); // the held item's own rect is left out by the caller
            Assert.That(InventoryLayoutMath.Check(new GridRect(1, 0, 2, 3), others, W, H), Is.EqualTo(PlacementCheck.Free));
        }

        [Test]
        public void AnItemMovedOverItsOwnCells_NextToAnother_IsFreeUntilItTouchesIt()
        {
            var others = new List<GridRect> { new GridRect(3, 0, 1, 1) }; // a ring right of the 2x3's new place
            Assert.That(InventoryLayoutMath.Check(new GridRect(1, 0, 2, 3), others, W, H), Is.EqualTo(PlacementCheck.Free));
            Assert.That(InventoryLayoutMath.Check(new GridRect(2, 0, 2, 3), others, W, H), Is.EqualTo(PlacementCheck.Occupied));
        }

        [Test]
        public void OverlappingAnotherItem_IsOccupied()
        {
            var others = new List<GridRect> { new GridRect(5, 2, 2, 3) };
            Assert.That(InventoryLayoutMath.Check(new GridRect(6, 4, 1, 1), others, W, H), Is.EqualTo(PlacementCheck.Occupied));
            Assert.That(InventoryLayoutMath.Check(new GridRect(4, 2, 1, 3), others, W, H), Is.EqualTo(PlacementCheck.Free));
        }

        [Test]
        public void StickingOut_IsOutOfBounds_AsAGuard()
        {
            Assert.That(InventoryLayoutMath.Check(new GridRect(11, 0, 2, 3), null, W, H), Is.EqualTo(PlacementCheck.OutOfBounds));
            Assert.That(InventoryLayoutMath.Check(new GridRect(0, -1, 1, 1), null, W, H), Is.EqualTo(PlacementCheck.OutOfBounds));
        }

        [Test]
        public void GridRect_OverlapsAndContains()
        {
            var a = new GridRect(0, 0, 2, 3);
            Assert.That(a.Overlaps(new GridRect(1, 2, 1, 1)), Is.True);
            Assert.That(a.Overlaps(new GridRect(2, 0, 1, 1)), Is.False, "touching edges don't overlap");
            Assert.That(a.Contains(1, 2), Is.True);
            Assert.That(a.Contains(2, 2), Is.False);
        }
    }
}
