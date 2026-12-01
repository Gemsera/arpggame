using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    public class ModLoaderTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private TagRegistry _modTags;
        private ModCategoryRegistry _categories;
        private TagRegistry _itemTags;
        private StatRegistry _stats;

        [SetUp]
        public void SetUp()
        {
            _modTags = TagDataLoader.Load(new[] { new DataFile("mod_tags.json", J("{'tags': ['defence', 'fire', 'life']}")) }, "Mod tag");
            _categories = ModCategoryLoader.Load(new[] { new DataFile("cats.json", J("{'categories': {'life': 2, 'damage': 3}}")) });
            _itemTags = TagDataLoader.Load(new[] { new DataFile("item_tags.json", J("{'tags': ['belt', 'jewellery', 'ring']}")) }, "Item tag");

            var b = new StatRegistryBuilder();
            b.Add(new StatRecord("maximum_life", "flat", "defences", null, "test"));
            b.Add(new StatRecord("fire_damage", "range", "offence", null, "test"));
            b.Add(new StatRecord("fork", "flag", "offence", null, "test"));
            _stats = b.Build();
        }

        private const string Life =
            "{'id': 'flat_life', 'tags': ['life', 'defence'], 'categories': ['life'], 'sources': ['forge', 'drop']," +
            " 'spawn': [{'tag': 'ring', 'weight': 1000}, {'tag': 'jewellery', 'weight': 0}]," +
            " 'tiers': [{'level': 1, 'weight': 500, 'grants': [{'stat': 'maximum_life', 'roll': [10, 19]}]}," +
            "           {'level': 20, 'grants': [{'stat': 'maximum_life', 'roll': [20, 34]}]}]}";

        /// <summary>A minimal valid mod with one property overridden or added via <paramref name="extra"/>.</summary>
        private static string Mod(string id, string extra = "", string tiers = null)
            => "{'id': '" + id + "', 'sources': ['forge']" + extra + ", 'tiers': " +
               (tiers ?? "[{'level': 1, 'grants': [{'stat': 'maximum_life', 'roll': [1, 2]}]}]") + "}";

        private static DataFile F(string path, params string[] mods)
            => new DataFile(path, J("{'mods': [" + string.Join(", ", mods) + "]}"));

        private ModRegistry Load(params DataFile[] files)
            => ModLoader.Load(files, _modTags, _categories, _itemTags, _stats);

        private DataLoadException LoadFails(params DataFile[] files)
            => Assert.Throws<DataLoadException>(() => Load(files));

        private string FailsWith(string mod) => LoadFails(F("mods/a.json", mod)).Errors[0];

        // --- loading ---

        [Test]
        public void LoadsAllFields()
        {
            ModRegistry reg = Load(F("mods/a.json", Life));
            ModDefinition mod = reg[reg.GetIndex("flat_life")];

            Assert.That(reg.Groups[mod.GroupIndex], Is.EqualTo("flat_life"), "group defaults to the id");
            Assert.That(mod.Tags, Is.EqualTo(_modTags.ToSet("life", "defence")));
            Assert.That(mod.Categories, Is.EqualTo(new[] { _categories.GetIndex("life") }));
            Assert.That(mod.Sources, Is.EqualTo(ModSources.Forge | ModSources.Drop));
            Assert.That(mod.Spawn, Has.Count.EqualTo(2));
            Assert.That(mod.Tiers, Has.Count.EqualTo(2));
            Assert.That(mod.Tiers[0].Level, Is.EqualTo(1));
            Assert.That(mod.Tiers[0].Weight, Is.EqualTo(500));
            Assert.That(mod.Tiers[1].Weight, Is.EqualTo(1), "tier weight defaults to 1");

            StatRoll roll = mod.Tiers[1].Rolls[0];
            Assert.That(roll.StatIndex, Is.EqualTo(_stats.GetIndex("maximum_life")));
            Assert.That(roll.IsRange, Is.False);
            Assert.That(roll.LowFrom, Is.EqualTo(20f));
            Assert.That(roll.LowTo, Is.EqualTo(34f));
        }

        [Test]
        public void OptionalFields_DefaultToEmpty()
        {
            ModRegistry reg = Load(F("mods/a.json", Mod("plain")));
            ModDefinition mod = reg[0];

            Assert.That(mod.Tags.IsEmpty, Is.True);
            Assert.That(mod.Categories, Is.Empty);
            Assert.That(mod.Spawn, Is.Empty);
        }

        [Test]
        public void SharedGroup_GivesSameGroupIndex()
        {
            ModRegistry reg = Load(F("mods/a.json",
                Mod("increased_armour", ", 'group': 'defence_percent'"),
                Mod("increased_evasion", ", 'group': 'defence_percent'")));

            Assert.That(reg.Groups.All, Is.EqualTo(new[] { "defence_percent" }));
            Assert.That(reg[0].GroupIndex, Is.EqualTo(reg[1].GroupIndex));
        }

        [Test]
        public void RangeRoll_AndFixedValue()
        {
            ModRegistry reg = Load(F("mods/a.json",
                Mod("fire", tiers: "[{'level': 1, 'grants': [{'stat': 'fire_damage', 'min': [1, 2], 'max': [3, 4]}]}]"),
                Mod("forks", tiers: "[{'level': 1, 'grants': [{'stat': 'fork', 'value': 1}]}]")));

            StatRoll fire = reg[reg.GetIndex("fire")].Tiers[0].Rolls[0];
            Assert.That(fire.IsRange, Is.True);
            Assert.That(new[] { fire.LowFrom, fire.LowTo, fire.HighFrom, fire.HighTo }, Is.EqualTo(new[] { 1f, 2f, 3f, 4f }));

            StatRoll fork = reg[reg.GetIndex("forks")].Tiers[0].Rolls[0];
            Assert.That(fork.LowFrom, Is.EqualTo(1f));
            Assert.That(fork.LowTo, Is.EqualTo(1f));
        }

        [Test]
        public void SpawnWeightFor_FirstMatchingRuleWins()
        {
            ModDefinition mod = Load(F("mods/a.json", Life))[0];

            Assert.That(mod.SpawnWeightFor(_itemTags.ToSet("ring", "jewellery")), Is.EqualTo(1000));
            Assert.That(mod.SpawnWeightFor(_itemTags.ToSet("jewellery", "belt")), Is.EqualTo(0), "weight 0 blocks");
            Assert.That(mod.SpawnWeightFor(_itemTags.ToSet("belt")), Is.EqualTo(0), "no matching rule");
            Assert.That(mod.SpawnWeightFor(TagSet.Empty), Is.EqualTo(0));
        }

        [Test]
        public void SameLevelTiers_AreAllowed()
        {
            ModRegistry reg = Load(F("mods/a.json", Mod("m", tiers:
                "[{'level': 5, 'grants': [{'stat': 'maximum_life', 'roll': [1, 2]}]}, {'level': 5, 'grants': [{'stat': 'maximum_life', 'roll': [3, 4]}]}]")));

            Assert.That(reg[0].Tiers, Has.Count.EqualTo(2));
        }

        [Test]
        public void Indices_FollowOrdinalIdOrder_AcrossFiles()
        {
            ModRegistry reg = Load(F("mods/b.json", Mod("zeta")), F("mods/a.json", Mod("alpha")));

            Assert.That(reg.GetIndex("alpha"), Is.EqualTo(0));
            Assert.That(reg[1].Id, Is.EqualTo("zeta"));
            Assert.That(reg[1].Index, Is.EqualTo(1));
        }

        [Test]
        public void Lookup_UnknownId()
        {
            ModRegistry reg = Load(F("mods/a.json", Mod("alpha")));

            Assert.That(reg.TryGetIndex(null, out _), Is.False);
            var ex = Assert.Throws<KeyNotFoundException>(() => reg.GetIndex("beta"));
            Assert.That(ex.Message, Does.Contain("Unknown mod 'beta'"));
        }

        [Test]
        public void Duplicate_ReportsFirstSource_RegardlessOfInputOrder()
        {
            DataFile a = F("mods/a.json", Mod("m"));
            DataFile b = F("mods/b.json", Mod("m"));

            string forward = LoadFails(a, b).Errors[0];
            string reversed = LoadFails(b, a).Errors[0];

            Assert.That(forward, Is.EqualTo(reversed));
            Assert.That(forward, Does.StartWith("mods/b.json").And.Contain("first defined in mods/a.json"));
        }

        // --- mod-level errors ---

        [TestCase("{'sources': ['forge'], 'tiers': []}", "missing 'id'")]
        [TestCase("{'id': 'Bad Id', 'sources': ['forge'], 'tiers': []}", "invalid mod id")]
        [TestCase("{'id': 'm', 'tiers': [{'level': 1, 'grants': [{'stat': 'fork', 'value': 1}]}]}", "missing 'sources'")]
        [TestCase("{'id': 'm', 'sources': [], 'tiers': [{'level': 1, 'grants': [{'stat': 'fork', 'value': 1}]}]}", "at least one of forge, drop, sear")]
        [TestCase("{'id': 'm', 'sources': ['craft'], 'tiers': [{'level': 1, 'grants': [{'stat': 'fork', 'value': 1}]}]}", "unknown source 'craft'")]
        [TestCase("{'id': 'm', 'sources': ['drop', 'drop'], 'tiers': [{'level': 1, 'grants': [{'stat': 'fork', 'value': 1}]}]}", "listed twice")]
        [TestCase("{'id': 'm', 'sources': ['forge']}", "'tiers' must be a non-empty array")]
        [TestCase("{'id': 'm', 'sources': ['forge'], 'tiers': []}", "'tiers' must be a non-empty array")]
        [TestCase("'flat_life'", "each mod must be an object")]
        public void BadMod_Fails(string mod, string expected)
        {
            Assert.That(FailsWith(mod), Does.Contain(expected));
        }

        [TestCase(", 'group': 'Bad Group'", "'group' must be a valid id")]
        [TestCase(", 'tags': ['speed']", "unknown mod tag 'speed'")]
        [TestCase(", 'tags': ['life', 'life']", "mod tag 'life' is listed twice")]
        [TestCase(", 'tags': 'life'", "'tags' must be an array of strings")]
        [TestCase(", 'categories': ['speed']", "unknown mod category 'speed'")]
        [TestCase(", 'categories': ['life', 'life']", "mod category 'life' is listed twice")]
        [TestCase(", 'spawn': {}", "'spawn' must be an array")]
        [TestCase(", 'spawn': ['ring']", "each spawn rule must be an object")]
        [TestCase(", 'spawn': [{'weight': 1}]", "missing 'tag'")]
        [TestCase(", 'spawn': [{'tag': 'amulet', 'weight': 1}]", "unknown item tag 'amulet'")]
        [TestCase(", 'spawn': [{'tag': 'ring'}]", "missing 'weight'")]
        [TestCase(", 'spawn': [{'tag': 'ring', 'weight': -1}]", "'weight' must be a whole number, 0 or higher")]
        [TestCase(", 'spawn': [{'tag': 'ring', 'weight': 1}, {'tag': 'ring', 'weight': 2}]", "more than one spawn rule")]
        [TestCase(", 'spawn': [{'tag': 'ring', 'weight': 1, 'level': 1}]", "unknown property 'level'")]
        [TestCase(", 'prefix': true", "unknown property 'prefix'")]
        public void BadModField_Fails(string extra, string expected)
        {
            Assert.That(FailsWith(Mod("m", extra)), Does.Contain(expected));
        }

        // --- tier and grant errors ---

        [TestCase("[{'grants': [{'stat': 'maximum_life', 'roll': [1, 2]}]}]", "missing 'level'")]
        [TestCase("[{'level': 0, 'grants': [{'stat': 'maximum_life', 'roll': [1, 2]}]}]", "'level' must be a whole number, 1 or higher")]
        [TestCase("[{'level': 1, 'weight': -1, 'grants': [{'stat': 'maximum_life', 'roll': [1, 2]}]}]", "'weight' must be a whole number, 0 or higher")]
        [TestCase("[{'level': 1}]", "'grants' must be a non-empty array")]
        [TestCase("[{'level': 1, 'grants': []}]", "'grants' must be a non-empty array")]
        [TestCase("[{'level': 1, 'tier': 1, 'grants': [{'stat': 'maximum_life', 'roll': [1, 2]}]}]", "unknown property 'tier'")]
        [TestCase("[{'level': 20, 'grants': [{'stat': 'maximum_life', 'roll': [1, 2]}]}, {'level': 10, 'grants': [{'stat': 'maximum_life', 'roll': [1, 2]}]}]", "lowest level first")]
        [TestCase("[5]", "each tier must be an object")]
        public void BadTier_Fails(string tiers, string expected)
        {
            Assert.That(FailsWith(Mod("m", tiers: tiers)), Does.Contain(expected));
        }

        [TestCase("{'roll': [1, 2]}", "missing 'stat'")]
        [TestCase("{'stat': 'mana', 'roll': [1, 2]}", "unknown stat 'mana'")]
        [TestCase("{'stat': 'maximum_life'}", "exactly one of 'roll'")]
        [TestCase("{'stat': 'maximum_life', 'roll': [1, 2], 'value': 1}", "exactly one of 'roll'")]
        [TestCase("{'stat': 'maximum_life', 'roll': [5, 2]}", "goes from high to low")]
        [TestCase("{'stat': 'maximum_life', 'roll': [1]}", "'roll' must be [from, to]")]
        [TestCase("{'stat': 'maximum_life', 'roll': [1, '2']}", "'roll' must be [from, to]")]
        [TestCase("{'stat': 'maximum_life', 'value': 'x'}", "'value' must be a finite number")]
        [TestCase("{'stat': 'maximum_life', 'min': [1, 2], 'max': [3, 4]}", "isn't a range")]
        [TestCase("{'stat': 'fire_damage', 'roll': [1, 2]}", "is a range")]
        [TestCase("{'stat': 'fire_damage', 'min': [1, 2]}", "is a range")]
        [TestCase("{'stat': 'fire_damage', 'min': [1, 5], 'max': [3, 6]}", "must stay at or below the max roll")]
        [TestCase("{'stat': 'maximum_life', 'value': 1, 'per': {'stat': 'fork', 'amount': 1}}", "'per' isn't supported")]
        [TestCase("{'stat': 'maximum_life', 'roll': [1, 2], 'side': 'prefix'}", "unknown property 'side'")]
        [TestCase("'maximum_life'", "each grant must be an object")]
        public void BadGrant_Fails(string grant, string expected)
        {
            Assert.That(FailsWith(Mod("m", tiers: "[{'level': 1, 'grants': [" + grant + "]}]")), Does.Contain(expected));
        }

        [Test]
        public void GrantError_PointsAtLine()
        {
            var ex = LoadFails(new DataFile("mods/a.json", J(
                "{'mods': [{'id': 'm', 'sources': ['forge'],\n'tiers': [{'level': 1,\n'grants': [\n{'stat': 'mana', 'roll': [1, 2]}]}]}]}")));

            Assert.That(ex.Errors[0], Does.StartWith("mods/a.json:4"));
        }

        [TestCase("[]", "root must be an object with a 'mods' array")]
        [TestCase("{}", "'mods' must be an array")]
        [TestCase("{'mods': [], 'mod': []}", "unknown property 'mod'")]
        [TestCase("{'mods': [", "invalid JSON")]
        public void BadFile_Fails(string json, string expected)
        {
            var ex = LoadFails(new DataFile("mods/a.json", J(json)));
            Assert.That(ex.Errors[0], Does.StartWith("mods/a.json").And.Contain(expected));
        }

        [Test]
        public void CollectsErrors_AcrossModsAndFiles()
        {
            var ex = LoadFails(
                F("mods/a.json", Mod("m1", ", 'tags': ['nope']"), Mod("m2", ", 'categories': ['nope']")),
                F("mods/b.json", Mod("m3", ", 'spawn': [{'tag': 'nope', 'weight': 1}]")));

            Assert.That(ex.Message, Does.StartWith("Mod data"));
            Assert.That(ex.Errors, Has.Count.EqualTo(3));
        }

        [Test]
        public void NoFiles_GivesEmptyRegistry()
        {
            ModRegistry reg = Load();
            Assert.That(reg.Count, Is.EqualTo(0));
            Assert.That(reg.Groups.Count, Is.EqualTo(0));
        }

        [Test]
        public void Nulls_Throw()
        {
            var files = Array.Empty<DataFile>();
            Assert.Throws<ArgumentNullException>(() => ModLoader.Load(null, _modTags, _categories, _itemTags, _stats));
            Assert.Throws<ArgumentNullException>(() => ModLoader.Load(files, null, _categories, _itemTags, _stats));
            Assert.Throws<ArgumentNullException>(() => ModLoader.Load(files, _modTags, null, _itemTags, _stats));
            Assert.Throws<ArgumentNullException>(() => ModLoader.Load(files, _modTags, _categories, null, _stats));
            Assert.Throws<ArgumentNullException>(() => ModLoader.Load(files, _modTags, _categories, _itemTags, null));
        }
    }

    public class StatRollTests
    {
        [Test]
        public void Value_ToGrant()
        {
            StatGrant g = StatRoll.Value(3, 10f, 19f).ToGrant(15f);

            Assert.That(g.Kind, Is.EqualTo(StatGrantKind.Value));
            Assert.That(g.StatIndex, Is.EqualTo(3));
            Assert.That(g.Value, Is.EqualTo(15f));
        }

        [Test]
        public void Value_IgnoresHigh_AndAcceptsBounds()
        {
            StatRoll roll = StatRoll.Value(3, 10f, 19f);

            Assert.That(roll.ToGrant(10f, 999f).Value, Is.EqualTo(10f));
            Assert.That(roll.ToGrant(19f).Value, Is.EqualTo(19f));
            Assert.That(roll.HighFrom, Is.EqualTo(10f));
            Assert.That(roll.HighTo, Is.EqualTo(19f));
        }

        [Test]
        public void Range_ToGrant()
        {
            StatGrant g = StatRoll.Range(5, 1f, 2f, 3f, 4f).ToGrant(2f, 3f);

            Assert.That(g.Kind, Is.EqualTo(StatGrantKind.Range));
            Assert.That(g.Value, Is.EqualTo(2f));
            Assert.That(g.Max, Is.EqualTo(3f));
        }

        [TestCase(9f, 0f)]
        [TestCase(20f, 0f)]
        public void Value_OutOfBounds_Throws(float low, float high)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => StatRoll.Value(3, 10f, 19f).ToGrant(low, high));
        }

        [TestCase(0.5f, 3f)]
        [TestCase(1f, 5f)]
        public void Range_OutOfBounds_Throws(float low, float high)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => StatRoll.Range(5, 1f, 2f, 3f, 4f).ToGrant(low, high));
        }
    }
}