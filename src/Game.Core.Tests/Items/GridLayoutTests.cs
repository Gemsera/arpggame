using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    /// <summary>GridLayout: placing without overlap, PoE's column-by-column search, removing, lookups.</summary>
    public class GridLayoutTests
    {
        private sealed class Thing
        {
            public readonly string Name;
            public Thing(string name) => Name = name;
            public override string ToString() => Name;
        }

        private static ItemSize S(int w, int h) => new ItemSize(w, h);

        [Test]
        public void ANewGrid_IsEmpty()
        {
            var grid = new GridLayout<Thing>(12, 5);

            Assert.That(grid.Width, Is.EqualTo(12));
            Assert.That(grid.Height, Is.EqualTo(5));
            Assert.That(grid.Count, Is.EqualTo(0));
            Assert.That(grid.At(0, 0), Is.Null);
            Assert.That(grid.IsFree(S(12, 5), 0, 0), Is.True);
        }

        [Test]
        public void TryPlace_CoversEveryCellOfTheSize()
        {
            var grid = new GridLayout<Thing>(12, 5);
            var vest = new Thing("vest");

            Assert.That(grid.TryPlace(vest, S(2, 3), 4, 1), Is.True);

            for (int y = 0; y < 5; y++)
            {
                for (int x = 0; x < 12; x++)
                {
                    bool inside = x >= 4 && x < 6 && y >= 1 && y < 4;
                    Assert.That(grid.At(x, y), Is.SameAs(inside ? vest : null), $"({x}, {y})");
                }
            }
            Assert.That(grid.Count, Is.EqualTo(1));
            Assert.That(grid.TryGetPlacement(vest, out GridPlacement<Thing> p), Is.True);
            Assert.That((p.X, p.Y, p.Size), Is.EqualTo((4, 1, S(2, 3))));
        }

        [Test]
        public void TryPlace_Overlapping_Fails_AndChangesNothing()
        {
            var grid = new GridLayout<Thing>(12, 5);
            grid.TryPlace(new Thing("a"), S(2, 2), 0, 0);
            int version = grid.Version;

            Assert.That(grid.TryPlace(new Thing("b"), S(1, 1), 1, 1), Is.False);
            Assert.That(grid.TryPlace(new Thing("c"), S(2, 2), 1, 0), Is.False);
            Assert.That(grid.Count, Is.EqualTo(1));
            Assert.That(grid.Version, Is.EqualTo(version));
        }

        [TestCase(-1, 0)]
        [TestCase(0, -1)]
        [TestCase(11, 0)]   // 2 wide from column 11 sticks out of 12 columns
        [TestCase(0, 3)]    // 3 tall from row 3 sticks out of 5 rows
        public void TryPlace_Outside_Fails(int x, int y)
        {
            var grid = new GridLayout<Thing>(12, 5);

            Assert.That(grid.TryPlace(new Thing("a"), S(2, 3), x, y), Is.False);
            Assert.That(grid.Count, Is.EqualTo(0));
        }

        [Test]
        public void TryPlace_TheSameThingTwice_Fails()
        {
            var grid = new GridLayout<Thing>(12, 5);
            var a = new Thing("a");
            grid.TryPlace(a, S(1, 1), 0, 0);

            Assert.That(grid.TryPlace(a, S(1, 1), 5, 0), Is.False);
            Assert.That(grid.TryAutoPlace(a, S(1, 1), out int x, out int y), Is.False);
            Assert.That((x, y), Is.EqualTo((-1, -1)));
            Assert.That(grid.Count, Is.EqualTo(1));
        }

        [Test]
        public void TryPlace_Null_Throws()
        {
            var grid = new GridLayout<Thing>(2, 2);

            Assert.Throws<System.ArgumentNullException>(() => grid.TryPlace(null!, S(1, 1), 0, 0));
            Assert.Throws<System.ArgumentNullException>(() => grid.TryAutoPlace(null!, S(1, 1), out _, out _));
        }

        // --- auto placement ---

        [Test]
        public void TryAutoPlace_FillsTopToBottom_ThenTheNextColumn()
        {
            var grid = new GridLayout<Thing>(3, 2);
            var order = new (int, int)[6];

            for (int i = 0; i < 6; i++)
            {
                Assert.That(grid.TryAutoPlace(new Thing("r" + i), S(1, 1), out int x, out int y), Is.True);
                order[i] = (x, y);
            }

            Assert.That(order, Is.EqualTo(new[] { (0, 0), (0, 1), (1, 0), (1, 1), (2, 0), (2, 1) }));
        }

        [Test]
        public void TryAutoPlace_MixedSizes_TakesTheFirstColumnWhereTheyFit()
        {
            var grid = new GridLayout<Thing>(12, 5);

            grid.TryAutoPlace(new Thing("vest"), S(2, 3), out int vx, out int vy);   // (0, 0)
            grid.TryAutoPlace(new Thing("ring"), S(1, 1), out int rx, out int ry);   // under the vest: (0, 3)
            grid.TryAutoPlace(new Thing("belt"), S(2, 1), out int bx, out int by);   // (0, 4): 2 wide still fits there
            grid.TryAutoPlace(new Thing("bow"), S(2, 4), out int wx, out int wy);    // column 1 is blocked: (2, 0)
            grid.TryAutoPlace(new Thing("ring2"), S(1, 1), out int r2x, out int r2y); // (1, 3)

            Assert.That((vx, vy), Is.EqualTo((0, 0)));
            Assert.That((rx, ry), Is.EqualTo((0, 3)));
            Assert.That((bx, by), Is.EqualTo((0, 4)));
            Assert.That((wx, wy), Is.EqualTo((2, 0)));
            Assert.That((r2x, r2y), Is.EqualTo((1, 3)));
        }

        [Test]
        public void TryAutoPlace_FullGrid_Fails_AndChangesNothing()
        {
            var grid = new GridLayout<Thing>(4, 2);
            Assert.That(grid.TryAutoPlace(new Thing("a"), S(2, 2), out _, out _), Is.True);
            Assert.That(grid.TryAutoPlace(new Thing("b"), S(2, 2), out _, out _), Is.True);
            int version = grid.Version;

            Assert.That(grid.TryAutoPlace(new Thing("c"), S(1, 1), out int x, out int y), Is.False);
            Assert.That((x, y), Is.EqualTo((-1, -1)));
            Assert.That(grid.Count, Is.EqualTo(2));
            Assert.That(grid.Version, Is.EqualTo(version));
        }

        [Test]
        public void TryAutoPlace_RoomButNoSpotBigEnough_Fails()
        {
            // Four free cells, but no 2 × 2 block of them.
            var grid = new GridLayout<Thing>(4, 2);
            grid.TryPlace(new Thing("a"), S(1, 1), 0, 0);
            grid.TryPlace(new Thing("b"), S(1, 1), 1, 1);
            grid.TryPlace(new Thing("c"), S(1, 1), 2, 0);
            grid.TryPlace(new Thing("d"), S(1, 1), 3, 1);

            Assert.That(grid.TryFindSpace(S(2, 2), out _, out _), Is.False);
            Assert.That(grid.TryFindSpace(S(1, 1), out int x, out int y), Is.True);
            Assert.That((x, y), Is.EqualTo((0, 1)));
        }

        [Test]
        public void TryAutoPlace_TooBigForTheGrid_Fails()
        {
            var grid = new GridLayout<Thing>(12, 5);

            Assert.That(grid.TryAutoPlace(new Thing("huge"), S(2, 6), out _, out _), Is.False);
        }

        [Test]
        public void AZeroSizedGrid_HoldsNothing()
        {
            var grid = new GridLayout<Thing>(0, 0);

            Assert.That(grid.TryAutoPlace(new Thing("a"), S(1, 1), out _, out _), Is.False);
            Assert.That(grid.At(0, 0), Is.Null);
        }

        [Test]
        public void NegativeSize_Throws()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => _ = new GridLayout<Thing>(-1, 5));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => _ = new GridLayout<Thing>(12, -1));
        }

        // --- removing ---

        [Test]
        public void Remove_FreesTheCells_AndTheSpotCanBeUsedAgain()
        {
            var grid = new GridLayout<Thing>(4, 2);
            var a = new Thing("a");
            var b = new Thing("b");
            grid.TryAutoPlace(a, S(2, 2), out _, out _);
            grid.TryAutoPlace(b, S(2, 2), out _, out _);

            Assert.That(grid.Remove(a), Is.True);
            Assert.That(grid.At(0, 0), Is.Null);
            Assert.That(grid.At(1, 1), Is.Null);
            Assert.That(grid.Contains(a), Is.False);

            Assert.That(grid.TryAutoPlace(new Thing("c"), S(1, 2), out int x, out int y), Is.True);
            Assert.That((x, y), Is.EqualTo((0, 0)));
        }

        [Test]
        public void Remove_KeepsTheOthersInOrder_AndTheirLookups()
        {
            var grid = new GridLayout<Thing>(12, 5);
            var a = new Thing("a");
            var b = new Thing("b");
            var c = new Thing("c");
            grid.TryAutoPlace(a, S(1, 1), out _, out _);
            grid.TryAutoPlace(b, S(1, 1), out _, out _);
            grid.TryAutoPlace(c, S(1, 1), out _, out _);

            grid.Remove(a);

            Assert.That(grid.Placements.Count, Is.EqualTo(2));
            Assert.That(grid.Placements[0].Item, Is.SameAs(b));
            Assert.That(grid.Placements[1].Item, Is.SameAs(c));
            Assert.That(grid.TryGetPlacement(c, out GridPlacement<Thing> pc), Is.True);
            Assert.That((pc.X, pc.Y), Is.EqualTo((0, 2)));
            Assert.That(grid.Remove(c), Is.True); // its index was updated after the first removal
            Assert.That(grid.Count, Is.EqualTo(1));
        }

        [Test]
        public void Remove_SomethingNotInTheGrid_ReturnsFalse()
        {
            var grid = new GridLayout<Thing>(4, 4);
            int version = grid.Version;

            Assert.That(grid.Remove(new Thing("stranger")), Is.False);
            Assert.That(grid.Remove(null!), Is.False);
            Assert.That(grid.Version, Is.EqualTo(version));
        }

        [Test]
        public void Version_GoesUpOnEveryChange()
        {
            var grid = new GridLayout<Thing>(4, 4);
            var a = new Thing("a");

            grid.TryPlace(a, S(1, 1), 0, 0);
            Assert.That(grid.Version, Is.EqualTo(1));
            grid.Remove(a);
            Assert.That(grid.Version, Is.EqualTo(2));
        }

        [Test]
        public void At_OutsideTheGrid_IsNull()
        {
            var grid = new GridLayout<Thing>(2, 2);
            grid.TryPlace(new Thing("a"), S(2, 2), 0, 0);

            Assert.That(grid.At(-1, 0), Is.Null);
            Assert.That(grid.At(2, 0), Is.Null);
            Assert.That(grid.At(0, 2), Is.Null);
        }

        [Test]
        public void ThingsAreToldApartByReference()
        {
            var grid = new GridLayout<Thing>(4, 1);

            Assert.That(grid.TryAutoPlace(new Thing("same"), S(1, 1), out _, out _), Is.True);
            Assert.That(grid.TryAutoPlace(new Thing("same"), S(1, 1), out _, out _), Is.True);
            Assert.That(grid.Count, Is.EqualTo(2));
        }
    }
}
