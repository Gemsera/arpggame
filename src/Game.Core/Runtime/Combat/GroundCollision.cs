using System;
using System.Collections.Generic;
using Game.Core.Movement;

namespace Game.Core.Combat
{
    /// <summary>A body a melee swing could hit: who (a caller's key), where it is in the caller's list, and how far its edge is.</summary>
    public struct TargetCandidate
    {
        /// <summary>A stable key for ties (the entity index in Unity).</summary>
        public int Key;

        /// <summary>The caller's index of this candidate (in its own lists).</summary>
        public int Index;

        /// <summary>Distance from the attacker's centre to the target's edge; 0 when they overlap.</summary>
        public float Distance;

        public TargetCandidate(int key, int index, float distance)
        {
            Key = key;
            Index = index;
            Distance = distance;
        }
    }

    /// <summary>
    /// Hit tests on the ground plane, between circles: a moving circle (a projectile) against a body, and a melee swing's
    /// range and arc against a body. Bodies are circles; height isn't part of it. The per-tick tests use only blittable
    /// types, so Burst-compiled systems can call them.
    /// </summary>
    public static class GroundCollision
    {
        /// <summary>
        /// When a circle of <paramref name="radius"/> moving from <paramref name="start"/> to <paramref name="end"/> first
        /// touches a circle of <paramref name="otherRadius"/> at <paramref name="center"/>: true with <paramref name="t"/>
        /// from 0 (at the start) to 1 (at the end), or false if it doesn't touch on the way (or moves away from it).
        /// Circles already touching at the start hit at t = 0. Negative radii count as 0; non-finite input never hits.
        /// Sweeping the whole step means a fast projectile can't pass through a body between ticks.
        /// </summary>
        public static bool SweepCircle(GroundVector start, GroundVector end, float radius, GroundVector center,
                                       float otherRadius, out float t)
        {
            t = 0f;
            if (!start.IsFinite || !end.IsFinite || !center.IsFinite
                || !GroundVector.IsFiniteNumber(radius) || !GroundVector.IsFiniteNumber(otherRadius))
                return false;

            double sum = Math.Max(radius, 0f) + (double)Math.Max(otherRadius, 0f);
            double fx = start.X - (double)center.X, fz = start.Z - (double)center.Z;
            double c = fx * fx + fz * fz - sum * sum;
            if (c <= 0.0)
                return true; // already touching

            double dx = end.X - (double)start.X, dz = end.Z - (double)start.Z;
            double a = dx * dx + dz * dz;
            if (a < 1e-12)
                return false; // not moving, not touching
            double b = 2.0 * (fx * dx + fz * dz);
            if (b >= 0.0)
                return false; // moving away (or alongside)
            double discriminant = b * b - 4.0 * a * c;
            if (discriminant < 0.0)
                return false; // passes by

            double first = (-b - Math.Sqrt(discriminant)) / (2.0 * a);
            if (first > 1.0)
                return false; // would touch, but not within this step
            t = (float)(first > 0.0 ? first : 0.0);
            return true;
        }

        /// <summary>
        /// True if a melee swing from <paramref name="attacker"/> facing <paramref name="facing"/> reaches a body of
        /// <paramref name="targetRadius"/> at <paramref name="target"/>. Range is measured to the target's edge. A target
        /// counts if any part of its circle is within the arc: the half-arc is widened per target by
        /// asin(radius / distance), clamped to 90 degrees when the target overlaps the attacker. A target right on the
        /// attacker always counts. <paramref name="edgeDistance"/> is the distance to the target's edge (0 when they
        /// overlap), for choosing the closest targets. A zero facing counts as +z.
        /// </summary>
        public static bool InMeleeReach(GroundVector attacker, GroundVector facing, float range, float arcDegrees,
                                        GroundVector target, float targetRadius, out float edgeDistance)
        {
            edgeDistance = 0f;
            if (!attacker.IsFinite || !target.IsFinite || !facing.IsFinite || !(range > 0f) || !(arcDegrees > 0f)
                || !GroundVector.IsFiniteNumber(targetRadius))
                return false;

            double r = Math.Max(targetRadius, 0f);
            double ox = target.X - (double)attacker.X, oz = target.Z - (double)attacker.Z;
            double distance = Math.Sqrt(ox * ox + oz * oz);
            double edge = distance - r;
            edgeDistance = (float)(edge > 0.0 ? edge : 0.0);
            if (edge > range)
                return false;
            if (arcDegrees >= 360f || distance < 1e-9)
                return true;

            double fx = facing.X, fz = facing.Z;
            double facingLength = Math.Sqrt(fx * fx + fz * fz);
            if (facingLength < 1e-9)
            {
                fx = 0.0;
                fz = 1.0;
            }
            else
            {
                fx /= facingLength;
                fz /= facingLength;
            }

            double cos = (ox * fx + oz * fz) / distance;
            double angle = Math.Acos(cos < -1.0 ? -1.0 : (cos > 1.0 ? 1.0 : cos)) * (180.0 / Math.PI);
            double ratio = r / distance;
            double widening = Math.Asin(ratio < 1.0 ? ratio : 1.0) * (180.0 / Math.PI);
            return angle <= arcDegrees * 0.5 + widening;
        }

        /// <summary>
        /// Keeps the <paramref name="maxTargets"/> closest candidates (by edge distance, ties to the lower key), sorted
        /// closest first; fewer than 1 keeps none.
        /// </summary>
        public static void SelectClosest(List<TargetCandidate> candidates, int maxTargets)
        {
            if (candidates == null)
                throw new ArgumentNullException(nameof(candidates));

            candidates.Sort((a, b) =>
            {
                int byDistance = a.Distance.CompareTo(b.Distance);
                return byDistance != 0 ? byDistance : a.Key.CompareTo(b.Key);
            });
            int keep = maxTargets > 0 ? maxTargets : 0;
            if (candidates.Count > keep)
                candidates.RemoveRange(keep, candidates.Count - keep);
        }
    }
}
