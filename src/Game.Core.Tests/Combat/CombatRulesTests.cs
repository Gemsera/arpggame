using System;
using Game.Core.Combat;
using Game.Core.Data;
using NUnit.Framework;

namespace Game.Core.Tests.Combat
{
    public class CombatRulesTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private const string Valid =
            "{'hit_chance': {'min': 5, 'max': 100, 'accuracy_factor': 1.25, 'evasion_factor': 0.2, 'evasion_exponent': 0.9}," +
            " 'armour': {'damage_factor': 5, 'max_reduction': 90}, 'resistance': {'floor': -200}," +
            " 'monster_ai': {'deaggro_multiplier': 2, 'approach_fraction': 0.9}, 'skill_use': {'release_fraction': 0.5}," +
            " 'bodies': {'default_radius': 0.5}, 'player': {'respawn_seconds': 3}," +
            " 'loot': {'drop_spacing': 0.8, 'pickup_range': 2.5}}";

        /// <summary>
        /// Adds valid monster_ai, skill_use, bodies, player and loot sections to an object that lacks them, so cases about the other sections
        /// fail only for their own reason (a missing section stops the loader before the range checks).
        /// </summary>
        private static string AddNewSections(string json)
        {
            if (!json.StartsWith('{'))
                return json;
            if (!json.Contains("monster_ai"))
                json = json.Substring(0, json.LastIndexOf('}')) + ", 'monster_ai': {'deaggro_multiplier': 2, 'approach_fraction': 0.9}}";
            if (!json.Contains("skill_use"))
                json = json.Substring(0, json.LastIndexOf('}')) + ", 'skill_use': {'release_fraction': 0.5}}";
            if (!json.Contains("bodies"))
                json = json.Substring(0, json.LastIndexOf('}')) + ", 'bodies': {'default_radius': 0.5}}";
            if (!json.Contains("'player'"))
                json = json.Substring(0, json.LastIndexOf('}')) + ", 'player': {'respawn_seconds': 3}}";
            if (!json.Contains("'loot'"))
                json = json.Substring(0, json.LastIndexOf('}')) + ", 'loot': {'drop_spacing': 0.8, 'pickup_range': 2.5}}";
            return json;
        }

        /// <summary>The valid file with its loot section replaced.</summary>
        private static string WithLoot(string loot) =>
            Valid.Replace("'loot': {'drop_spacing': 0.8, 'pickup_range': 2.5}", "'loot': " + loot);

        /// <summary>The valid file with its player section replaced.</summary>
        private static string WithPlayer(string player) =>
            Valid.Replace("'player': {'respawn_seconds': 3}", "'player': " + player);

        /// <summary>The valid file with its bodies section replaced.</summary>
        private static string WithBodies(string bodies) =>
            Valid.Replace("'bodies': {'default_radius': 0.5}", "'bodies': " + bodies);

        /// <summary>The valid file with its skill_use section replaced.</summary>
        private static string WithSkillUse(string skillUse) =>
            Valid.Replace("'skill_use': {'release_fraction': 0.5}", "'skill_use': " + skillUse);

        /// <summary>The valid file with its monster_ai section replaced.</summary>
        private static string WithMonsterAI(string monsterAI) =>
            Valid.Replace("'monster_ai': {'deaggro_multiplier': 2, 'approach_fraction': 0.9}", "'monster_ai': " + monsterAI);

        private static CombatRules Load(params string[] jsons)
        {
            var files = new DataFile[jsons.Length];
            for (int i = 0; i < jsons.Length; i++)
                files[i] = new DataFile($"combat/file{i}.json", J(jsons[i]));
            return CombatRulesLoader.Load(files);
        }

