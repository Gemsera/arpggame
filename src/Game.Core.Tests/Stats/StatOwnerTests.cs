using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    /// <summary>StatOwner: the lazy rebuild, Version, polling and the extra sources, with a fake owner.</summary>
    public class StatOwnerTests
    {
        private static readonly StatSource Own = new StatSource(StatSourceKind.Base, 0);
        private static readonly StatSource BuffA = new StatSource(StatSourceKind.Buff, 1);
        private static readonly StatSource BuffB = new StatSource(StatSourceKind.Buff, 2);

        private static Dictionary<string, string> Folders() => new Dictionary<string, string>
        {
            ["tags"] = "{'tags': ['spell']}",
            ["stats"] = "{'stats': [" +
                "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'maximum_life', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'damage', 'kind': 'range', 'stage': 'offence'}," +
                "{'id': 'local_armour', 'kind': 'flat', 'stage': 'defences', 'local': true}," +
                "{'id': 'damage_effectiveness', 'kind': 'flat', 'stage': 'offence', 'skill': true}" +
                "]}",
        };

        /// <summary>
        /// Own grants: strength 10. Dependent grants: maximum life equal to the strength compiled so far, so a test
        /// can see that FillDependent runs after the extra sources. Logs every call.
        /// </summary>
        private sealed class FakeContent : IStatContent
        {
            private readonly StatRegistry _stats;
            public readonly List<string> Calls = new List<string>();
            public bool ChangeOnNextPoll;

            public FakeContent(StatRegistry stats) => _stats = stats;

            public bool PollChanges()
            {
                Calls.Add("poll");
                bool changed = ChangeOnNextPoll;
                ChangeOnNextPoll = false;
                return changed;
            }

            public void FillOwn(StatCollection stats)
            {
                Calls.Add("own");
                Assert.That(stats.EntryCount, Is.EqualTo(0), "FillOwn gets an empty collection");
                stats.Add(_stats.GetIndex("strength"), 10f, Own);
            }

            public void FillDependent(StatCollection stats, StatCompiler compiler)
            {
                Calls.Add("dependent");
                double strength = compiler.Compile(stats).Get("strength");
                stats.Add(_stats.GetIndex("maximum_life"), (float)strength, Own);
            }

            public void ClearCalls() => Calls.Clear();
        }

        private StatRegistry _registry;
        private FakeContent _content;
        private StatOwner _owner;

        [SetUp]
        public void SetUp()
        {
            _registry = TestData.Load(Folders()).Stats;
            _content = new FakeContent(_registry);
            _owner = new StatOwner(_registry, _content);
        }

        private int S(string id) => _registry.GetIndex(id);

        private StatGrant[] Strength(float value) => new[] { StatGrant.Plain(S("strength"), value) };

        // --- rebuilding ---

        [Test]
        public void NewOwner_DoesNothingUntilRead()
        {
            Assert.That(_owner.RebuildCount, Is.EqualTo(0));
            Assert.That(_content.Calls, Is.Empty);
            Assert.That(_owner.Registry, Is.SameAs(_registry));
            Assert.That(_owner.SourceCount, Is.EqualTo(0));
        }

        [Test]
        public void FirstRead_RebuildsOnce_InOrder()
        {
            CompiledStats stats = _owner.Stats;

            Assert.That(_owner.RebuildCount, Is.EqualTo(1));
            Assert.That(_content.Calls, Is.EqualTo(new[] { "poll", "own", "dependent" }));
            Assert.That(stats.Get("strength"), Is.EqualTo(10.0));
            Assert.That(stats.Get("maximum_life"), Is.EqualTo(10.0));
        }

        [Test]
        public void ReadsWithoutChanges_DontRebuild_AndReturnTheSameInstance()
        {
            CompiledStats first = _owner.Stats;
            _content.ClearCalls();

            CompiledStats second = _owner.Stats;

            Assert.That(second, Is.SameAs(first));
            Assert.That(_owner.RebuildCount, Is.EqualTo(1));
            Assert.That(_content.Calls, Is.EqualTo(new[] { "poll" }));
        }

        [Test]
        public void MarkChanged_BumpsVersion_AndRebuildsOnceOnTheNextRead()
        {
            _ = _owner.Stats;
            int version = _owner.Version;

            _owner.MarkChanged();
            _owner.MarkChanged();
            _owner.MarkChanged();

            Assert.That(_owner.Version, Is.EqualTo(version + 3));
            Assert.That(_owner.RebuildCount, Is.EqualTo(1)); // nothing rebuilt yet
            _ = _owner.Stats;
            _ = _owner.Stats;
            Assert.That(_owner.RebuildCount, Is.EqualTo(2));
        }

        [Test]
        public void BumpVersion_DoesntRebuild()
        {
            _ = _owner.Stats;
            int version = _owner.Version;

            _owner.BumpVersion();
            _ = _owner.Stats;

            Assert.That(_owner.Version, Is.EqualTo(version + 1));
            Assert.That(_owner.RebuildCount, Is.EqualTo(1));
        }

        // --- polling ---

        [Test]
        public void Version_Polls_AndAPolledChangeBumpsIt_WithoutRebuildingYet()
        {
            _ = _owner.Stats;
            int version = _owner.Version;
            _content.ChangeOnNextPoll = true;

            Assert.That(_owner.Version, Is.EqualTo(version + 1));
            Assert.That(_owner.RebuildCount, Is.EqualTo(1));
            _ = _owner.Stats;
            Assert.That(_owner.RebuildCount, Is.EqualTo(2));
        }

        [Test]
        public void Stats_Polls_AndAPolledChangeRebuilds()
        {
            _ = _owner.Stats;
            int version = _owner.Version;
            _content.ChangeOnNextPoll = true;

            _ = _owner.Stats;

            Assert.That(_owner.RebuildCount, Is.EqualTo(2));
            Assert.That(_owner.Version, Is.EqualTo(version + 1));
        }

        // --- sources ---

        [Test]
        public void SetSource_AddsGrants_BeforeTheDependentFill()
        {
            _ = _owner.Stats;
            int version = _owner.Version;

            _owner.SetSource(BuffA, Strength(5f));

            Assert.That(_owner.Version, Is.EqualTo(version + 1));
            Assert.That(_owner.HasSource(BuffA), Is.True);
            Assert.That(_owner.SourceCount, Is.EqualTo(1));
            CompiledStats stats = _owner.Stats;
            Assert.That(stats.Get("strength"), Is.EqualTo(15.0));
            Assert.That(stats.Get("maximum_life"), Is.EqualTo(15.0)); // the dependent fill saw the source
        }

        [Test]
        public void SetSource_Again_ReplacesItsGrants()
        {
            _owner.SetSource(BuffA, Strength(5f));
            _owner.SetSource(BuffB, Strength(1f));

            _owner.SetSource(BuffA, Strength(20f));

            Assert.That(_owner.SourceCount, Is.EqualTo(2));
            Assert.That(_owner.Stats.Get("strength"), Is.EqualTo(31.0));
        }

        [Test]
        public void SetSource_WithNoGrants_KeepsTheSource()
        {
            _owner.SetSource(BuffA, Array.Empty<StatGrant>());

            Assert.That(_owner.HasSource(BuffA), Is.True);
            Assert.That(_owner.Stats.Get("strength"), Is.EqualTo(10.0));
        }

        [Test]
        public void SetSource_CopiesTheGrants()
        {
            StatGrant[] grants = Strength(5f);
            _owner.SetSource(BuffA, grants);

            grants[0] = StatGrant.Plain(S("strength"), 500f);

            Assert.That(_owner.Stats.Get("strength"), Is.EqualTo(15.0));
        }

        [Test]
        public void SetSource_AnySourceKind_IsAllowed()
        {
            // StatOwner reserves nothing: Character and Monster check kinds themselves.
            _owner.SetSource(new StatSource(StatSourceKind.Base, 7), Strength(1f));
            _owner.SetSource(new StatSource(StatSourceKind.Item, 7), Strength(1f));

            Assert.That(_owner.Stats.Get("strength"), Is.EqualTo(12.0));
        }

        [Test]
        public void SetSource_BadGrant_Throws_AndChangesNothing()
        {
            _owner.SetSource(BuffA, Strength(5f));
            int version = _owner.Version;

            Assert.Catch(() => _owner.SetSource(BuffA, new[] { StatGrant.Plain(S("damage_effectiveness"), 1f) }));
            Assert.Catch(() => _owner.SetSource(BuffB, new[] { StatGrant.Plain(S("local_armour"), 1f) }));
            Assert.Catch(() => _owner.SetSource(BuffB, new[] { StatGrant.Plain(S("strength"), 1f), StatGrant.Plain(S("damage"), 1f) }));
            Assert.Catch(() => _owner.SetSource(BuffB, new[] { StatGrant.Plain(99, 1f) }));

            Assert.That(_owner.Version, Is.EqualTo(version));
            Assert.That(_owner.SourceCount, Is.EqualTo(1));
            Assert.That(_owner.HasSource(BuffB), Is.False);
            Assert.That(_owner.Stats.Get("strength"), Is.EqualTo(15.0)); // BuffA kept its old grants
        }

        [Test]
        public void RemoveSource_RemovesIt_AndBumpsVersion()
        {
            _owner.SetSource(BuffA, Strength(5f));
            _ = _owner.Stats;
            int version = _owner.Version;

            Assert.That(_owner.RemoveSource(BuffA), Is.True);

            Assert.That(_owner.Version, Is.EqualTo(version + 1));
            Assert.That(_owner.HasSource(BuffA), Is.False);
            Assert.That(_owner.Stats.Get("strength"), Is.EqualTo(10.0));
            Assert.That(_owner.RebuildCount, Is.EqualTo(2));
        }

        [Test]
        public void RemoveSource_ThatIsntSet_ReturnsFalse_AndChangesNothing()
        {
            _ = _owner.Stats;
            int version = _owner.Version;

            Assert.That(_owner.RemoveSource(BuffA), Is.False);

            Assert.That(_owner.Version, Is.EqualTo(version));
            _ = _owner.Stats;
            Assert.That(_owner.RebuildCount, Is.EqualTo(1));
        }

        // --- internals: EnsureBuilt, Entries, FillWithoutDependents, Compiler ---

        private double Compiled(StatCollection entries, string stat) => new StatCompiler(_registry).Compile(entries).Get(stat);

        [Test]
        public void EnsureBuilt_RebuildsWhenDirty_AndOnlyThen()
        {
            _owner.EnsureBuilt();
            _owner.EnsureBuilt();
            Assert.That(_owner.RebuildCount, Is.EqualTo(1));
            Assert.That(_content.Calls, Is.EqualTo(new[] { "poll", "own", "dependent", "poll" }));

            _owner.MarkChanged();
            _owner.EnsureBuilt();
            Assert.That(_owner.RebuildCount, Is.EqualTo(2));
        }

        [Test]
        public void EnsureBuilt_Polls()
        {
            _owner.EnsureBuilt();
            _content.ChangeOnNextPoll = true;

            _owner.EnsureBuilt();

            Assert.That(_owner.RebuildCount, Is.EqualTo(2));
        }

        [Test]
        public void Entries_AreTheRebuiltEntries_OwnSourcesAndDependent()
        {
            _owner.SetSource(BuffA, Strength(5f));

            StatCollection entries = _owner.Entries;

            Assert.That(_owner.RebuildCount, Is.EqualTo(1));
            Assert.That(entries.Registry, Is.SameAs(_registry));
            Assert.That(entries.EntryCount, Is.EqualTo(3)); // own strength, the buff's strength, dependent life
            Assert.That(Compiled(entries, "strength"), Is.EqualTo(15.0));
            Assert.That(Compiled(entries, "maximum_life"), Is.EqualTo(15.0));
        }

        [Test]
        public void Entries_AreTheSameCollection_RefilledOnRebuild()
        {
            StatCollection first = _owner.Entries;

            _owner.SetSource(BuffA, Strength(5f));
            StatCollection second = _owner.Entries;

            Assert.That(second, Is.SameAs(first));
            Assert.That(_owner.RebuildCount, Is.EqualTo(2));
            Assert.That(Compiled(second, "strength"), Is.EqualTo(15.0));
        }

        [Test]
        public void Entries_RefuseSkillStats()
        {
            Assert.That(_owner.Entries.AllowsSkillStats, Is.False);
        }

        [Test]
        public void FillWithoutDependents_AddsOwnGrantsAndSources_ButNotTheDependentFill()
        {
            _owner.SetSource(BuffA, Strength(5f));
            var target = new StatCollection(_registry);

            _owner.FillWithoutDependents(target);

            Assert.That(target.EntryCount, Is.EqualTo(2));
            Assert.That(Compiled(target, "strength"), Is.EqualTo(15.0));
            Assert.That(Compiled(target, "maximum_life"), Is.EqualTo(0.0));
            Assert.That(_content.Calls, Is.EqualTo(new[] { "own" })); // no poll, no dependent fill
        }

        [Test]
        public void FillWithoutDependents_ClearsTheTargetFirst()
        {
            var target = new StatCollection(_registry);
            target.Add(S("maximum_life"), 999f, BuffB);

            _owner.FillWithoutDependents(target);

            Assert.That(target.EntryCount, Is.EqualTo(1));
            Assert.That(Compiled(target, "maximum_life"), Is.EqualTo(0.0));
        }

        [Test]
        public void FillWithoutDependents_DoesntTouchTheOwner()
        {
            _owner.SetSource(BuffA, Strength(5f));
            StatCollection entries = _owner.Entries;
            int version = _owner.Version;
            int entryCount = entries.EntryCount;

            _owner.FillWithoutDependents(new StatCollection(_registry));

            Assert.That(_owner.Version, Is.EqualTo(version));
            Assert.That(entries.EntryCount, Is.EqualTo(entryCount));
            Assert.That(_owner.Entries, Is.SameAs(entries));
            Assert.That(_owner.RebuildCount, Is.EqualTo(1));
        }

        [Test]
        public void FillWithoutDependents_BadTarget_Throws()
        {
            StatRegistry other = TestData.Load(Folders()).Stats;

            Assert.Throws<ArgumentNullException>(() => _owner.FillWithoutDependents(null!));
            Assert.Throws<ArgumentException>(() => _owner.FillWithoutDependents(new StatCollection(other)));
        }

        [Test]
        public void Compiler_UsesTheOwnersRegistry()
        {
            var entries = new StatCollection(_registry);
            entries.Add(S("strength"), 7f, BuffA);

            Assert.That(_owner.Compiler.Compile(entries).Get("strength"), Is.EqualTo(7.0));
        }

        // --- arguments ---

        [Test]
        public void NullArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => _ = new StatOwner(null!, _content));
            Assert.Throws<ArgumentNullException>(() => _ = new StatOwner(_registry, null!));
            Assert.Throws<ArgumentNullException>(() => _owner.SetSource(BuffA, null!));
        }
    }
}
