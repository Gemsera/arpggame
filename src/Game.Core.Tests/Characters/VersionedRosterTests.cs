using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Characters;
using NUnit.Framework;

namespace Game.Core.Tests.Characters
{
    /// <summary>VersionedRoster: items by key, and reporting only those added or changed since the last ask.</summary>
    public class VersionedRosterTests
    {
        private sealed class Thing
        {
            public int Version;
        }

        private static VersionedRoster<int, Thing> NewRoster() => new VersionedRoster<int, Thing>(t => t.Version, "thing");

        private static List<KeyValuePair<int, Thing>> Collect(VersionedRoster<int, Thing> roster)
        {
            var changed = new List<KeyValuePair<int, Thing>>();
            roster.CollectChanged(changed);
            return changed;
        }

        [Test]
        public void Add_TryGet_Contains_Remove()
        {
            VersionedRoster<int, Thing> roster = NewRoster();
            var thing = new Thing();

            roster.Add(3, thing);

            Assert.That(roster.Count, Is.EqualTo(1));
            Assert.That(roster.Contains(3), Is.True);
            Assert.That(roster.TryGet(3, out Thing? found), Is.True);
            Assert.That(found, Is.SameAs(thing));
            Assert.That(roster.TryGet(4, out Thing? missing), Is.False);
            Assert.That(missing, Is.Null);
            Assert.That(roster.Remove(3), Is.True);
            Assert.That(roster.Remove(3), Is.False);
            Assert.That(roster.Count, Is.EqualTo(0));
        }

        [Test]
        public void Add_SameKeyTwice_Throws_NamingTheItem()
        {
            VersionedRoster<int, Thing> roster = NewRoster();
            roster.Add(1, new Thing());

            var e = Assert.Throws<ArgumentException>(() => roster.Add(1, new Thing()));
            Assert.That(e!.Message, Does.Contain("thing"));
        }

        [Test]
        public void BadArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => _ = new VersionedRoster<int, Thing>(null!));
            Assert.Throws<ArgumentNullException>(() => NewRoster().Add(1, null!));
            Assert.Throws<ArgumentNullException>(() => NewRoster().CollectChanged(null!));
        }

        [Test]
        public void NewItems_AreReportedOnce()
        {
            VersionedRoster<int, Thing> roster = NewRoster();
            roster.Add(1, new Thing());
            roster.Add(2, new Thing());

            Assert.That(Collect(roster).Select(p => p.Key), Is.EquivalentTo(new[] { 1, 2 }));
            Assert.That(Collect(roster), Is.Empty);
        }

        [Test]
        public void ChangedVersion_IsReported_OthersAreNot()
        {
            VersionedRoster<int, Thing> roster = NewRoster();
            var a = new Thing();
            var b = new Thing();
            roster.Add(1, a);
            roster.Add(2, b);
            Collect(roster);

            b.Version = 5;

            List<KeyValuePair<int, Thing>> changed = Collect(roster);
            Assert.That(changed, Has.Count.EqualTo(1));
            Assert.That(changed[0].Key, Is.EqualTo(2));
            Assert.That(changed[0].Value, Is.SameAs(b));
            Assert.That(Collect(roster), Is.Empty);
        }

        [Test]
        public void VersionGoingBack_StillCountsAsAChange()
        {
            VersionedRoster<int, Thing> roster = NewRoster();
            var thing = new Thing { Version = 3 };
            roster.Add(1, thing);
            Collect(roster);

            thing.Version = 2;

            Assert.That(Collect(roster), Has.Count.EqualTo(1));
        }

        [Test]
        public void CollectChanged_ClearsTheListFirst()
        {
            var changed = new List<KeyValuePair<int, Thing>> { new KeyValuePair<int, Thing>(9, new Thing()) };

            NewRoster().CollectChanged(changed);

            Assert.That(changed, Is.Empty);
        }

        [Test]
        public void ReAddedKey_CountsAsNew()
        {
            VersionedRoster<int, Thing> roster = NewRoster();
            roster.Add(1, new Thing());
            Collect(roster);
            roster.Remove(1);
            var replacement = new Thing();

            roster.Add(1, replacement);

            List<KeyValuePair<int, Thing>> changed = Collect(roster);
            Assert.That(changed, Has.Count.EqualTo(1));
            Assert.That(changed[0].Value, Is.SameAs(replacement));
        }
    }
}
