using System;
using Game.Core.Data;
using Game.Core.Items;
using Game.DataLoading;
using NUnit.Framework;
using Unity.Entities;

namespace Game.Combat.Tests
{
    /// <summary>GroundItemRoster: the item behind each ground item ghost, keyed by the full Entity.</summary>
    public class GroundItemRosterTests
    {
        private World _world;
        private EntityManager _em;
        private GameData _data;

        [SetUp]
        public void SetUp()
        {
            _data = GameDataProvider.Current.Data;
            if (_data == null || _data.ItemBases.Count == 0)
                Assert.Ignore("The game data didn't load in the editor, so there are no items to test with.");
            _world = new World("GroundItemRosterTests");
            _em = _world.EntityManager;
        }

        [TearDown]
        public void TearDown()
        {
            _world?.Dispose();
            _world = null;
        }

        private Item NewItem() => new Item(_data.ItemBases[0], 1, 6, _data.Mods, _data.ModCategories);

        [Test]
        public void Add_ThenTryGet_FindsTheItem()
        {
            var roster = new GroundItemRoster();
            Entity e = _em.CreateEntity();
            Item item = NewItem();

            roster.Add(e, item);

            Assert.That(roster.TryGet(e, out Item found), Is.True);
            Assert.That(found, Is.SameAs(item));
            Assert.That(roster.Contains(e), Is.True);
            Assert.That(roster.Count, Is.EqualTo(1));
        }

        [Test]
        public void AReusedEntityIndex_DoesNotFindTheOldItem()
        {
            var roster = new GroundItemRoster();
            Entity old = _em.CreateEntity();
            roster.Add(old, NewItem());
            _em.DestroyEntity(old);
            Entity reused = _em.CreateEntity(); // the freed index comes back with a new version

            Assert.That(reused.Index, Is.EqualTo(old.Index), "test setup: expected the index to be reused");
            Assert.That(reused.Version, Is.Not.EqualTo(old.Version));
            Assert.That(roster.TryGet(reused, out _), Is.False);
            Assert.That(roster.Contains(old), Is.True);
        }

        [Test]
        public void Remove_ForgetsTheItem_Once()
        {
            var roster = new GroundItemRoster();
            Entity e = _em.CreateEntity();
            roster.Add(e, NewItem());

            Assert.That(roster.Remove(e), Is.True);
            Assert.That(roster.Remove(e), Is.False);
            Assert.That(roster.TryGet(e, out _), Is.False);
            Assert.That(roster.Count, Is.EqualTo(0));
        }

        [Test]
        public void Add_Twice_OrBadInput_Throws()
        {
            var roster = new GroundItemRoster();
            Entity e = _em.CreateEntity();
            roster.Add(e, NewItem());

            Assert.Throws<ArgumentException>(() => roster.Add(e, NewItem()));
            Assert.Throws<ArgumentException>(() => roster.Add(Entity.Null, NewItem()));
            Assert.Throws<ArgumentNullException>(() => roster.Add(_em.CreateEntity(), null));
        }
    }
}
