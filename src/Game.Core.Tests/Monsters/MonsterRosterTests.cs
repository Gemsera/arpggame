using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Loot;
using Game.Core.Monsters;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Monsters
{
    /// <summary>MonsterRoster: the VersionedRoster wrapper for monsters reports new and changed monsters.</summary>
    public class MonsterRosterTests
    {
        private static readonly StatSource Buff = new StatSource(StatSourceKind.Buff, 1);

        private static GameData _data = null!;

        [OneTimeSetUp]
        public void LoadData() => _data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

        private static Monster NewMonster() => new Monster(_data, _data.Monsters[0].Id, 1, MonsterRarity.Normal);

        private static List<KeyValuePair<int, Monster>> Collect(MonsterRoster<int> roster)
        {
            var changed = new List<KeyValuePair<int, Monster>>();
            roster.CollectChanged(changed);
            return changed;
        }

        [Test]
        public void NewMonster_IsReportedOnce_ThenOnlyWhenItChanges()
        {
            var roster = new MonsterRoster<int>();
            Monster monster = NewMonster();
            roster.Add(1, monster);

            Assert.That(Collect(roster), Has.Count.EqualTo(1));
            Assert.That(Collect(roster), Is.Empty);

            monster.SetStatSource(Buff, new[] { StatGrant.Plain(_data.Stats.GetIndex("movement_speed_increased_percent"), -30f) });

            List<KeyValuePair<int, Monster>> changed = Collect(roster);
            Assert.That(changed, Has.Count.EqualTo(1));
            Assert.That(changed[0].Value, Is.SameAs(monster));
        }

        [Test]
        public void Add_Remove_TryGet()
        {
            var roster = new MonsterRoster<int>();
            Monster monster = NewMonster();
            roster.Add(4, monster);

            Assert.That(roster.Contains(4), Is.True);
            Assert.That(roster.TryGet(4, out Monster? found), Is.True);
            Assert.That(found, Is.SameAs(monster));
            Assert.Throws<ArgumentException>(() => roster.Add(4, NewMonster()));
            Assert.That(roster.Remove(4), Is.True);
            Assert.That(roster.Count, Is.EqualTo(0));
        }
    }
}
