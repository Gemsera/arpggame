using Game.Core.Combat;
using Game.Core.Movement;

namespace Game.Core.Monsters
{
    /// <summary>
    /// A monster's decisions on the ground plane, as pure functions: whom it notices, which candidate it prefers, when it
    /// gives up, and where it walks while chasing. The server runs them every tick; nothing here keeps state.
    /// </summary>
    /// <remarks>
    /// The per-tick functions use only blittable types (floats, <see cref="GroundVector"/>, <see cref="MoveIntent"/>),
    /// so Burst-compiled systems can call them. <see cref="LeashRadius"/> and <see cref="Reach"/> read definitions and
    /// run when a monster's numbers are (re)computed. No line of sight yet, and only the first skill's reach counts.
    /// </remarks>
    public static class MonsterAI
    {
        // --- per tick ---

        /// <summary>
        /// True if the monster at <paramref name="self"/> notices a player at <paramref name="candidate"/>: within its aggro
        /// radius (the edge counts). A monster without an aggro radius (0) never notices anyone; non-finite positions never
        /// count.
        /// </summary>
        public static bool CanNotice(GroundVector self, GroundVector candidate, float aggroRadius)
        {
            if (!(aggroRadius > 0f) || !self.IsFinite || !candidate.IsFinite)
                return false;
            float distanceSquared = (candidate - self).LengthSquared;
            return distanceSquared <= aggroRadius * aggroRadius;
        }

        /// <summary>
        /// True if a candidate is a better target than the best so far: there's no best yet, or it's closer, or it's as
        /// close and has the lower key (the entity index in Unity), so the choice never depends on iteration order.
        /// </summary>
        public static bool IsBetterTarget(float candidateDistanceSquared, int candidateKey,
                                          bool hasBest, float bestDistanceSquared, int bestKey)
        {
            if (!hasBest)
                return true;
            if (candidateDistanceSquared < bestDistanceSquared)
                return true;
            return candidateDistanceSquared == bestDistanceSquared && candidateKey < bestKey;
        }

        /// <summary>
        /// True if the monster should drop its target: the target is farther than the leash (the edge doesn't), or a
        /// position isn't finite. A leash of 0 or less means "never drops" (no leash known, e.g. rules built in code).
        /// </summary>
        public static bool ShouldDrop(GroundVector self, GroundVector target, float leashRadius)
        {
            if (!self.IsFinite || !target.IsFinite)
                return true;
            if (!(leashRadius > 0f))
                return false;
            float distanceSquared = (target - self).LengthSquared;
            return distanceSquared > leashRadius * leashRadius;
        }

        /// <summary>
        /// Where the monster walks while chasing: toward a point on the line to the target,
        /// <paramref name="approachDistance"/> short of it. No intent once it's that close or closer (it stands and, from
        /// U4, uses its skill), or when a position isn't finite. An approach distance of 0 or less walks right up to the
        /// target.
        /// </summary>
        public static MoveIntent ChaseIntent(GroundVector self, GroundVector target, float approachDistance)
        {
            if (!self.IsFinite || !target.IsFinite)
                return MoveIntent.None;

            float stopAt = approachDistance > 0f ? approachDistance : 0f;
            GroundVector offset = target - self;
            float distance = offset.Length;
            if (!GroundVector.IsFiniteNumber(distance) || distance <= stopAt)
                return MoveIntent.None;

            return MoveIntent.To(target - offset * (stopAt / distance));
        }

        /// <summary>
        /// True if the target is within reach (the edge counts): close enough to use the skill. U4 uses this to start a
        /// cast; the chase stops a little inside it (<see cref="ApproachDistance"/>).
        /// </summary>
        public static bool InReach(GroundVector self, GroundVector target, float reach)
        {
            if (!(reach > 0f) || !self.IsFinite || !target.IsFinite)
                return false;
            return (target - self).LengthSquared <= reach * reach;
        }

        // --- numbers, when a monster is set up or changes ---

        /// <summary>
        /// How close a chasing monster comes: its reach × the rules' approach fraction. Rules without monster AI numbers
        /// (built in code) use the full reach.
        /// </summary>
        public static double ApproachDistance(double reach, in MonsterAIRules rules)
        {
            if (!(reach > 0.0) || double.IsInfinity(reach))
                return 0.0;
            return rules.IsEmpty ? reach : reach * rules.ApproachFraction;
        }

        /// <summary>
        /// A monster's leash: its own deaggro radius if data gives one, otherwise its aggro radius × the rules' deaggro
        /// multiplier. 0 for a monster that never aggroes, and for rules without monster AI numbers (then
        /// <see cref="ShouldDrop"/> never drops).
        /// </summary>
        public static double LeashRadius(MonsterDefinition definition, in MonsterAIRules rules)
        {
            if (definition == null)
                throw new System.ArgumentNullException(nameof(definition));
            if (!definition.Aggroes)
                return 0.0;
            if (definition.DeaggroRadius > 0.0)
                return definition.DeaggroRadius;
            return rules.IsEmpty ? 0.0 : definition.AggroRadius * rules.DeaggroMultiplier;
        }

        /// <summary>The reach the AI uses: the first skill's (<see cref="Game.Core.Skills.DeliveryShape.Reach"/>), 0 with no skills.</summary>
        public static double Reach(MonsterDefinition definition)
        {
            if (definition == null)
                throw new System.ArgumentNullException(nameof(definition));
            return definition.Skills.Count > 0 ? definition.Skills[0].Skill.Shape.Reach : 0.0;
        }
    }
}
