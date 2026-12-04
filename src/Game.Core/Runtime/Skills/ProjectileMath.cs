using Game.Core.Movement;

namespace Game.Core.Skills
{
    /// <summary>Where a projectile is after one <see cref="ProjectileMath.Step"/>, and whether it's spent.</summary>
    public readonly struct ProjectileStep
    {
        public readonly GroundVector Position;

        /// <summary>How much farther it may fly, in world units; 0 once spent.</summary>
        public readonly float Remaining;

        /// <summary>It has flown its whole distance (or can't fly at all) and should be removed.</summary>
        public readonly bool Expired;

        public ProjectileStep(GroundVector position, float remaining, bool expired)
        {
            Position = position;
            Remaining = remaining;
            Expired = expired;
        }
    }

    /// <summary>
    /// Projectile flight on the ground plane: the launch direction, and straight-line steps that never pass the
    /// skill's maximum distance. Blittable types only, so Burst-compiled systems can call it. No hits here: those come
    /// with collision (U5).
    /// </summary>
    public static class ProjectileMath
    {
        /// <summary>Directions shorter than this (squared) count as no direction.</summary>
        public const float MinLengthSquared = 1e-8f;

        /// <summary>
        /// The unit direction from <paramref name="from"/> toward <paramref name="aim"/>; when the aim is on top of the
        /// caster (or not finite), <paramref name="facing"/> normalized; failing that, +z.
        /// </summary>
        public static GroundVector LaunchDirection(GroundVector from, GroundVector aim, GroundVector facing)
        {
            if (TryNormalize(aim - from, out GroundVector toAim))
                return toAim;
            if (TryNormalize(facing, out GroundVector forward))
                return forward;
            return new GroundVector(0f, 1f);
        }

        /// <summary>
        /// One step: moves speed × delta time along <paramref name="direction"/> (a unit vector), but no farther than
        /// <paramref name="remaining"/>, so the last step stops exactly at the maximum distance. A projectile with nothing
        /// left, a speed not above 0, or a bad direction or position is spent at once, without moving. A delta time not
        /// above 0 changes nothing.
        /// </summary>
        public static ProjectileStep Step(GroundVector position, GroundVector direction, float speed, float remaining,
                                          float deltaTime)
        {
            if (!(remaining > 0f) || float.IsInfinity(remaining) || !(speed > 0f) || float.IsInfinity(speed)
                || !position.IsFinite || !direction.IsFinite || !(direction.LengthSquared >= MinLengthSquared))
                return new ProjectileStep(position, 0f, true);
            if (!(deltaTime > 0f) || float.IsInfinity(deltaTime))
                return new ProjectileStep(position, remaining, false);

            float distance = speed * deltaTime;
            if (!(distance < remaining))
                distance = remaining;

            float left = remaining - distance;
            bool expired = !(left > 0f);
            return new ProjectileStep(position + direction * distance, expired ? 0f : left, expired);
        }

        private static bool TryNormalize(GroundVector v, out GroundVector unit)
        {
            if (!v.IsFinite || !(v.LengthSquared >= MinLengthSquared))
            {
                unit = default;
                return false;
            }
            float length = v.Length;
            unit = new GroundVector(v.X / length, v.Z / length);
            return true;
        }
    }
}
