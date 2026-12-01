using System;
using Game.Core.Data;
using Game.Core.Loot;
using NUnit.Framework;

namespace Game.Core.Tests.Loot
{
    public class DropRatesLoaderTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private const string Rarities =
            "'monster_rarities': {" +
            "'normal': {'items': 0.15, 'mod_counts': [400, 500, 80]}," +
            "'magic': {'items': 0.6, 'mod_counts': [200, 500, 200]}," +
            "'rare': {'items': 1.5, 'mod_counts': [50, 250, 300, 230]}," +
            "'unique': {'items': 6, 'mod_counts': [0, 100, 200]}}";

        private const string Rest = "'mod_caps': [0, 0, 0, 300, 400], 'max_quantity_bonus': 200, 'max_rarity_bonus': 300";

        private static DataFile F(string json, string path = "drop_rates/drops.json") => new DataFile(path, J(json));

        private static string Valid(string rarities = Rarities, string rest = Rest) => "{" + rarities + ", " + rest + "}";

        private static DataLoadException LoadFails(params DataFile[] files)
            => Assert.Throws<DataLoadException>(() => DropRatesLoader.Load(files));

        [Test]
        public void LoadsEverything()
        {
            DropRates rates = DropRatesLoader.Load(new[] { F(Valid()) });

            Assert.That(rates.IsEmpty, Is.False);
            Assert.That(rates.For(MonsterRarity.Normal).Items, Is.EqualTo(0.15f));
            Assert.That(rates.For(MonsterRarity.Unique).Items, Is.EqualTo(6f));
            Assert.That(rates.For(MonsterRarity.Rare).ModCountWeights, Is.EqualTo(new[] { 50, 250, 300, 230 }));
            Assert.That(rates.ModCapWeights, Is.EqualTo(new[] { 0, 0, 0, 300, 400 }));
            Assert.That(rates.MaxQuantityBonus, Is.EqualTo(200));
            Assert.That(rates.MaxRarityBonus, Is.EqualTo(300));
        }

        [Test]
        public void NoFile_GivesEmptyRates()
        {
            DropRates rates = DropRatesLoader.Load(Array.Empty<DataFile>());

            Assert.That(rates.IsEmpty, Is.True);
            Assert.Throws<InvalidOperationException>(() => rates.For(MonsterRarity.Normal));
        }

        [Test]
        public void MoreThanOneFile_Fails()
        {
            var ex = LoadFails(F(Valid(), "drop_rates/b.json"), F(Valid(), "drop_rates/a.json"));

            Assert.That(ex.Message, Does.StartWith("Drop rate data"));
            Assert.That(ex.Errors[0], Does.Contain("found 2: drop_rates/a.json, drop_rates/b.json"));
        }

        [Test]
        public void MissingRarity_Fails()
        {
            string withoutUnique = "'monster_rarities': {" +
                "'normal': {'items': 1, 'mod_counts': [1]}, 'magic': {'items': 1, 'mod_counts': [1]}," +
                "'rare': {'items': 1, 'mod_counts': [1]}}";
            var ex = LoadFails(F(Valid(withoutUnique)));
            Assert.That(ex.Errors[0], Does.Contain("missing monster rarity 'unique'"));
        }

        [TestCase("'boss': {'items': 1, 'mod_counts': [1]}", "unknown monster rarity 'boss'")]
        public void UnknownRarity_Fails(string extra, string expected)
        {
            string rarities = Rarities.Substring(0, Rarities.Length - 1) + ", " + extra + "}";
            Assert.That(LoadFails(F(Valid(rarities))).Errors[0], Does.Contain(expected));
        }

        [TestCase("{'items': -1, 'mod_counts': [1]}", "'items' must be a number, 0 or higher")]
        [TestCase("{'items': '1', 'mod_counts': [1]}", "'items' must be a number, 0 or higher")]
        [TestCase("{'mod_counts': [1]}", "'items' must be a number, 0 or higher")]
        [TestCase("{'items': 1}", "'mod_counts' must be a non-empty array")]
        [TestCase("{'items': 1, 'mod_counts': []}", "'mod_counts' must be a non-empty array")]
        [TestCase("{'items': 1, 'mod_counts': [0, 0]}", "at least one above 0")]
        [TestCase("{'items': 1, 'mod_counts': [1, -1]}", "'mod_counts' must be a non-empty array")]
        [TestCase("{'items': 1, 'mod_counts': [1.5]}", "'mod_counts' must be a non-empty array")]
        [TestCase("{'items': 1, 'mod_counts': [1], 'drops': 2}", "unknown property 'drops'")]
        [TestCase("5", "'normal' must be an object")]
        public void BadRarityEntry_Fails(string normal, string expected)
        {
            string rarities = "'monster_rarities': {'normal': " + normal + "," +
                "'magic': {'items': 1, 'mod_counts': [1]}, 'rare': {'items': 1, 'mod_counts': [1]}," +
                "'unique': {'items': 1, 'mod_counts': [1]}}";
            Assert.That(LoadFails(F(Valid(rarities))).Errors[0], Does.Contain(expected));
        }

        [TestCase("'mod_caps': [], 'max_quantity_bonus': 1, 'max_rarity_bonus': 1", "'mod_caps' must be a non-empty array")]
        [TestCase("'mod_caps': [1], 'max_rarity_bonus': 1", "'max_quantity_bonus' must be a whole number")]
        [TestCase("'mod_caps': [1], 'max_quantity_bonus': -5, 'max_rarity_bonus': 1", "'max_quantity_bonus' must be a whole number")]
        [TestCase("'mod_caps': [1], 'max_quantity_bonus': 1, 'max_rarity_bonus': 1.5", "'max_rarity_bonus' must be a whole number")]
        [TestCase("'mod_caps': [1], 'max_quantity_bonus': 1, 'max_rarity_bonus': 1, 'extra': 1", "unknown property 'extra'")]
        public void BadRootField_Fails(string rest, string expected)
        {
            Assert.That(LoadFails(F(Valid(rest: rest))).Errors[0], Does.Contain(expected));
        }

        [TestCase("[]", "root must be an object")]
        [TestCase("{'monster_rarities': [], 'mod_caps': [1], 'max_quantity_bonus': 1, 'max_rarity_bonus': 1}", "'monster_rarities' must be an object")]
        [TestCase("{", "invalid JSON")]
        public void BadFile_Fails(string json, string expected)
        {
            var ex = LoadFails(F(json));
            Assert.That(ex.Errors[0], Does.StartWith("drop_rates/drops.json").And.Contain(expected));
        }

        [Test]
        public void CollectsAllErrors()
        {
            string rarities = "'monster_rarities': {'normal': {'items': -1, 'mod_counts': [1]}," +
                "'magic': {'items': 1, 'mod_counts': [1]}, 'rare': {'items': 1, 'mod_counts': [1]}}";
            var ex = LoadFails(F(Valid(rarities, "'mod_caps': [], 'max_quantity_bonus': 1, 'max_rarity_bonus': 1")));

            Assert.That(ex.Errors, Has.Count.EqualTo(3)); // items, missing unique, mod_caps
        }

        [Test]
        public void Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => DropRatesLoader.Load(null));
        }
    }
}