using Game.Core.Skills;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    /// <summary>PresentationMath: when bars show, display rounding, the main damage type and the respawn text.</summary>
    public class PresentationMathTests
    {
        // --- ShowBar ---

        [Test]
        public void ShowBar_FullLifeAndPlates_IsHidden()
        {
            Assert.That(PresentationMath.ShowBar(1f, 3, 3, false), Is.False);
            Assert.That(PresentationMath.ShowBar(1f, 0, 0, false), Is.False);
        }

        [Test]
        public void ShowBar_LifeLost_Shows()
        {
            Assert.That(PresentationMath.ShowBar(0.999f, 0, 0, false), Is.True); // one quantization step
            Assert.That(PresentationMath.ShowBar(0.5f, 2, 2, false), Is.True);
        }

        [Test]
        public void ShowBar_PlateBrokenAtFullLife_Shows()
        {
            Assert.That(PresentationMath.ShowBar(1f, 1, 2, false), Is.True);
        }

        [Test]
        public void ShowBar_Dead_IsHidden()
        {
            Assert.That(PresentationMath.ShowBar(0f, 0, 2, true), Is.False);
            Assert.That(PresentationMath.ShowBar(0.4f, 0, 0, true), Is.False);
        }

        // --- FormatAmount ---

        [TestCase(150.0, "150")]
        [TestCase(12.99, "12")]
        [TestCase(10.0, "10")]
        [TestCase(9.99, "9.9")]
        [TestCase(7.0, "7")]
        [TestCase(7.39, "7.3")]
        [TestCase(1.05, "1")]
        [TestCase(0.15, "0.1")]
        [TestCase(0.1, "0.1")]
        public void FormatAmount_RoundsDown(double value, string expected)
        {
            Assert.That(PresentationMath.FormatAmount(value), Is.EqualTo(expected));
        }

        [TestCase(0.09)]
        [TestCase(0.001)]
        [TestCase(1e-12)]
        public void FormatAmount_AboveZeroBelowATenth_ShowsATenth(double value)
        {
            Assert.That(PresentationMath.FormatAmount(value), Is.EqualTo("0.1"));
        }

        [TestCase(0.0)]
        [TestCase(-3.0)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void FormatAmount_ZeroNegativeOrNotFinite_ShowsZero(double value)
        {
            Assert.That(PresentationMath.FormatAmount(value), Is.EqualTo("0"));
        }

        [Test]
        public void FormatAmount_Float_UsesTheShownDigits()
        {
            Assert.That(PresentationMath.FormatAmount(2.3f), Is.EqualTo("2.3"));   // not 2.2 from 2.2999999
            Assert.That(PresentationMath.FormatAmount(0.05f), Is.EqualTo("0.1"));
            Assert.That(PresentationMath.FormatAmount(48.7f), Is.EqualTo("48"));
        }

        // --- MainDamageType ---

        [Test]
        public void MainDamageType_IsTheLargest()
        {
            Assert.That(PresentationMath.MainDamageType(10f, 30f, 5f, 0f, 0f), Is.EqualTo(DamageType.Fire));
            Assert.That(PresentationMath.MainDamageType(1f, 0f, 0f, 0f, 2f), Is.EqualTo(DamageType.Chaos));
            Assert.That(PresentationMath.MainDamageType(0f, 0f, 9f, 9.5f, 0f), Is.EqualTo(DamageType.Lightning));
        }

        [Test]
        public void MainDamageType_Ties_GoToTheEarlierType()
        {
            Assert.That(PresentationMath.MainDamageType(5f, 5f, 0f, 0f, 0f), Is.EqualTo(DamageType.Physical));
            Assert.That(PresentationMath.MainDamageType(0f, 4f, 4f, 4f, 0f), Is.EqualTo(DamageType.Fire));
            Assert.That(PresentationMath.MainDamageType(0f, 0f, 0f, 3f, 3f), Is.EqualTo(DamageType.Lightning));
        }

        [Test]
        public void MainDamageType_NothingOrNotFinite_IsPhysical()
        {
            Assert.That(PresentationMath.MainDamageType(0f, 0f, 0f, 0f, 0f), Is.EqualTo(DamageType.Physical));
            Assert.That(PresentationMath.MainDamageType(float.NaN, 0f, 0f, 0f, 0f), Is.EqualTo(DamageType.Physical));
            Assert.That(PresentationMath.MainDamageType(0f, float.PositiveInfinity, 0f, 0f, 1f), Is.EqualTo(DamageType.Chaos));
        }

        [Test]
        public void DamageTypeOrder_IsTheFixedOrder()
        {
            Assert.That(PresentationMath.DamageTypeOrder, Is.EqualTo(new[]
                { DamageType.Physical, DamageType.Fire, DamageType.Cold, DamageType.Lightning, DamageType.Chaos }));
        }

        // --- RespawnText ---

        [Test]
        public void RespawnText_CountsDown_ThenWaits()
        {
            Assert.That(PresentationMath.RespawnText(3f), Is.EqualTo("Respawning in 3"));
            Assert.That(PresentationMath.RespawnText(2.46f), Is.EqualTo("Respawning in 2.4"));
            Assert.That(PresentationMath.RespawnText(0.02f), Is.EqualTo("Respawning in 0.1"));
            Assert.That(PresentationMath.RespawnText(0f), Is.EqualTo("Respawning…"));
        }
    }
}
