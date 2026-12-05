using Game.Core.Combat;
using Game.Core.Stats;
using Unity.Entities;

namespace Game.Combat
{
    /// <summary>
    /// Writes an entity's fight numbers from its Game.Core stats, whenever the character or monster changes: the defences
    /// and plate rules, the body radius, and the maximums of life and plates. Current life and plates stay what the fight
    /// made them, keeping the same fraction (<see cref="LifeMath.SetMaximum"/>, <see cref="PlateMath.SetMaximum"/>); a new
    /// entity starts full.
    /// </summary>
    public static class CombatBake
    {
        public static void Apply(EntityManager entityManager, Entity entity, CompiledStats stats, in CombatStatIndices indices,
                                 float bodyRadius)
        {
            if (!entityManager.HasComponent<CombatLife>(entity))
                return;

            CombatLife life = entityManager.GetComponentData<CombatLife>(entity);
            LifeMath.SetMaximum(ref life.Life, CombatStatIndices.Read(stats, indices.MaximumLife));
            int plates = PlateRules.CountFrom(stats, indices);
            PlateMath.SetMaximum(ref life.Plates, plates);
            life.HasPlates = plates > 0;
            entityManager.SetComponentData(entity, life);

            entityManager.SetComponentData(entity, new CombatDefences
            {
                Defences = DefenderDefences.From(stats, indices),
                PlateRules = PlateRules.From(stats, indices),
            });

            if (entityManager.HasComponent<Body>(entity))
                entityManager.SetComponentData(entity, new Body { Radius = bodyRadius > 0f ? bodyRadius : 0f });
        }
    }
}
