using System;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Loot;
using Game.Core.Movement;
using NUnit.Framework;

namespace Game.Core.Tests.Loot
{
    /// <summary>PickUpRules: each rejection in its order, the range on the ground, and placing on success.</summary>
    public class PickUpRulesTests
    {
        private const double Range = 2.5;
        private static readonly GroundVector Here = new GroundVector(0f, 0f);

        private GameData _data = null!;

        [OneTimeSetUp]
        public void LoadData()
        {
            _data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());
        }

        private Item New(string baseId)
            => new Item(_data.ItemBases[_data.ItemBases.GetIndex(baseId)], 1, 6, _data.Mods, _data.ModCategories);

        private PickUpTarget OnTheGround(Item item, float x = 1f, float z = 0f)
            => new PickUpTarget(exists: true, isGroundItem: true, item, new GroundVector(x, z));

        private static InventoryGrid Empty() => new InventoryGrid(12, 5);

        // --- success ---

        [Test]
        public void ANearbyItem_IsPickedUp_IntoTheInventory()
        {
            Item ring = New("iron_ring");
            InventoryGrid inventory = Empty();

            PickUpResult result = PickUpRules.TryPickUp(OnTheGround(ring), true, Here, Range, inventory);

            Assert.That(result, Is.EqualTo(PickUpResult.PickedUp));
            Assert.That(inventory.Contains(ring), Is.True);
        }

        // --- rejections, each leaving the inventory alone ---

        [Test]
        public void AnEntityThatDoesntExist_IsGone()
        {
            InventoryGrid inventory = Empty();

            Assert.That(PickUpRules.TryPickUp(PickUpTarget.Missing, true, Here, Range, inventory), Is.EqualTo(PickUpResult.Gone));
            Assert.That(inventory.Count, Is.EqualTo(0));
        }

        [Test]
        public void SomethingThatIsntAGroundItem_IsRejected()
        {
            // e.g. a modified client naming a monster or a player
            var monster = new PickUpTarget(exists: true, isGroundItem: false, item: null!, new GroundVector(1f, 0f));
            InventoryGrid inventory = Empty();

            Assert.That(PickUpRules.TryPickUp(monster, true, Here, Range, inventory), Is.EqualTo(PickUpResult.NotAGroundItem));
            Assert.That(inventory.Count, Is.EqualTo(0));
        }

        [Test]
        public void AGroundItemNotInTheRoster_IsGone()
        {
            var taken = new PickUpTarget(exists: true, isGroundItem: true, item: null!, new GroundVector(1f, 0f));

            Assert.That(PickUpRules.TryPickUp(taken, true, Here, Range, Empty()), Is.EqualTo(PickUpResult.Gone));
        }

        [Test]
        public void ADeadPlayer_CantPickUp()
        {
            Item ring = New("iron_ring");
            InventoryGrid inventory = Empty();

            Assert.That(PickUpRules.TryPickUp(OnTheGround(ring), false, Here, Range, inventory), Is.EqualTo(PickUpResult.Dead));
            Assert.That(inventory.Contains(ring), Is.False);
        }

        [Test]
        public void AFarItem_IsTooFar()
        {
            Item ring = New("iron_ring");
            InventoryGrid inventory = Empty();

            Assert.That(PickUpRules.TryPickUp(OnTheGround(ring, 3f, 0f), true, Here, Range, inventory),
                        Is.EqualTo(PickUpResult.TooFar));
            Assert.That(inventory.Contains(ring), Is.False);
        }

        [Test]
        public void AFullInventory_LeavesTheItemOnTheGround()
        {
            Item vest = New("plate_vest");
            var inventory = new InventoryGrid(2, 2); // no 2 × 3 spot

            Assert.That(PickUpRules.TryPickUp(OnTheGround(vest), true, Here, Range, inventory),
                        Is.EqualTo(PickUpResult.InventoryFull));
            Assert.That(inventory.Contains(vest), Is.False);
        }

        [Test]
        public void TheSecondRequestForTheSameItem_IsGone()
        {
            // The server handles requests one after another; the first takes the item off the ground (out of the roster),
            // so the second finds no roster entry (or no entity at all).
            Item ring = New("iron_ring");
            InventoryGrid first = Empty(), second = Empty();

            Assert.That(PickUpRules.TryPickUp(OnTheGround(ring), true, Here, Range, first), Is.EqualTo(PickUpResult.PickedUp));
            Assert.That(PickUpRules.TryPickUp(PickUpTarget.Missing, true, Here, Range, second), Is.EqualTo(PickUpResult.Gone));
            Assert.That(second.Count, Is.EqualTo(0));
        }

        // --- order ---

        [Test]
        public void TheChecks_RunInOrder()
        {
            Item vest = New("plate_vest");
            var full = new InventoryGrid(1, 1);
            var farAndFull = OnTheGround(vest, 50f, 0f);
            var notGround = new PickUpTarget(true, false, vest, new GroundVector(50f, 0f));
            var notInRoster = new PickUpTarget(true, true, null!, new GroundVector(50f, 0f));

            Assert.That(PickUpRules.TryPickUp(PickUpTarget.Missing, false, Here, Range, full), Is.EqualTo(PickUpResult.Gone));
            Assert.That(PickUpRules.TryPickUp(notGround, false, Here, Range, full), Is.EqualTo(PickUpResult.NotAGroundItem));
            Assert.That(PickUpRules.TryPickUp(notInRoster, false, Here, Range, full), Is.EqualTo(PickUpResult.Gone));
            Assert.That(PickUpRules.TryPickUp(farAndFull, false, Here, Range, full), Is.EqualTo(PickUpResult.Dead));
            Assert.That(PickUpRules.TryPickUp(farAndFull, true, Here, Range, full), Is.EqualTo(PickUpResult.TooFar));
            Assert.That(PickUpRules.TryPickUp(OnTheGround(vest), true, Here, Range, full), Is.EqualTo(PickUpResult.InventoryFull));
        }

        [Test]
        public void Check_ChangesNothing()
        {
            Item ring = New("iron_ring");

            Assert.That(PickUpRules.Check(OnTheGround(ring), true, Here, Range), Is.EqualTo(PickUpResult.PickedUp));
        }

        // --- range ---

        [Test]
        public void TheRange_IsMeasuredOnTheGround_AndTheEdgeCounts()
        {
            Assert.That(PickUpRules.InRange(Here, new GroundVector(2.5f, 0f), 2.5), Is.True);  // on the edge
            Assert.That(PickUpRules.InRange(Here, new GroundVector(1.5f, 2f), 2.5), Is.True);  // 3-4-5 scaled: exactly 2.5
            Assert.That(PickUpRules.InRange(Here, new GroundVector(2.51f, 0f), 2.5), Is.False);
            Assert.That(PickUpRules.InRange(Here, new GroundVector(-1.8f, -1.8f), 2.5), Is.False); // 2.55 away diagonally
        }

        [TestCase(0.0)]
        [TestCase(-1.0)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void ABadRange_ReachesNothing(double range)
        {
            Assert.That(PickUpRules.InRange(Here, Here, range), Is.False);
        }

        [Test]
        public void ANonFinitePosition_IsNeverInRange()
        {
            Assert.That(PickUpRules.InRange(Here, new GroundVector(float.NaN, 0f), 2.5), Is.False);
        }

        [Test]
        public void NullInventory_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                PickUpRules.TryPickUp(OnTheGround(New("iron_ring")), true, Here, Range, null!));
        }
    }
}
