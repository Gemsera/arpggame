using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    /// <summary>Final item properties: base values with local implicits and mods applied, rounded down.</summary>
    public class ItemPropertyTests
    {
        private const float Tol = 1e-5f;
        private static readonly StatSource Source = new StatSource(StatSourceKind.Item, 1);

        private static readonly Dictionary<string, string> Folders = new Dictionary<string, string>
        {
            ["stats"] = "{'stats': [" +
                "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'local_armour', 'kind': 'flat', 'stage': 'defences', 'local': true, 'global_target': 'armour'}," +
                "{'id': 'local_evasion', 'kind': 'flat', 'stage': 'defences', 'local': true}," +
                "{'id': 'local_armour_inc', 'kind': 'increased', 'stage': 'defences', 'target': 'local_armour', 'local': true}," +
                "{'id': 'local_defence_inc', 'kind': 'increased', 'stage': 'defences', 'target': ['local_armour', 'local_evasion'], 'local': true}," +
                "{'id': 'local_phys', 'kind': 'range', 'stage': 'offence', 'local': true}," +
                "{'id': 'local_phys_inc', 'kind': 'increased', 'stage': 'offence', 'target': 'local_phys', 'local': true}," +
                "{'id': 'local_fire', 'kind': 'range', 'stage': 'offence', 'local': true}," +
                "{'id': 'local_speed', 'kind': 'flat', 'stage': 'offence', 'local': true, 'decimals': 2}," +
                "{'id': 'local_speed_inc', 'kind': 'increased', 'stage': 'offence', 'target': 'local_speed', 'local': true}" +
                "]}",
            ["item_tags"] = "{'tags': ['armour', 'weapon']}",
            ["item_classes"] = "{'classes': [" +
                "{'id': 'body_armour', 'size': [2, 3], 'properties': ['local_armour', 'local_evasion']}," +
                "{'id': 'one_hand_axe', 'size': [2, 3], 'properties': ['local_phys', 'local_speed']}]}",
            ["item_bases"] = "{'bases': [" +
                "{'id': 'vest', 'class': 'body_armour', 'tags': ['armour'], 'drop_level': 1, 'properties': {'local_armour': 100}}," +
                "{'id': 'robe', 'class': 'body_armour', 'tags': ['armour'], 'drop_level': 1, 'implicits': [{'stat': 'local_armour', 'value': 10}]}," +
                "{'id': 'axe', 'class': 'one_hand_axe', 'tags': ['weapon'], 'drop_level': 1, " +
                "  'properties': {'local_phys': [40, 60], 'local_speed': 1.5}}," +
                "{'id': 'fancy_axe', 'class': 'one_hand_axe', 'tags': ['weapon'], 'drop_level': 1, 'properties': {'local_speed': 1.65}}" +
                "]}",
            ["mods"] = "{'mods': [" + string.Join(",",
                Mod("flat_armour", "armour", "{'stat': 'local_armour', 'roll': [1, 20000]}"),
                Mod("neg_armour", "armour", "{'stat': 'local_armour', 'roll': [-500, -1]}"),
                Mod("inc_armour", "armour", "{'stat': 'local_armour_inc', 'roll': [1, 100]}"),
                Mod("inc_defences", "armour", "{'stat': 'local_defence_inc', 'roll': [1, 50]}"),
                Mod("flat_life", "armour", "{'stat': 'life', 'roll': [1, 50]}"),
                Mod("add_fire", "weapon", "{'stat': 'local_fire', 'min': [1, 5], 'max': [5, 10]}"),
                Mod("inc_phys", "weapon", "{'stat': 'local_phys_inc', 'roll': [1, 100]}"),
                Mod("inc_speed", "weapon", "{'stat': 'local_speed_inc', 'roll': [1, 50]}")) + "]}",
        };

        private static string Mod(string id, string tag, string grant)
            => "{'id': '" + id + "', 'sources': ['forge'], 'spawn': [{'tag': '" + tag + "', 'weight': 1000}], " +
               "'tiers': [{'level': 1, 'grants': [" + grant + "]}]}";

        private GameData _data;

        [SetUp]
        public void SetUp()
        {
            _data = TestData.Load(Folders);
        }

        private int S(string id) => _data.Stats.GetIndex(id);

        private Item New(string baseId, params (string mod, float low, float high)[] mods)
        {
            var item = new Item(_data.ItemBases[_data.ItemBases.GetIndex(baseId)], 50, 6, _data.Mods, _data.ModCategories);
            foreach ((string mod, float low, float high) in mods)
                item.AddMod(RolledOf(mod, low, high));
            return item;
        }

        private RolledMod RolledOf(string mod, float low, float high = 0f)
            => new RolledMod(_data.Mods.GetIndex(mod), 0, new RolledValue(low, high));

        private ItemProperty Prop(Item item, string statId)
        {
            Assert.That(item.TryGetProperty(S(statId), out ItemProperty p), Is.True, $"no '{statId}' property");
            return p;
        }

        // --- values ---

        [Test]
        public void BaseOnly_IsTheBaseValue_NotModified()
        {
            Item vest = New("vest");

            Assert.That(vest.Properties, Has.Count.EqualTo(1));
            ItemProperty armour = Prop(vest, "local_armour");
            Assert.That(armour.Min, Is.EqualTo(100f));
            Assert.That(armour.Max, Is.EqualTo(100f));
            Assert.That(armour.BaseMin, Is.EqualTo(100f));
            Assert.That(armour.AddedMin, Is.EqualTo(0f));
            Assert.That(armour.IncreasedPercent, Is.EqualTo(0f));
            Assert.That(armour.IsModified, Is.False);
        }

        [Test]
        public void FlatThenIncreased_KeepsBaseAndAddedSeparate()
        {
            // (100 + 20) × 1.5 = 180
            ItemProperty armour = Prop(New("vest", ("flat_armour", 20, 0), ("inc_armour", 50, 0)), "local_armour");

            Assert.That(armour.Min, Is.EqualTo(180f));
            Assert.That(armour.BaseMin, Is.EqualTo(100f));
            Assert.That(armour.AddedMin, Is.EqualTo(20f));
            Assert.That(armour.IncreasedPercent, Is.EqualTo(50f));
            Assert.That(armour.IsModified, Is.True);
        }

        [Test]
        public void JustUnderAWholeNumber_RoundsDown()
        {
            // 100 × 1.3999 = 139.99 → 139
            Assert.That(Prop(New("vest", ("inc_armour", 39.99f, 0)), "local_armour").Min, Is.EqualTo(139f));
        }

        [Test]
        public void LargeValue_RoundsDownToWhole()
        {
            // 100 + 12245.67 = 12345.67 → 12345
            Assert.That(Prop(New("vest", ("flat_armour", 12245.67f, 0)), "local_armour").Min, Is.EqualTo(12345f));
        }

        [TestCase(10f, 1.65f)]  // 1.5 × 1.10 = 1.65
        [TestCase(13f, 1.69f)]  // 1.5 × 1.13 = 1.695 → 1.69
        [TestCase(33f, 1.99f)]  // 1.5 × 1.33 = 1.995 → 1.99
        public void TwoDecimalStat_RoundsDownToHundredths(float increased, float expected)
        {
            Assert.That(Prop(New("axe", ("inc_speed", increased, 0)), "local_speed").Min, Is.EqualTo(expected).Within(Tol));
        }

        [Test]
        public void FloatStoredFraction_DoesNotLoseAStep()
        {
            // 1.65f is 1.6499999762 as a float; it must stay 1.65, not round down to 1.64.
            Assert.That(Prop(New("fancy_axe"), "local_speed").Min, Is.EqualTo(1.65f).Within(Tol));
        }

        [Test]
        public void FloatStoredFraction_DisplaysAtStatDecimals()
        {
            int speed = S("local_speed");
            ItemProperty prop = Prop(New("fancy_axe"), "local_speed");

            Assert.That(StatFormula.Format(prop.Min, _data.Stats[speed].Decimals), Is.EqualTo("1.65"));
        }

        [Test]
        public void Range_ScalesAndRoundsEachEndSeparately()
        {
            // 40 × 1.33 = 53.2 → 53; 60 × 1.33 = 79.8 → 79
            ItemProperty phys = Prop(New("axe", ("inc_phys", 33, 0)), "local_phys");

            Assert.That(phys.Min, Is.EqualTo(53f));
            Assert.That(phys.Max, Is.EqualTo(79f));
            Assert.That(phys.BaseMin, Is.EqualTo(40f));
            Assert.That(phys.BaseMax, Is.EqualTo(60f));
        }

        [Test]
        public void AddedDamage_WithNoBase_IsItsOwnProperty()
        {
            ItemProperty fire = Prop(New("axe", ("add_fire", 2, 7)), "local_fire");

            Assert.That(fire.BaseMin, Is.EqualTo(0f));
            Assert.That(fire.BaseMax, Is.EqualTo(0f));
            Assert.That(fire.AddedMin, Is.EqualTo(2f));
            Assert.That(fire.AddedMax, Is.EqualTo(7f));
            Assert.That(fire.Min, Is.EqualTo(2f));
            Assert.That(fire.Max, Is.EqualTo(7f));
            Assert.That(fire.IsModified, Is.True);
        }

        [Test]
        public void LocalImplicit_CountsAsAdded_AndShowsModified()
        {
            ItemProperty armour = Prop(New("robe"), "local_armour");

            Assert.That(armour.BaseMin, Is.EqualTo(0f));
            Assert.That(armour.AddedMin, Is.EqualTo(10f));
            Assert.That(armour.Min, Is.EqualTo(10f));
            Assert.That(armour.IsModified, Is.True);
        }

        [Test]
        public void IncreasedWithSeveralTargets_AppliesToEach_ButCreatesNoProperty()
        {
            Item vest = New("vest", ("inc_defences", 10, 0));

            Assert.That(Prop(vest, "local_armour").Min, Is.EqualTo(110f));
            // No base or flat evasion: increased alone makes no evasion property.
            Assert.That(vest.TryGetProperty(S("local_evasion"), out _), Is.False);
        }

        [Test]
        public void NegativeTotal_ClampsAtZero()
        {
            ItemProperty armour = Prop(New("vest", ("neg_armour", -500, 0)), "local_armour");

            Assert.That(armour.Min, Is.EqualTo(0f));
            Assert.That(armour.AddedMin, Is.EqualTo(-500f));
        }

        [Test]
        public void NonLocalMods_DoNotTouchProperties()
        {
            Item vest = New("vest", ("flat_life", 30, 0));

            Assert.That(vest.Properties, Has.Count.EqualTo(1));
            Assert.That(Prop(vest, "local_armour").IsModified, Is.False);
        }

        [Test]
        public void Properties_AreInStatIndexOrder()
        {
            IReadOnlyList<ItemProperty> props = New("axe", ("add_fire", 2, 7)).Properties;

            Assert.That(props, Has.Count.EqualTo(3));
            for (int i = 1; i < props.Count; i++)
                Assert.That(props[i].StatIndex, Is.GreaterThan(props[i - 1].StatIndex));
        }

        [Test]
        public void Compiler_MatchesItem()
        {
            Item axe = New("axe", ("inc_phys", 20, 0), ("add_fire", 1, 5));

            ItemProperty[] fresh = ItemPropertyCompiler.Compile(axe.Base, axe.Mods, _data.Mods);

            Assert.That(fresh, Has.Length.EqualTo(axe.Properties.Count));
            for (int i = 0; i < fresh.Length; i++)
            {
                Assert.That(fresh[i].StatIndex, Is.EqualTo(axe.Properties[i].StatIndex));
                Assert.That(fresh[i].Min, Is.EqualTo(axe.Properties[i].Min));
                Assert.That(fresh[i].Max, Is.EqualTo(axe.Properties[i].Max));
            }
        }

        // --- cache ---

        [Test]
        public void Properties_AreCached_UntilModsChange()
        {
            Item vest = New("vest");
            IReadOnlyList<ItemProperty> first = vest.Properties;

            Assert.That(vest.Properties, Is.SameAs(first));

            vest.AddMod(RolledOf("inc_armour", 50));
            Assert.That(vest.Properties, Is.Not.SameAs(first));
            Assert.That(Prop(vest, "local_armour").Min, Is.EqualTo(150f));
        }

        [Test]
        public void ReplaceModAt_RecompilesProperties()
        {
            Item vest = New("vest", ("inc_armour", 50, 0));
            Assert.That(Prop(vest, "local_armour").Min, Is.EqualTo(150f));

            vest.ReplaceModAt(0, RolledOf("inc_armour", 20));

            Assert.That(Prop(vest, "local_armour").Min, Is.EqualTo(120f));
        }

        [Test]
        public void RemoveModAt_RecompilesProperties()
        {
            Item vest = New("vest", ("flat_armour", 25, 0));
            Assert.That(Prop(vest, "local_armour").Min, Is.EqualTo(125f));

            vest.RemoveModAt(0);

            Assert.That(Prop(vest, "local_armour").Min, Is.EqualTo(100f));
            Assert.That(Prop(vest, "local_armour").IsModified, Is.False);
        }

        // --- ApplyTo ---

        [Test]
        public void ApplyTo_AddsRoundedFinalArmour_AsFlatArmour()
        {
            var stats = new StatCollection(_data.Stats);

            New("vest", ("inc_armour", 39.99f, 0)).ApplyTo(stats, Source);

            Assert.That(stats.EntriesFor(S("armour")), Has.Count.EqualTo(1));
            Assert.That(stats.Sum(S("armour")), Is.EqualTo(139f)); // same as the tooltip value
            Assert.That(stats.EntriesFor(S("armour"))[0].Source, Is.EqualTo(Source));
        }

        [Test]
        public void ApplyTo_WeaponProperties_StayOnTheItem()
        {
            var stats = new StatCollection(_data.Stats);

            New("axe", ("inc_phys", 20, 0), ("add_fire", 2, 7), ("inc_speed", 10, 0)).ApplyTo(stats, Source);

            Assert.That(stats.EntryCount, Is.EqualTo(0));
            Assert.That(stats.PerEntryCount, Is.EqualTo(0));
        }

        [Test]
        public void ApplyTo_OtherRegistry_Throws()
        {
            GameData other = TestData.Load(Folders);

            var ex = Assert.Throws<ArgumentException>(() => New("vest").ApplyTo(new StatCollection(other.Stats), Source));
            Assert.That(ex.Message, Does.Contain("stat registry"));
        }

        [Test]
        public void ModRegistry_KnowsItsStats()
        {
            Assert.That(_data.Mods.Stats, Is.SameAs(_data.Stats));
        }
    }
}