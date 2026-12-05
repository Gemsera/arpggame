using System;

namespace Game.Core.Skills
{
    /// <summary>
    /// How a skill reaches its targets in the world, as numbers: for melee, its range, arc and how many targets one swing
    /// hits; for a projectile, its
    /// speed, radius and how far it flies. Units are world units (1 = 1 metre) and seconds. Blittable, so it can be baked
    /// into ECS components; the fields the type doesn't use are 0.
    /// </summary>
    /// <remarks>
    /// These are the skill's base numbers from data. <see cref="CompiledSkill.Shape"/> carries them through compiling,
    /// where stats (more melee range, faster projectiles) can change them later; the world reads the compiled shape.
    /// </remarks>
    public readonly struct DeliveryShape
    {
        public SkillDelivery Type { get; }

        /// <summary>Melee: from the attacker's centre to the target's edge. 0 for projectiles.</summary>
        public double MeleeRange { get; }

        /// <summary>Melee: the arc in front of the attacker that's hit, above 0 and at most 360 degrees. 0 for projectiles.</summary>
        public double MeleeArcDegrees { get; }

        /// <summary>
        /// Melee: the most targets one swing hits, closest first; 1 or more (1 for a single-target strike, more for a
        /// cleave). 0 for projectiles.
        /// </summary>
        public int MeleeMaxTargets { get; }

        /// <summary>Projectile: world units per second. 0 for melee.</summary>
        public double ProjectileSpeed { get; }

        /// <summary>Projectile: collision radius. 0 for melee.</summary>
        public double ProjectileRadius { get; }

        /// <summary>Projectile: how far it flies before it's gone. 0 for melee.</summary>
        public double ProjectileMaxDistance { get; }

        private DeliveryShape(SkillDelivery type, double meleeRange, double meleeArcDegrees, int meleeMaxTargets,
                              double projectileSpeed, double projectileRadius, double projectileMaxDistance)
        {
            Type = type;
            MeleeRange = meleeRange;
            MeleeArcDegrees = meleeArcDegrees;
            MeleeMaxTargets = meleeMaxTargets;
            ProjectileSpeed = projectileSpeed;
            ProjectileRadius = projectileRadius;
            ProjectileMaxDistance = projectileMaxDistance;
        }

        /// <summary>
        /// How far away the skill can reach a target: the melee range, or the projectile's max distance. Monster AI
        /// uses it as the distance to attack from.
        /// </summary>
        public double Reach => Type == SkillDelivery.Melee ? MeleeRange : ProjectileMaxDistance;

        /// <summary>
        /// A melee shape. Throws for a range that isn't finite and above 0, an arc outside (0, 360], or fewer than 1 target.
        /// </summary>
        public static DeliveryShape Melee(double range, double arcDegrees, int maxTargets = 1)
        {
            string error = CheckMelee(range, arcDegrees, maxTargets);
            if (error != null)
                throw new ArgumentOutOfRangeException(nameof(range), error);
            return new DeliveryShape(SkillDelivery.Melee, range, arcDegrees, maxTargets, 0, 0, 0);
        }

        /// <summary>A projectile shape. Throws unless speed, radius and max distance are all finite and above 0.</summary>
        public static DeliveryShape Projectile(double speed, double radius, double maxDistance)
        {
            string error = CheckProjectile(speed, radius, maxDistance);
            if (error != null)
                throw new ArgumentOutOfRangeException(nameof(speed), error);
            return new DeliveryShape(SkillDelivery.Projectile, 0, 0, 0, speed, radius, maxDistance);
        }

        /// <summary>Null if the melee numbers are usable, otherwise what's wrong with the first bad one.</summary>
        internal static string CheckMelee(double range, double arcDegrees, int maxTargets = 1)
        {
            if (!Positive(range))
                return $"Melee range must be a finite number greater than 0; got {range}.";
            if (!(arcDegrees > 0.0 && arcDegrees <= 360.0))
                return $"Melee arc must be above 0 and at most 360 degrees; got {arcDegrees}.";
            if (maxTargets < 1)
                return $"Melee max targets must be 1 or more; got {maxTargets}.";
            return null;
        }

        /// <summary>Null if the projectile numbers are usable, otherwise what's wrong with the first bad one.</summary>
        internal static string CheckProjectile(double speed, double radius, double maxDistance)
        {
            if (!Positive(speed))
                return $"Projectile speed must be a finite number greater than 0; got {speed}.";
            if (!Positive(radius))
                return $"Projectile radius must be a finite number greater than 0; got {radius}.";
            if (!Positive(maxDistance))
                return $"Projectile max distance must be a finite number greater than 0; got {maxDistance}.";
            return null;
        }

        private static bool Positive(double v) => v > 0.0 && !double.IsInfinity(v);

        public override string ToString()
            => Type == SkillDelivery.Melee
                ? $"melee, range {MeleeRange}, arc {MeleeArcDegrees}°, up to {MeleeMaxTargets} target(s)"
                : $"projectile, speed {ProjectileSpeed}, radius {ProjectileRadius}, max distance {ProjectileMaxDistance}";
    }
}
