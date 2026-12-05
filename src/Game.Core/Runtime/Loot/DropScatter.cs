using System;
using Game.Core.Movement;

namespace Game.Core.Loot
{
    /// <summary>
    /// Where a death's drops land: the first on the death point, the rest on a sunflower spiral around it (each the
    /// golden angle further round, at a radius growing with the square root of its number), so any number of drops is
    /// spread evenly and no two land closer than the spacing. The same inputs always give the same positions.
    /// </summary>
    /// <remarks>
    /// There is no navmesh or wall check yet: drops near a wall can land inside it. The spacing comes from the combat
    /// rules' "loot" section and is a placeholder.
    /// </remarks>
    public static class DropScatter
    {
        /// <summary>The golden angle in radians, π(3 − √5): about 137.5°.</summary>
        public static readonly double GoldenAngle = Math.PI * (3.0 - Math.Sqrt(5.0));

        /// <summary>
        /// The position of drop number <paramref name="index"/> (0 first) around <paramref name="centre"/>, turned by
        /// <paramref name="startAngle"/> radians so piles don't all look the same.
        /// </summary>
        /// <param name="spacing">The closest two drops can be; finite and above 0.</param>
        public static GroundVector Position(GroundVector centre, int index, double spacing, double startAngle = 0.0)
        {
            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(index), index, "Index must be 0 or more.");
            if (!(spacing > 0.0) || double.IsInfinity(spacing))
                throw new ArgumentOutOfRangeException(nameof(spacing), spacing, "Spacing must be a finite number above 0.");
            if (index == 0)
                return centre;

            double radius = spacing * Math.Sqrt(index);
            double angle = startAngle + index * GoldenAngle;
            return new GroundVector(centre.X + (float)(radius * Math.Cos(angle)),
                                    centre.Z + (float)(radius * Math.Sin(angle)));
        }

        /// <summary>The positions of <paramref name="count"/> drops (see <see cref="Position"/>).</summary>
        public static GroundVector[] Positions(GroundVector centre, int count, double spacing, double startAngle = 0.0)
        {
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count), count, "Count must be 0 or more.");
            var positions = new GroundVector[count];
            for (int i = 0; i < count; i++)
                positions[i] = Position(centre, i, spacing, startAngle);
            return positions;
        }
    }
}
