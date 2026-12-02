using System;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    public class StatFormulaTests
    {
        private const double Tol = 1e-12;

        [TestCase(20.0, 1.2)]
        [TestCase(0.0, 1.0)]
        [TestCase(-30.0, 0.7)]
        [TestCase(-100.0, 0.0)]
        [TestCase(-150.0, 0.0)]
        public void MoreMultiplier_ClampsAtZero(double more, double expected)
        {
            Assert.That(StatFormula.MoreMultiplier(more), Is.EqualTo(expected).Within(Tol));
        }

        [TestCase(50.0, 1.0, 1.5)]
        [TestCase(0.0, 1.0, 1.0)]
        [TestCase(50.0, 1.2, 1.8)]
        [TestCase(-150.0, 1.2, 0.0)]
        public void Factor_IsIncreasedTimesMore(double increased, double moreProduct, double expected)
        {
            Assert.That(StatFormula.Factor(increased, moreProduct), Is.EqualTo(expected).Within(Tol));
        }

        [Test]
        public void Final_IsBasePlusFlatTimesFactor()
        {
            // (80 + 20) × 1.5 × 1.2
            Assert.That(StatFormula.Final(100.0, 50.0, 1.2), Is.EqualTo(180.0).Within(Tol));
        }

        [TestCase(39.99, 0, 39.0)]
        [TestCase(40.0, 0, 40.0)]
        [TestCase(12345.67, 0, 12345.0)]
        [TestCase(1.659, 2, 1.65)]
        [TestCase(1.65, 2, 1.65)]
        [TestCase(1.695, 2, 1.69)]
        [TestCase(0.29, 2, 0.29)]   // 0.29 × 100 is 28.999999999999996 in double
        [TestCase(1.5 * 1.1, 2, 1.65)] // 1.6500000000000001
        [TestCase(0.0, 2, 0.0)]
        public void RoundDown_FloorsToDecimals(double value, int decimals, double expected)
        {
            Assert.That(StatFormula.RoundDown(value, decimals), Is.EqualTo(expected).Within(Tol));
        }

        [Test]
        public void RoundDown_EpsilonIsAppliedAfterScaling()
        {
            // Just under a step by much more than the epsilon still rounds down.
            Assert.That(StatFormula.RoundDown(1.6499, 2), Is.EqualTo(1.64).Within(Tol));
            Assert.That(StatFormula.RoundDown(164.9999, 0), Is.EqualTo(164.0).Within(Tol));
        }

        [TestCase(-1)]
        [TestCase(5)]
        public void RoundDown_BadDecimals_Throws(int decimals)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => StatFormula.RoundDown(1.0, decimals));
        }

        [Test]
        public void Widen_KeepsFloatDigits()
        {
            Assert.That(StatFormula.Widen(1.65f), Is.EqualTo(1.65));
            Assert.That(StatFormula.Widen(29.99f), Is.EqualTo(29.99));
            Assert.That(StatFormula.Widen(-10.5f), Is.EqualTo(-10.5));
            Assert.That(StatFormula.Widen(1e20f), Is.EqualTo((double)1e20f)); // too big for decimal: plain cast
        }

        [Test]
        public void Format_StoredFloat_ShowsTheStepItWasRoundedTo()
        {
            float stored = (float)StatFormula.RoundDown(1.65, 2); // 1.6499999762 as a float

            Assert.That(StatFormula.Format(stored, 2), Is.EqualTo("1.65"));
            // The trap Format avoids: rounding the stored float down again loses a step.
            Assert.That(StatFormula.RoundDown(stored, 2), Is.EqualTo(1.64).Within(Tol));
        }

        [TestCase(1.5, 2, "1.50")]
        [TestCase((double)1.99f, 2, "1.99")]
        [TestCase(40.0, 0, "40")]
        [TestCase((double)53.0f, 0, "53")]
        [TestCase(12345.0, 0, "12345")]
        [TestCase((double)0.1f, 4, "0.1000")]
        [TestCase(-5.0, 0, "-5")]
        [TestCase(-0.001, 2, "0.00")] // no "-0.00"
        public void Format_RoundsToNearestWithFixedDecimals(double value, int decimals, string expected)
        {
            Assert.That(StatFormula.Format(value, decimals), Is.EqualTo(expected));
        }

        [TestCase(-1)]
        [TestCase(5)]
        public void Format_BadDecimals_Throws(int decimals)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => StatFormula.Format(1.0, decimals));
        }
    }
}