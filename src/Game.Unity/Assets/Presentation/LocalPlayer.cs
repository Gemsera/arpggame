using Game.Combat;
using Unity.Entities;
using Unity.NetCode;

namespace Game.Presentation
{
    /// <summary>Client-side checks for "is this the local player".</summary>
    public static class LocalPlayer
    {
        /// <summary>
        /// True when the entity exists, is a player, and is the local client's own (GhostOwnerIsLocal enabled).
        /// GhostOwnerIsLocal is an enableable component that every owned ghost has, so having it isn't enough: it must
        /// be enabled. Entity.Null (a ghost reference to something gone, or never a ghost) is never local.
        /// </summary>
        public static bool Is(EntityManager entityManager, Entity entity)
        {
            if (entity == Entity.Null || !entityManager.Exists(entity))
                return false;
            if (!entityManager.HasComponent<Player>(entity) || !entityManager.HasComponent<GhostOwnerIsLocal>(entity))
                return false;
            return entityManager.IsComponentEnabled<GhostOwnerIsLocal>(entity);
        }
    }
}