        [Test]
        public void Loads()
        {
            CombatRules r = Load(Valid);

            Assert.That(r.IsEmpty, Is.False);
            Assert.That(r.HitChanceMin, Is.EqualTo(5.0));
            Assert.That(r.HitChanceMax, Is.EqualTo(100.0));
            Assert.That(r.AccuracyFactor, Is.EqualTo(1.25));
            Assert.That(r.EvasionFactor, Is.EqualTo(0.2));
            Assert.That(r.EvasionExponent, Is.EqualTo(0.9));
            Assert.That(r.ArmourDamageFactor, Is.EqualTo(5.0));
            Assert.That(r.ArmourMaxReduction, Is.EqualTo(90.0));
            Assert.That(r.ResistanceFloor, Is.EqualTo(-200.0));
            Assert.That(r.MonsterAI.IsEmpty, Is.False);
            Assert.That(r.MonsterAI.DeaggroMultiplier, Is.EqualTo(2.0));
            Assert.That(r.MonsterAI.ApproachFraction, Is.EqualTo(0.9));
            Assert.That(r.SkillUse.IsEmpty, Is.False);
            Assert.That(r.SkillUse.ReleaseFraction, Is.EqualTo(0.5));
            Assert.That(r.Bodies.IsEmpty, Is.False);
            Assert.That(r.Bodies.DefaultRadius, Is.EqualTo(0.5));
            Assert.That(r.Player.IsSet, Is.True);
            Assert.That(r.Player.RespawnSeconds, Is.EqualTo(3.0));
        }

        [Test]
        public void NoFile_IsEmpty()
        {
            CombatRules r = CombatRulesLoader.Load(Array.Empty<DataFile>());

            Assert.That(r.IsEmpty, Is.True);
            Assert.That(default(CombatRules).IsEmpty, Is.True);
        }

        [Test]
        public void TwoFiles_AreAnError()
        {
            var e = Assert.Throws<DataLoadException>(() => Load(Valid, Valid));
            Assert.That(e!.Errors[0], Does.Contain("Expected one combat rules file, found 2"));
        }

        [TestCase("{'armour': {'damage_factor': 5, 'max_reduction': 90}, 'resistance': {'floor': -200}}", "'hit_chance' must be an object")]
        [TestCase("{'hit_chance': {'min': 5, 'max': 100, 'accuracy_factor': 1.25, 'evasion_factor': 0.2, 'evasion_exponent': 0.9}, 'armour': {'damage_factor': 5, 'max_reduction': 90}}", "'resistance' must be an object")]
        [TestCase("{'hit_chance': {'max': 100, 'accuracy_factor': 1.25, 'evasion_factor': 0.2, 'evasion_exponent': 0.9}, 'armour': {'damage_factor': 5, 'max_reduction': 90}, 'resistance': {'floor': -200}}", "'hit_chance.min' must be a number")]
        [TestCase("{'hit_chance': {'min': '5', 'max': 100, 'accuracy_factor': 1.25, 'evasion_factor': 0.2, 'evasion_exponent': 0.9}, 'armour': {'damage_factor': 5, 'max_reduction': 90}, 'resistance': {'floor': -200}}", "'hit_chance.min' must be a number")]
        [TestCase("{'hit_chance': {'min': 5, 'max': 100, 'accuracy_factor': 1.25, 'evasion_factor': 0.2, 'evasion_exponent': 0.9, 'curve': 2}, 'armour': {'damage_factor': 5, 'max_reduction': 90}, 'resistance': {'floor': -200}}", "unknown property 'curve'")]
        [TestCase("{'hit_chance': {'min': 5, 'max': 100, 'accuracy_factor': 1.25, 'evasion_factor': 0.2, 'evasion_exponent': 0.9}, 'armour': {'damage_factor': 5, 'max_reduction': 90}, 'resistance': {'floor': -200}, 'block': {}}", "unknown property 'block'")]
        [TestCase("{'hit_chance': {'min': -1, 'max': 100, 'accuracy_factor': 1.25, 'evasion_factor': 0.2, 'evasion_exponent': 0.9}, 'armour': {'damage_factor': 5, 'max_reduction': 90}, 'resistance': {'floor': -200}}", "Hit chance min must be 0 to 100")]
        [TestCase("{'hit_chance': {'min': 50, 'max': 40, 'accuracy_factor': 1.25, 'evasion_factor': 0.2, 'evasion_exponent': 0.9}, 'armour': {'damage_factor': 5, 'max_reduction': 90}, 'resistance': {'floor': -200}}", "Hit chance max must be between the min (50) and 100")]
        [TestCase("{'hit_chance': {'min': 5, 'max': 101, 'accuracy_factor': 1.25, 'evasion_factor': 0.2, 'evasion_exponent': 0.9}, 'armour': {'damage_factor': 5, 'max_reduction': 90}, 'resistance': {'floor': -200}}", "Hit chance max must be between")]
        [TestCase("{'hit_chance': {'min': 5, 'max': 100, 'accuracy_factor': 0, 'evasion_factor': 0.2, 'evasion_exponent': 0.9}, 'armour': {'damage_factor': 5, 'max_reduction': 90}, 'resistance': {'floor': -200}}", "Accuracy factor must be")]
        [TestCase("{'hit_chance': {'min': 5, 'max': 100, 'accuracy_factor': 1.25, 'evasion_factor': -1, 'evasion_exponent': 0.9}, 'armour': {'damage_factor': 5, 'max_reduction': 90}, 'resistance': {'floor': -200}}", "Evasion factor must be")]
        [TestCase("{'hit_chance': {'min': 5, 'max': 100, 'accuracy_factor': 1.25, 'evasion_factor': 0.2, 'evasion_exponent': 0}, 'armour': {'damage_factor': 5, 'max_reduction': 90}, 'resistance': {'floor': -200}}", "Evasion exponent must be")]
        [TestCase("{'hit_chance': {'min': 5, 'max': 100, 'accuracy_factor': 1.25, 'evasion_factor': 0.2, 'evasion_exponent': 0.9}, 'armour': {'damage_factor': 0, 'max_reduction': 90}, 'resistance': {'floor': -200}}", "Armour damage factor must be")]
        [TestCase("{'hit_chance': {'min': 5, 'max': 100, 'accuracy_factor': 1.25, 'evasion_factor': 0.2, 'evasion_exponent': 0.9}, 'armour': {'damage_factor': 5, 'max_reduction': 101}, 'resistance': {'floor': -200}}", "Armour max reduction must be 0 to 100")]
        [TestCase("{'hit_chance': {'min': 5, 'max': 100, 'accuracy_factor': 1.25, 'evasion_factor': 0.2, 'evasion_exponent': 0.9}, 'armour': {'damage_factor': 5, 'max_reduction': 90}, 'resistance': {'floor': 10}}", "Resistance floor must be a finite number 0 or below")]
        [TestCase("[]", "root must be an object")]
        public void BadData_IsReported(string json, string expected)
        {
            var e = Assert.Throws<DataLoadException>(() => Load(AddNewSections(json)));

            Assert.That(e!.Message, Does.StartWith("Combat rules data"));
            Assert.That(e.Errors, Has.Some.Contains(expected), string.Join("\n", e.Errors));
        }

