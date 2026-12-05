using Game.Core.Monsters;
using Unity.Entities;
using Unity.NetCode;

namespace Game.Combat
{
    /// <summary>Server, for debug logs: a short name for a combat entity ("player of NetworkId 1", "zombie Entity(8202:3)").</summary>
    public static class CombatNames
    {
        public static string Describe(World world, Entity entity)
        {
            if (entity == Entity.Null)
                return "nobody";
            EntityManager entityManager = world.EntityManager;
            if (!entityManager.Exists(entity))
                return $"{entity} (gone)";
            if (entityManager.HasComponent<Player>(entity) && entityManager.HasComponent<GhostOwner>(entity))
                return $"player of NetworkId {entityManager.GetComponentData<GhostOwner>(entity).NetworkId}";

            MonsterSystem monsters = world.GetExistingSystemManaged<MonsterSystem>();
            if (monsters != null && monsters.TryGetMonster(entity, out Monster monster))
                return $"{monster.Id} {entity}";
            return entity.ToString();
        }
    }
}
