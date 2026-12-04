using System;
using System.Globalization;

namespace Game.Core.Movement
{
    /// <summary>
    /// A point or a direction on the ground plane: X and Z in world units. Y (up) isn't part of ground movement.
    /// Blittable, so Burst-compiled systems can use it.
    /// </summary>
    public readonly struct GroundVector : IEquatable<GroundVector>
    {
        public readonly float X;
        public readonly float Z;

        public GroundVector(float x, float z)
        {
            X = x;
            Z = z;
        }

        public static GroundVector Zero => default;

        public float LengthSquared => X * X + Z * Z;

        public float Length => (float)Math.Sqrt((double)X * X + (double)Z * Z);

        /// <summary>Both parts are finite numbers (not NaN, not infinite).</summary>
        public bool IsFinite => IsFiniteNumber(X) && IsFiniteNumber(Z);

        public static GroundVector operator +(GroundVector a, GroundVector b) => new GroundVector(a.X + b.X, a.Z + b.Z);
        public static GroundVector operator -(GroundVector a, GroundVector b) => new GroundVector(a.X - b.X, a.Z - b.Z);
        public static GroundVector operator *(GroundVector v, float s) => new GroundVector(v.X * s, v.Z * s);

        public bool Equals(GroundVector other) => X.Equals(other.X) && Z.Equals(other.Z);
        public override bool Equals(object obj) => obj is GroundVector other && Equals(other);
        public override int GetHashCode() => (X.GetHashCode() * 397) ^ Z.GetHashCode();
        public static bool operator ==(GroundVector a, GroundVector b) => a.Equals(b);
        public static bool operator !=(GroundVector a, GroundVector b) => !a.Equals(b);

        public override string ToString()
            => "(" + X.ToString("0.###", CultureInfo.InvariantCulture) + ", " + Z.ToString("0.###", CultureInfo.InvariantCulture) + ")";

        internal static bool IsFiniteNumber(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