        [Test]
        public void EveryMissingNumber_IsReportedAtOnce()
        {
            var e = Assert.Throws<DataLoadException>(() => Load("{'hit_chance': {}, 'armour': {}, 'resistance': {}, 'monster_ai': {}, 'skill_use': {}, 'bodies': {}, 'player': {}, 'loot': {}}"));

            Assert.That(e!.Errors, Has.Count.EqualTo(15));
        }

        // --- every bad value in a section is reported ---

        private const string GoodHitChance = "{'min': 5, 'max': 100, 'accuracy_factor': 1.25, 'evasion_factor': 0.2, 'evasion_exponent': 0.9}";
        private const string GoodArmour = "{'damage_factor': 5, 'max_reduction': 90}";

        private static string WithHitChance(string hit) => Valid.Replace("'hit_chance': " + GoodHitChance, "'hit_chance': " + hit);
        private static string WithArmour(string armour) => Valid.Replace("'armour': " + GoodArmour, "'armour': " + armour);

        [Test]
        public void EveryBadHitChanceValue_IsReported()
        {
            string json = WithHitChance("{'min': -1, 'max': 101, 'accuracy_factor': 0, 'evasion_factor': -1, 'evasion_exponent': 0}");
            Assert.That(json, Is.Not.EqualTo(Valid), "test setup: the section wasn't replaced");

            var e = Assert.Throws<DataLoadException>(() => Load(json));

            Assert.That(e!.Errors, Has.Count.EqualTo(5), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain("Hit chance min must be 0 to 100"));
            Assert.That(e.Errors[1], Does.Contain("Hit chance max must be 0 to 100")); // checked without the bad min
            Assert.That(e.Errors[2], Does.Contain("Accuracy factor"));
            Assert.That(e.Errors[3], Does.Contain("Evasion factor"));
            Assert.That(e.Errors[4], Does.Contain("Evasion exponent"));
        }

        [Test]
        public void ABadMin_DoesntAlsoReportAGoodMax()
        {
            var e = Assert.Throws<DataLoadException>(() => Load(WithHitChance(
                "{'min': -1, 'max': 100, 'accuracy_factor': 1.25, 'evasion_factor': 0.2, 'evasion_exponent': 0.9}")));

            Assert.That(e!.Errors, Has.Count.EqualTo(1), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain("Hit chance min"));
        }

