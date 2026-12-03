using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    public class RequirementResolverTests
    {
        private static readonly StatSource CharacterBase = new StatSource(StatSourceKind.Base, 0);

        private static string Base(string id, string itemClass, string extra)
            => "{'id': '" + id + "', 'class': '" + itemClass + "', 'tags': ['" + (itemClass == "ring" ? "ring" : "armour") +
               "'], 'drop_level': 1" + (extra == "" ? "" : ", " + extra) + "}";

        private static Dictionary<string, string> Folders(bool withDexterity = true) => new Dictionary<string, string>
        {
            ["stats"] = "{'stats': [" +
                "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'strength_inc', 'kind': 'increased', 'stage': 'attributes', 'target': 'strength'}," +
                (withDexterity ? "{'id': 'dexterity', 'kind': 'flat', 'stage': 'attributes'}," : "") +
                "{'id': 'intelligence', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}]}",
            ["item_tags"] = "{'tags': ['ring', 'armour']}",
            ["item_classes"] = "{'classes': [{'id': 'ring', 'size': [1, 1]}, {'id': 'body_armour', 'size': [2, 3]}]}",
            ["item_bases"] = "{'bases': [" + string.Join(",",
                Base("plain_ring", "ring", "'implicits': [{'stat': 'life', 'value': 5}]"),
                Base("self_str_ring", "ring", "'requirements': {'strength': 30}, 'implicits': [{'stat': 'strength', 'value': 10}]"),
                Base("inc_str_ring", "ring", "'implicits': [{'stat': 'strength_inc', 'value': 50}]"),
                Base("giver_ring", "ring", "'requirements': {'dexterity': 30}, 'implicits': [{'stat': 'strength', 'value': 15}]"),
                Base("ring_a", "ring", "'requirements': {'dexterity': 25}, 'implicits': [{'stat': 'strength', 'value': 10}]"),
                Base("ring_b", "ring", "'requirements': {'strength': 25}, 'implicits': [{'stat': 'dexterity', 'value': 10}]"),
                Base("level_vest", "body_armour", "'requirements': {'level': 10}"),
                Base("str_vest", "body_armour", "'requirements': {'level': 1, 'strength': 30}, 'implicits': [{'stat': 'life', 'value': 50}]"),
                Base("taker_vest", "body_armour", "'requirements': {'strength': 35}"),
                Base("heavy_vest", "body_armour", "'requirements': {'level': 5, 'strength': 50, 'intelligence': 40}")) + "]}",
        };

        private GameData _data;
        private StatCompiler _compiler;

        [SetUp]
        public void SetUp()
        {
            _data = TestData.Load(Folders());
            _compiler = new StatCompiler(_data.Stats);
        }

        /// <summary>A character with 20 of each attribute (as the shipped character base).</summary>
        private StatCollection Character(GameData data = null)
        {
            data ??= _data;
            var stats = new StatCollection(data.Stats);
            stats.Add("strength", 20f, CharacterBase);
            if (data.Stats.TryGetIndex("dexterity", out _))
                stats.Add("dexterity", 20f, CharacterBase);
            stats.Add("intelligence", 20f, CharacterBase);
            return stats;
        }

        private Item NewItem(string baseId, GameData data = null)
        {
            data ??= _data;
            return new Item(data.ItemBases[data.ItemBases.GetIndex(baseId)], 1, 6, data.Mods, data.ModCategories);
        }

        private List<EquippedItem> Equip(params string[] baseIds)
        {
            var list = new List<EquippedItem>();
            for (int i = 0; i < baseIds.Length; i++)
                list.Add(new EquippedItem(NewItem(baseIds[i]), new StatSource(StatSourceKind.Item, i)));
            return list;
        }

        private RequirementResult Resolve(int level, params string[] baseIds)
            => RequirementResolver.Resolve(Character(), level, Equip(baseIds), _compiler);

        // --- basics ---

        [Test]
        public void NoItems_NoRounds()
        {
            RequirementResult r = Resolve(1);

            Assert.That(r.Items, Is.Empty);
            Assert.That(r.Rounds, Is.EqualTo(0));
        }

        [Test]
        public void NoRequirements_AllActive()
        {
            RequirementResult r = Resolve(1, "plain_ring", "inc_str_ring");

            Assert.That(r.IsActive(0) && r.IsActive(1), Is.True);
            Assert.That(r.Items[0].Reason, Is.EqualTo(InactiveReason.None));
            Assert.That(r.Items[0].Unmet, Is.Empty);
            Assert.That(r.Items[0].DeactivatedInRound, Is.EqualTo(0));
            Assert.That(r.Rounds, Is.EqualTo(1));
        }

        [Test]
        public void MetRequirements_StayActive()
        {
            Assert.That(Resolve(10, "level_vest").IsActive(0), Is.True);
        }

        [Test]
        public void LevelTooLow_IsInactive()
        {
            RequirementResult r = Resolve(9, "level_vest");

            EquippedItemStatus s = r.Items[0];
            Assert.That(s.IsActive, Is.False);
            Assert.That(s.Reason, Is.EqualTo(InactiveReason.Requirements));
            Assert.That(s.Unmet, Has.Count.EqualTo(1));
            Assert.That(s.Unmet[0].Kind, Is.EqualTo(RequirementKind.Level));
            Assert.That(s.Unmet[0].Required, Is.EqualTo(10));
            Assert.That(s.Unmet[0].Actual, Is.EqualTo(9f));
            Assert.That(s.DeactivatedInRound, Is.EqualTo(1));
        }

        [Test]
        public void AttributeTooLow_IsInactive_WithRequiredAndActual()
        {
            EquippedItemStatus s = Resolve(1, "str_vest").Items[0];

            Assert.That(s.IsActive, Is.False);
            Assert.That(s.Unmet, Has.Count.EqualTo(1));
            Assert.That(s.Unmet[0].Kind, Is.EqualTo(RequirementKind.Strength));
            Assert.That(s.Unmet[0].Required, Is.EqualTo(30));
            Assert.That(s.Unmet[0].Actual, Is.EqualTo(20f));
            Assert.That(s.Unmet[0].ToString(), Is.EqualTo("requires 30 strength, has 20"));
        }

        [Test]
        public void EveryUnmetRequirement_IsReported()
        {
            EquippedItemStatus s = Resolve(1, "heavy_vest").Items[0];

            Assert.That(s.Unmet, Has.Count.EqualTo(3));
            Assert.That(s.Unmet[0].Kind, Is.EqualTo(RequirementKind.Level));
            Assert.That(s.Unmet[1].Kind, Is.EqualTo(RequirementKind.Strength));
            Assert.That(s.Unmet[2].Kind, Is.EqualTo(RequirementKind.Intelligence));
        }

        [Test]
        public void UsesCompiledAttributes_NotRawSums()
        {
            // 20 strength × 1.5 from the other ring = 30: the vest's 30 strength is met.
            RequirementResult r = Resolve(1, "inc_str_ring", "str_vest");

            Assert.That(r.IsActive(1), Is.True);
        }

        // --- the PoE rules ---

        [TestCase(9.99f, false, 29f)]  // 29.99 rounds down to 29: fails 30
        [TestCase(10f, true, 0f)]      // exactly 30: met
        public void ComparesRoundedAttributes(float extraStrength, bool active, float actual)
        {
            StatCollection stats = Character(); // 20 strength
            stats.Add("strength", extraStrength, new StatSource(StatSourceKind.Passive, 1));

            RequirementResult r = RequirementResolver.Resolve(stats, 1, Equip("str_vest"), _compiler);

            Assert.That(r.IsActive(0), Is.EqualTo(active));
            if (!active)
            {
                Assert.That(r.Items[0].Unmet, Has.Count.EqualTo(1));
                Assert.That(r.Items[0].Unmet[0].Kind, Is.EqualTo(RequirementKind.Strength));
                Assert.That(r.Items[0].Unmet[0].Actual, Is.EqualTo(actual));
            }
        }

        // --- items that don't apply stats (charms) ---

        [Test]
        public void ItemNotApplyingStats_IsCheckedButNeverHelpsOthers()
        {
            // inc_str_ring would give 20 × 1.5 = 30 strength; without its stats str_vest (30) fails.
            var equipped = new List<EquippedItem>
            {
                new EquippedItem(NewItem("inc_str_ring"), new StatSource(StatSourceKind.Item, 0), appliesStats: false),
                new EquippedItem(NewItem("str_vest"), new StatSource(StatSourceKind.Item, 1)),
            };
            StatCollection stats = Character();
            int before = stats.EntryCount;

            RequirementResult r = RequirementResolver.Resolve(stats, 1, equipped, _compiler);

            Assert.That(r.IsActive(0), Is.True);
            Assert.That(r.IsActive(1), Is.False);
            Assert.That(r.Items[1].Unmet[0].Actual, Is.EqualTo(20f));
            Assert.That(stats.EntryCount, Is.EqualTo(before));
        }

        [Test]
        public void ItemNotApplyingStats_CanBeInactive()
        {
            var equipped = new List<EquippedItem>
            {
                new EquippedItem(NewItem("level_vest"), new StatSource(StatSourceKind.Item, 0), appliesStats: false),
            };

            RequirementResult r = RequirementResolver.Resolve(Character(), 9, equipped, _compiler);

            Assert.That(r.IsActive(0), Is.False);
            Assert.That(r.Items[0].Equipped.AppliesStats, Is.False);
        }

        [Test]
        public void EquippedItem_AppliesStatsByDefault()
        {
            Assert.That(new EquippedItem(NewItem("plain_ring"), CharacterBase).AppliesStats, Is.True);
        }

        [Test]
        public void Item_NeverCountsTowardItsOwnRequirement()
        {
            // 20 strength + its own 10 would be 30, but its own strength doesn't count.
            EquippedItemStatus s = Resolve(1, "self_str_ring").Items[0];

            Assert.That(s.IsActive, Is.False);
            Assert.That(s.Unmet[0].Actual, Is.EqualTo(20f));
        }

        [Test]
        public void Chain_InactiveItemStopsCountingForOthers_NextRound()
        {
            // giver needs 30 dex (has 20): off in round 1. taker needs 35 str: met in round 1 with
            // giver's 15, then off in round 2 once giver gives nothing. Round 3 changes nothing.
            RequirementResult r = Resolve(1, "giver_ring", "taker_vest");

            Assert.That(r.Items[0].IsActive, Is.False);
            Assert.That(r.Items[0].DeactivatedInRound, Is.EqualTo(1));
            Assert.That(r.Items[1].IsActive, Is.False);
            Assert.That(r.Items[1].DeactivatedInRound, Is.EqualTo(2));
            Assert.That(r.Items[1].Unmet[0].Actual, Is.EqualTo(20f));
            Assert.That(r.Rounds, Is.EqualTo(3));
        }

        [Test]
        public void MutualSupport_BothStayActive_InEitherOrder()
        {
            // ring_a needs 25 dex, gives 10 str; ring_b needs 25 str, gives 10 dex. With 20 of each,
            // each only meets its requirement thanks to the other.
            RequirementResult ab = Resolve(1, "ring_a", "ring_b");
            RequirementResult ba = Resolve(1, "ring_b", "ring_a");

            Assert.That(ab.IsActive(0) && ab.IsActive(1), Is.True);
            Assert.That(ba.IsActive(0) && ba.IsActive(1), Is.True);
        }

        [Test]
        public void MutualSupport_AloneFails()
        {
            Assert.That(Resolve(1, "ring_a").IsActive(0), Is.False);
            Assert.That(Resolve(1, "ring_b").IsActive(0), Is.False);
        }

        [Test]
        public void SameItemsInAnyOrder_GiveTheSameResult()
        {
            string[] items = { "giver_ring", "taker_vest", "ring_a", "ring_b", "inc_str_ring", "str_vest" };
            RequirementResult forward = Resolve(1, items);
            var reversedIds = (string[])items.Clone();
            Array.Reverse(reversedIds);
            RequirementResult reversed = Resolve(1, reversedIds);

            for (int i = 0; i < items.Length; i++)
                Assert.That(reversed.IsActive(items.Length - 1 - i), Is.EqualTo(forward.IsActive(i)), items[i]);
        }

        // --- the caller's collection ---

        [Test]
        public void Collection_IsUnchangedAfterwards()
        {
            StatCollection stats = Character();
            int entries = stats.EntryCount;
            double strength = _compiler.Compile(stats).Get("strength");

            RequirementResolver.Resolve(stats, 1, Equip("giver_ring", "taker_vest", "inc_str_ring", "str_vest"), _compiler);

            Assert.That(stats.EntryCount, Is.EqualTo(entries));
            Assert.That(_compiler.Compile(stats).Get("strength"), Is.EqualTo(strength));
            for (int i = 0; i < 4; i++)
                Assert.That(stats.ContainsSource(new StatSource(StatSourceKind.Item, i)), Is.False);
        }

        [Test]
        public void Collection_IsRestored_WhenSomethingThrowsMidway()
        {
            // The second item belongs to other data, so applying it throws after the first was added.
            GameData other = TestData.Load(Folders());
            StatCollection stats = Character();
            int entries = stats.EntryCount;
            var equipped = new List<EquippedItem>
            {
                new EquippedItem(NewItem("str_vest"), new StatSource(StatSourceKind.Item, 0)),
                new EquippedItem(NewItem("plain_ring", other), new StatSource(StatSourceKind.Item, 1)),
            };

            Assert.Throws<ArgumentException>(() => RequirementResolver.Resolve(stats, 1, equipped, _compiler));

            Assert.That(stats.EntryCount, Is.EqualTo(entries));
            Assert.That(stats.ContainsSource(new StatSource(StatSourceKind.Item, 0)), Is.False);
        }

        [Test]
        public void SourceAlreadyInCollection_Throws()
        {
            StatCollection stats = Character();
            stats.Add("life", 1f, new StatSource(StatSourceKind.Item, 0));

            var ex = Assert.Throws<ArgumentException>(() => RequirementResolver.Resolve(stats, 1, Equip("plain_ring"), _compiler));
            Assert.That(ex.Message, Does.Contain("already has stats from Item:0"));
        }

        [Test]
        public void DuplicateSources_Throw()
        {
            var equipped = new List<EquippedItem>
            {
                new EquippedItem(NewItem("plain_ring"), new StatSource(StatSourceKind.Item, 3)),
                new EquippedItem(NewItem("plain_ring"), new StatSource(StatSourceKind.Item, 3)),
            };

            var ex = Assert.Throws<ArgumentException>(() => RequirementResolver.Resolve(Character(), 1, equipped, _compiler));
            Assert.That(ex.Message, Does.Contain("share source Item:3"));
        }

        [Test]
        public void MissingAttributeStat_Throws()
        {
            // No bases: ring_b's dexterity implicit wouldn't load, and the resolver throws before reading items.
            Dictionary<string, string> folders = Folders(withDexterity: false);
            folders.Remove("item_bases");
            GameData noDex = TestData.Load(folders);

            var ex = Assert.Throws<InvalidOperationException>(() => RequirementResolver.Resolve(
                Character(noDex), 1, new List<EquippedItem>(), new StatCompiler(noDex.Stats)));
            Assert.That(ex.Message, Does.Contain("'dexterity'"));
        }

        [Test]
        public void BadArguments_Throw()
        {
            var none = new List<EquippedItem>();
            Assert.Throws<ArgumentNullException>(() => RequirementResolver.Resolve(null, 1, none, _compiler));
            Assert.Throws<ArgumentNullException>(() => RequirementResolver.Resolve(Character(), 1, null, _compiler));
            Assert.Throws<ArgumentNullException>(() => RequirementResolver.Resolve(Character(), 1, none, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => RequirementResolver.Resolve(Character(), 0, none, _compiler));
            Assert.Throws<ArgumentNullException>(() => new EquippedItem(null, CharacterBase));
            Assert.Throws<ArgumentException>(() => RequirementResolver.Resolve(Character(), 1,
                new List<EquippedItem> { default }, _compiler));
        }

        // --- shipped data ---

        [Test]
        public void RepoData_StartingBases_AreActiveForANewCharacter()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());
            var stats = new StatCollection(data.Stats);
            data.ApplyCharacterBase(stats);

            var equipped = new List<EquippedItem>();
            int slot = 0;
            foreach (ItemBaseDefinition b in data.ItemBases.All)
            {
                var item = new Item(b, 1, 6, data.Mods, data.ModCategories);
                equipped.Add(new EquippedItem(item, new StatSource(StatSourceKind.Item, slot++)));
            }

            RequirementResult r = RequirementResolver.Resolve(stats, 1, equipped, new StatCompiler(data.Stats));

            foreach (EquippedItemStatus s in r.Items)
                Assert.That(s.IsActive, Is.True, $"{s.Item.Base.Id}: {string.Join("; ", s.Unmet)}");
        }
    }
}