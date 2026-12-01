using System;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    public class TagSetTests
    {
        [Test]
        public void Empty_HasNothing()
        {
            TagSet s = TagSet.Empty;

            Assert.That(s.IsEmpty, Is.True);
            Assert.That(s.Count, Is.EqualTo(0));
            Assert.That(s.Contains(0), Is.False);
            Assert.That(s, Is.EqualTo(default(TagSet)));
        }

        [TestCase(0)]
        [TestCase(63)]
        [TestCase(64)]
        [TestCase(127)]
        public void With_SetsOnlyThatBit(int index)
        {
            TagSet s = TagSet.Of(index);

            Assert.That(s.Contains(index), Is.True);
            Assert.That(s.Count, Is.EqualTo(1));
            for (int i = 0; i < TagSet.Capacity; i++)
            {
                if (i != index)
                    Assert.That(s.Contains(i), Is.False, $"bit {i}");
            }
        }

        [Test]
        public void With_IsImmutable()
        {
            TagSet a = TagSet.Of(1);
            TagSet b = a.With(70);

            Assert.That(a.Contains(70), Is.False);
            Assert.That(b.Contains(1) && b.Contains(70), Is.True);
            Assert.That(b.Count, Is.EqualTo(2));
        }

        [Test]
        public void ContainsAll()
        {
            TagSet skill = TagSet.Of(1).With(2).With(100);

            Assert.That(skill.ContainsAll(TagSet.Of(2)), Is.True);
            Assert.That(skill.ContainsAll(TagSet.Of(1).With(100)), Is.True);
            Assert.That(skill.ContainsAll(TagSet.Of(1).With(3)), Is.False);
            Assert.That(skill.ContainsAll(TagSet.Of(101)), Is.False);
            Assert.That(skill.ContainsAll(TagSet.Empty), Is.True);
            Assert.That(TagSet.Empty.ContainsAll(TagSet.Empty), Is.True);
            Assert.That(TagSet.Empty.ContainsAll(TagSet.Of(0)), Is.False);
        }

        [Test]
        public void Overlaps()
        {
            Assert.That(TagSet.Of(1).With(80).Overlaps(TagSet.Of(80)), Is.True);
            Assert.That(TagSet.Of(1).Overlaps(TagSet.Of(2)), Is.False);
            Assert.That(TagSet.Of(1).Overlaps(TagSet.Empty), Is.False);
        }

        [Test]
        public void Union()
        {
            TagSet u = TagSet.Of(1) | TagSet.Of(90);

            Assert.That(u, Is.EqualTo(TagSet.Of(1).With(90)));
            Assert.That(TagSet.Of(5).Union(TagSet.Empty), Is.EqualTo(TagSet.Of(5)));
        }

        [TestCase(-1)]
        [TestCase(128)]
        public void OutOfRange_Throws(int index)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => TagSet.Of(index));
            Assert.Throws<ArgumentOutOfRangeException>(() => TagSet.Empty.Contains(index));
        }

        [Test]
        public void Equality()
        {
            TagSet a = TagSet.Of(3).With(99);
            TagSet b = TagSet.Of(99).With(3);

            Assert.That(a == b, Is.True);
            Assert.That(a != TagSet.Of(3), Is.True);
            Assert.That(a.GetHashCode(), Is.EqualTo(b.GetHashCode()));
        }

        [Test]
        public void ToString_ListsIndices()
        {
            Assert.That(TagSet.Of(2).With(65).ToString(), Is.EqualTo("{2, 65}"));
        }
    }
}