        [Test]
        public void BothBadArmourValues_AreReported()
        {
            string json = WithArmour("{'damage_factor': 0, 'max_reduction': 101}");
            Assert.That(json, Is.Not.EqualTo(Valid), "test setup: the section wasn't replaced");

            var e = Assert.Throws<DataLoadException>(() => Load(json));

            Assert.That(e!.Errors, Has.Count.EqualTo(2), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain("Armour damage factor"));
            Assert.That(e.Errors[1], Does.Contain("Armour max reduction"));
        }

        [Test]
        public void BothBadMonsterAIValues_AreReported()
        {
            var e = Assert.Throws<DataLoadException>(() => Load(WithMonsterAI("{'deaggro_multiplier': 0.5, 'approach_fraction': 1.5}")));

            Assert.That(e!.Errors, Has.Count.EqualTo(2), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain("Deaggro multiplier"));
            Assert.That(e.Errors[1], Does.Contain("Approach fraction"));
        }

        [Test]
        public void BadValuesInEverySection_AreAllReportedTogether()
        {
            string json = WithMonsterAI("{'deaggro_multiplier': 0.5, 'approach_fraction': 1.5}")
                .Replace("'hit_chance': " + GoodHitChance,
                         "'hit_chance': {'min': -1, 'max': 101, 'accuracy_factor': 0, 'evasion_factor': -1, 'evasion_exponent': 0}")
                .Replace("'armour': " + GoodArmour, "'armour': {'damage_factor': 0, 'max_reduction': 101}")
                .Replace("'floor': -200", "'floor': 10")
                .Replace("'drop_spacing': 0.8, 'pickup_range': 2.5", "'drop_spacing': 0, 'pickup_range': 0");

            var e = Assert.Throws<DataLoadException>(() => Load(json));

            // 5 hit chance + 2 armour + 1 resistance + 2 monster_ai + 2 loot
            Assert.That(e!.Errors, Has.Count.EqualTo(12), string.Join("\n", e.Errors));
        }

        [Test]
        public void TheConstructors_NameEveryBadValue()
        {
            var combat = Assert.Throws<ArgumentException>(() => _ = new CombatRules(-1, 101, 0, -1, 0, 0, 101, 10));
            Assert.That(combat!.Message, Does.Contain("Hit chance min").And.Contain("Hit chance max")
                                             .And.Contain("Accuracy factor").And.Contain("Evasion factor")
                                             .And.Contain("Evasion exponent").And.Contain("Armour damage factor")
                                             .And.Contain("Armour max reduction").And.Contain("Resistance floor"));

            var ai = Assert.Throws<ArgumentException>(() => _ = new MonsterAIRules(0.5, 1.5));
            Assert.That(ai!.Message, Does.Contain("Deaggro multiplier").And.Contain("Approach fraction"));
        }

        // --- monster_ai ---

        [Test]
        public void MissingMonsterAI_IsReported()
        {
            string json = Valid.Replace(", 'monster_ai': {'deaggro_multiplier': 2, 'approach_fraction': 0.9}", "");

            var e = Assert.Throws<DataLoadException>(() => Load(json));

            Assert.That(e!.Errors, Has.Count.EqualTo(1));
            Assert.That(e.Errors[0], Does.Contain("'monster_ai' must be an object"));
        }

        [TestCase("{'deaggro_multiplier': 0.5, 'approach_fraction': 0.9}", "Deaggro multiplier must be a finite number 1 or more")]
        [TestCase("{'deaggro_multiplier': 0, 'approach_fraction': 0.9}", "Deaggro multiplier must be a finite number 1 or more")]
        [TestCase("{'deaggro_multiplier': 2, 'approach_fraction': 0}", "Approach fraction must be above 0 and at most 1")]
        [TestCase("{'deaggro_multiplier': 2, 'approach_fraction': 1.5}", "Approach fraction must be above 0 and at most 1")]
        [TestCase("{'deaggro_multiplier': 2}", "'monster_ai.approach_fraction' must be a number")]
        [TestCase("{'deaggro_multiplier': '2', 'approach_fraction': 0.9}", "'monster_ai.deaggro_multiplier' must be a number")]
        [TestCase("{'deaggro_multiplier': 2, 'approach_fraction': 0.9, 'leash': 3}", "unknown property 'leash'")]
        [TestCase("[]", "'monster_ai' must be an object")]
        public void BadMonsterAI_IsReported(string monsterAI, string expected)
        {
            var e = Assert.Throws<DataLoadException>(() => Load(WithMonsterAI(monsterAI)));

            Assert.That(e!.Errors, Has.Count.EqualTo(1), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain(expected));
        }

