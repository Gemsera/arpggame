using System;
using Game.Core.Characters;
using Game.Core.Items;
using Game.Core.Tests.Characters;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    /// <summary>ItemHandleTable: server handles for items, by reference, never reused.</summary>
    public class ItemHandleTableTests
    {
        private InventoryFixture _f = null!;

        [SetUp]
        public void SetUp() => _f = new InventoryFixture();

        [Test]
        public void GetOrAssign_GivesOneTwoThree_AndTheSameHandleAgain()
        {
            var table = new ItemHandleTable();
            Item a = _f.New("life_ring");
            Item b = _f.New("life_ring"); // same base, different item

            Assert.That(table.GetOrAssign(a), Is.EqualTo(1u));
            Assert.That(table.GetOrAssign(b), Is.EqualTo(2u));
            Assert.That(table.GetOrAssign(a), Is.EqualTo(1u));
            Assert.That(table.Count, Is.EqualTo(2));
        }

        [Test]
        public void Lookups_WorkBothWays()
        {
            var table = new ItemHandleTable();
            Item a = _f.New("life_ring");
            uint handle = table.GetOrAssign(a);

            Assert.That(table.TryGetItem(handle, out Item found), Is.True);
            Assert.That(found, Is.SameAs(a));
            Assert.That(table.TryGetHandle(a, out uint back), Is.True);
            Assert.That(back, Is.EqualTo(handle));
            Assert.That(table.TryGetItem(0, out _), Is.False);
            Assert.That(table.TryGetItem(77, out _), Is.False);
            Assert.That(table.TryGetHandle(_f.New("life_ring"), out _), Is.False);
        }

        [Test]
        public void Release_ForgetsTheItem_AndTheHandleIsNeverReused()
        {
            var table = new ItemHandleTable();
            Item a = _f.New("life_ring");
            Item b = _f.New("str_ring");
            uint ha = table.GetOrAssign(a);

            Assert.That(table.Release(a), Is.True);
            Assert.That(table.Count, Is.EqualTo(0));
            Assert.That(table.TryGetItem(ha, out _), Is.False);
            Assert.That(table.TryGetHandle(a, out _), Is.False);
            Assert.That(table.Release(a), Is.False, "already released");

            Assert.That(table.GetOrAssign(b), Is.EqualTo(2u), "handle 1 isn't handed out again");
            Assert.That(table.GetOrAssign(a), Is.EqualTo(3u), "a released item that comes back gets a new handle");
        }

        [Test]
        public void Release_OfAnItemWithoutAHandle_IsFalse()
        {
            Assert.That(new ItemHandleTable().Release(_f.New("life_ring")), Is.False);
        }

        [Test]
        public void NullItems_Throw()
        {
            var table = new ItemHandleTable();
            Assert.Throws<ArgumentNullException>(() => table.GetOrAssign(null!));
            Assert.Throws<ArgumentNullException>(() => table.TryGetHandle(null!, out _));
            Assert.Throws<ArgumentNullException>(() => table.Release(null!));
        }
    }
}
