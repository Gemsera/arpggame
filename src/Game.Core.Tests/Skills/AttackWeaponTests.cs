using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Skills;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Skills
{
    /// <summary>AttackWeapon: built from an item or from numbers, validated, immutable. SkillBase's checks.</summary>
    public class AttackWeaponTests
    {
        private const double Tol = 1e-9;

        private static Dictionary<string, string> Folders() => new Dictionary<string, string>
        {
            ["stats"] = "{'stats': [" +
                "{'id': 'physical_damage', 'kind': 'range', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'local_physical_damage', 'kind': 'range', 'stage': 'offence', 'local': true}," +
                "{'id': 'local_fire_damage', 'kind': 'range', 'stage': 'offence', 'local': true}," +
                "{'id': 'local_attack_speed', 'kind': 'flat', 'stage': 'offence', 'local': true, 'decimals': 2}," +
                "{'id': 'local_critical_chance', 'kind': 'flat', 'stage': 'offence', 'local': true, 'decimals': 2}" +
                "]}",
            ["item_tags"] = "{'tags': ['axe', 'melee_weapon', 'ring']}",
            ["item_classes"] = "{'classes': [" +
                "{'id': 'axe', 'size': [2, 3], 'properties': ['local_physical_damage', 'local_fire_damage', 'local_attack_speed', 'local_critical_chance']}," +
                "{'id': 'ring', 'size': [1, 1]}]}",
            ["item_bases"] = "{'bases': [" +
                "{'id': 'fire_axe', 'class': 'axe', 'tags': ['axe', 'melee_weapon'], 'drop_level': 1," +
                " 'properties': {'local_physical_damage': [10, 20], 'local_fire_damage': [4, 8], 'local_attack_speed': 1.65, 'local_critical_chance': 5.5}}," +
                "{'id': 'ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1}]}",
            ["mods"] = "{'mods': [{'id': 'local_physical', 'sources': ['forge'], 'spawn': [{'tag': 'axe', 'weight': 1000}]," +
                       " 'tiers': [{'level': 1, 'grants': [{'stat': 'local_physical_damage', 'min': [5, 5], 'max': [10, 10]}]}]}]}",
        };

        private GameData _data;

        [SetUp]
        public void SetUp() => _data = TestData.Load(Folders());

        private Item NewItem(string baseId) => new Item(_data.ItemBases[_data.ItemBases.GetIndex(baseId)], 1, 6, _data.Mods, _data.ModCategories);

        private static double[] PerType(double physical = 0, double fire = 0, double cold = 0, double lightning = 0, double chaos = 0)
            => new[] { physical, fire, cold, lightning, chaos };

        // --- from an item ---

        [Test]
        public void FromItem_ReadsDamageSpeedCritAndTags()
        {
            Item axe = NewItem("fire_axe");

            AttackWeapon w = AttackWeapon.FromItem(axe, true, _data.Stats);

            Assert.That(w.ItemTags, Is.EqualTo(axe.Base.Tags));
            Assert.That(w.IsActive, Is.True);
            Assert.That(w.DamageMin(DamageType.Physical), Is.EqualTo(10.0));
            Assert.That(w.DamageMax(DamageType.Physical), Is.EqualTo(20.0));
            Assert.That(w.DamageMin(DamageType.Fire), Is.EqualTo(4.0));
            Assert.That(w.DamageMax(DamageType.Fire), Is.EqualTo(8.0));
            Assert.That(w.Deals(DamageType.Cold), Is.False);
            Assert.That(w.AttackSpeed, Is.EqualTo((double)1.65f)); // the exact float, stored as a float entry again
            Assert.That(w.CriticalChance, Is.EqualTo((double)5.5f));
        }

        [Test]
        public void FromItem_UsesTheFinalProperty_WithLocalMods()
        {
            Item axe = NewItem("fire_axe");
            axe.AddMod(ModRoller.RollValues(_data.Mods, _data.Mods.GetIndex("local_physical"), 0, new GameRandom(1)));

            AttackWeapon w = AttackWeapon.FromItem(axe, true, _data.Stats);

            Assert.That(w.DamageMin(DamageType.Physical), Is.EqualTo(15.0));
            Assert.That(w.DamageMax(DamageType.Physical), Is.EqualTo(30.0));
        }

        [Test]
        public void FromItem_KeepsTheActiveFlag()
        {
            Assert.That(AttackWeapon.FromItem(NewItem("fire_axe"), false, _data.Stats).IsActive, Is.False);
        }

        [Test]
        public void FromItem_WithoutWeaponProperties_IsAllZero()
        {
            AttackWeapon w = AttackWeapon.FromItem(NewItem("ring"), true, _data.Stats);

            foreach (DamageType type in DamageTypes.All)
                Assert.That(w.Deals(type), Is.False, type.ToString());
            Assert.That(w.AttackSpeed, Is.EqualTo(0.0));
            Assert.That(w.CriticalChance, Is.EqualTo(0.0));
        }

        [Test]
        public void FromItem_NullArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => AttackWeapon.FromItem(null!, true, _data.Stats));
            Assert.Throws<ArgumentNullException>(() => AttackWeapon.FromItem(NewItem("fire_axe"), true, null!));
        }

        // --- from numbers ---

        [Test]
        public void Constructor_KeepsItsValues()
        {
            TagSet tags = _data.ItemTags.ToSet("melee_weapon");

            var w = new AttackWeapon(tags, PerType(physical: 4.5, chaos: 1), PerType(physical: 7.25, chaos: 2), 1.2, 5);

            Assert.That(w.ItemTags, Is.EqualTo(tags));
            Assert.That(w.IsActive, Is.True);
            Assert.That(w.DamageMin(DamageType.Physical), Is.EqualTo(4.5));
            Assert.That(w.DamageMax(DamageType.Physical), Is.EqualTo(7.25));
            Assert.That(w.DamageMax(DamageType.Chaos), Is.EqualTo(2.0));
            Assert.That(w.Deals(DamageType.Fire), Is.False);
            Assert.That(w.AttackSpeed, Is.EqualTo(1.2));
            Assert.That(w.CriticalChance, Is.EqualTo(5.0));
        }

        [Test]
        public void Constructor_CopiesTheArrays()
        {
            double[] min = PerType(physical: 1), max = PerType(physical: 2);
            var w = new AttackWeapon(TagSet.Empty, min, max, 1, 0);

            min[0] = 50;
            max[0] = 60;

            Assert.That(w.DamageMin(DamageType.Physical), Is.EqualTo(1.0));
            Assert.That(w.DamageMax(DamageType.Physical), Is.EqualTo(2.0));
        }

        [Test]
        public void Constructor_BadArguments_Throw()
        {
            double[] ok = PerType();

            Assert.Throws<ArgumentNullException>(() => _ = new AttackWeapon(TagSet.Empty, null!, ok, 1, 0));
            Assert.Throws<ArgumentNullException>(() => _ = new AttackWeapon(TagSet.Empty, ok, null!, 1, 0));
            Assert.Throws<ArgumentException>(() => _ = new AttackWeapon(TagSet.Empty, new double[4], ok, 1, 0));
            Assert.Throws<ArgumentException>(() => _ = new AttackWeapon(TagSet.Empty, ok, new double[6], 1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new AttackWeapon(TagSet.Empty, PerType(physical: -1), ok, 1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new AttackWeapon(TagSet.Empty, ok, PerType(fire: double.NaN), 1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new AttackWeapon(TagSet.Empty, ok, PerType(fire: double.PositiveInfinity), 1, 0));
            Assert.Throws<ArgumentException>(() => _ = new AttackWeapon(TagSet.Empty, PerType(physical: 5), PerType(physical: 4), 1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new AttackWeapon(TagSet.Empty, ok, ok, -0.1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new AttackWeapon(TagSet.Empty, ok, ok, double.NaN, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new AttackWeapon(TagSet.Empty, ok, ok, 1, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new AttackWeapon(TagSet.Empty, ok, ok, 1, double.PositiveInfinity));
        }

        // --- SkillBase ---

        [Test]
        public void SkillBase_DefaultsToMultiplier1()
        {
            var b = new SkillBase(null);

            Assert.That(b.Weapon, Is.Null);
            Assert.That(b.SpellBaseMultiplier, Is.EqualTo(1.0));
            Assert.That(b.IsValid, Is.True);
            Assert.That(SkillBase.None.IsValid, Is.True);
            Assert.That(default(SkillBase).IsValid, Is.False);
        }

        [TestCase(0.0)]
        [TestCase(-1.0)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void SkillBase_BadMultiplier_Throws(double multiplier)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new SkillBase(null, multiplier));
        }
    }
}
