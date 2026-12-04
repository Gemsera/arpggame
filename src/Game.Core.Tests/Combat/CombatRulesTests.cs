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
            " 'monster_ai': {'deaggro_multiplier': 2, 'approach_fraction': 0.9}}";

        /// <summary>
        /// Adds a valid monster_ai section to an object that has none, so cases about the other sections fail only for
        /// their own reason (a missing section stops the loader before the range checks).
        /// </summary>
        private static string AddMonsterAI(string json) =>
            json.StartsWith('{') && !json.Contains("monster_ai")
                ? json.Substring(0, json.LastIndexOf('}')) + ", 'monster_ai': {'deaggro_multiplier': 2, 'approach_fraction': 0.9}}"
                : json;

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
            var e = Assert.Throws<DataLoadException>(() => Load(AddMonsterAI(json)));

            Assert.That(e!.Message, Does.StartWith("Combat rules data"));
            Assert.That(e.Errors, Has.Some.Contains(expected), string.Join("\n", e.Errors));
        }

        [Test]
        public void EveryMissingNumber_IsReportedAtOnce()
        {
            var e = Assert.Throws<DataLoadException>(() => Load("{'hit_chance': {}, 'armour': {}, 'resistance': {}, 'monster_ai': {}}"));

            Assert.That(e!.Errors, Has.Count.EqualTo(10));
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
        }
    }
}