        [Test]
        public void BadCombatNumbers_AndBadMonsterAI_AreReportedTogether()
        {
            string json = WithMonsterAI("{'deaggro_multiplier': 0.5, 'approach_fraction': 0.9}").Replace("'floor': -200", "'floor': 10");

            var e = Assert.Throws<DataLoadException>(() => Load(json));

            Assert.That(e!.Errors, Has.Count.EqualTo(2));
        }

        [Test]
        public void ApproachFractionOfOne_IsAllowed()
        {
            CombatRules r = Load(WithMonsterAI("{'deaggro_multiplier': 1, 'approach_fraction': 1}"));

            Assert.That(r.MonsterAI.DeaggroMultiplier, Is.EqualTo(1.0));
            Assert.That(r.MonsterAI.ApproachFraction, Is.EqualTo(1.0));
        }

        [Test]
        public void MonsterAIRules_Constructor_ChecksItsValues()
        {
            Assert.That(new MonsterAIRules(2, 0.9).IsEmpty, Is.False);
            Assert.That(default(MonsterAIRules).IsEmpty, Is.True);
            Assert.Throws<ArgumentException>(() => _ = new MonsterAIRules(0.99, 0.9));
            Assert.Throws<ArgumentException>(() => _ = new MonsterAIRules(double.PositiveInfinity, 0.9));
            Assert.Throws<ArgumentException>(() => _ = new MonsterAIRules(2, double.NaN));
            Assert.Throws<ArgumentException>(() => _ = new MonsterAIRules(2, 1.01));
        }

        [Test]
        public void CombatRules_BuiltWithoutMonsterAI_HaveEmptyMonsterAI()
        {
            Assert.That(new CombatRules(5, 100, 1.25, 0.2, 0.9, 5, 90, -200).MonsterAI.IsEmpty, Is.True);
        }

        // --- skill_use ---

        [Test]
        public void MissingSkillUse_IsReported()
        {
            string json = Valid.Replace(" 'skill_use': {'release_fraction': 0.5},", "");

            var e = Assert.Throws<DataLoadException>(() => Load(json));

            Assert.That(e!.Errors, Has.Count.EqualTo(1));
            Assert.That(e.Errors[0], Does.Contain("'skill_use' must be an object"));
        }

        [TestCase("{'release_fraction': 0}", "Release fraction must be above 0 and at most 1")]
        [TestCase("{'release_fraction': -0.5}", "Release fraction must be above 0 and at most 1")]
        [TestCase("{'release_fraction': 1.2}", "Release fraction must be above 0 and at most 1")]
        [TestCase("{'release_fraction': '0.5'}", "'skill_use.release_fraction' must be a number")]
        [TestCase("{}", "'skill_use.release_fraction' must be a number")]
        [TestCase("{'release_fraction': 0.5, 'windup': 1}", "unknown property 'windup'")]
        [TestCase("[]", "'skill_use' must be an object")]
        public void BadSkillUse_IsReported(string skillUse, string expected)
        {
            var e = Assert.Throws<DataLoadException>(() => Load(WithSkillUse(skillUse)));

            Assert.That(e!.Errors, Has.Count.EqualTo(1), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain(expected));
        }

        [Test]
        public void ReleaseFractionOfOne_IsAllowed()
        {
            Assert.That(Load(WithSkillUse("{'release_fraction': 1}")).SkillUse.ReleaseFraction, Is.EqualTo(1.0));
        }

        [Test]
        public void SkillUseRules_Constructor_ChecksItsValue()
        {
            Assert.That(new SkillUseRules(0.5).IsEmpty, Is.False);
            Assert.That(default(SkillUseRules).IsEmpty, Is.True);
            Assert.Throws<ArgumentException>(() => _ = new SkillUseRules(0));
            Assert.Throws<ArgumentException>(() => _ = new SkillUseRules(1.5));
            Assert.Throws<ArgumentException>(() => _ = new SkillUseRules(double.NaN));
            Assert.That(new CombatRules(5, 100, 1.25, 0.2, 0.9, 5, 90, -200).SkillUse.IsEmpty, Is.True);
        }

