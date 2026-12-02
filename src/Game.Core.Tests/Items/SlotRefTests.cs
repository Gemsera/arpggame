using System;
using Game.Core.Items;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    /// <summary>SlotRef: a container slot, and the item stat source it packs into.</summary>
    public class SlotRefTests
    {
        [TestCase(0, 0)]
        [TestCase(1, 9)]
        [TestCase(0, 65535)]
        [TestCase(32767, 0)]
        [TestCase(32767, 65535)]
        public void StatSource_RoundTrips(int container, int slot)
        {
            var slotRef = new SlotRef(container, slot);

            StatSource source = slotRef.ToStatSource();
            Assert.That(source.Kind, Is.EqualTo(StatSourceKind.Item));
            Assert.That(source.Id, Is.EqualTo((container << 16) | slot));
            Assert.That(source.Id, Is.GreaterThanOrEqualTo(0));

            Assert.That(SlotRef.TryFromStatSource(source, out SlotRef back), Is.True);
            Assert.That(back, Is.EqualTo(slotRef));
        }

        [Test]
        public void DifferentSlots_GiveDifferentSources()
        {
            Assert.That(new SlotRef(0, 1).ToStatSource(), Is.Not.EqualTo(new SlotRef(1, 0).ToStatSource()));
            Assert.That(new SlotRef(1, 0).ToStatSource(), Is.Not.EqualTo(new SlotRef(0, 65535).ToStatSource()));
        }

        [Test]
        public void TryFromStatSource_RefusesOtherKindsAndNegativeIds()
        {
            Assert.That(SlotRef.TryFromStatSource(new StatSource(StatSourceKind.Passive, 5), out _), Is.False);
            Assert.That(SlotRef.TryFromStatSource(new StatSource(StatSourceKind.Base, 0), out _), Is.False);
            Assert.That(SlotRef.TryFromStatSource(new StatSource(StatSourceKind.Item, -1), out _), Is.False);
        }

        [TestCase(-1, 0)]
        [TestCase(32768, 0)]
        [TestCase(0, -1)]
        [TestCase(0, 65536)]
        public void IndicesOutOfRange_Throw(int container, int slot)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new SlotRef(container, slot));
        }

        [Test]
        public void Equality_AndToString()
        {
            var a = new SlotRef(1, 9);

            Assert.That(a == new SlotRef(1, 9), Is.True);
            Assert.That(a != new SlotRef(9, 1), Is.True);
            Assert.That(a.Equals((object)new SlotRef(1, 9)), Is.True);
            Assert.That(a.GetHashCode(), Is.EqualTo(new SlotRef(1, 9).GetHashCode()));
            Assert.That(a.ToString(), Is.EqualTo("1/9"));
        }
    }
}
