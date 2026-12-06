using NUnit.Framework;
using Unity.Collections;

namespace Game.Combat.Tests
{
    /// <summary>DevRpcText: what fits a dev RPC, cutting long replies, and the "off" answer for each kind of server.</summary>
    public class DevRpcTextTests
    {
        [Test]
        public void Fits_CountsUtf8Bytes()
        {
            Assert.That(DevRpcText.Fits(new string('a', DevRpcText.MaxBytes)), Is.True);
            Assert.That(DevRpcText.Fits(new string('a', DevRpcText.MaxBytes + 1)), Is.False);
            Assert.That(DevRpcText.Fits(new string('é', 255)), Is.False, "2 bytes each: 510");
            Assert.That(DevRpcText.Fits(null), Is.True);
        }

        [Test]
        public void MaxBytes_IsWhatTheFixedStringHolds()
        {
            Assert.That(DevRpcText.MaxBytes, Is.EqualTo(new FixedString512Bytes().Capacity));
        }

        [Test]
        public void ToFixed_KeepsShortText_AndCutsLongTextToFit()
        {
            Assert.That(DevRpcText.ToFixed("gave life_ring").ToString(), Is.EqualTo("gave life_ring"));
            Assert.That(DevRpcText.ToFixed(null).ToString(), Is.EqualTo(""));

            FixedString512Bytes cut = DevRpcText.ToFixed(new string('x', 2000));
            Assert.That(cut.Length, Is.EqualTo(DevRpcText.MaxBytes));
        }

        [Test]
        public void Off_SaysTheyAreOff_AndHowToTurnThemOn()
        {
            Assert.That(DevRpcText.Off(true, false), Does.StartWith("dev commands are off on this server").And.Contains("Allow Dev Commands"));
            Assert.That(DevRpcText.Off(false, true), Does.StartWith("dev commands are off on this server").And.Contains("-allow-dev-commands"));
            Assert.That(DevRpcText.Off(false, false), Does.StartWith("dev commands are off on this server").And.Contains("release"));
        }
    }
}
