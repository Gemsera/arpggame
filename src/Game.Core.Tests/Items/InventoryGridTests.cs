using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    /// <summary>InventoryGrid with real items from the repo data: sizes from the base, PoE fill order, full, remove.</summary>
    public class InventoryGridTests
    {
        private GameData _data = null!;

        [OneTimeSetUp]
        public void LoadData()
        {
            _data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());
        }

        private Item New(string baseId)
            => new Item(_data.ItemBases[_data.ItemBases.GetIndex(baseId)], 1, 6, _data.Mods, _data.ModCategories);

        [Test]
        public void For_UsesTheDataGridSize()
        {
            InventoryGrid grid = InventoryGrid.For(_data.Inventory);

            Assert.That(grid.Width, Is.EqualTo(_data.Inventory.GridWidth));
            Assert.That(grid.Height, Is.EqualTo(_data.Inventory.GridHeight));
            Assert.That(grid.Count, Is.EqualTo(0));
        }

        [Test]
        public void For_EmptySettings_GivesAGridWhereNothingFits()
        {
            GameData noInventory = TestData.Load(new System.Collections.Generic.Dictionary<string, string>());
            InventoryGrid grid = InventoryGrid.For(noInventory.Inventory);

            Assert.That(grid.Width, Is.EqualTo(0));
            Assert.That(grid.Height, Is.EqualTo(0));
        }

        [Test]
        public void TryAutoPlace_UsesTheItemsBaseSize_InPoEOrder()
        {
            var grid = new InventoryGrid(12, 5);
            Item vest = New("plate_vest");   // 2 × 3
            Item ring = New("iron_ring");    // 1 × 1
            Item bow = New("crude_bow");     // 2 × 4

            Assert.That(grid.TryAutoPlace(vest, out int vx, out int vy), Is.True);
            Assert.That(grid.TryAutoPlace(ring, out int rx, out int ry), Is.True);
            Assert.That(grid.TryAutoPlace(bow, out int bx, out int by), Is.True);

            Assert.That((vx, vy), Is.EqualTo((0, 0)));
            Assert.That((rx, ry), Is.EqualTo((0, 3)));
            Assert.That((bx, by), Is.EqualTo((2, 0)));
            Assert.That(grid.ItemAt(1, 2), Is.SameAs(vest));
            Assert.That(grid.ItemAt(3, 3), Is.SameAs(bow));
            Assert.That(grid.TryGetPosition(ring, out int px, out int py), Is.True);
            Assert.That((px, py), Is.EqualTo((0, 3)));
        }

        [Test]
        public void AFullGrid_RefusesMore()
        {
            var grid = new InventoryGrid(2, 3);
            Assert.That(grid.TryAutoPlace(New("plate_vest"), out _, out _), Is.True); // fills all 6 cells

            Item ring = New("iron_ring");
            Assert.That(grid.HasRoomFor(ring), Is.False);
            Assert.That(grid.TryAutoPlace(ring, out int x, out int y), Is.False);
            Assert.That((x, y), Is.EqualTo((-1, -1)));
            Assert.That(grid.Contains(ring), Is.False);
        }

        [Test]
        public void TryPlace_ChecksTheSpot()
        {
            var grid = new InventoryGrid(12, 5);
            Item belt = New("leather_belt"); // 2 × 1

            Assert.That(grid.CanPlace(belt, 11, 0), Is.False); // sticks out
            Assert.That(grid.CanPlace(belt, 10, 4), Is.True);
            Assert.That(grid.TryPlace(belt, 10, 4), Is.True);
            Assert.That(grid.CanPlace(New("iron_ring"), 11, 4), Is.False);
        }

        [Test]
        public void Remove_ThenPlaceAgain()
        {
            var grid = new InventoryGrid(2, 3);
            Item vest = New("plate_vest");
            grid.TryAutoPlace(vest, out _, out _);

            Assert.That(grid.Remove(vest), Is.True);
            Assert.That(grid.Count, Is.EqualTo(0));
            Assert.That(grid.TryAutoPlace(New("rusted_hatchet"), out int x, out int y), Is.True);
            Assert.That((x, y), Is.EqualTo((0, 0)));
            Assert.That(grid.Remove(vest), Is.False);
        }

        [Test]
        public void Null_Throws()
        {
            var grid = new InventoryGrid(12, 5);

            Assert.Throws<System.ArgumentNullException>(() => grid.TryAutoPlace(null!, out _, out _));
            Assert.Throws<System.ArgumentNullException>(() => InventoryGrid.For(null!));
        }

        // --- on the character ---

        private double[] AllStats(Character character)
        {
            var values = new double[_data.Stats.Count];
            for (int i = 0; i < values.Length; i++)
                values[i] = character.Stats[i];
            return values;
        }

        [Test]
        public void ACharacter_HasAnEmptyInventory_OfTheDataSize()
        {
            var character = new Character(_data, _data.CharacterClasses[0].Id, 1);

            Assert.That(character.Inventory.Width, Is.EqualTo(_data.Inventory.GridWidth));
            Assert.That(character.Inventory.Height, Is.EqualTo(_data.Inventory.GridHeight));
            Assert.That(character.Inventory.Count, Is.EqualTo(0));
        }

        [Test]
        public void InventoryItems_DontChangeTheCharactersStats()
        {
            var character = new Character(_data, _data.CharacterClasses[0].Id, 1);
            int version = character.Version;
            double[] before = AllStats(character);

            Assert.That(character.Inventory.TryAutoPlace(New("iron_ring"), out _, out _), Is.True);

            Assert.That(character.Version, Is.EqualTo(version));
            Assert.That(AllStats(character), Is.EqualTo(before));
        }
    }
}
