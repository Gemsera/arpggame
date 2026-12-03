using System;
using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Crafting;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Skills;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Characters
{
    /// <summary>Skills on a character: giving and removing them, compiling them from the main hand, and the cache.</summary>
    public class CharacterSkillTests
    {
        private const double Tol = 1e-9;
        private static readonly StatSource Debug = new StatSource(StatSourceKind.Buff, 9999);

        private static Dictionary<string, string> Folders() => new Dictionary<string, string>
        {
            ["tags"] = "{'tags': ['attack', 'spell', 'melee', 'projectile', 'physical', 'fire', 'axe']}",
            ["stats"] = "{'stats': [" +
                "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'dexterity', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'intelligence', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'accuracy_rating', 'kind': 'flat', 'stage': 'offence'}," +
                "{'id': 'physical_damage', 'kind': 'range', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'fire_damage', 'kind': 'range', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'critical_chance', 'kind': 'flat', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'critical_multiplier', 'kind': 'flat', 'stage': 'offence'}," +
                "{'id': 'attack_speed', 'kind': 'flat', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'cast_speed', 'kind': 'flat', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'local_physical_damage', 'kind': 'range', 'stage': 'offence', 'local': true}," +
                "{'id': 'local_attack_speed', 'kind': 'flat', 'stage': 'offence', 'local': true, 'decimals': 2}," +
                "{'id': 'local_critical_chance', 'kind': 'flat', 'stage': 'offence', 'local': true, 'decimals': 2}," +
                "{'id': 'damage_effectiveness', 'kind': 'flat', 'stage': 'offence', 'skill': true}," +
                "{'id': 'skill_fire_damage', 'kind': 'range', 'stage': 'offence', 'decimals': 2, 'skill': true}," +
                "{'id': 'base_cast_time', 'kind': 'flat', 'stage': 'offence', 'decimals': 2, 'skill': true}," +
                "{'id': 'base_critical_chance', 'kind': 'flat', 'stage': 'offence', 'decimals': 2, 'skill': true}" +
                "]}",
            ["characters"] = "{'grants': [{'stat': 'strength', 'value': 20}, {'stat': 'critical_multiplier', 'value': 150}," +
                             " {'stat': 'accuracy_rating', 'value': 300}]}",
            ["character_classes"] = "{'classes': [{'id': 'witch'}]}",
            ["item_tags"] = "{'tags': [{'id': 'axe', 'skill_tag': 'axe'}, 'melee_weapon']}",
            ["item_classes"] = "{'classes': [" +
                "{'id': 'axe', 'size': [2, 3], 'properties': ['local_physical_damage', 'local_attack_speed', 'local_critical_chance']}]}",
            ["item_bases"] = "{'bases': [" +
                "{'id': 'hatchet', 'class': 'axe', 'tags': ['axe', 'melee_weapon'], 'drop_level': 1," +
                " 'properties': {'local_physical_damage': [10, 20], 'local_attack_speed': 1.5, 'local_critical_chance': 5}}," +
                "{'id': 'heavy_axe', 'class': 'axe', 'tags': ['axe', 'melee_weapon'], 'drop_level': 1, 'requirements': {'strength': 30}," +
                " 'properties': {'local_physical_damage': [10, 20], 'local_attack_speed': 1.5, 'local_critical_chance': 5}}]}",
            ["containers"] = "{'containers': [{'id': 'equipment', 'stats': 'character', 'slots': [" +
                "{'id': 'main_hand', 'role': 'main_hand', 'accepts': ['axe']}, {'id': 'off_hand', 'accepts': ['axe']}]}]}",
            ["mods"] = "{'mods': [{'id': 'local_physical', 'sources': ['forge'], 'spawn': [{'tag': 'axe', 'weight': 1000}]," +
                       " 'tiers': [{'level': 1, 'grants': [{'stat': 'local_physical_damage', 'min': [5, 5], 'max': [10, 10]}]}]}]}",
            ["crafting"] = "{'temper': {'success': 1, 'fail': 0, 'drop': 0}}",
            ["skills"] = "{'skills': [" +
                "{'id': 'strike', 'tags': ['attack', 'melee', 'physical'], 'delivery': 'melee', 'weapon_tags': ['melee_weapon'], 'levels': [" +
                "  {'level': 1, 'stats': [{'stat': 'damage_effectiveness', 'value': 150}]}," +
                "  {'level': 2, 'stats': [{'stat': 'damage_effectiveness', 'value': 200}]}]}," +
                "{'id': 'big_strike', 'tags': ['attack', 'melee', 'physical'], 'delivery': 'melee', 'weapon_tags': ['melee_weapon'], 'levels': [" +
                "  {'level': 1, 'stats': [{'stat': 'damage_effectiveness', 'value': 200}]}]}," +
                "{'id': 'fireball', 'tags': ['spell', 'projectile', 'fire'], 'delivery': 'projectile'," +
                "  'stats': [{'stat': 'base_cast_time', 'value': 0.75}, {'stat': 'base_critical_chance', 'value': 6}]," +
                "  'levels': [" +
                "  {'level': 1, 'stats': [{'stat': 'skill_fire_damage', 'min': 10, 'max': 20}]}," +
                "  {'level': 2, 'stats': [{'stat': 'skill_fire_damage', 'min': 20, 'max': 40}]}," +
                "  {'level': 3, 'stats': [{'stat': 'skill_fire_damage', 'min': 30, 'max': 60}]}]}" +
                "]}",
        };

        private GameData _data;
        private SlotRef _mainHand;
        private SlotRef _offHand;

        [SetUp]
        public void SetUp()
        {
            _data = TestData.Load(Folders());
            _mainHand = _data.Containers.FindSlot("equipment", "main_hand");
            _offHand = _data.Containers.FindSlot("equipment", "off_hand");
        }

        private Character Witch() => new Character(_data, "witch", 1);

        private Item NewItem(string baseId) => new Item(_data.ItemBases[_data.ItemBases.GetIndex(baseId)], 1, 6, _data.Mods, _data.ModCategories);

        private Character WitchWithHatchet()
        {
            Character c = Witch();
            Assert.That(c.Equip(_mainHand, NewItem("hatchet")).Succeeded, Is.True);
            return c;
        }

        // --- giving and removing skills ---

        [Test]
        public void NewCharacter_HasNoSkills()
        {
            Character c = Witch();

            Assert.That(c.Skills, Is.Empty);
            Assert.That(c.HasSkill("fireball"), Is.False);
        }

        [Test]
        public void SetSkill_AddsTheSkill_AndBumpsVersion()
        {
            Character c = Witch();
            int version = c.Version;

            c.SetSkill("fireball", 2);

            Assert.That(c.Version, Is.EqualTo(version + 1));
            Assert.That(c.HasSkill("fireball"), Is.True);
            Assert.That(c.Skills.Count, Is.EqualTo(1));
            Assert.That(c.Skills[0].Skill.Id, Is.EqualTo("fireball"));
            Assert.That(c.Skills[0].Level, Is.EqualTo(2));
        }

        [Test]
        public void SetSkill_AgainWithAnotherLevel_ChangesTheLevel_InPlace()
        {
            Character c = Witch();
            c.SetSkill("strike", 1);
            c.SetSkill("fireball", 1);
            int version = c.Version;

            c.SetSkill("strike", 2);

            Assert.That(c.Version, Is.EqualTo(version + 1));
            Assert.That(c.Skills.Count, Is.EqualTo(2));
            Assert.That(c.Skills[0].Skill.Id, Is.EqualTo("strike"));
            Assert.That(c.Skills[0].Level, Is.EqualTo(2));
            Assert.That(c.Skills[1].Skill.Id, Is.EqualTo("fireball"));
        }

        [Test]
        public void SetSkill_SameLevel_ChangesNothing()
        {
            Character c = Witch();
            c.SetSkill("fireball", 2);
            int version = c.Version;

            c.SetSkill("fireball", 2);

            Assert.That(c.Version, Is.EqualTo(version));
        }

        [Test]
        public void SetSkill_DoesntRebuildTheCharactersStats()
        {
            Character c = Witch();
            _ = c.Stats;
            int rebuilds = c.RebuildCount;

            c.SetSkill("fireball", 1);
            _ = c.Stats;

            Assert.That(c.RebuildCount, Is.EqualTo(rebuilds));
        }

        [TestCase("nope")]
        [TestCase("")]
        [TestCase(null)]
        public void SetSkill_UnknownSkill_Throws(string? id)
        {
            Character c = Witch();

            var e = Assert.Throws<ArgumentException>(() => c.SetSkill(id!, 1));
            Assert.That(e!.Message, Does.Contain("Unknown skill"));
            Assert.That(c.Skills, Is.Empty);
        }

        [TestCase(0)]
        [TestCase(4)]
        [TestCase(-1)]
        public void SetSkill_LevelTheSkillDoesntHave_Throws_WithAClearMessage(int level)
        {
            Character c = Witch();
            int version = c.Version;

            var e = Assert.Throws<ArgumentOutOfRangeException>(() => c.SetSkill("fireball", level));

            Assert.That(e!.Message, Does.Contain("Skill 'fireball' has levels 1 to 3; " + level + " isn't one of them."));
            Assert.That(c.Skills, Is.Empty);
            Assert.That(c.Version, Is.EqualTo(version));
        }

        [Test]
        public void SetSkill_BadLevel_LeavesAnExistingSkillAlone()
        {
            Character c = Witch();
            c.SetSkill("fireball", 2);

            Assert.Throws<ArgumentOutOfRangeException>(() => c.SetSkill("fireball", 9));

            Assert.That(c.Skills[0].Level, Is.EqualTo(2));
        }

        [Test]
        public void RemoveSkill_RemovesIt_AndBumpsVersion()
        {
            Character c = Witch();
            c.SetSkill("fireball", 1);
            int version = c.Version;

            Assert.That(c.RemoveSkill("fireball"), Is.True);

            Assert.That(c.HasSkill("fireball"), Is.False);
            Assert.That(c.Skills, Is.Empty);
            Assert.That(c.Version, Is.EqualTo(version + 1));
        }

        [Test]
        public void RemoveSkill_ItDoesntHave_ReturnsFalse_AndChangesNothing()
        {
            Character c = Witch();
            int version = c.Version;

            Assert.That(c.RemoveSkill("fireball"), Is.False);
            Assert.That(c.Version, Is.EqualTo(version));
        }

        [Test]
        public void RemoveSkill_UnknownSkill_Throws()
        {
            Assert.Throws<ArgumentException>(() => Witch().RemoveSkill("nope"));
        }

        // --- compiling ---

        [Test]
        public void GetCompiledSkill_SkillTheCharacterDoesntHave_Throws()
        {
            Character c = Witch();

            var e = Assert.Throws<KeyNotFoundException>(() => c.GetCompiledSkill("fireball"));
            Assert.That(e!.Message, Does.Contain("fireball"));
        }

        [Test]
        public void GetCompiledSkill_UnknownSkill_Throws()
        {
            Assert.Throws<ArgumentException>(() => Witch().GetCompiledSkill("nope"));
        }

        [Test]
        public void Spell_CompilesWithoutAWeapon()
        {
            Character c = Witch();
            c.SetSkill("fireball", 2);

            CompiledSkill s = c.GetCompiledSkill("fireball");

            Assert.That(s.Usable, Is.True);
            Assert.That(s.Level, Is.EqualTo(2));
            Assert.That(s.DamageMin(DamageType.Fire), Is.EqualTo(20.0).Within(Tol));
            Assert.That(s.DamageMax(DamageType.Fire), Is.EqualTo(40.0).Within(Tol));
            Assert.That(s.CriticalChance, Is.EqualTo(6.0).Within(Tol));
            Assert.That(s.CriticalMultiplier, Is.EqualTo(150.0)); // from the character's base grants
        }

        [Test]
        public void Attack_WithoutAWeapon_IsUnusable_ThenUsableAfterEquipping()
        {
            Character c = Witch();
            c.SetSkill("strike", 1);

            Assert.That(c.GetCompiledSkill("strike").UnusableReason, Is.EqualTo(SkillUnusableReason.NoWeapon));

            Assert.That(c.Equip(_mainHand, NewItem("hatchet")).Succeeded, Is.True);
            CompiledSkill s = c.GetCompiledSkill("strike");

            Assert.That(s.Usable, Is.True);
            Assert.That(s.DamageMin(DamageType.Physical), Is.EqualTo(15.0).Within(Tol)); // 10 × 1.5
            Assert.That(s.DamageMax(DamageType.Physical), Is.EqualTo(30.0).Within(Tol)); // 20 × 1.5
            Assert.That(s.UsesPerSecond, Is.EqualTo(1.5).Within(Tol));
            Assert.That(s.Accuracy, Is.EqualTo(300.0));
        }

        [Test]
        public void Attack_UsesTheMainHand_NotTheOffHand()
        {
            Character c = Witch();
            c.SetSkill("strike", 1);
            Assert.That(c.Equip(_offHand, NewItem("hatchet")).Succeeded, Is.True);

            Assert.That(c.GetCompiledSkill("strike").UnusableReason, Is.EqualTo(SkillUnusableReason.NoWeapon));
        }

        [Test]
        public void Attack_WithAnInactiveMainHand_IsUnusable()
        {
            // heavy_axe needs 30 strength; the witch has 20, so it's equipped with a debug +10 and then that goes away
            Character c = Witch();
            c.SetSkill("strike", 1);
            int str = _data.Stats.GetIndex("strength");
            c.SetStatSource(Debug, new[] { StatGrant.Plain(str, 10f) });
            Assert.That(c.Equip(_mainHand, NewItem("heavy_axe")).Succeeded, Is.True);
            Assert.That(c.GetCompiledSkill("strike").Usable, Is.True);

            c.RemoveStatSource(Debug);

            Assert.That(c.GetSlot(_mainHand).IsActive, Is.False);
            Assert.That(c.GetCompiledSkill("strike").UnusableReason, Is.EqualTo(SkillUnusableReason.WeaponInactive));
        }

        // --- the cache ---

        [Test]
        public void GetCompiledSkill_NothingChanged_ReturnsTheSameInstance()
        {
            Character c = WitchWithHatchet();
            c.SetSkill("strike", 1);

            CompiledSkill first = c.GetCompiledSkill("strike");

            Assert.That(c.GetCompiledSkill("strike"), Is.SameAs(first));
        }

        [Test]
        public void GetCompiledSkill_AfterEquip_CompilesAgain()
        {
            Character c = Witch();
            c.SetSkill("strike", 1);
            CompiledSkill before = c.GetCompiledSkill("strike");

            c.Equip(_mainHand, NewItem("hatchet"));
            CompiledSkill after = c.GetCompiledSkill("strike");

            Assert.That(after, Is.Not.SameAs(before));
            Assert.That(after.Usable, Is.True);
        }

        [Test]
        public void GetCompiledSkill_AfterALevelChange_CompilesAgain()
        {
            Character c = WitchWithHatchet();
            c.SetSkill("strike", 1);
            CompiledSkill before = c.GetCompiledSkill("strike");

            c.SetSkill("strike", 2);
            CompiledSkill after = c.GetCompiledSkill("strike");

            Assert.That(after, Is.Not.SameAs(before));
            Assert.That(after.Level, Is.EqualTo(2));
            Assert.That(after.DamageMin(DamageType.Physical), Is.EqualTo(20.0).Within(Tol)); // 10 × 2
        }

        [Test]
        public void GetCompiledSkill_AfterCraftingTheWeapon_CompilesAgain_WithoutInvalidate()
        {
            Character c = Witch();
            c.SetSkill("strike", 1);
            Item hatchet = NewItem("hatchet");
            hatchet.AddMod(ModRoller.RollValues(_data.Mods, _data.Mods.GetIndex("local_physical"), 0, new GameRandom(1)));
            Assert.That(c.Equip(_mainHand, hatchet).Succeeded, Is.True);
            CompiledSkill before = c.GetCompiledSkill("strike");
            Assert.That(before.DamageMin(DamageType.Physical), Is.EqualTo(22.5).Within(Tol)); // (10 + 5) × 1.5

            CraftResult result = OrbCrafting.Apply(hatchet, Orb.Strip, _data.Mods, _data.OrbSettings, new GameRandom(2));
            Assert.That(result.Outcome, Is.EqualTo(CraftOutcome.Changed));
            CompiledSkill after = c.GetCompiledSkill("strike");

            Assert.That(after, Is.Not.SameAs(before));
            Assert.That(after.DamageMin(DamageType.Physical), Is.EqualTo(15.0).Within(Tol)); // 10 × 1.5
        }

        [Test]
        public void GetCompiledSkill_AfterAnotherSkillChanges_StillGivesTheRightValues()
        {
            Character c = WitchWithHatchet();
            c.SetSkill("strike", 1);
            c.SetSkill("fireball", 1);
            _ = c.GetCompiledSkill("strike");

            c.SetSkill("fireball", 3);

            Assert.That(c.GetCompiledSkill("strike").DamageMin(DamageType.Physical), Is.EqualTo(15.0).Within(Tol));
            Assert.That(c.GetCompiledSkill("fireball").DamageMin(DamageType.Fire), Is.EqualTo(30.0).Within(Tol));
        }

        // --- isolation ---

        [Test]
        public void Compiling_DoesntChangeTheCharacter()
        {
            Character c = WitchWithHatchet();
            c.SetSkill("strike", 1);
            c.SetSkill("fireball", 1);
            CompiledStats stats = c.Stats;
            int version = c.Version;
            int rebuilds = c.RebuildCount;

            _ = c.GetCompiledSkill("strike");
            _ = c.GetCompiledSkill("fireball");

            Assert.That(c.Stats, Is.SameAs(stats));
            Assert.That(c.Version, Is.EqualTo(version));
            Assert.That(c.RebuildCount, Is.EqualTo(rebuilds));
            Assert.That(c.Stats.Get("damage_effectiveness"), Is.EqualTo(0.0));
            int skillFire = _data.Stats.GetIndex("skill_fire_damage");
            Assert.That(c.Stats.Min(skillFire), Is.EqualTo(0.0));
            Assert.That(c.Stats.Max(skillFire), Is.EqualTo(0.0));
            int physical = _data.Stats.GetIndex("physical_damage");
            Assert.That(c.Stats.Max(physical), Is.EqualTo(0.0)); // the weapon's damage is local: only the skill sees it
        }

        [Test]
        public void TwoSkills_DontSeeEachOthersStats()
        {
            Character c = WitchWithHatchet();
            c.SetSkill("big_strike", 1);
            c.SetSkill("strike", 1);

            CompiledSkill big = c.GetCompiledSkill("big_strike");
            CompiledSkill strike = c.GetCompiledSkill("strike");

            Assert.That(big.DamageEffectiveness, Is.EqualTo(200.0));
            Assert.That(strike.DamageEffectiveness, Is.EqualTo(150.0));
            Assert.That(big.DamageMin(DamageType.Physical), Is.EqualTo(20.0).Within(Tol));
            Assert.That(strike.DamageMin(DamageType.Physical), Is.EqualTo(15.0).Within(Tol));
        }

        // --- shipped data ---

        [Test]
        public void RepoData_AWitchWithTheSlicesSkillsAndAHatchet_CanUseBoth()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());
            var c = new Character(data, "witch", 1);
            var hatchet = new Item(data.ItemBases[data.ItemBases.GetIndex("rusted_hatchet")], 1, 6, data.Mods, data.ModCategories);
            Assert.That(c.Equip(data.Containers.FindSlot("equipment", "main_hand"), hatchet).Succeeded, Is.True);

            c.SetSkill("heavy_strike", 1);
            c.SetSkill("fireball", 1);
            CompiledSkill strike = c.GetCompiledSkill("heavy_strike");
            CompiledSkill fireball = c.GetCompiledSkill("fireball");

            Assert.That(strike.Usable, Is.True, strike.UnusableReason.ToString());
            Assert.That(strike.Deals(DamageType.Physical), Is.True);
            Assert.That(fireball.Usable, Is.True, fireball.UnusableReason.ToString());
            Assert.That(fireball.Deals(DamageType.Fire), Is.True);
        }
    }
}
