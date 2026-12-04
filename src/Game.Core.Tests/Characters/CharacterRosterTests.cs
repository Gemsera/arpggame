using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Characters
{
    /// <summary>CharacterRoster: characters by key, and reporting only those that changed since the last ask.</summary>
    public class CharacterRosterTests
    {
        private static readonly StatSource Buff = new StatSource(StatSourceKind.Buff, 1);

        private static GameData _data = null!;

        [OneTimeSetUp]
        public void LoadData() => _data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

        private static Character NewCharacter() => new Character(_data, _data.CharacterClasses[0].Id, 1);

        private static List<KeyValuePair<int, Character>> Collect(CharacterRoster<int> roster)
        {
            var changed = new List<KeyValuePair<int, Character>>();
            roster.CollectChanged(changed);
            return changed;
        }

        private static void Change(Character character)
            => character.SetStatSource(Buff, new[] { StatGrant.Plain(_data.Stats.GetIndex("movement_speed_increased_percent"), 10f) });

        [Test]
        public void Add_ThenTryGet_ReturnsTheCharacter()
        {
            var roster = new CharacterRoster<int>();
            Character character = NewCharacter();

            roster.Add(7, character);

            Assert.That(roster.Count, Is.EqualTo(1));
            Assert.That(roster.Contains(7), Is.True);
            Assert.That(roster.TryGet(7, out Character? found), Is.True);
            Assert.That(found, Is.SameAs(character));
            Assert.That(roster.TryGet(8, out Character? missing), Is.False);
            Assert.That(missing, Is.Null);
        }

        [Test]
        public void Add_SameKeyTwice_Throws()
        {
            var roster = new CharacterRoster<int>();
            roster.Add(1, NewCharacter());

            Assert.Throws<ArgumentException>(() => roster.Add(1, NewCharacter()));
        }

        [Test]
        public void Add_NullCharacter_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new CharacterRoster<int>().Add(1, null!));
        }

        [Test]
        public void Remove_ForgetsTheKey_AndReportsWhetherItWasThere()
        {
            var roster = new CharacterRoster<int>();
            roster.Add(1, NewCharacter());

            Assert.That(roster.Remove(1), Is.True);
            Assert.That(roster.Remove(1), Is.False);
            Assert.That(roster.Contains(1), Is.False);
            Assert.That(roster.Count, Is.EqualTo(0));
            Assert.That(Collect(roster), Is.Empty);
        }

        [Test]
        public void NewCharacters_AreReportedOnce()
        {
            var roster = new CharacterRoster<int>();
            roster.Add(1, NewCharacter());
            roster.Add(2, NewCharacter());

            Assert.That(Collect(roster).Select(p => p.Key), Is.EquivalentTo(new[] { 1, 2 }));
            Assert.That(Collect(roster), Is.Empty);
        }

        [Test]
        public void ChangedCharacter_IsReported_OthersAreNot()
        {
            var roster = new CharacterRoster<int>();
            Character first = NewCharacter();
            Character second = NewCharacter();
            roster.Add(1, first);
            roster.Add(2, second);
            Collect(roster);

            Change(second);

            List<KeyValuePair<int, Character>> changed = Collect(roster);
            Assert.That(changed, Has.Count.EqualTo(1));
            Assert.That(changed[0].Key, Is.EqualTo(2));
            Assert.That(changed[0].Value, Is.SameAs(second));
            Assert.That(Collect(roster), Is.Empty);
        }

        [Test]
        public void CollectChanged_ClearsTheListFirst()
        {
            var roster = new CharacterRoster<int>();
            var changed = new List<KeyValuePair<int, Character>> { new KeyValuePair<int, Character>(99, NewCharacter()) };

            roster.CollectChanged(changed);

            Assert.That(changed, Is.Empty);
        }

        [Test]
        public void CollectChanged_NullList_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new CharacterRoster<int>().CollectChanged(null!));
        }

        [Test]
        public void ReAddedKey_CountsAsNew()
        {
            var roster = new CharacterRoster<int>();
            roster.Add(1, NewCharacter());
            Collect(roster);
            roster.Remove(1);
            Character replacement = NewCharacter();

            roster.Add(1, replacement);

            List<KeyValuePair<int, Character>> changed = Collect(roster);
            Assert.That(changed, Has.Count.EqualTo(1));
            Assert.That(changed[0].Value, Is.SameAs(replacement));
        }
    }
}
