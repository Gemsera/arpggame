using System;

namespace Game.Core.Combat
{
    /// <summary>
    /// Plates for ordinary code: a <see cref="PlateState"/>, the current <see cref="PlateRules"/>, and the
    /// <see cref="PlateMath"/> rules around them. Unlike PlateMath, which clamps bad input in release builds, this always
    /// throws for it.
    /// </summary>
    public sealed class PlatePool
    {
        private PlateState _state;

        /// <summary>Every plate intact. Throws for a negative maximum.</summary>
        public PlatePool(int maximum, PlateRules rules)
        {
            CheckMaximum(maximum);
            _state = PlateMath.Create(maximum);
            Rules = rules;
        }

        /// <summary>The plates as plain data, e.g. to copy into an ECS component.</summary>
        public PlateState State => _state;

        internal ref PlateState StateRef => ref _state;

        /// <summary>Absorb share, strength and regrow time; set from stats when they change.</summary>
        public PlateRules Rules { get; set; }

        public int Maximum => _state.Maximum;
        public int Intact => _state.Intact;
        public double RegrowProgress => _state.RegrowProgress;

        /// <summary>The front plate meets a hit's damage; see <see cref="PlateMath.Absorb"/>. Throws for invalid damage.</summary>
        public PlateResult Absorb(in DamageAmounts damage)
        {
            CheckDamage(damage);
            return PlateMath.Absorb(ref _state, damage, Rules);
        }

        /// <summary>Time passes and plates regrow; see <see cref="PlateMath.Tick"/>. Throws for NaN, infinite or negative seconds.</summary>
        public int Tick(double seconds)
        {
            if (!(seconds >= 0.0) || double.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "Seconds must be finite and 0 or more.");
            return PlateMath.Tick(ref _state, seconds, Rules);
        }

        /// <summary>Changes the number of plates, keeping the share intact; see <see cref="PlateMath.SetMaximum"/>.</summary>
        public void SetMaximum(int maximum)
        {
            CheckMaximum(maximum);
            PlateMath.SetMaximum(ref _state, maximum);
        }

        internal static void CheckDamage(in DamageAmounts damage)
        {
            if (!damage.IsValid)
                throw new ArgumentException($"Damage must be finite and 0 or more for every type; got {damage}.", nameof(damage));
        }

        private static void CheckMaximum(int maximum)
        {
            if (maximum < 0)
                throw new ArgumentOutOfRangeException(nameof(maximum), maximum, "The number of plates must be 0 or more.");
        }

        public override string ToString() => _state.ToString();
    }
}
