using Game.Core.Combat;
using Game.Core.Skills;
using NUnit.Framework;

namespace Game.Combat.Tests
{
    /// <summary>CombatEventMath: damage as clients receive it, and the main type agreeing on both sides.</summary>
    public class CombatEventMathTests
    {
        [Test]
        public void AsSent_RoundsEachTypeToAFloat()
        {
            DamageAmounts sent = CombatEventMath.AsSent(new DamageAmounts(0.1, 2.5, 0, 1e9 + 1, 7));

            Assert.That(sent.Physical, Is.EqualTo((double)0.1f));
            Assert.That(sent.Fire, Is.EqualTo(2.5));
            Assert.That(sent.Cold, Is.EqualTo(0.0));
            Assert.That(sent.Lightning, Is.EqualTo((double)(float)(1e9 + 1)));
            Assert.That(sent.Chaos, Is.EqualTo(7.0));
        }

        [Test]
        public void AsSent_MainType_IsWhatTheClientWorksOutFromTheFloats()
        {
            // 100000000.5 and 100000000.0 differ as doubles but are the same float: the client sees a tie.
            var server = new DamageAmounts(100000000.0, 100000000.5, 0, 0, 0);
            float physical = (float)server.Physical, fire = (float)server.Fire;

            DamageType client = new DamageAmounts(physical, fire, 0f, 0f, 0f).MainType;

            Assert.That(server.MainType, Is.EqualTo(DamageType.Fire));            // full precision
            Assert.That(CombatEventMath.AsSent(server).MainType, Is.EqualTo(client)); // what the server uses
            Assert.That(client, Is.EqualTo(DamageType.Physical));                  // the tie goes to the earlier type
        }
    }
}
