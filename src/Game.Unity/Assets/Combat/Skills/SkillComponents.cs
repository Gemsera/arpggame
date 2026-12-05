using Game.Core.Combat;
using Game.Core.Movement;
using Game.Core.Skills;
using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;

namespace Game.Combat
{
    /// <summary>
    /// The timing and delivery numbers of the skill an entity uses (its first skill), written by the server from its
    /// <see cref="CompiledSkill"/> whenever the character or monster changes. The use time and release fraction are
    /// ghost fields, so the owning client predicts uses with exactly the server's numbers; the rest is for the server.
    /// </summary>
    [GhostComponent(SendTypeOptimization = GhostSendType.OnlyPredictedClients)]
    public struct SkillTiming : IComponentData
    {
        /// <summary>Seconds per use; 0 when the entity has no usable skill.</summary>
        [GhostField] public float UseTime;

        /// <summary>When in a use it releases, as a fraction of the use time.</summary>
        [GhostField] public float ReleaseFraction;

        /// <summary>Server: the skill's index in the game data's skills (runtime only); -1 for none.</summary>
        public int SkillIndex;

        public SkillDelivery Delivery;
        public float MeleeRange;
        public float MeleeArcDegrees;
        public int MeleeMaxTargets;
        public float ProjectileSpeed;
        public float ProjectileRadius;
        public float ProjectileMaxDistance;

        public bool CanUse => UseTime > 0f;

        /// <summary>No skill: can't be used.</summary>
        public static SkillTiming None => new SkillTiming { SkillIndex = -1 };

        /// <summary>
        /// The numbers of a compiled skill. An unusable skill (an attack without a weapon, a spell without a cast time)
        /// gets a use time of 0, so it never starts.
        /// </summary>
        public static SkillTiming From(CompiledSkill skill, in SkillUseRules rules)
        {
            if (skill == null)
                return None;

            DeliveryShape shape = skill.Shape;
            return new SkillTiming
            {
                UseTime = skill.Usable ? SkillUseMath.UseTime(skill.UsesPerSecond) : 0f,
                ReleaseFraction = (float)SkillUseMath.ReleaseFraction(skill.Skill, rules),
                SkillIndex = skill.Skill.Index,
                Delivery = shape.Type,
                MeleeRange = (float)shape.MeleeRange,
                MeleeArcDegrees = (float)shape.MeleeArcDegrees,
                MeleeMaxTargets = shape.MeleeMaxTargets,
                ProjectileSpeed = (float)shape.ProjectileSpeed,
                ProjectileRadius = (float)shape.ProjectileRadius,
                ProjectileMaxDistance = (float)shape.ProjectileMaxDistance,
            };
        }
    }

    /// <summary>
    /// The skill use in progress, if any: Game.Core's <see cref="SkillUseState"/> as ghost fields, so the owning client
    /// predicts it (and rolls it back) like the transform. Monsters have it too; they aren't predicted, so for them
    /// it stays on the server.
    /// </summary>
    [GhostComponent(SendTypeOptimization = GhostSendType.OnlyPredictedClients)]
    public struct SkillUse : IComponentData
    {
        [GhostField] public float Remaining;
        [GhostField] public float Duration;
        [GhostField] public bool Released;

        /// <summary>The ground point (x, z) locked when the use started.</summary>
        [GhostField] public float2 Aim;

        /// <summary>
        /// Server only, not replicated: how many uses released this tick (more than one only for skills faster than the
        /// tick). Set by <see cref="SkillUseSystem"/>, handled and cleared by <see cref="SkillReleaseSystem"/> in the
        /// same tick.
        /// </summary>
        public byte ReleasesThisTick;

        public bool IsBusy => Remaining > 0f;

        public SkillUseState ToState() => new SkillUseState
        {
            Remaining = Remaining,
            Duration = Duration,
            Released = Released,
            Aim = GroundConvert.ToGround(Aim),
        };

        public void SetState(in SkillUseState state)
        {
            Remaining = state.Remaining;
            Duration = state.Duration;
            Released = state.Released;
            Aim = GroundConvert.ToFloat2(state.Aim);
        }
    }

    /// <summary>
    /// Server only: the hit the entity's skill makes now (Game.Core's <see cref="AttackerHit"/>: damage ranges, crit,
    /// accuracy), written with <see cref="SkillTiming"/> whenever the character or monster changes. A projectile copies
    /// it at release as a snapshot, so it keeps the damage it was cast with even if the caster changes gear, dies or
    /// leaves before it lands. Stripped from clients.
    /// </summary>
    [GhostComponent(PrefabType = GhostPrefabType.Server)]
    public struct SkillHit : IComponentData
    {
        public AttackerHit Hit;

        /// <summary>False when the entity has no usable skill: <see cref="Hit"/> is empty.</summary>
        public bool HasHit;

        /// <summary>No hit.</summary>
        public static SkillHit None => default;

        /// <summary>The hit of a compiled skill; none for no skill or an unusable one.</summary>
        public static SkillHit From(CompiledSkill skill)
            => skill != null && skill.Usable ? new SkillHit { Hit = AttackerHit.FromSkill(skill), HasHit = true } : None;
    }

    /// <summary>
    /// Server only: a monster's wish to use its skill, written by <see cref="MonsterAISystem"/> when its target is in
    /// reach and read (then cleared) by <see cref="SkillUseSystem"/> on the next tick.
    /// </summary>
    [GhostComponent(PrefabType = GhostPrefabType.Server)]
    public struct MonsterSkillRequest : IComponentData
    {
        public bool Wants;

        /// <summary>The target's ground position (x, z) when the request was made: moving players can dodge.</summary>
        public float2 Aim;
    }
}
