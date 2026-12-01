using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    public class StatJsonReaderTests
    {
        // Tests write JSON with single quotes for readability; J() swaps them for double quotes.
        private static string J(string s) => s.Replace('\'', '"');

        private static IReadOnlyList<StatRecord> Read(string json) => StatJsonReader.Read(J(json), "stats.json");

        private static DataLoadException ReadFails(string json)
            => Assert.Throws<DataLoadException>(() => Read(json));

        [Test]
        public void ReadsEntries_InFileOrder()
        {
            var records = Read(
                "{'stats': [" +
                "  {'id': 'life', 'kind': 'flat', 'stage': 'defences'}," +
                "  {'id': 'life_inc', 'kind': 'increased', 'stage': 'defences', 'target': 'life'}" +
                "]}");

            Assert.That(records, Has.Count.EqualTo(2));
            Assert.That(records[0].Id, Is.EqualTo("life"));
            Assert.That(records[0].Kind, Is.EqualTo("flat"));
            Assert.That(records[0].Stage, Is.EqualTo("defences"));
            Assert.That(records[0].Target, Is.Null);
            Assert.That(records[1].Target, Is.EqualTo("life"));
        }

        [Test]
        public void Source_IncludesEntryLine()
        {
            var records = Read("{\n'stats': [\n{'id': 'life', 'kind': 'flat', 'stage': 'defences'}\n]}");
            Assert.That(records[0].Source, Is.EqualTo("stats.json:3"));
        }

        [Test]
        public void NullTarget_IsAllowed()
        {
            var records = Read("{'stats': [{'id': 'life', 'kind': 'flat', 'stage': 'defences', 'target': null}]}");
            Assert.That(records[0].Target, Is.Null);
        }

        [Test]
        public void EmptyArray_ReadsNothing()
        {
            Assert.That(Read("{'stats': []}"), Is.Empty);
        }

        [Test]
        public void DateLikeStrings_StayVerbatim()
        {
            var records = Read("{'stats': [{'id': '2026-01-01T00:00:00', 'kind': 'flat', 'stage': 'defences'}]}");
            Assert.That(records[0].Id, Is.EqualTo("2026-01-01T00:00:00"));
        }

        [Test]
        public void Comments_AreAllowed()
        {
            var records = Read("// core stats\n{'stats': [{'id': 'life', 'kind': 'flat', 'stage': 'defences'}]} // end");
            Assert.That(records, Has.Count.EqualTo(1));
        }

        [TestCase("{'stats': [")]
        [TestCase("{'stats': []} {}")]
        [TestCase("")]
        public void InvalidJson_Fails(string json)
        {
            var ex = ReadFails(json);
            Assert.That(ex.Errors[0], Does.StartWith("stats.json").And.Contain("invalid JSON"));
        }

        [TestCase("[]")]
        [TestCase("'stats'")]
        public void RootNotObject_Fails(string json)
        {
            Assert.That(ReadFails(json).Errors[0], Does.Contain("root must be an object"));
        }

        [TestCase("{}")]
        [TestCase("{'stats': {}}")]
        public void StatsNotArray_Fails(string json)
        {
            Assert.That(ReadFails(json).Errors[0], Does.Contain("'stats' must be an array"));
        }

        [Test]
        public void UnknownRootProperty_Fails()
        {
            var ex = ReadFails("{'stat': [], 'stats': []}");
            Assert.That(ex.Errors[0], Does.Contain("unknown property 'stat'"));
        }

        [Test]
        public void EntryNotObject_Fails()
        {
            Assert.That(ReadFails("{'stats': ['life']}").Errors[0], Does.Contain("must be an object"));
        }

        [Test]
        public void UnknownEntryProperty_Fails()
        {
            var ex = ReadFails("{'stats': [{'id': 'a', 'kind': 'increased', 'stage': 'defences', 'taget': 'b'}]}");
            Assert.That(ex.Errors[0], Does.Contain("unknown property 'taget'"));
        }

        [TestCase("id")]
        [TestCase("kind")]
        [TestCase("stage")]
        public void MissingRequired_Fails(string name)
        {
            string entry = "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}".Replace($"'{name}'", "'_skip'");
            var ex = ReadFails("{'stats': [" + entry + "]}");
            Assert.That(ex.Errors, Has.Some.Contains($"missing '{name}'"));
        }

        [Test]
        public void NonStringValue_Fails()
        {
            var ex = ReadFails("{'stats': [{'id': 'life', 'kind': 1, 'stage': 'defences'}]}");
            Assert.That(ex.Errors[0], Does.Contain("'kind' must be a string"));
        }

        [Test]
        public void CollectsErrors_AcrossEntries()
        {
            var ex = ReadFails("{'stats': [{'id': 'a'}, 5, {'id': 'b', 'kind': 'flat', 'stage': 'defences', 'x': 1}]}");
            // a: missing kind + missing stage; 5: not an object; b: unknown property
            Assert.That(ex.Errors, Has.Count.EqualTo(4));
        }

        [Test]
        public void Records_FeedTheBuilder()
        {
            var builder = new StatRegistryBuilder();
            foreach (StatRecord r in Read(
                "{'stats': [" +
                "  {'id': 'armour_inc', 'kind': 'increased', 'stage': 'defences', 'target': 'armour'}," +
                "  {'id': 'armour', 'kind': 'flat', 'stage': 'defences'}" +
                "]}"))
            {
                builder.Add(r);
            }

            StatRegistry reg = builder.Build();
            Assert.That(reg[reg.GetIndex("armour_inc")].TargetIndex, Is.EqualTo(reg.GetIndex("armour")));
        }
    }
}