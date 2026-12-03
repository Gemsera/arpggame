using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Skills;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Skills
{
    /// <summary>SkillCompiler: attacks from weapons, spells from their level table, effectiveness, tags, speed, crit.</summary>
    public class SkillCompilerTests
    {
        private const double Tol = 1e-9;
        private static readonly StatSource CharacterBase = new StatSource(StatSourceKind.Base, 0);

        private static string Base(string id, string itemClass, string tags, string props)
            => "{'id': '" + id + "', 'class': '" + itemClass + "', 'tags': [" + tags + "], 'drop_level': 1, 'properties': {" + props + "}}";

        private const string FlatFireDamage = "{'id': 'fire_damage', 'kind': 'flat', 'stage': 'offence', 'decimals': 2}";
        private const string FlatFireGrant = "{'stat': 'fire_damage', 'value': 1}";

        /// <summary>
        /// The test data. <paramref name="fireDamage"/> is the fire_damage stat entry and <paramref name="addedFireGrant"/>
        /// fireball's level 2 added fire, so variants can change them.
        /// </summary>
        private static Dictionary<string, string> Folders(
            string fireDamage = "{'id': 'fire_damage', 'kind': 'range', 'stage': 'offence', 'decimals': 2}",
            string addedFireGrant = "{'stat': 'fire_damage', 'min': 1, 'max': 2}") => new Dictionary<string, string>
        {
            ["tags"] = "{'tags': ['attack', 'spell', 'melee', 'projectile', 'physical', 'fire', 'axe', 'bow']}",
            ["stats"] = "{'stats': [" +
                "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'accuracy_rating', 'kind': 'flat', 'stage': 'offence'}," +
                "{'id': 'physical_damage', 'kind': 'range', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'physical_damage_increased_percent', 'kind': 'increased', 'stage': 'offence', 'target': 'physical_damage'}," +
                "{'id': 'axe_physical_increased', 'kind': 'increased', 'stage': 'offence', 'target': 'physical_damage', 'requires': ['axe']}," +
                "{'id': 'bow_physical_increased', 'kind': 'increased', 'stage': 'offence', 'target': 'physical_damage', 'requires': ['bow']}," +
                fireDamage + "," +
                "{'id': 'spell_fire_increased', 'kind': 'increased', 'stage': 'offence', 'target': 'fire_damage', 'requires': ['spell']}," +
                "{'id': 'critical_chance', 'kind': 'flat', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'critical_chance_increased_percent', 'kind': 'increased', 'stage': 'offence', 'target': 'critical_chance'}," +
                "{'id': 'critical_multiplier', 'kind': 'flat', 'stage': 'offence'}," +
                "{'id': 'attack_speed', 'kind': 'flat', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'attack_speed_increased_percent', 'kind': 'increased', 'stage': 'offence', 'target': 'attack_speed'}," +
                "{'id': 'cast_speed', 'kind': 'flat', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'cast_speed_increased_percent', 'kind': 'increased', 'stage': 'offence', 'target': 'cast_speed'}," +
                "{'id': 'local_physical_damage', 'kind': 'range', 'stage': 'offence', 'local': true}," +
                "{'id': 'local_fire_damage', 'kind': 'range', 'stage': 'offence', 'local': true}," +
                "{'id': 'local_attack_speed', 'kind': 'flat', 'stage': 'offence', 'local': true, 'decimals': 2}," +
                "{'id': 'local_critical_chance', 'kind': 'flat', 'stage': 'offence', 'local': true, 'decimals': 2}," +
                "{'id': 'damage_effectiveness', 'kind': 'flat', 'stage': 'offence', 'skill': true}," +
                "{'id': 'skill_fire_damage', 'kind': 'range', 'stage': 'offence', 'decimals': 2, 'skill': true}," +
                "{'id': 'base_cast_time', 'kind': 'flat', 'stage': 'offence', 'decimals': 2, 'skill': true}," +
                "{'id': 'base_critical_chance', 'kind': 'flat', 'stage': 'offence', 'decimals': 2, 'skill': true}" +
                "]}",
            ["item_tags"] = "{'tags': [{'id': 'axe', 'skill_tag': 'axe'}, 'bow', 'melee_weapon']}",
            ["item_classes"] = "{'classes': [" +
                "{'id': 'axe', 'size': [2, 3], 'properties': ['local_physical_damage', 'local_fire_damage', 'local_attack_speed', 'local_critical_chance']}," +
                "{'id': 'bow', 'size': [2, 4], 'properties': ['local_physical_damage', 'local_attack_speed', 'local_critical_chance']}]}",
            ["item_bases"] = "{'bases': [" + string.Join(",",
                Base("hatchet", "axe", "'axe', 'melee_weapon'",
                     "'local_physical_damage': [10, 20], 'local_attack_speed': 1.5, 'local_critical_chance': 5"),
                Base("fire_axe", "axe", "'axe', 'melee_weapon'",
                     "'local_physical_damage': [10, 20], 'local_fire_damage': [4, 8], 'local_attack_speed': 1.5, 'local_critical_chance': 5"),
                Base("short_bow", "bow", "'bow'",
                     "'local_physical_damage': [5, 10], 'local_attack_speed': 1.2, 'local_critical_chance': 5")) + "]}",
            ["skills"] = "{'skills': [" +
                "{'id': 'strike', 'tags': ['attack', 'melee', 'physical'], 'delivery': 'melee', 'weapon_tags': ['melee_weapon'], 'levels': [" +
                "  {'level': 1, 'stats': [{'stat': 'damage_effectiveness', 'value': 150}]}," +
                "  {'level': 2, 'stats': [{'stat': 'damage_effectiveness', 'value': 200}]}]}," +
                "{'id': 'plain_strike', 'tags': ['attack', 'melee'], 'delivery': 'melee', 'weapon_tags': ['melee_weapon'], 'levels': [{'level': 1, 'stats': []}]}," +
                "{'id': 'shot', 'tags': ['attack', 'projectile'], 'delivery': 'projectile', 'weapon_tags': ['bow'], 'levels': [{'level': 1, 'stats': []}]}," +
                "{'id': 'fireball', 'tags': ['spell', 'projectile', 'fire'], 'delivery': 'projectile'," +
                "  'stats': [{'stat': 'base_cast_time', 'value': 0.75}, {'stat': 'base_critical_chance', 'value': 6}, {'stat': 'damage_effectiveness', 'value': 200}]," +
                "  'levels': [" +
                "  {'level': 1, 'stats': [{'stat': 'skill_fire_damage', 'min': 10, 'max': 20}]}," +
                "  {'level': 2, 'stats': [{'stat': 'skill_fire_damage', 'min': 10, 'max': 20}, " + addedFireGrant + "]}]}," +
                "{'id': 'broken_spell', 'tags': ['spell'], 'delivery': 'projectile', 'levels': [{'level': 1, 'stats': []}]}" +
                "]}",
        };

        private GameData _data;
        private SkillCompiler _compiler;

        [SetUp]
        public void SetUp() => Use(Folders());

        private void Use(Dictionary<string, string> folders)
        {
            _data = TestData.Load(folders);
            _compiler = new SkillCompiler(_data);
        }

        private int S(string id) => _data.Stats.GetIndex(id);
        private SkillDefinition Skill(string id) => _data.Skills[_data.Skills.GetIndex(id)];
        private Item Weapon(string baseId) => new Item(_data.ItemBases[_data.ItemBases.GetIndex(baseId)], 1, 6, _data.Mods, _data.ModCategories);

        /// <summary>A character's entries: 150% crit multiplier and 300 accuracy, plus whatever the test adds.</summary>
        private StatCollection Character(Action<StatCollection> extra = null)
        {
            var stats = new StatCollection(_data.Stats);
            stats.Add("critical_multiplier", 150f, CharacterBase);
            stats.Add("accuracy_rating", 300f, CharacterBase);
            extra?.Invoke(stats);
            return stats;
        }

        private CompiledSkill Compile(string skill, int level = 1, string weapon = "hatchet", Action<StatCollection> extra = null, bool active = true)
            => _compiler.Compile(Character(extra), Skill(skill), level, weapon == null ? null : Weapon(weapon), active);

        // --- attacks ---

        [Test]
        public void Attack_DealsWeaponDamageTimesEffectiveness_WithTheWeaponsSpeedAndCrit()
        {
            CompiledSkill c = Compile("strike");

            Assert.That(c.Usable, Is.True);
            Assert.That(c.UnusableReason, Is.EqualTo(SkillUnusableReason.None));
            Assert.That(c.DamageEffectiveness, Is.EqualTo(150.0));
            Assert.That(c.DamageMin(DamageType.Physical), Is.EqualTo(15.0).Within(Tol)); // 10 × 1.5
            Assert.That(c.DamageMax(DamageType.Physical), Is.EqualTo(30.0).Within(Tol)); // 20 × 1.5
            Assert.That(c.Deals(DamageType.Fire), Is.False);
            Assert.That(c.UsesPerSecond, Is.EqualTo(1.5).Within(Tol));
            Assert.That(c.CriticalChance, Is.EqualTo(5.0).Within(Tol));
            Assert.That(c.CriticalMultiplier, Is.EqualTo(150.0));
            Assert.That(c.Accuracy, Is.EqualTo(300.0));
            Assert.That(c.AlwaysHits, Is.False);
            Assert.That(c.Stats, Is.Not.Null);
        }

        [Test]
        public void Attack_LevelPicksTheRow()
        {
            CompiledSkill c = Compile("strike", level: 2);

            Assert.That(c.Level, Is.EqualTo(2));
            Assert.That(c.DamageMin(DamageType.Physical), Is.EqualTo(20.0).Within(Tol)); // 10 × 2
            Assert.That(c.DamageMax(DamageType.Physical), Is.EqualTo(40.0).Within(Tol));
        }

        [Test]
        public void Effectiveness_DefaultsTo100()
        {
            CompiledSkill c = Compile("plain_strike");

            Assert.That(c.DamageEffectiveness, Is.EqualTo(100.0));
            Assert.That(c.DamageMin(DamageType.Physical), Is.EqualTo(10.0).Within(Tol));
            Assert.That(c.DamageMax(DamageType.Physical), Is.EqualTo(20.0).Within(Tol));
        }

        [Test]
        public void Attack_WeaponElementalDamage_IsScaledToo()
        {
            CompiledSkill c = Compile("strike", weapon: "fire_axe");

            Assert.That(c.DamageMin(DamageType.Fire), Is.EqualTo(6.0).Within(Tol));  // 4 × 1.5
            Assert.That(c.DamageMax(DamageType.Fire), Is.EqualTo(12.0).Within(Tol)); // 8 × 1.5
        }

        [Test]
        public void Attack_IncreasedAppliesAfterEffectiveness()
        {
            // (10-20) × 1.5 × 1.5
            CompiledSkill c = Compile("strike", extra: s => s.Add("physical_damage_increased_percent", 50f, CharacterBase));

            Assert.That(c.DamageMin(DamageType.Physical), Is.EqualTo(22.5).Within(Tol));
            Assert.That(c.DamageMax(DamageType.Physical), Is.EqualTo(45.0).Within(Tol));
        }

        [Test]
        public void Attack_SpeedAndCrit_TakeTheirIncreases()
        {
            CompiledSkill c = Compile("strike", extra: s =>
            {
                s.Add("attack_speed_increased_percent", 10f, CharacterBase);
                s.Add("critical_chance_increased_percent", 100f, CharacterBase);
            });

            Assert.That(c.UsesPerSecond, Is.EqualTo(1.65).Within(Tol)); // 1.5 × 1.1
            Assert.That(c.CriticalChance, Is.EqualTo(10.0).Within(Tol)); // 5 × 2
        }

        [Test]
        public void CritChance_IsNotClamped()
        {
            CompiledSkill c = Compile("strike", extra: s => s.Add("critical_chance_increased_percent", 2000f, CharacterBase));

            Assert.That(c.CriticalChance, Is.EqualTo(105.0).Within(Tol)); // 5 × 21; hit resolution clamps
        }

        // --- weapon checks ---

        [Test]
        public void Attack_WithoutAWeapon_IsUnusable()
        {
            CompiledSkill c = Compile("strike", weapon: null);

            Assert.That(c.Usable, Is.False);
            Assert.That(c.UnusableReason, Is.EqualTo(SkillUnusableReason.NoWeapon));
            Assert.That(c.Deals(DamageType.Physical), Is.False);
            Assert.That(c.UsesPerSecond, Is.EqualTo(0.0));
            Assert.That(c.Stats, Is.Null);
        }

        [Test]
        public void Attack_WithAnInactiveWeapon_IsUnusable()
        {
            Assert.That(Compile("strike", active: false).UnusableReason, Is.EqualTo(SkillUnusableReason.WeaponInactive));
        }

        [Test]
        public void Attack_WithTheWrongWeapon_IsUnusable()
        {
            Assert.That(Compile("strike", weapon: "short_bow").UnusableReason, Is.EqualTo(SkillUnusableReason.WrongWeapon));
            Assert.That(Compile("shot", weapon: "short_bow").Usable, Is.True);
            Assert.That(Compile("shot", weapon: "hatchet").UnusableReason, Is.EqualTo(SkillUnusableReason.WrongWeapon));
        }

        // --- tags ---

        [Test]
        public void Attack_GetsTheSkillTagsItsWeaponDeclares()
        {
            // The axe item tag declares the axe skill tag, so axe-only increased damage applies: (10-20) × 1.5 × 2.
            CompiledSkill c = Compile("strike", extra: s => s.Add("axe_physical_increased", 100f, CharacterBase));

            Assert.That(c.Tags.Contains(_data.Tags.GetIndex("axe")), Is.True);
            Assert.That(c.DamageMin(DamageType.Physical), Is.EqualTo(30.0).Within(Tol));
        }

        [Test]
        public void Attack_DoesntGetASkillTag_ItsWeaponDoesntDeclare()
        {
            // 'bow' is both an item tag and a skill tag, but the item tag doesn't declare it: bow-only damage doesn't apply.
            CompiledSkill c = Compile("shot", weapon: "short_bow", extra: s => s.Add("bow_physical_increased", 100f, CharacterBase));

            Assert.That(c.Tags.Contains(_data.Tags.GetIndex("bow")), Is.False);
            Assert.That(c.DamageMin(DamageType.Physical), Is.EqualTo(5.0).Within(Tol));
        }

        [Test]
        public void Spell_DoesntGetWeaponTags()
        {
            CompiledSkill c = Compile("fireball", weapon: "hatchet");

            Assert.That(c.Tags, Is.EqualTo(_data.Tags.ToSet("spell", "projectile", "fire")));
        }

        [Test]
        public void TagConditions_FollowTheSkill()
        {
            // spell_fire_increased requires 'spell': fireball gets it, the axe's fire damage on an attack doesn't.
            Action<StatCollection> spellFire = s => s.Add("spell_fire_increased", 50f, CharacterBase);

            Assert.That(Compile("fireball", extra: spellFire).DamageMin(DamageType.Fire), Is.EqualTo(15.0).Within(Tol)); // 10 × 1.5
            Assert.That(Compile("strike", weapon: "fire_axe", extra: spellFire).DamageMin(DamageType.Fire), Is.EqualTo(6.0).Within(Tol));
        }

        // --- spells ---

        [Test]
        public void Spell_DealsItsBaseDamage_WithItsCastTimeAndCrit()
        {
            CompiledSkill c = Compile("fireball", weapon: null);

            Assert.That(c.Usable, Is.True);
            Assert.That(c.DamageEffectiveness, Is.EqualTo(200.0));
            Assert.That(c.DamageMin(DamageType.Fire), Is.EqualTo(10.0).Within(Tol)); // base damage isn't scaled
            Assert.That(c.DamageMax(DamageType.Fire), Is.EqualTo(20.0).Within(Tol));
            Assert.That(c.Deals(DamageType.Physical), Is.False);
            Assert.That(c.UsesPerSecond, Is.EqualTo(1.33).Within(Tol)); // 1 / 0.75, rounded down to 2 decimals
            Assert.That(c.CriticalChance, Is.EqualTo(6.0).Within(Tol));
            Assert.That(c.CriticalMultiplier, Is.EqualTo(150.0));
            Assert.That(c.AlwaysHits, Is.True);
            Assert.That(c.Accuracy, Is.EqualTo(0.0));
        }

        [Test]
        public void Spell_CastSpeed_IsComputedInDouble()
        {
            // 1 / 0.75 × 1.5 is exactly 2; as a float entry it would come out as 1.99.
            CompiledSkill c = Compile("fireball", extra: s => s.Add("cast_speed_increased_percent", 50f, CharacterBase));

            Assert.That(c.UsesPerSecond, Is.EqualTo(2.0).Within(Tol));
        }

        [Test]
        public void Spell_WithoutACastTime_IsUnusable()
        {
            Assert.That(Compile("broken_spell").UnusableReason, Is.EqualTo(SkillUnusableReason.NoCastTime));
        }

        [Test]
        public void Spell_SkillGrantedAddedDamage_IsScaled()
        {
            // Level 2 also grants 1-2 added fire: × 2 → 2-4, on top of the unscaled 10-20 base.
            CompiledSkill c = Compile("fireball", level: 2);

            Assert.That(c.DamageMin(DamageType.Fire), Is.EqualTo(12.0).Within(Tol));
            Assert.That(c.DamageMax(DamageType.Fire), Is.EqualTo(24.0).Within(Tol));
        }

        // --- effectiveness scales every kind of added-damage entry ---

        [Test]
        public void Scaling_PlainRangeEntries()
        {
            Action<StatCollection> added = s => s.AddRange("physical_damage", 2f, 4f, CharacterBase);

            // Attack: (10 + 2) × 1.5, (20 + 4) × 1.5.
            CompiledSkill strike = Compile("strike", extra: added);
            Assert.That(strike.DamageMin(DamageType.Physical), Is.EqualTo(18.0).Within(Tol));
            Assert.That(strike.DamageMax(DamageType.Physical), Is.EqualTo(36.0).Within(Tol));

            // Spell: 10 + 2 × 2, 20 + 4 × 2.
            CompiledSkill fireball = Compile("fireball", extra: s => s.AddRange("fire_damage", 2f, 4f, CharacterBase));
            Assert.That(fireball.DamageMin(DamageType.Fire), Is.EqualTo(14.0).Within(Tol));
            Assert.That(fireball.DamageMax(DamageType.Fire), Is.EqualTo(28.0).Within(Tol));
        }

        [Test]
        public void Scaling_PerEntries()
        {
            // Per entries can't add to range stats yet, so this data makes fire_damage flat to reach the per path.
            Use(Folders(FlatFireDamage, FlatFireGrant));

            // +1 fire per 10 strength with 30 strength → 3, × 2 → 6; plus the base's min 10.
            CompiledSkill c = Compile("fireball", extra: s =>
            {
                s.Add("strength", 30f, CharacterBase);
                s.AddPer("fire_damage", 1f, "strength", 10f, CharacterBase);
            });

            Assert.That(c.DamageMin(DamageType.Fire), Is.EqualTo(16.0).Within(Tol));
        }

        [Test]
        public void Scaling_PlainFlatEntries()
        {
            Use(Folders(FlatFireDamage, FlatFireGrant));

            CompiledSkill c = Compile("fireball", extra: s => s.Add("fire_damage", 3f, CharacterBase));

            Assert.That(c.DamageMin(DamageType.Fire), Is.EqualTo(16.0).Within(Tol)); // 10 + 3 × 2
        }

        [Test]
        public void Scaling_ConditionalEntries_KeepTheirCondition()
        {
            // fire_damage only counts for spells here: the scaled copy keeps the condition.
            Use(Folders("{'id': 'fire_damage', 'kind': 'range', 'stage': 'offence', 'decimals': 2, 'requires': ['spell']}"));
            Action<StatCollection> added = s => s.AddRange("fire_damage", 2f, 4f, CharacterBase);

            CompiledSkill fireball = Compile("fireball", extra: added);
            Assert.That(fireball.DamageMin(DamageType.Fire), Is.EqualTo(14.0).Within(Tol)); // 10 + 2 × 2
            Assert.That(fireball.DamageMax(DamageType.Fire), Is.EqualTo(28.0).Within(Tol));

            Assert.That(Compile("strike", extra: added).Deals(DamageType.Fire), Is.False);
        }

        // --- the character's collection ---

        [Test]
        public void Compiling_NeverChangesTheCharactersCollection()
        {
            StatCollection character = Character(s =>
            {
                s.AddRange("physical_damage", 2f, 4f, CharacterBase);
                s.Add("strength", 30f, CharacterBase);
            });
            int entries = character.EntryCount;
            int perEntries = character.PerEntryCount;
            double strength = new StatCompiler(_data.Stats).Compile(character).Get("strength");

            _compiler.Compile(character, Skill("strike"), 2, Weapon("fire_axe"), true);
            _compiler.Compile(character, Skill("fireball"), 2, null, true);

            Assert.That(character.EntryCount, Is.EqualTo(entries));
            Assert.That(character.PerEntryCount, Is.EqualTo(perEntries));
            Assert.That(character.EntriesFor(S("physical_damage"))[0].Value, Is.EqualTo(2f));
            Assert.That(character.EntriesFor(S("damage_effectiveness")), Is.Empty);
            Assert.That(character.EntriesFor(S("skill_fire_damage")), Is.Empty);
            Assert.That(new StatCompiler(_data.Stats).Compile(character).Get("strength"), Is.EqualTo(strength));
        }

        [Test]
        public void TwoSkills_DontSeeEachOthersStats()
        {
            StatCollection character = Character();

            CompiledSkill fireball = _compiler.Compile(character, Skill("fireball"), 1, null, true);
            CompiledSkill strike = _compiler.Compile(character, Skill("strike"), 1, Weapon("hatchet"), true);

            Assert.That(strike.Stats[S("skill_fire_damage")], Is.EqualTo(0.0));
            Assert.That(strike.Stats[S("base_cast_time")], Is.EqualTo(0.0));
            Assert.That(fireball.Stats[S("damage_effectiveness")], Is.EqualTo(200.0));
            Assert.That(strike.Stats[S("damage_effectiveness")], Is.EqualTo(150.0));
        }

        // --- skill base: weapons that aren't items, the spell base multiplier ---

        private TagSet ItemTags(params string[] ids) => _data.ItemTags.ToSet(ids);

        private static double[] PerType(double physical = 0, double fire = 0)
            => new[] { physical, fire, 0.0, 0.0, 0.0 };

        /// <summary>A monster-style weapon: 8-12 physical, 1.2 attacks per second, 4% crit, with these item tags.</summary>
        private AttackWeapon Claws(TagSet tags, bool active = true)
            => new AttackWeapon(tags, PerType(physical: 8), PerType(physical: 12), 1.2, 4, active);

        private CompiledSkill CompileWith(string skill, in SkillBase skillBase, int level = 1, Action<StatCollection> extra = null)
            => _compiler.Compile(Character(extra), Skill(skill), level, skillBase);

        [Test]
        public void Attack_WithANonItemWeapon_UsesItsNumbers()
        {
            CompiledSkill c = CompileWith("strike", new SkillBase(Claws(ItemTags("melee_weapon"))));

            Assert.That(c.Usable, Is.True);
            Assert.That(c.DamageMin(DamageType.Physical), Is.EqualTo(12.0).Within(Tol)); // 8 × 1.5
            Assert.That(c.DamageMax(DamageType.Physical), Is.EqualTo(18.0).Within(Tol)); // 12 × 1.5
            Assert.That(c.UsesPerSecond, Is.EqualTo(1.2).Within(1e-6));
            Assert.That(c.CriticalChance, Is.EqualTo(4.0).Within(Tol));
            Assert.That(c.Accuracy, Is.EqualTo(300.0));
        }

        [Test]
        public void Attack_WithANonItemWeapon_GetsTheSkillTagsItsItemTagsDeclare()
        {
            Action<StatCollection> axeOnly = s => s.Add("axe_physical_increased", 100f, CharacterBase);

            CompiledSkill axe = CompileWith("strike", new SkillBase(Claws(ItemTags("axe", "melee_weapon"))), extra: axeOnly);
            CompiledSkill plain = CompileWith("strike", new SkillBase(Claws(ItemTags("melee_weapon"))), extra: axeOnly);

            Assert.That(axe.Tags.Contains(_data.Tags.GetIndex("axe")), Is.True);
            Assert.That(axe.DamageMin(DamageType.Physical), Is.EqualTo(24.0).Within(Tol)); // 8 × 1.5 × 2
            Assert.That(plain.Tags.Contains(_data.Tags.GetIndex("axe")), Is.False);
            Assert.That(plain.DamageMin(DamageType.Physical), Is.EqualTo(12.0).Within(Tol));
        }

        [Test]
        public void Attack_WithANonItemWeapon_ChecksLikeAnItem()
        {
            Assert.That(CompileWith("strike", SkillBase.None).UnusableReason, Is.EqualTo(SkillUnusableReason.NoWeapon));
            Assert.That(CompileWith("strike", new SkillBase(Claws(ItemTags("melee_weapon"), active: false))).UnusableReason,
                        Is.EqualTo(SkillUnusableReason.WeaponInactive));
            Assert.That(CompileWith("strike", new SkillBase(Claws(ItemTags("bow")))).UnusableReason,
                        Is.EqualTo(SkillUnusableReason.WrongWeapon));
            Assert.That(CompileWith("strike", new SkillBase(Claws(TagSet.Empty))).UnusableReason,
                        Is.EqualTo(SkillUnusableReason.WrongWeapon));
        }

        [TestCase("hatchet")]
        [TestCase("fire_axe")]
        [TestCase("short_bow")]
        public void ItemOverload_GivesTheSameResult_AsFromItem(string weapon)
        {
            string skill = weapon == "short_bow" ? "shot" : "strike";
            Item item = Weapon(weapon);
            Action<StatCollection> extra = s => s.Add("attack_speed_increased_percent", 10f, CharacterBase);

            CompiledSkill viaItem = _compiler.Compile(Character(extra), Skill(skill), 1, item, true);
            CompiledSkill viaBase = CompileWith(skill, new SkillBase(AttackWeapon.FromItem(item, true, _data.Stats)), extra: extra);

            Assert.That(viaBase.Tags, Is.EqualTo(viaItem.Tags));
            foreach (DamageType type in DamageTypes.All)
            {
                Assert.That(viaBase.DamageMin(type), Is.EqualTo(viaItem.DamageMin(type)), type + " min");
                Assert.That(viaBase.DamageMax(type), Is.EqualTo(viaItem.DamageMax(type)), type + " max");
            }
            Assert.That(viaBase.UsesPerSecond, Is.EqualTo(viaItem.UsesPerSecond));
            Assert.That(viaBase.CriticalChance, Is.EqualTo(viaItem.CriticalChance));
        }

        [Test]
        public void Attack_IgnoresTheSpellBaseMultiplier()
        {
            CompiledSkill c = CompileWith("strike", new SkillBase(Claws(ItemTags("melee_weapon")), 3.0));

            Assert.That(c.DamageMin(DamageType.Physical), Is.EqualTo(12.0).Within(Tol));
        }

        [Test]
        public void Spell_BaseDamage_IsScaledByTheSpellBaseMultiplier()
        {
            CompiledSkill c = CompileWith("fireball", new SkillBase(null, 1.5));

            Assert.That(c.DamageMin(DamageType.Fire), Is.EqualTo(15.0).Within(Tol)); // 10 × 1.5
            Assert.That(c.DamageMax(DamageType.Fire), Is.EqualTo(30.0).Within(Tol)); // 20 × 1.5
            Assert.That(c.CriticalChance, Is.EqualTo(6.0).Within(Tol));               // only damage scales
            Assert.That(c.UsesPerSecond, Is.EqualTo(1.33).Within(Tol));
        }

        [Test]
        public void Spell_AddedDamage_IsntScaledByTheSpellBaseMultiplier()
        {
            // Level 2: base 10-20 × 1.5 = 15-30; its own added 1-2 is scaled by effectiveness (× 2 → 2-4) but not by the multiplier.
            // The character's added 1-2 likewise → 2-4.
            CompiledSkill c = CompileWith("fireball", new SkillBase(null, 1.5), level: 2,
                                          extra: s => s.AddRange("fire_damage", 1f, 2f, CharacterBase));

            Assert.That(c.DamageMin(DamageType.Fire), Is.EqualTo(19.0).Within(Tol)); // 15 + 2 + 2
            Assert.That(c.DamageMax(DamageType.Fire), Is.EqualTo(38.0).Within(Tol)); // 30 + 4 + 4
        }

        [Test]
        public void Spell_IncreasedDamage_AppliesAfterTheMultiplier()
        {
            CompiledSkill c = CompileWith("fireball", new SkillBase(null, 2.0),
                                          extra: s => s.Add("spell_fire_increased", 50f, CharacterBase));

            Assert.That(c.DamageMin(DamageType.Fire), Is.EqualTo(30.0).Within(Tol)); // 10 × 2 × 1.5
        }

        [Test]
        public void Spell_IgnoresTheWeapon()
        {
            CompiledSkill with = CompileWith("fireball", new SkillBase(Claws(ItemTags("axe", "melee_weapon"))));
            CompiledSkill without = CompileWith("fireball", SkillBase.None);

            Assert.That(with.Tags, Is.EqualTo(without.Tags));
            Assert.That(with.DamageMin(DamageType.Fire), Is.EqualTo(without.DamageMin(DamageType.Fire)));
            Assert.That(with.Deals(DamageType.Physical), Is.False);
        }

        // --- arguments ---

        [Test]
        public void BadArguments_Throw()
        {
            GameData other = TestData.Load(Folders());

            Assert.Throws<ArgumentNullException>(() => _ = new SkillCompiler(null!));
            Assert.Throws<ArgumentNullException>(() => _compiler.Compile(null!, Skill("strike"), 1, null, true));
            Assert.Throws<ArgumentNullException>(() => _compiler.Compile(Character(), null!, 1, null, true));
            Assert.Throws<ArgumentException>(() => _compiler.Compile(new StatCollection(other.Stats), Skill("strike"), 1, null, true));
            Assert.Throws<ArgumentException>(() => _compiler.Compile(Character(), other.Skills[0], 1, null, true));
            Assert.Throws<ArgumentException>(() => _compiler.Compile(Character(), Skill("strike"), 1,
                new Item(other.ItemBases[0], 1, 6, other.Mods, other.ModCategories), true));
            Assert.Throws<ArgumentOutOfRangeException>(() => _compiler.Compile(Character(), Skill("strike"), 3, Weapon("hatchet"), true));
            Assert.Throws<ArgumentOutOfRangeException>(() => _compiler.Compile(Character(), Skill("strike"), 0, Weapon("hatchet"), true));
            Assert.Throws<ArgumentException>(() => _compiler.Compile(Character(), Skill("fireball"), 1, default(SkillBase)));
            Assert.Throws<ArgumentNullException>(() => _compiler.Compile(null!, Skill("fireball"), 1, SkillBase.None));
            Assert.Throws<ArgumentOutOfRangeException>(() => _compiler.Compile(Character(), Skill("fireball"), 4, SkillBase.None));
        }

        // --- shipped data ---

        [Test]
        public void RepoData_TheSlicesSkills_Compile()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());
            var stats = new StatCollection(data.Stats);
            data.ApplyCharacterBase(stats);
            var compiler = new SkillCompiler(data);
            var hatchet = new Item(data.ItemBases[data.ItemBases.GetIndex("rusted_hatchet")], 1, 6, data.Mods, data.ModCategories);

            CompiledSkill strike = compiler.Compile(stats, data.Skills[data.Skills.GetIndex("heavy_strike")], 1, hatchet, true);
            CompiledSkill fireball = compiler.Compile(stats, data.Skills[data.Skills.GetIndex("fireball")], 1, null, true);

            Assert.That(strike.Usable, Is.True);
            Assert.That(strike.Deals(DamageType.Physical), Is.True);
            Assert.That(strike.UsesPerSecond, Is.GreaterThan(0.0));
            Assert.That(strike.CriticalMultiplier, Is.GreaterThan(0.0));
            Assert.That(fireball.Usable, Is.True);
            Assert.That(fireball.Deals(DamageType.Fire), Is.True);
            Assert.That(fireball.UsesPerSecond, Is.GreaterThan(0.0));
        }
    }
}
