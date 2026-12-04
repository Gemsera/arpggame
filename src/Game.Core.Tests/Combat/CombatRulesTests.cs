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
            " 'armour': {'damage_factor': 5, 'max_reduction': 90}, 'resistance': {'floor': -200}}";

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
            var e = Assert.Throws<DataLoadException>(() => Load(json));

            Assert.That(e!.Message, Does.StartWith("Combat rules data"));
            Assert.That(e.Errors, Has.Some.Contains(expected), string.Join("\n", e.Errors));
        }

        [Test]
        public void EveryMissingNumber_IsReportedAtOnce()
        {
            var e = Assert.Throws<DataLoadException>(() => Load("{'hit_chance': {}, 'armour': {}, 'resistance': {}}"));

            Assert.That(e!.Errors, Has.Count.EqualTo(8));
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
        }
    }
}
