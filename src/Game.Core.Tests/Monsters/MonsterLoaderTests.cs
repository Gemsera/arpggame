using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Loot;
using Game.Core.Monsters;
using Game.Core.Skills;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Monsters
{
    /// <summary>Monster data: the level table, the monster base, monster types, scaled grants and attacks.</summary>
    public class MonsterLoaderTests
    {
        private const double Tol = 1e-9;

        private static string J(string s) => s.Replace('\'', '"');

        private static DataFile[] Files(string folder, params string[] jsons)
        {
            var files = new DataFile[jsons.Length];
            for (int i = 0; i < jsons.Length; i++)
                files[i] = new DataFile($"{folder}/file{i}.json", J(jsons[i]));
            return files;
        }

        private static Dictionary<string, string> Folders() => new Dictionary<string, string>
        {
            ["tags"] = "{'tags': ['attack', 'spell', 'melee', 'projectile', 'physical', 'fire']}",
            ["stats"] = "{'stats': [" +
                "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
                "{'id': 'maximum_life', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'maximum_life_more_percent', 'kind': 'more', 'stage': 'defences', 'target': 'maximum_life'}," +
                "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'fire_resistance', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'physical_damage', 'kind': 'range', 'stage': 'offence', 'decimals': 2}," +
                "{'id': 'critical_multiplier', 'kind': 'flat', 'stage': 'offence'}," +
                "{'id': 'local_armour', 'kind': 'flat', 'stage': 'defences', 'local': true}," +
                "{'id': 'damage_effectiveness', 'kind': 'flat', 'stage': 'offence', 'skill': true}" +
                "]}",
            ["item_tags"] = "{'tags': ['melee_weapon', 'bow']}",
            ["skills"] = "{'skills': [" +
                "{'id': 'strike', 'tags': ['attack', 'melee', 'physical'], 'delivery': 'melee', 'weapon_tags': ['melee_weapon'], 'levels': [" +
                "  {'level': 1, 'stats': []}, {'level': 2, 'stats': []}, {'level': 3, 'stats': []}]}," +
                "{'id': 'shot', 'tags': ['attack', 'projectile'], 'delivery': 'projectile', 'weapon_tags': ['bow'], 'levels': [{'level': 1, 'stats': []}]}," +
                "{'id': 'bolt', 'tags': ['spell', 'projectile', 'fire'], 'delivery': 'projectile', 'levels': [{'level': 1, 'stats': []}]}" +
                "]}",
        };

        private const string LevelsJson =
            "{'columns': ['life', 'damage', 'armour'], 'levels': [" +
            "{'level': 1, 'life': 1, 'damage': 1, 'armour': 1}," +
            "{'level': 2, 'life': 1.5, 'damage': 1.25, 'armour': 1.1}," +
            "{'level': 3, 'life': 2, 'damage': 1.5, 'armour': 1.2}]}";

        private GameData _data;
        private MonsterLevelTable _levels;

        [SetUp]
        public void SetUp()
        {
            _data = TestData.Load(Folders());
            _levels = MonsterLevelTableLoader.Load(Files("monster_levels", LevelsJson));
        }

        private int S(string id) => _data.Stats.GetIndex(id);

        private MonsterRegistry LoadMonsters(params string[] jsons) => LoadMonsters(_levels, jsons);

        private MonsterRegistry LoadMonsters(MonsterLevelTable levels, params string[] jsons)
            => MonsterLoader.Load(Files("monsters", jsons), _data.Stats, _data.Skills, _data.ItemTags, levels);

        private MonsterBase LoadBase(string json) => MonsterBaseLoader.Load(Files("monster_base", json), _data.Stats, _levels);

        private static string Monsters(string monster) => "{'monsters': [" + monster + "]}";

        private const string Claws = "'attack': {'weapon_tags': ['melee_weapon'], 'damage': {'physical': [4, 7], 'fire': [1, 2]}, 'attack_speed': 1.2, 'critical_chance': 5}";

        private static string AssertError(TestDelegate load, string expected)
        {
            var e = Assert.Throws<DataLoadException>(load);
            Assert.That(e!.Errors, Has.Some.Contains(expected), string.Join("\n", e.Errors));
            return e.Message;
        }

        // --- level table ---

        [Test]
        public void Levels_Load()
        {
            Assert.That(_levels.Columns, Is.EqualTo(new[] { "life", "damage", "armour" }));
            Assert.That(_levels.MaxLevel, Is.EqualTo(3));
            Assert.That(_levels.IsEmpty, Is.False);
            Assert.That(_levels.DamageColumnIndex, Is.EqualTo(1));
            Assert.That(_levels.Multiplier(2, "life"), Is.EqualTo(1.5));
            Assert.That(_levels.Multiplier(3, _levels.ColumnIndex("armour")), Is.EqualTo(1.2));
            Assert.That(_levels.DamageMultiplier(2), Is.EqualTo(1.25));
            Assert.That(_levels.HasLevel(1), Is.True);
            Assert.That(_levels.HasLevel(3), Is.True);
            Assert.That(_levels.HasLevel(0), Is.False);
            Assert.That(_levels.HasLevel(4), Is.False);
        }

        [Test]
        public void Levels_OutsideTheTable_Throw()
        {
            var e = Assert.Throws<ArgumentOutOfRangeException>(() => _levels.Multiplier(4, 0));
            Assert.That(e!.Message, Does.Contain("Monster levels are 1 to 3; 4 isn't one of them."));
            Assert.Throws<ArgumentOutOfRangeException>(() => _levels.Multiplier(0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => _levels.DamageMultiplier(4));
            Assert.Throws<ArgumentOutOfRangeException>(() => _levels.Multiplier(1, 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => _levels.Multiplier(1, -1));
            Assert.Throws<KeyNotFoundException>(() => _levels.ColumnIndex("speed"));
            Assert.That(_levels.TryGetColumn(null!, out _), Is.False);
        }

        [Test]
        public void Levels_NoFile_IsEmpty()
        {
            MonsterLevelTable empty = MonsterLevelTableLoader.Load(Array.Empty<DataFile>());

            Assert.That(empty, Is.SameAs(MonsterLevelTable.Empty));
            Assert.That(empty.IsEmpty, Is.True);
            Assert.That(empty.MaxLevel, Is.EqualTo(0));
            Assert.That(empty.DamageColumnIndex, Is.EqualTo(-1));
            var e = Assert.Throws<ArgumentOutOfRangeException>(() => empty.DamageMultiplier(1));
            Assert.That(e!.Message, Does.Contain("no monster level table"));
        }

        [Test]
        public void Levels_TwoFiles_AreAnError()
        {
            AssertError(() => MonsterLevelTableLoader.Load(Files("monster_levels", LevelsJson, LevelsJson)),
                        "Expected one monster level file, found 2");
        }

        [TestCase("{'columns': ['life'], 'levels': [{'level': 1, 'life': 1}]}", "must include 'damage'")]
        [TestCase("{'columns': [], 'levels': []}", "'columns' must be a non-empty array")]
        [TestCase("{'columns': ['damage', 'damage'], 'levels': []}", "column 'damage' is listed twice")]
        [TestCase("{'columns': ['damage', 'level'], 'levels': []}", "'level' can't be a column")]
        [TestCase("{'columns': ['damage', 'Life'], 'levels': []}", "invalid column id 'Life'")]
        [TestCase("{'columns': ['damage', 3], 'levels': []}", "each column must be a string id")]
        [TestCase("{'columns': ['damage'], 'levels': []}", "'levels' must be a non-empty array")]
        [TestCase("{'columns': ['damage'], 'levels': [{'level': 2, 'damage': 1}]}", "expected 1, got 2")]
        [TestCase("{'columns': ['damage'], 'levels': [{'damage': 1}]}", "missing 'level'")]
        [TestCase("{'columns': ['damage', 'life'], 'levels': [{'level': 1, 'damage': 1}]}", "level 1 is missing 'life'")]
        [TestCase("{'columns': ['damage'], 'levels': [{'level': 1, 'damage': 1, 'life': 1}]}", "unknown property 'life' (not a column)")]
        [TestCase("{'columns': ['damage'], 'levels': [{'level': 1, 'damage': 0}]}", "'damage' must be a finite number greater than 0")]
        [TestCase("{'columns': ['damage'], 'levels': [{'level': 1, 'damage': -1}]}", "'damage' must be a finite number greater than 0")]
        [TestCase("{'columns': ['damage'], 'levels': [{'level': 1, 'damage': '1'}]}", "'damage' must be a finite number greater than 0")]
        [TestCase("{'columns': ['damage'], 'levels': [5]}", "each level must be an object")]
        [TestCase("{'columns': ['damage'], 'levels': [{'level': 1, 'damage': 1}], 'extra': 1}", "unknown property 'extra'")]
        [TestCase("[]", "root must be an object")]
        public void Levels_BadData_IsReported(string json, string expected)
        {
            string message = AssertError(() => MonsterLevelTableLoader.Load(Files("monster_levels", json)), expected);
            Assert.That(message, Does.StartWith("Monster level data"));
        }

        [Test]
        public void Levels_EveryRowError_IsReportedAtOnce()
        {
            var e = Assert.Throws<DataLoadException>(() => MonsterLevelTableLoader.Load(Files("monster_levels",
                "{'columns': ['damage'], 'levels': [{'level': 1, 'damage': 0}, {'level': 2, 'damage': -2}, {'level': 4, 'damage': 1}]}")));

            Assert.That(e!.Errors, Has.Count.EqualTo(3));
        }

        // --- scaled grants ---

        [Test]
        public void Grant_At_ScalesPlainAndRangeValues()
        {
            var life = new MonsterGrant(StatGrant.Plain(S("maximum_life"), 60f), _levels.ColumnIndex("life"));
            var damage = new MonsterGrant(StatGrant.Range(S("physical_damage"), 4f, 7f), _levels.ColumnIndex("damage"));

            Assert.That(life.IsScaled, Is.True);
            Assert.That(life.At(_levels, 1).Value, Is.EqualTo(60f));
            Assert.That(life.At(_levels, 2).Value, Is.EqualTo(90f));
            StatGrant d = damage.At(_levels, 2);
            Assert.That(d.Kind, Is.EqualTo(StatGrantKind.Range));
            Assert.That(d.Value, Is.EqualTo(5f));    // 4 × 1.25
            Assert.That(d.Max, Is.EqualTo(8.75f));   // 7 × 1.25
        }

        [Test]
        public void Grant_At_WidensTheStoredValue()
        {
            // 1.1f is 1.10000002; widened it's 1.1, so 1.1 × 2 gives exactly 2.2f.
            var g = new MonsterGrant(StatGrant.Plain(S("armour"), 1.1f), _levels.ColumnIndex("life"));

            Assert.That(g.At(_levels, 3).Value, Is.EqualTo(2.2f));
        }

        [Test]
        public void Grant_Unscaled_IsUnchanged_AtAnyLevel()
        {
            var g = new MonsterGrant(StatGrant.Plain(S("fire_resistance"), 40f));

            Assert.That(g.IsScaled, Is.False);
            Assert.That(g.At(_levels, 3).Value, Is.EqualTo(40f));
            Assert.That(g.At(null!, 99).Value, Is.EqualTo(40f)); // doesn't read the table at all
        }

        [Test]
        public void Grant_ApplyTo_AddsTheScaledValue()
        {
            var g = new MonsterGrant(StatGrant.Plain(S("maximum_life"), 60f), _levels.ColumnIndex("life"));
            var stats = new StatCollection(_data.Stats);
            var source = new StatSource(StatSourceKind.Base, 0);

            g.ApplyTo(stats, source, _levels, 3);

            Assert.That(new StatCompiler(_data.Stats).Compile(stats).Get("maximum_life"), Is.EqualTo(120.0));
        }

        [Test]
        public void Grant_ScaledAtALevelOutsideTheTable_Throws()
        {
            var g = new MonsterGrant(StatGrant.Plain(S("maximum_life"), 60f), 0);

            Assert.Throws<ArgumentOutOfRangeException>(() => g.At(_levels, 4));
            Assert.Throws<ArgumentNullException>(() => g.At(null!, 1));
        }

        [Test]
        public void Grant_Constructor_RefusesAScaledPerGrant_AndBadColumns()
        {
            StatGrant per = StatGrant.Per(S("maximum_life"), 1f, S("strength"), 2f);

            Assert.That(new MonsterGrant(per).IsScaled, Is.False);
            Assert.Throws<ArgumentException>(() => _ = new MonsterGrant(per, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new MonsterGrant(StatGrant.Plain(S("armour"), 1f), -2));
        }

        // --- monster base ---

        [Test]
        public void Base_Loads()
        {
            MonsterBase b = LoadBase(
                "{'grants': [{'stat': 'critical_multiplier', 'value': 150}, {'stat': 'armour', 'value': 10, 'scale': 'armour'}]," +
                " 'rarities': {'normal': [], 'magic': [{'stat': 'maximum_life_more_percent', 'value': 50}]," +
                "              'rare': [{'stat': 'maximum_life_more_percent', 'value': 150}], 'unique': []}}");

            Assert.That(b.Grants, Has.Count.EqualTo(2));
            Assert.That(b.Grants[0].IsScaled, Is.False);
            Assert.That(b.Grants[1].ScaleColumn, Is.EqualTo(_levels.ColumnIndex("armour")));
            Assert.That(b.RarityGrants(MonsterRarity.Normal), Is.Empty);
            Assert.That(b.RarityGrants(MonsterRarity.Magic)[0].Value, Is.EqualTo(50f));
            Assert.That(b.RarityGrants(MonsterRarity.Rare)[0].Value, Is.EqualTo(150f));
            Assert.That(b.RarityGrants(MonsterRarity.Unique), Is.Empty);
            Assert.Throws<ArgumentOutOfRangeException>(() => b.RarityGrants((MonsterRarity)9));
        }

        [Test]
        public void Base_NoFile_IsEmpty()
        {
            MonsterBase b = MonsterBaseLoader.Load(Array.Empty<DataFile>(), _data.Stats, _levels);

            Assert.That(b, Is.SameAs(MonsterBase.Empty));
            Assert.That(b.Grants, Is.Empty);
            foreach (MonsterRarity r in Enum.GetValues(typeof(MonsterRarity)))
                Assert.That(b.RarityGrants(r), Is.Empty, r.ToString());
        }

        [Test]
        public void Base_TwoFiles_AreAnError()
        {
            const string ok = "{'grants': [], 'rarities': {'normal': [], 'magic': [], 'rare': [], 'unique': []}}";
            AssertError(() => MonsterBaseLoader.Load(Files("monster_base", ok, ok), _data.Stats, _levels),
                        "Expected one monster base file, found 2");
        }

        private const string Rarities = "'rarities': {'normal': [], 'magic': [], 'rare': [], 'unique': []}";

        [TestCase("{" + Rarities + "}", "'grants' must be an array")]
        [TestCase("{'grants': []}", "'rarities' must be an object")]
        [TestCase("{'grants': [], 'rarities': {'normal': [], 'magic': [], 'rare': []}}", "missing rarity 'unique'")]
        [TestCase("{'grants': [], 'rarities': {'normal': [], 'magic': [], 'rare': [], 'unique': [], 'boss': []}}", "unknown monster rarity 'boss'")]
        [TestCase("{'grants': [], 'rarities': {'normal': 1, 'magic': [], 'rare': [], 'unique': []}}", "rarity 'normal' must be an array")]
        [TestCase("{'grants': [], 'rarities': {'normal': [{'stat': 'armour', 'value': 1, 'scale': 'armour'}], 'magic': [], 'rare': [], 'unique': []}}", "unknown property 'scale'")]
        [TestCase("{'grants': [{'stat': 'armour', 'value': 1, 'scale': 'speed'}], " + Rarities + "}", "unknown monster level column 'speed'")]
        [TestCase("{'grants': [{'stat': 'damage_effectiveness', 'value': 1}], " + Rarities + "}", "only skill data can grant it")]
        [TestCase("{'grants': [{'stat': 'local_armour', 'value': 1}], " + Rarities + "}", "only items can grant it")]
        [TestCase("{'grants': [], " + Rarities + ", 'extra': 1}", "unknown property 'extra'")]
        public void Base_BadData_IsReported(string json, string expected)
        {
            string message = AssertError(() => LoadBase(json), expected);
            Assert.That(message, Does.StartWith("Monster base data"));
        }

        // --- monsters ---

        [Test]
        public void Monster_Loads()
        {
            MonsterRegistry monsters = LoadMonsters(Monsters(
                "{'id': 'zombie', 'stats': [{'stat': 'maximum_life', 'value': 60, 'scale': 'life'}, {'stat': 'fire_resistance', 'value': -20}]," +
                " " + Claws + ", 'skills': [{'skill': 'strike', 'level': 2}, {'skill': 'bolt', 'level': 1}]}"));

            MonsterDefinition zombie = monsters[monsters.GetIndex("zombie")];
            Assert.That(zombie.Index, Is.EqualTo(0));
            Assert.That(zombie.Grants, Has.Count.EqualTo(2));
            Assert.That(zombie.Grants[0].Grant.StatIndex, Is.EqualTo(S("maximum_life")));
            Assert.That(zombie.Grants[0].ScaleColumn, Is.EqualTo(_levels.ColumnIndex("life")));
            Assert.That(zombie.Grants[1].IsScaled, Is.False);
            Assert.That(zombie.Grants[1].Grant.Value, Is.EqualTo(-20f));

            MonsterAttack attack = zombie.Attack;
            Assert.That(attack, Is.Not.Null);
            Assert.That(attack.ItemTags, Is.EqualTo(_data.ItemTags.ToSet("melee_weapon")));
            Assert.That(attack.DamageMin(DamageType.Physical), Is.EqualTo(4.0));
            Assert.That(attack.DamageMax(DamageType.Physical), Is.EqualTo(7.0));
            Assert.That(attack.DamageMax(DamageType.Fire), Is.EqualTo(2.0));
            Assert.That(attack.Deals(DamageType.Cold), Is.False);
            Assert.That(attack.AttackSpeed, Is.EqualTo(1.2));
            Assert.That(attack.CriticalChance, Is.EqualTo(5.0));

            Assert.That(zombie.Skills, Has.Count.EqualTo(2));
            Assert.That(zombie.Skills[0].Skill.Id, Is.EqualTo("strike"));
            Assert.That(zombie.Skills[0].Level, Is.EqualTo(2));
            Assert.That(zombie.Skills[1].Skill.Id, Is.EqualTo("bolt"));
        }

        [Test]
        public void Monster_WithOnlyAnId_HasNothing()
        {
            MonsterDefinition dummy = LoadMonsters(Monsters("{'id': 'dummy'}"))[0];

            Assert.That(dummy.Grants, Is.Empty);
            Assert.That(dummy.Attack, Is.Null);
            Assert.That(dummy.Skills, Is.Empty);
        }

        [Test]
        public void Monsters_AreInIdOrder_AcrossFiles()
        {
            MonsterRegistry monsters = LoadMonsters(Monsters("{'id': 'zombie'}, {'id': 'bat'}"), Monsters("{'id': 'imp'}"));

            Assert.That(monsters.Count, Is.EqualTo(3));
            Assert.That(monsters[0].Id, Is.EqualTo("bat"));
            Assert.That(monsters[1].Id, Is.EqualTo("imp"));
            Assert.That(monsters[2].Id, Is.EqualTo("zombie"));
            Assert.That(monsters[2].Index, Is.EqualTo(2));
            Assert.That(monsters.TryGetIndex(null!, out _), Is.False);
            Assert.Throws<KeyNotFoundException>(() => monsters.GetIndex("nope"));
        }

        [Test]
        public void Monsters_NoFiles_GiveAnEmptyRegistry_EvenWithoutALevelTable()
        {
            Assert.That(LoadMonsters(MonsterLevelTable.Empty).Count, Is.EqualTo(0));
        }

        [Test]
        public void Monsters_NeedALevelTable()
        {
            AssertError(() => LoadMonsters(MonsterLevelTable.Empty, Monsters("{'id': 'dummy'}")), "Monsters need a monster level table");
        }

        [TestCase("{'id': 'imp'}, {'id': 'imp'}", "duplicate monster 'imp'")]
        [TestCase("{'id': 'Imp'}", "invalid monster id 'Imp'")]
        [TestCase("{}", "missing 'id'")]
        [TestCase("{'id': 'imp', 'name': 'Imp'}", "unknown property 'name'")]
        [TestCase("{'id': 'imp', 'stats': {}}", "'stats' must be an array")]
        [TestCase("{'id': 'imp', 'stats': [{'stat': 'armour', 'value': 1, 'scale': 'speed'}]}", "unknown monster level column 'speed'")]
        [TestCase("{'id': 'imp', 'stats': [{'stat': 'armour', 'value': 1, 'scale': 2}]}", "'scale' must be a monster level column")]
        [TestCase("{'id': 'imp', 'stats': [{'stat': 'maximum_life', 'value': 1, 'per': {'stat': 'strength', 'amount': 2}, 'scale': 'life'}]}", "a per grant can't scale")]
        [TestCase("{'id': 'imp', 'stats': [{'stat': 'damage_effectiveness', 'value': 1}]}", "only skill data can grant it")]
        [TestCase("{'id': 'imp', 'stats': [{'stat': 'local_armour', 'value': 1}]}", "only items can grant it")]
        [TestCase("{'id': 'imp', 'attack': 5}", "'attack' must be an object")]
        [TestCase("{'id': 'imp', 'attack': {'damage': {'physical': [1, 2]}, 'attack_speed': 1, 'critical_chance': 0}}", "needs 'weapon_tags'")]
        [TestCase("{'id': 'imp', 'attack': {'weapon_tags': ['claw'], 'damage': {'physical': [1, 2]}, 'attack_speed': 1, 'critical_chance': 0}}", "unknown item tag 'claw'")]
        [TestCase("{'id': 'imp', 'attack': {'weapon_tags': ['bow', 'bow'], 'damage': {'physical': [1, 2]}, 'attack_speed': 1, 'critical_chance': 0}}", "'bow' is listed twice")]
        [TestCase("{'id': 'imp', 'attack': {'weapon_tags': ['bow'], 'attack_speed': 1, 'critical_chance': 0}}", "needs 'damage'")]
        [TestCase("{'id': 'imp', 'attack': {'weapon_tags': ['bow'], 'damage': {}, 'attack_speed': 1, 'critical_chance': 0}}", "needs 'damage'")]
        [TestCase("{'id': 'imp', 'attack': {'weapon_tags': ['bow'], 'damage': {'holy': [1, 2]}, 'attack_speed': 1, 'critical_chance': 0}}", "unknown damage type 'holy'")]
        [TestCase("{'id': 'imp', 'attack': {'weapon_tags': ['bow'], 'damage': {'Physical': [1, 2]}, 'attack_speed': 1, 'critical_chance': 0}}", "unknown damage type 'Physical'")]
        [TestCase("{'id': 'imp', 'attack': {'weapon_tags': ['bow'], 'damage': {'physical': [3, 2]}, 'attack_speed': 1, 'critical_chance': 0}}", "with 0 <= min <= max")]
        [TestCase("{'id': 'imp', 'attack': {'weapon_tags': ['bow'], 'damage': {'physical': [-1, 2]}, 'attack_speed': 1, 'critical_chance': 0}}", "with 0 <= min <= max")]
        [TestCase("{'id': 'imp', 'attack': {'weapon_tags': ['bow'], 'damage': {'physical': [1]}, 'attack_speed': 1, 'critical_chance': 0}}", "with 0 <= min <= max")]
        [TestCase("{'id': 'imp', 'attack': {'weapon_tags': ['bow'], 'damage': {'physical': [0, 0]}, 'attack_speed': 1, 'critical_chance': 0}}", "must deal some damage")]
        [TestCase("{'id': 'imp', 'attack': {'weapon_tags': ['bow'], 'damage': {'physical': [1, 2]}, 'attack_speed': 0, 'critical_chance': 0}}", "'attack_speed' must be a finite number greater than 0")]
        [TestCase("{'id': 'imp', 'attack': {'weapon_tags': ['bow'], 'damage': {'physical': [1, 2]}, 'critical_chance': 0}}", "'attack_speed' must be a finite number greater than 0")]
        [TestCase("{'id': 'imp', 'attack': {'weapon_tags': ['bow'], 'damage': {'physical': [1, 2]}, 'attack_speed': 1, 'critical_chance': -1}}", "'critical_chance' must be a finite number 0 or more")]
        [TestCase("{'id': 'imp', 'attack': {'weapon_tags': ['bow'], 'damage': {'physical': [1, 2]}, 'attack_speed': 1}}", "'critical_chance' must be a finite number 0 or more")]
        [TestCase("{'id': 'imp', 'attack': {'weapon_tags': ['bow'], 'damage': {'physical': [1, 2]}, 'attack_speed': 1, 'critical_chance': 0, 'range': 2}}", "unknown property 'range'")]
        [TestCase("{'id': 'imp', 'skills': {}}", "'skills' must be an array")]
        [TestCase("{'id': 'imp', 'skills': ['bolt']}", "each skill must be an object")]
        [TestCase("{'id': 'imp', 'skills': [{'level': 1}]}", "missing 'skill'")]
        [TestCase("{'id': 'imp', 'skills': [{'skill': 'nope', 'level': 1}]}", "unknown skill 'nope'")]
        [TestCase("{'id': 'imp', 'skills': [{'skill': 'bolt'}]}", "skill 'bolt' is missing 'level'")]
        [TestCase("{'id': 'imp', 'skills': [{'skill': 'bolt', 'level': 1.5}]}", "skill 'bolt' is missing 'level'")]
        [TestCase("{'id': 'imp', 'skills': [{'skill': 'strike', 'level': 4}]}", "skill 'strike' has levels 1 to 3; 4 isn't one of them.")]
        [TestCase("{'id': 'imp', 'skills': [{'skill': 'bolt', 'level': 0}]}", "skill 'bolt' has levels 1 to 1; 0 isn't one of them.")]
        [TestCase("{'id': 'imp', 'skills': [{'skill': 'bolt', 'level': 1}, {'skill': 'bolt', 'level': 1}]}", "skill 'bolt' is listed twice")]
        [TestCase("{'id': 'imp', 'skills': [{'skill': 'bolt', 'level': 1, 'chance': 5}]}", "unknown property 'chance'")]
        [TestCase("{'id': 'imp', 'skills': [{'skill': 'strike', 'level': 1}]}", "'strike' is an attack, but the monster has no 'attack'")]
        [TestCase("{'id': 'imp', " + Claws + ", 'skills': [{'skill': 'shot', 'level': 1}]}", "'shot' needs one of its weapon tags")]
        public void Monster_BadData_IsReported(string monsters, string expected)
        {
            string message = AssertError(() => LoadMonsters(Monsters(monsters)), expected);
            Assert.That(message, Does.StartWith("Monster data"));
        }

        [Test]
        public void Monster_ErrorsFromEveryFile_AreReportedAtOnce()
        {
            var e = Assert.Throws<DataLoadException>(() => LoadMonsters(
                Monsters("{'id': 'imp', 'skills': [{'skill': 'nope', 'level': 1}]}, {'id': 'bat', 'stats': [{'stat': 'nope', 'value': 1}]}"),
                Monsters("{'id': 'Rat'}")));

            Assert.That(e!.Errors, Has.Count.EqualTo(3));
        }

        [Test]
        public void Monster_WithABrokenAttack_DoesntAlsoBlameItsAttackSkills()
        {
            // The attack is there but bad: one error for the attack, none for the skill that would use it.
            var e = Assert.Throws<DataLoadException>(() => LoadMonsters(Monsters(
                "{'id': 'imp', 'attack': {'weapon_tags': ['melee_weapon'], 'damage': {'physical': [1, 2]}, 'attack_speed': 0, 'critical_chance': 0}," +
                " 'skills': [{'skill': 'strike', 'level': 1}]}")));

            Assert.That(e!.Errors, Has.Count.EqualTo(1));
            Assert.That(e.Errors[0], Does.Contain("'attack_speed'"));
        }

        // --- attack as a weapon ---

        [Test]
        public void Attack_ToWeapon_ScalesDamageOnly()
        {
            MonsterAttack attack = LoadMonsters(Monsters("{'id': 'zombie', " + Claws + "}"))[0].Attack;

            AttackWeapon w = attack.ToWeapon(1.5);

            Assert.That(w.IsActive, Is.True);
            Assert.That(w.ItemTags, Is.EqualTo(attack.ItemTags));
            Assert.That(w.DamageMin(DamageType.Physical), Is.EqualTo(6.0).Within(Tol));
            Assert.That(w.DamageMax(DamageType.Physical), Is.EqualTo(10.5).Within(Tol));
            Assert.That(w.DamageMin(DamageType.Fire), Is.EqualTo(1.5).Within(Tol));
            Assert.That(w.AttackSpeed, Is.EqualTo(1.2));
            Assert.That(w.CriticalChance, Is.EqualTo(5.0));
        }

        [TestCase(0.0)]
        [TestCase(-1.0)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void Attack_ToWeapon_BadMultiplier_Throws(double multiplier)
        {
            MonsterAttack attack = LoadMonsters(Monsters("{'id': 'zombie', " + Claws + "}"))[0].Attack;

            Assert.Throws<ArgumentOutOfRangeException>(() => attack.ToWeapon(multiplier));
        }

        [Test]
        public void Attack_ToWeapon_CompilesWithTheMonstersSkill()
        {
            MonsterDefinition zombie = LoadMonsters(Monsters("{'id': 'zombie', " + Claws + ", 'skills': [{'skill': 'strike', 'level': 1}]}"))[0];
            var stats = new StatCollection(_data.Stats);

            CompiledSkill c = new SkillCompiler(_data).Compile(stats, zombie.Skills[0].Skill, 1,
                new SkillBase(zombie.Attack.ToWeapon(_levels.DamageMultiplier(3))));

            Assert.That(c.Usable, Is.True);
            Assert.That(c.DamageMin(DamageType.Physical), Is.EqualTo(6.0).Within(Tol)); // 4 × 1.5, effectiveness 100
            Assert.That(c.DamageMax(DamageType.Physical), Is.EqualTo(10.5).Within(Tol));
        }

        // --- shipped data ---

        [Test]
        public void RepoData_Monsters_Load_AndTheirSkillsCompile()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            Assert.That(data.MonsterLevels.IsEmpty, Is.False);
            Assert.That(data.Monsters.Count, Is.GreaterThan(0));
            var compiler = new SkillCompiler(data);
            foreach (MonsterDefinition monster in data.Monsters.All)
            {
                for (int level = 1; level <= data.MonsterLevels.MaxLevel; level++)
                {
                    var stats = new StatCollection(data.Stats);
                    foreach (MonsterGrant g in monster.Grants)
                        g.ApplyTo(stats, new StatSource(StatSourceKind.Base, 0), data.MonsterLevels, level);
                    double damage = data.MonsterLevels.DamageMultiplier(level);
                    var skillBase = new SkillBase(monster.Attack?.ToWeapon(damage), damage);
                    foreach (MonsterSkill skill in monster.Skills)
                    {
                        CompiledSkill c = compiler.Compile(stats, skill.Skill, skill.Level, skillBase);
                        Assert.That(c.Usable, Is.True, $"{monster.Id} level {level}: {skill.Skill.Id}: {c.UnusableReason}");
                    }
                }
            }
        }

        [Test]
        public void RepoData_Zombie_HasAnAttack_AndHeavyStrike()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());
            MonsterDefinition zombie = data.Monsters[data.Monsters.GetIndex("zombie")];

            Assert.That(zombie.Attack, Is.Not.Null);
            Assert.That(zombie.Skills, Has.Some.Matches<MonsterSkill>(s => s.Skill.Id == "heavy_strike"));
        }
    }
}
