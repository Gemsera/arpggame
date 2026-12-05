using System;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    /// <summary>PoolBook: reuse, the cap, recycling the oldest, returns.</summary>
    public class PoolBookTests
    {
        private sealed class Item
        {
            public int Id;
        }

        private static PoolBook<Item> Book(int capacity)
        {
            int next = 0;
            return new PoolBook<Item>(capacity, () => new Item { Id = next++ });
        }

        [Test]
        public void Take_CreatesUpToTheCap()
        {
            PoolBook<Item> book = Book(2);

            Item a = book.Take(out bool r1);
            Item b = book.Take(out bool r2);

            Assert.That(a, Is.Not.SameAs(b));
            Assert.That(r1 || r2, Is.False);
            Assert.That(book.Count, Is.EqualTo(2));
            Assert.That(book.InUseCount, Is.EqualTo(2));
        }

        [Test]
        public void AReturnedItem_IsReused_WithoutCreating()
        {
            PoolBook<Item> book = Book(4);
            Item a = book.Take(out _);

            Assert.That(book.Return(a), Is.True);
            Item again = book.Take(out bool recycled);

            Assert.That(again, Is.SameAs(a));
            Assert.That(recycled, Is.False);
            Assert.That(book.Count, Is.EqualTo(1));
        }

        [Test]
        public void AtTheCap_TheOldestInUse_IsRecycled_AndBecomesTheNewest()
        {
            PoolBook<Item> book = Book(3);
            Item a = book.Take(out _);
            Item b = book.Take(out _);
            Item c = book.Take(out _);

            Item d = book.Take(out bool recycled);
            Item e = book.Take(out bool recycled2);

            Assert.That(d, Is.SameAs(a));
            Assert.That(recycled, Is.True);
            Assert.That(e, Is.SameAs(b));
            Assert.That(recycled2, Is.True);
            Assert.That(book.Count, Is.EqualTo(3));     // never grows
            Assert.That(book.InUseCount, Is.EqualTo(3));
            Assert.That(book.Take(out _), Is.SameAs(c)); // c is now the oldest
        }

        [Test]
        public void AFreeItem_IsPreferredOverRecycling()
        {
            PoolBook<Item> book = Book(2);
            Item a = book.Take(out _);
            Item b = book.Take(out _);
            book.Return(b);

            Item next = book.Take(out bool recycled);

            Assert.That(next, Is.SameAs(b));
            Assert.That(recycled, Is.False);
            Assert.That(book.IsInUse(a), Is.True);
        }

        [Test]
        public void Return_OfAnItemNotInUse_ChangesNothing()
        {
            PoolBook<Item> book = Book(2);
            Item a = book.Take(out _);
            book.Return(a);

            Assert.That(book.Return(a), Is.False);       // twice
            Assert.That(book.Return(new Item()), Is.False); // never taken
            Assert.That(book.Return(null), Is.False);
            Assert.That(book.FreeCount, Is.EqualTo(1));
        }

        [Test]
        public void AReturnedOldItem_DoesNotDisturbTheOrder()
        {
            PoolBook<Item> book = Book(3);
            Item a = book.Take(out _);
            Item b = book.Take(out _);
            Item c = book.Take(out _);
            book.Return(a);
            Item a2 = book.Take(out _); // a again, now the newest

            Assert.That(a2, Is.SameAs(a));
            Assert.That(book.Take(out bool recycled), Is.SameAs(b));
            Assert.That(recycled, Is.True);
            Assert.That(book.IsInUse(c), Is.True);
        }

        [Test]
        public void CapacityBelowOne_CountsAsOne()
        {
            PoolBook<Item> book = Book(0);
            Item a = book.Take(out _);

            Assert.That(book.Capacity, Is.EqualTo(1));
            Assert.That(book.Take(out bool recycled), Is.SameAs(a));
            Assert.That(recycled, Is.True);
        }

        [Test]
        public void ALongRun_NeverCreatesMoreThanTheCap()
        {
            PoolBook<Item> book = Book(5);
            var rng = new Random(1);
            for (int i = 0; i < 1000; i++)
            {
                Item item = book.Take(out _);
                if (rng.Next(3) == 0)
                    book.Return(item);
            }

            Assert.That(book.Count, Is.LessThanOrEqualTo(5));
            Assert.That(book.InUseCount + book.FreeCount, Is.EqualTo(book.Count));
        }

        [Test]
        public void NullCreate_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new PoolBook<Item>(3, null));
        }
    }
}
