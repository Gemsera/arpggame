using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Skills;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Skills
{
    /// <summary>Skills from data/skills: reading, level tables, attack or spell, weapon tags, errors, and the shipped data.</summary>
    public class SkillLoaderTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private static DataFile F(string path, string skillsJson) => new DataFile(path, J("{'skills': [" + skillsJson + "]}"));

        private static readonly TagRegistry SkillTags = TagDataLoader.Load(new[]
            { new DataFile("tags/core.json", J("{'tags': ['attack', 'spell', 'melee', 'projectile', 'physical', 'fire']}")) });

        private static readonly TagRegistry ItemTags = TagDataLoader.Load(new[]
            { new DataFile("item_tags/core.json", J("{'tags': ['axe', 'bow', 'melee_weapon']}")) }, "Item tag");

        private static readonly StatRegistry Stats = StatDataLoader.Load(new[] { new DataFile("stats/core.json", J("{'stats': [" +
            "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
            "{'id': 'fire_damage', 'kind': 'range', 'stage': 'offence'}," +
            "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
            "{'id': 'local_armour', 'kind': 'flat', 'stage': 'defences', 'local': true, 'global_target': 'armour'}," +
            "{'id': 'damage_effectiveness', 'kind': 'flat', 'stage': 'offence', 'skill': true}," +
            "{'id': 'skill_fire_damage', 'kind': 'range', 'stage': 'offence', 'decimals': 2, 'skill': true}," +
            "{'id': 'base_cast_time', 'kind': 'flat', 'stage': 'offence', 'decimals': 2, 'skill': true}" +
            "]}")) });

        private static readonly string Strike = TestSkills.Attack("heavy_strike", levels: TestSkills.Levels(
            "{'stat': 'damage_effectiveness', 'value': 150}",
            "{'stat': 'damage_effectiveness', 'value': 155}"));

        private static readonly string Fireball = TestSkills.Spell("fireball", tags: "'spell', 'projectile', 'fire'",
            stats: "{'stat': 'base_cast_time', 'value': 0.75}, {'stat': 'damage_effectiveness', 'value': 240}",
            levels: TestSkills.Levels(
                "{'stat': 'skill_fire_damage', 'min': 9, 'max': 14}",
                "{'stat': 'skill_fire_damage', 'min': 11, 'max': 17}, {'stat': 'fire_damage', 'min': 1, 'max': 2}",
                "{'stat': 'skill_fire_damage', 'min': 14, 'max': 21}"));

        private static SkillRegistry Load(params DataFile[] files) => SkillLoader.Load(files, Stats, SkillTags, ItemTags);

        private static DataLoadException LoadFails(params DataFile[] files)
            => Assert.Throws<DataLoadException>(() => Load(files));

        private static int S(string id) => Stats.GetIndex(id);

        // --- loading ---

        [Test]
        public void LoadsSkills_InOrdinalIdOrder_AcrossFiles()
        {
            SkillRegistry reg = Load(F("skills/b.json", Strike), F("skills/a.json", Fireball));

            Assert.That(reg.Count, Is.EqualTo(2));
            Assert.That(reg[0].Id, Is.EqualTo("fireball"));
            Assert.That(reg[1].Id, Is.EqualTo("heavy_strike"));
            Assert.That(reg[1].Index, Is.EqualTo(1));
            Assert.That(reg.GetIndex("heavy_strike"), Is.EqualTo(1));
            Assert.That(reg.All, Has.Count.EqualTo(2));
            Assert.That(reg.TryGetIndex("cleave", out _), Is.False);
            Assert.That(reg.TryGetIndex(null, out _), Is.False);
            Assert.Throws<KeyNotFoundException>(() => reg.GetIndex("cleave"));
        }

        [Test]
        public void Attack_KindTagsDeliveryAndWeaponTags()
        {
            SkillDefinition strike = Load(F("skills/a.json", Strike))[0];

            Assert.That(strike.Kind, Is.EqualTo(SkillKind.Attack));
            Assert.That(strike.Delivery, Is.EqualTo(SkillDelivery.Melee));
            Assert.That(strike.Tags, Is.EqualTo(SkillTags.ToSet("attack", "melee", "physical")));
            Assert.That(strike.WeaponTags, Is.EqualTo(ItemTags.ToSet("melee_weapon")));
            Assert.That(strike.ConstantGrants, Is.Empty);
            Assert.That(strike.MaxLevel, Is.EqualTo(2));
        }

        [Test]
        public void Spell_KindDeliveryAndNoWeaponTags()
        {
            SkillDefinition fireball = Load(F("skills/a.json", Fireball))[0];

            Assert.That(fireball.Kind, Is.EqualTo(SkillKind.Spell));
            Assert.That(fireball.Delivery, Is.EqualTo(SkillDelivery.Projectile));
            Assert.That(fireball.WeaponTags.IsEmpty, Is.True);
            Assert.That(fireball.ConstantGrants, Has.Count.EqualTo(2));
            Assert.That(fireball.MaxLevel, Is.EqualTo(3));
        }

        [Test]
        public void Levels_AreRowsInOrder_WithTheirOwnStats()
        {
            SkillDefinition fireball = Load(F("skills/a.json", Fireball))[0];

            SkillLevel two = fireball.GetLevel(2);
            Assert.That(two.Level, Is.EqualTo(2));
            Assert.That(two.Grants, Has.Count.EqualTo(2));
            Assert.That(two.Grants[0].StatIndex, Is.EqualTo(S("skill_fire_damage")));
            Assert.That(two.Grants[0].Value, Is.EqualTo(11f));
            Assert.That(two.Grants[0].Max, Is.EqualTo(17f));
            Assert.That(fireball.Levels[0].Level, Is.EqualTo(1));
            Assert.That(fireball.Levels[2].Level, Is.EqualTo(3));
        }

        [Test]
        public void GrantsAt_IsConstantStatsThenTheRow()
        {
            SkillDefinition fireball = Load(F("skills/a.json", Fireball))[0];

            IReadOnlyList<StatGrant> grants = fireball.GrantsAt(2);

            Assert.That(grants, Has.Count.EqualTo(4));
            Assert.That(grants[0].StatIndex, Is.EqualTo(S("base_cast_time")));
            Assert.That(grants[1].StatIndex, Is.EqualTo(S("damage_effectiveness")));
            Assert.That(grants[2].StatIndex, Is.EqualTo(S("skill_fire_damage")));
            Assert.That(grants[3].StatIndex, Is.EqualTo(S("fire_damage"))); // ordinary stats are allowed too
        }

        [TestCase(0)]
        [TestCase(4)]
        public void LevelOutsideTheTable_Throws(int level)
        {
            SkillDefinition fireball = Load(F("skills/a.json", Fireball))[0];

            Assert.Throws<ArgumentOutOfRangeException>(() => fireball.GetLevel(level));
            Assert.Throws<ArgumentOutOfRangeException>(() => fireball.GrantsAt(level));
        }

        [Test]
        public void CanUseWeapon_AttacksNeedAMatchingWeaponTag_SpellsDont()
        {
            SkillRegistry reg = Load(F("skills/a.json", Strike + "," + Fireball));
            SkillDefinition strike = reg[reg.GetIndex("heavy_strike")];
            SkillDefinition fireball = reg[reg.GetIndex("fireball")];

            Assert.That(strike.CanUseWeapon(ItemTags.ToSet("axe", "melee_weapon")), Is.True);
            Assert.That(strike.CanUseWeapon(ItemTags.ToSet("bow")), Is.False);
            Assert.That(strike.CanUseWeapon(TagSet.Empty), Is.False);
            Assert.That(fireball.CanUseWeapon(TagSet.Empty), Is.True);
        }

        [Test]
        public void WeaponTags_AreAnyOf()
        {
            SkillDefinition skill = Load(F("skills/a.json", TestSkills.Attack("chop", tags: "'attack'", weaponTags: "'axe', 'bow'")))[0];

            Assert.That(skill.CanUseWeapon(ItemTags.ToSet("axe")), Is.True);
            Assert.That(skill.CanUseWeapon(ItemTags.ToSet("bow")), Is.True);
            Assert.That(skill.CanUseWeapon(ItemTags.ToSet("melee_weapon")), Is.False);
        }

        [Test]
        public void NoFiles_GiveAnEmptyRegistry()
        {
            Assert.That(Load().Count, Is.EqualTo(0));
        }

        // --- errors ---

        /// <summary>A valid spell with the given extra text; replace parts to break it.</summary>
        private static string Spell(string tags = "'spell'", string extra = "", string levels = TestSkills.OneEmptyLevel)
            => TestSkills.Skill("zap", tags, TestSkills.Projectile, levels: levels, extra: extra);

        private static readonly object[] BadSkills =
        {
            new object[] { TestSkills.Skill("zap", "'spell'", TestSkills.Projectile, extra: ", 'gem': 1"), "unknown property 'gem'" },
            new object[] { TestSkills.Skill(null, "'spell'", TestSkills.Projectile), "missing 'id'" },
            new object[] { TestSkills.Skill("Zap", "'spell'", TestSkills.Projectile), "invalid skill id 'Zap'" },
            new object[] { TestSkills.Skill("zap", null, TestSkills.Projectile), "skill 'zap': missing 'tags'" },
            new object[] { TestSkills.Skill("zap", "", TestSkills.Projectile), "skill 'zap': 'tags' must be a non-empty array of skill tags" },
            new object[] { TestSkills.Skill("zap", "'spell', 'arcane'", TestSkills.Projectile), "skill 'zap': unknown skill tag 'arcane' in 'tags'" },
            new object[] { TestSkills.Skill("zap", "'spell', 'spell'", TestSkills.Projectile), "skill 'zap': skill tag 'spell' is listed twice in 'tags'" },
            new object[] { TestSkills.Skill("zap", "'spell', 'attack'", TestSkills.Projectile), "skill 'zap': 'tags' must include exactly one of 'attack' and 'spell'" },
            new object[] { TestSkills.Skill("zap", "'projectile'", TestSkills.Projectile), "skill 'zap': 'tags' must include exactly one of 'attack' and 'spell'" },
            new object[] { TestSkills.Skill("zap", "'spell'", null), "skill 'zap': 'delivery' must be an object" },
            new object[] { TestSkills.Skill("zap", "'spell'", "'beam'"), "skill 'zap': 'delivery' must be an object" },
            new object[] { TestSkills.Skill("zap", "'spell'", TestSkills.Projectile, weaponTags: "'axe'"), "skill 'zap': 'weapon_tags' are for attacks" },
            new object[] { TestSkills.Skill("zap", "'attack'", TestSkills.Melee), "skill 'zap': missing 'weapon_tags'" },
            new object[] { TestSkills.Skill("zap", "'attack'", TestSkills.Melee, weaponTags: ""), "skill 'zap': 'weapon_tags' must be a non-empty array of item tags" },
            new object[] { TestSkills.Skill("zap", "'attack'", TestSkills.Melee, weaponTags: "'dagger'"), "skill 'zap': unknown item tag 'dagger' in 'weapon_tags'" },
            new object[] { TestSkills.Skill("zap", "'spell'", TestSkills.Projectile, extra: ", 'stats': {}"), "skill 'zap': 'stats' must be an array of grants" },
            new object[] { TestSkills.Skill("zap", "'spell'", TestSkills.Projectile, levels: null), "skill 'zap': 'levels' must be a non-empty array of level rows" },
            new object[] { TestSkills.Skill("zap", "'spell'", TestSkills.Projectile, levels: "[]"), "skill 'zap': 'levels' must be a non-empty array of level rows" },
        };

        [TestCaseSource(nameof(BadSkills))]
        public void BadSkill_Fails(string entry, string expected)
        {
            var ex = LoadFails(F("skills/a.json", entry));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("skills/a.json:").And.Contain(expected));
        }

        [TestCase("[1]", "skill 'zap': each level must be an object")]
        [TestCase("[{'level': 2, 'stats': []}]", "skill 'zap': levels must be numbered 1, 2, 3... in order; expected 1, got 2")]
        [TestCase("[{'level': 1, 'stats': []}, {'level': 3, 'stats': []}]", "expected 2, got 3")]
        [TestCase("[{'level': 1, 'stats': []}, {'level': 1, 'stats': []}]", "expected 2, got 1")]
        [TestCase("[{'stats': []}]", "skill 'zap': level row 1 is missing 'level'")]
        [TestCase("[{'level': 1.5, 'stats': []}]", "skill 'zap': level row 1 is missing 'level'")]
        [TestCase("[{'level': 1}]", "skill 'zap': level 1: 'stats' is missing")]
        [TestCase("[{'level': 1, 'stats': [], 'mana': 5}]", "unknown property 'mana'")]
        [TestCase("[{'level': 1, 'stats': [{'stat': 'mana', 'value': 1}]}]", "unknown stat 'mana'")]
        [TestCase("[{'level': 1, 'stats': [{'stat': 'local_armour', 'value': 1}]}]", "'local_armour' is a local stat")]
        [TestCase("[{'level': 1, 'stats': [{'stat': 'skill_fire_damage', 'value': 1}]}]", "'skill_fire_damage' is a range")]
        public void BadLevelRow_Fails(string levels, string expected)
        {
            var ex = LoadFails(F("skills/a.json", Spell(levels: levels)));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("skills/a.json:").And.Contain(expected));
        }

        [Test]
        public void StatRepeated_InTheConstantStats_Fails()
        {
            var ex = LoadFails(F("skills/a.json",
                Spell(extra: ", 'stats': [{'stat': 'base_cast_time', 'value': 1}, {'stat': 'base_cast_time', 'value': 2}]")));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("skill 'zap': 'base_cast_time' is listed twice in 'stats'"));
        }

        [Test]
        public void StatRepeated_InOneLevel_Fails()
        {
            var ex = LoadFails(F("skills/a.json", Spell(levels:
                "[{'level': 1, 'stats': [{'stat': 'damage_effectiveness', 'value': 100}, {'stat': 'damage_effectiveness', 'value': 110}]}]")));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("skill 'zap': level 1: 'damage_effectiveness' is listed twice in this level"));
        }

        [Test]
        public void StatInBothTheConstantStatsAndALevel_Fails()
        {
            var ex = LoadFails(F("skills/a.json", Spell(
                extra: ", 'stats': [{'stat': 'damage_effectiveness', 'value': 100}]",
                levels: "[{'level': 1, 'stats': []}, {'level': 2, 'stats': [{'stat': 'damage_effectiveness', 'value': 110}]}]")));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("skill 'zap': level 2: 'damage_effectiveness' is in both the constant 'stats' and this level"));
        }

        [Test]
        public void SameStatInDifferentLevels_IsFine()
        {
            Assert.DoesNotThrow(() => Load(F("skills/a.json", Strike)));
        }

        [Test]
        public void DuplicateSkill_AcrossFiles_NamesTheFirst()
        {
            var ex = LoadFails(F("skills/b.json", Fireball), F("skills/a.json", Fireball));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("skills/b.json:")
                .And.Contain("duplicate skill 'fireball' (first defined in skills/a.json:"));
        }

        [TestCase("[]", "root must be an object with a 'skills' array")]
        [TestCase("{'skills': [], 'extra': 1}", "unknown property 'extra'")]
        [TestCase("{'skills': {}}", "'skills' must be an array")]
        [TestCase("{'skills': [1]}", "each skill must be an object")]
        public void BadRoot_Fails(string json, string expected)
        {
            var ex = LoadFails(new DataFile("skills/a.json", J(json)));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain(expected));
        }

        [Test]
        public void ReportsEveryErrorFromEveryFile()
        {
            var ex = LoadFails(
                F("skills/a.json", TestSkills.Skill("zap", "'spell'", "'beam'", levels: "[{'level': 2, 'stats': []}]")),
                F("skills/b.json", TestSkills.Skill("chop", "'attack'", TestSkills.Melee)));

            Assert.That(ex.Message, Does.StartWith("Skill data"));
            Assert.That(ex.Errors, Has.Count.EqualTo(3));
            Assert.That(ex.Errors[0], Does.StartWith("skills/a.json").And.Contain("'delivery' must be"));
            Assert.That(ex.Errors[1], Does.StartWith("skills/a.json").And.Contain("expected 1, got 2"));
            Assert.That(ex.Errors[2], Does.StartWith("skills/b.json").And.Contain("missing 'weapon_tags'"));
        }

        [Test]
        public void NullArguments_Throw()
        {
            var none = Array.Empty<DataFile>();
            Assert.Throws<ArgumentNullException>(() => SkillLoader.Load(null!, Stats, SkillTags, ItemTags));
            Assert.Throws<ArgumentNullException>(() => SkillLoader.Load(none, null!, SkillTags, ItemTags));
            Assert.Throws<ArgumentNullException>(() => SkillLoader.Load(none, Stats, null!, ItemTags));
            Assert.Throws<ArgumentNullException>(() => SkillLoader.Load(none, Stats, SkillTags, null!));
        }

        // --- shipped data ---

        [Test]
        public void RepoData_TheTwoSlicesSkills()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            SkillDefinition strike = data.Skills[data.Skills.GetIndex("heavy_strike")];
            Assert.That(strike.Kind, Is.EqualTo(SkillKind.Attack));
            Assert.That(strike.Delivery, Is.EqualTo(SkillDelivery.Melee));
            Assert.That(strike.WeaponTags.IsEmpty, Is.False);

            SkillDefinition fireball = data.Skills[data.Skills.GetIndex("fireball")];
            Assert.That(fireball.Kind, Is.EqualTo(SkillKind.Spell));
            Assert.That(fireball.Delivery, Is.EqualTo(SkillDelivery.Projectile));
        }

        [Test]
        public void RepoData_EveryAttackHasAWeaponBaseThatCanUseIt()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            foreach (SkillDefinition skill in data.Skills.All)
            {
                if (skill.Kind != SkillKind.Attack)
                    continue;
                bool usable = false;
                foreach (var b in data.ItemBases.All)
                    usable |= skill.CanUseWeapon(b.Tags);
                Assert.That(usable, Is.True, $"no item base can use '{skill.Id}'");
            }
        }

        /// <summary>Weapon types that are melee: every base with one of these tags needs melee_weapon.</summary>
        private static readonly string[] MeleeWeaponTypes = { "axe", "sword", "mace", "staff" };

        [Test]
        public void RepoData_MeleeWeaponBases_HaveTheMeleeWeaponTag()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());
            int melee = data.ItemTags.GetIndex("melee_weapon");

            var missing = new List<string>();
            foreach (var b in data.ItemBases.All)
            {
                foreach (string type in MeleeWeaponTypes)
                {
                    if (data.ItemTags.TryGetIndex(type, out int t) && b.Tags.Contains(t) && !b.Tags.Contains(melee))
                        missing.Add($"{b.Id} ({type})");
                }
            }
            Assert.That(missing, Is.Empty);
        }
    }
}