        // --- bodies ---

        [Test]
        public void MissingBodies_IsReported()
        {
            string json = Valid.Replace(" 'bodies': {'default_radius': 0.5},", "");

            var e = Assert.Throws<DataLoadException>(() => Load(json));

            Assert.That(e!.Errors, Has.Count.EqualTo(1));
            Assert.That(e.Errors[0], Does.Contain("'bodies' must be an object"));
        }

        [TestCase("{'default_radius': 0}", "Default body radius must be a finite number greater than 0")]
        [TestCase("{'default_radius': -1}", "Default body radius must be a finite number greater than 0")]
        [TestCase("{'default_radius': '0.5'}", "'bodies.default_radius' must be a number")]
        [TestCase("{}", "'bodies.default_radius' must be a number")]
        [TestCase("{'default_radius': 0.5, 'height': 2}", "unknown property 'height'")]
        [TestCase("[]", "'bodies' must be an object")]
        public void BadBodies_IsReported(string bodies, string expected)
        {
            var e = Assert.Throws<DataLoadException>(() => Load(WithBodies(bodies)));

            Assert.That(e!.Errors, Has.Count.EqualTo(1), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain(expected));
        }

        [Test]
        public void BodyRules_RadiusOr_UsesTheOwnRadius_OrTheDefault()
        {
            var rules = new BodyRules(0.5);

            Assert.That(rules.RadiusOr(0.8), Is.EqualTo(0.8));
            Assert.That(rules.RadiusOr(0.0), Is.EqualTo(0.5));
            Assert.That(rules.RadiusOr(double.PositiveInfinity), Is.EqualTo(0.5));
            Assert.That(default(BodyRules).RadiusOr(0.0), Is.EqualTo(0.0));
            Assert.Throws<ArgumentException>(() => _ = new BodyRules(0));
            Assert.That(new CombatRules(5, 100, 1.25, 0.2, 0.9, 5, 90, -200).Bodies.IsEmpty, Is.True);
        }

        // --- player ---

        [Test]
        public void MissingPlayer_IsReported()
        {
            string json = Valid.Replace(", 'player': {'respawn_seconds': 3}", "");

            var e = Assert.Throws<DataLoadException>(() => Load(json));

            Assert.That(e!.Errors, Has.Count.EqualTo(1));
            Assert.That(e.Errors[0], Does.Contain("'player' must be an object"));
        }

        [TestCase("{'respawn_seconds': -1}", "Respawn seconds must be a finite number, 0 or more")]
        [TestCase("{'respawn_seconds': '3'}", "'player.respawn_seconds' must be a number")]
        [TestCase("{}", "'player.respawn_seconds' must be a number")]
        [TestCase("{'respawn_seconds': 3, 'lives': 1}", "unknown property 'lives'")]
        [TestCase("[]", "'player' must be an object")]
        public void BadPlayer_IsReported(string player, string expected)
        {
            var e = Assert.Throws<DataLoadException>(() => Load(WithPlayer(player)));

            Assert.That(e!.Errors, Has.Count.EqualTo(1), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain(expected));
        }

        [Test]
        public void RespawnSecondsOfZero_IsAllowed()
        {
            CombatRules r = Load(WithPlayer("{'respawn_seconds': 0}"));

            Assert.That(r.Player.IsSet, Is.True);
            Assert.That(r.Player.RespawnSeconds, Is.EqualTo(0.0));
        }

        // --- loot ---

        [Test]
        public void Loot_IsLoaded()
        {
            CombatRules r = Load(Valid);

            Assert.That(r.Loot.IsSet, Is.True);
            Assert.That(r.Loot.DropSpacing, Is.EqualTo(0.8));
            Assert.That(r.Loot.PickupRange, Is.EqualTo(2.5));
        }

        [Test]
        public void MissingLoot_IsReported()
        {
            string json = Valid.Replace(", 'loot': {'drop_spacing': 0.8, 'pickup_range': 2.5}", "");

            var e = Assert.Throws<DataLoadException>(() => Load(json));

            Assert.That(e!.Errors, Has.Count.EqualTo(1));
            Assert.That(e.Errors[0], Does.Contain("'loot' must be an object"));
        }

