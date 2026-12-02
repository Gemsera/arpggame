using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    /// <summary>ItemText: display text for items, mods, tiers and requirements.</summary>
    public class ItemTextTests
    {
        private static string Mod(string id, string tag, string tiers)
            => "{'id': '" + id + "', 'sources': ['forge'], 'spawn': [{'tag': '" + tag + "', 'weight': 1000}], 'tiers': [" + tiers + "]}";

        private static readonly Dictionary<string, string> Folders = new Dictionary<string, string>
        {
            ["stats"] = "{'stats': [" +
                "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'fire', 'kind': 'range', 'stage': 'offence'}," +
                "{'id': 'local_armour', 'kind': 'flat', 'stage': 'defences', 'local': true, 'global_target': 'armour'}," +
                "{'id': 'local_armour_inc', 'kind': 'increased', 'stage': 'defences', 'target': 'local_armour', 'local': true}," +
                "{'id': 'local_phys', 'kind': 'range', 'stage': 'offence', 'local': true}," +
                "{'id': 'local_speed', 'kind': 'flat', 'stage': 'offence', 'local': true, 'decimals': 2}]}",
            ["item_tags"] = "{'tags': ['ring', 'armour', 'weapon']}",
            ["item_classes"] = "{'classes': [" +
                "{'id': 'ring', 'size': [1, 1]}," +
                "{'id': 'body_armour', 'size': [2, 3], 'properties': ['local_armour']}," +
                "{'id': 'axe', 'size': [2, 3], 'properties': ['local_phys', 'local_speed']}]}",
            ["item_bases"] = "{'bases': [" +
                "{'id': 'coral_ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1, 'implicits': [{'stat': 'life', 'value': 20}]}," +
                "{'id': 'plate_vest', 'class': 'body_armour', 'tags': ['armour'], 'drop_level': 1," +
                " 'requirements': {'level': 10, 'strength': 30}, 'properties': {'local_armour': 100}}," +
                "{'id': 'hatchet', 'class': 'axe', 'tags': ['weapon'], 'drop_level': 1," +
                " 'requirements': {'dexterity': 12, 'intelligence': 5}, 'properties': {'local_phys': [40, 60], 'local_speed': 1.5}}]}",
            ["mods"] = "{'mods': [" + string.Join(",",
                Mod("flat_life", "ring",
                    "{'level': 1, 'grants': [{'stat': 'life', 'roll': [10, 19]}]}," +
                    "{'level': 10, 'grants': [{'stat': 'life', 'roll': [20, 29]}]}," +
                    "{'level': 20, 'grants': [{'stat': 'life', 'roll': [30, 39]}]}"),
                Mod("added_fire", "ring", "{'level': 1, 'grants': [{'stat': 'fire', 'min': [1, 2], 'max': [3, 4]}]}"),
                Mod("life_and_strength", "ring",
                    "{'level': 1, 'grants': [{'stat': 'life', 'roll': [5, 9]}, {'stat': 'strength', 'roll': [10, 20]}]}"),
                Mod("inc_armour", "armour", "{'level': 1, 'grants': [{'stat': 'local_armour_inc', 'roll': [1, 100]}]}")) + "]}",
        };

        private GameData _data;

        [SetUp]
        public void SetUp()
        {
            _data = TestData.Load(Folders);
        }

        private Item New(string baseId) => new Item(_data.ItemBases[_data.ItemBases.GetIndex(baseId)], 30, 6, _data.Mods, _data.ModCategories);

        private RolledMod Rolled(string mod, int tier, params RolledValue[] values)
            => new RolledMod(_data.Mods.GetIndex(mod), tier, values);

        /// <summary>A rare ring: flat_life tier 2 (25), added_fire (2-3), life_and_strength (6, 15).</summary>
        private Item RareRing()
        {
            Item ring = New("coral_ring");
            ring.AddMod(Rolled("flat_life", 1, new RolledValue(25f)));
            ring.AddMod(Rolled("added_fire", 0, new RolledValue(2f, 3f)));
            ring.AddMod(Rolled("life_and_strength", 0, new RolledValue(6f), new RolledValue(15f)));
            return ring;
        }

        // --- title, requirements ---

        [Test]
        public void Title_ShowsBaseAndRarity()
        {
            Item ring = RareRing();

            Assert.That(ItemText.Title(New("coral_ring")), Is.EqualTo("coral_ring (Normal)"));
            Assert.That(ItemText.Title(ring), Is.EqualTo("coral_ring (Rare)"));
            ring.MarkUnidentified();
            Assert.That(ItemText.Title(ring), Is.EqualTo("coral_ring (Rare, unidentified)"));
        }

        [Test]
        public void Requirements_ListOnlyWhatsNeeded()
        {
            Assert.That(ItemText.Requirements(New("plate_vest").Base.Requirements), Is.EqualTo("requires level 10, 30 strength"));
            Assert.That(ItemText.Requirements(New("hatchet").Base.Requirements), Is.EqualTo("requires 12 dexterity, 5 intelligence"));
            Assert.That(ItemText.Requirements(ItemRequirements.None), Is.EqualTo(""));
        }

        [Test]
        public void Unmet_SaysWhatsNeededAndWhatTheCharacterHas()
        {
            Assert.That(ItemText.Unmet(new UnmetRequirement(RequirementKind.Strength, 30, 20f)), Is.EqualTo("needs 30 strength, has 20"));
            Assert.That(ItemText.Unmet(new UnmetRequirement(RequirementKind.Intelligence, 40, 12.5f)), Is.EqualTo("needs 40 intelligence, has 12.5"));
            Assert.That(ItemText.Unmet(new UnmetRequirement(RequirementKind.Level, 10, 9f)), Is.EqualTo("needs level 10, has 9"));
        }

        // --- properties and implicits ---

        [Test]
        public void Properties_UseTheStatsDecimals_AndMarkModifiedValues()
        {
            Item vest = New("plate_vest");
            Assert.That(ItemText.Properties(vest, _data.Stats), Is.EqualTo(new[] { "local_armour: 100" }));

            vest.AddMod(Rolled("inc_armour", 0, new RolledValue(50f)));
            Assert.That(ItemText.Properties(vest, _data.Stats), Is.EqualTo(new[] { "local_armour: 150 (modified)" }));
        }

        [Test]
        public void Properties_ShowRangesAndDecimals()
        {
            Assert.That(ItemText.Properties(New("hatchet"), _data.Stats),
                        Is.EquivalentTo(new[] { "local_phys: 40–60", "local_speed: 1.50" }));
        }

        [Test]
        public void Implicits_OneLinePerGrant()
        {
            Assert.That(ItemText.Implicits(New("coral_ring"), _data.Stats), Is.EqualTo(new[] { "life: 20" }));
            Assert.That(ItemText.Implicits(New("plate_vest"), _data.Stats), Is.Empty);
        }

        // --- mods and tiers ---

        [Test]
        public void Mods_ShowIdTierAndValues()
        {
            Assert.That(ItemText.Mods(RareRing(), _data.Mods), Is.EqualTo(new[]
            {
                "flat_life tier 2/3: 25",
                "added_fire tier 1/1: 2–3",
                "life_and_strength tier 1/1: 6, 15",
            }));
        }

        [Test]
        public void Mods_IncreasedValues_ReadAsPercent()
        {
            Item vest = New("plate_vest");
            vest.AddMod(Rolled("inc_armour", 0, new RolledValue(50f)));

            Assert.That(ItemText.Mods(vest, _data.Mods), Is.EqualTo(new[] { "inc_armour tier 1/1: 50% increased" }));
        }

        [Test]
        public void Mods_Unidentified_AreHidden()
        {
            Item ring = RareRing();
            ring.MarkUnidentified();

            Assert.That(ItemText.Mods(ring, _data.Mods), Is.EqualTo(new[] { ItemText.UnidentifiedLine }));
        }

        [Test]
        public void Mods_NoMods_NoLines_EvenUnidentified()
        {
            Item ring = New("coral_ring");
            Assert.That(ItemText.Mods(ring, _data.Mods), Is.Empty);
            ring.MarkUnidentified();
            Assert.That(ItemText.Mods(ring, _data.Mods), Is.Empty);
        }

        [TestCase(0, 3, "tier 1/3")]
        [TestCase(2, 3, "tier 3/3")]
        [TestCase(0, 1, "tier 1/1")]
        public void Tier_IsOneBasedFromTheLowest(int index, int count, string expected)
        {
            Assert.That(ItemText.Tier(index, count), Is.EqualTo(expected));
        }

        [Test]
        public void HighestTier_HasTheHighestNumber()
        {
            Item ring = New("coral_ring");
            ring.AddMod(Rolled("flat_life", 2, new RolledValue(35f)));

            Assert.That(ItemText.Mods(ring, _data.Mods)[0], Is.EqualTo("flat_life tier 3/3: 35"));
        }

        // --- whole tooltip ---

        [Test]
        public void Lines_TitleLevelRequirementsPropertiesImplicitsMods()
        {
            Assert.That(ItemText.Lines(RareRing(), _data.Mods), Is.EqualTo(new[]
            {
                "coral_ring (Rare)",
                "item level 30",
                "life: 20",
                "flat_life tier 2/3: 25",
                "added_fire tier 1/1: 2–3",
                "life_and_strength tier 1/1: 6, 15",
            }));

            Item vest = New("plate_vest");
            Assert.That(ItemText.Lines(vest, _data.Mods), Is.EqualTo(new[]
            {
                "plate_vest (Normal)",
                "item level 30",
                "requires level 10, 30 strength",
                "local_armour: 100",
            }));
        }

        [Test]
        public void NullArguments_Throw()
        {
            Item ring = New("coral_ring");
            Assert.Throws<ArgumentNullException>(() => ItemText.Title(null));
            Assert.Throws<ArgumentNullException>(() => ItemText.Properties(null, _data.Stats));
            Assert.Throws<ArgumentNullException>(() => ItemText.Properties(ring, null));
            Assert.Throws<ArgumentNullException>(() => ItemText.Implicits(null, _data.Stats));
            Assert.Throws<ArgumentNullException>(() => ItemText.Mods(null, _data.Mods));
            Assert.Throws<ArgumentNullException>(() => ItemText.Mods(ring, null));
            Assert.Throws<ArgumentNullException>(() => ItemText.Mod(null, _data.Mods));
            Assert.Throws<ArgumentNullException>(() => ItemText.Lines(ring, null));
        }
    }
}
