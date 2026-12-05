using Game.Combat;
using NUnit.Framework;
using Unity.Entities;
using Unity.NetCode;

namespace Game.Presentation.Tests
{
    /// <summary>LocalPlayer.Is: only an existing player whose GhostOwnerIsLocal is enabled.</summary>
    public class LocalPlayerTests
    {
        private World _world;
        private EntityManager _em;

        [SetUp]
        public void SetUp()
        {
            _world = new World("LocalPlayerTests");
            _em = _world.EntityManager;
        }

        [TearDown]
        public void TearDown()
        {
            _world.Dispose();
        }

        private Entity OwnedPlayer(bool local)
        {
            Entity e = _em.CreateEntity(typeof(Player), typeof(GhostOwnerIsLocal));
            _em.SetComponentEnabled<GhostOwnerIsLocal>(e, local);
            return e;
        }

        [Test]
        public void TheLocalPlayer_IsLocal()
        {
            Assert.That(LocalPlayer.Is(_em, OwnedPlayer(local: true)), Is.True);
        }

        [Test]
        public void AnOwnedButNotLocalPlayer_IsNotLocal()
        {
            // Every owned ghost has GhostOwnerIsLocal; on other players' ghosts it is disabled.
            Entity other = OwnedPlayer(local: false);

            Assert.That(_em.HasComponent<GhostOwnerIsLocal>(other), Is.True);
            Assert.That(LocalPlayer.Is(_em, other), Is.False);
        }

        [Test]
        public void ALocalGhostThatIsNotAPlayer_IsNotLocal()
        {
            Entity e = _em.CreateEntity(typeof(GhostOwnerIsLocal)); // e.g. a projectile the local player owns

            Assert.That(LocalPlayer.Is(_em, e), Is.False);
        }

        [Test]
        public void APlayerWithoutOwnership_IsNotLocal()
        {
            Assert.That(LocalPlayer.Is(_em, _em.CreateEntity(typeof(Player))), Is.False);
        }

        [Test]
        public void NullOrGone_IsNotLocal()
        {
            Entity gone = OwnedPlayer(local: true);
            _em.DestroyEntity(gone);

            Assert.That(LocalPlayer.Is(_em, Entity.Null), Is.False);
            Assert.That(LocalPlayer.Is(_em, gone), Is.False);
        }
    }
}