        [TestCase("{'drop_spacing': 0, 'pickup_range': 2.5}", "Drop spacing must be a finite number greater than 0")]
        [TestCase("{'drop_spacing': -1, 'pickup_range': 2.5}", "Drop spacing must be a finite number greater than 0")]
        [TestCase("{'drop_spacing': 0.8, 'pickup_range': 0}", "Pick-up range must be a finite number greater than 0")]
        [TestCase("{'drop_spacing': 0.8, 'pickup_range': -2}", "Pick-up range must be a finite number greater than 0")]
        [TestCase("{'drop_spacing': '0.8', 'pickup_range': 2.5}", "'loot.drop_spacing' must be a number")]
        [TestCase("{'drop_spacing': 0.8}", "'loot.pickup_range' must be a number")]
        [TestCase("{'drop_spacing': 0.8, 'pickup_range': 2.5, 'despawn': 60}", "unknown property 'despawn'")]
        [TestCase("[]", "'loot' must be an object")]
        public void BadLoot_IsReported(string loot, string expected)
        {
            var e = Assert.Throws<DataLoadException>(() => Load(WithLoot(loot)));

            Assert.That(e!.Errors, Has.Count.EqualTo(1), string.Join("\n", e.Errors));
            Assert.That(e.Errors[0], Does.Contain(expected));
        }

        [Test]
        public void BothBadLootNumbers_AreBothReported()
        {
            var e = Assert.Throws<DataLoadException>(() => Load(WithLoot("{'drop_spacing': 0, 'pickup_range': -1}")));

            Assert.That(e!.Errors, Has.Count.EqualTo(2));
            Assert.That(e.Errors[0], Does.Contain("Drop spacing"));
            Assert.That(e.Errors[1], Does.Contain("Pick-up range"));
        }

        [Test]
        public void LootRules_Constructor_ChecksItsValues()
        {
            Assert.That(new LootRules(0.8, 2.5).IsSet, Is.True);
            Assert.That(default(LootRules).IsSet, Is.False);
            Assert.Throws<ArgumentException>(() => _ = new LootRules(0, 2.5));
            Assert.Throws<ArgumentException>(() => _ = new LootRules(0.8, double.NaN));
            Assert.Throws<ArgumentException>(() => _ = new LootRules(double.PositiveInfinity, 2.5));
            var both = Assert.Throws<ArgumentException>(() => _ = new LootRules(0, 0));
            Assert.That(both!.Message, Does.Contain("Drop spacing").And.Contain("Pick-up range"));
            Assert.That(new CombatRules(5, 100, 1.25, 0.2, 0.9, 5, 90, -200).Loot.IsSet, Is.False);
        }

        [Test]
        public void PlayerRules_Constructor_ChecksItsValue()
        {
            Assert.That(new PlayerRules(3).IsSet, Is.True);
            Assert.That(default(PlayerRules).IsSet, Is.False);
            Assert.Throws<ArgumentException>(() => _ = new PlayerRules(-0.1));
            Assert.Throws<ArgumentException>(() => _ = new PlayerRules(double.NaN));
            Assert.Throws<ArgumentException>(() => _ = new PlayerRules(double.PositiveInfinity));
            Assert.That(new CombatRules(5, 100, 1.25, 0.2, 0.9, 5, 90, -200).Player.IsSet, Is.False);
        }

        [Test]
        public void Constructor_ChecksItsValues()
        {
            Assert.That(new CombatRules(0, 100, 1, 1, 1, 1, 0, 0).IsEmpty, Is.False);
            Assert.Throws<ArgumentException>(() => _ = new CombatRules(5, 100, 1.25, 0.2, 0.9, 5, 90, 1));
            Assert.Throws<ArgumentException>(() => _ = new CombatRules(5, 100, double.NaN, 0.2, 0.9, 5, 90, -200));
            Assert.Throws<ArgumentException>(() => _ = new CombatRules(5, 100, 1.25, 0.2, 0.9, double.PositiveInfinity, 90, -200));
            Assert.Throws<ArgumentException>(() => _ = new CombatRules(5, 100, 1.25, 0.2, 0.9, 5, 90, double.NegativeInfinity));
        }

        [Test]
        public void RepoData_HasCombatRules()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            Assert.That(data.CombatRules.IsEmpty, Is.False);
            Assert.That(data.CombatRules.MonsterAI.IsEmpty, Is.False);
            Assert.That(data.CombatRules.SkillUse.IsEmpty, Is.False);
            Assert.That(data.CombatRules.Bodies.IsEmpty, Is.False);
            Assert.That(data.CombatRules.Player.IsSet, Is.True);
        }
    }
}
