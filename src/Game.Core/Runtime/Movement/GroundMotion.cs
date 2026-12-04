using System;
using Game.Core.Combat;
using Game.Core.Stats;

namespace Game.Core.Movement
{
    /// <summary>
    /// Ground movement from a <see cref="MoveIntent"/>, shared by client prediction and the server so both compute
    /// exactly the same step. No collision or pathfinding yet: a flat, open plane.
    /// </summary>
    /// <remarks>
    /// <see cref="Step"/> and <see cref="ClampDirection"/> use only blittable types and no managed objects, so
    /// Burst-compiled systems can call them. <see cref="SpeedFrom"/> reads compiled stats and runs on the server's
    /// main thread.
    /// </remarks>
    public static class GroundMotion
    {
        /// <summary>
        /// One movement step. Returns the new position; returns the position unchanged when there's nothing to do:
        /// no intent, speed or delta time not above 0 (or not finite), a non-finite intent or position.
        /// A direction longer than 1 is clamped to 1; a shorter one moves proportionally slower.
        /// A target is approached in a straight line and reached exactly, never overshot.
        /// </summary>
        public static GroundVector Step(GroundVector position, in MoveIntent intent, float speed, float deltaTime)
        {
            if (!position.IsFinite || !(speed > 0f) || !(deltaTime > 0f))
                return position;

            float maxDistance = speed * deltaTime;
            if (!GroundVector.IsFiniteNumber(maxDistance))
                return position;

            switch (intent.Kind)
            {
                case MoveIntentKind.Direction:
                {
                    GroundVector direction = ClampDirection(intent.Value);
                    return position + direction * maxDistance;
                }
                case MoveIntentKind.Target:
                {
                    GroundVector target = intent.Value;
                    if (!target.IsFinite)
                        return position;
                    GroundVector offset = target - position;
                    float distance = offset.Length;
                    if (!GroundVector.IsFiniteNumber(distance))
                        return position;
                    if (distance <= maxDistance)
                        return target;
                    return position + offset * (maxDistance / distance);
                }
                default:
                    return position;
            }
        }

        /// <summary>
        /// A direction made safe to move along: non-finite gives zero, longer than 1 is scaled to length 1,
        /// 1 or shorter is kept as it is.
        /// </summary>
        public static GroundVector ClampDirection(GroundVector direction)
        {
            if (!direction.IsFinite)
                return GroundVector.Zero;

            float lengthSquared = direction.LengthSquared;
            if (lengthSquared <= 1f)
                return direction;

            if (float.IsInfinity(lengthSquared))
            {
                // Too long to square in a float: scale down first, then normalize.
                float largest = Math.Max(Math.Abs(direction.X), Math.Abs(direction.Z));
                direction = new GroundVector(direction.X / largest, direction.Z / largest);
            }

            float length = direction.Length;
            return new GroundVector(direction.X / length, direction.Z / length);
        }

        /// <summary>
        /// Movement speed in world units per second, from the movement_speed stat. A registry without the stat
        /// (index -1), a negative or a non-finite value all give 0: the owner can't move.
        /// </summary>
        public static float SpeedFrom(CompiledStats stats, in CombatStatIndices indices)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));

            double value = CombatStatIndices.Read(stats, indices.MovementSpeed);
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0)
                return 0f;

            float speed = (float)value;
            return GroundVector.IsFiniteNumber(speed) ? speed : 0f;
        }
    }
}
