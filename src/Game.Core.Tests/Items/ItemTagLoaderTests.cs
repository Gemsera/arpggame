using System;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    /// <summary>Item tags from data/item_tags: plain ids, and ids that declare the skill tag they add.</summary>
    public class ItemTagLoaderTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private static DataFile F(string path, string entries) => new DataFile(path, J("{'tags': [" + entries + "]}"));

        private static readonly TagRegistry SkillTags = TagDataLoader.Load(new[]
            { new DataFile("tags/core.json", J("{'tags': ['attack', 'axe', 'one_hand', 'sword']}")) });

        private static TagRegistry Load(out ItemTagSkillTags map, params DataFile[] files)
            => ItemTagLoader.Load(files, SkillTags, out map);

        private static DataLoadException LoadFails(params DataFile[] files)
            => Assert.Throws<DataLoadException>(() => ItemTagLoader.Load(files, SkillTags, out _));

        [Test]
        public void PlainIdsAndObjects_LoadInOrdinalOrder_AcrossFiles()
        {
            TagRegistry tags = Load(out _,
                F("item_tags/b.json", "'ring', {'id': 'axe', 'skill_tag': 'axe'}"),
                F("item_tags/a.json", "'melee_weapon'"));

            Assert.That(tags.All, Is.EqualTo(new[] { "axe", "melee_weapon", "ring" }));
        }

        [Test]
        public void SkillTags_AreDeclaredPerItemTag()
        {
            TagRegistry tags = Load(out ItemTagSkillTags map, F("item_tags/a.json",
                "{'id': 'axe', 'skill_tag': 'axe'}, {'id': 'one_handed', 'skill_tag': 'one_hand'}, 'melee_weapon', 'sword'"));

            Assert.That(map.TryGetSkillTag(tags.GetIndex("axe"), out int axe), Is.True);
            Assert.That(axe, Is.EqualTo(SkillTags.GetIndex("axe")));
            Assert.That(map.TryGetSkillTag(tags.GetIndex("one_handed"), out int oneHand), Is.True);
            Assert.That(oneHand, Is.EqualTo(SkillTags.GetIndex("one_hand")));
            Assert.That(map.TryGetSkillTag(tags.GetIndex("melee_weapon"), out _), Is.False);
        }

        [Test]
        public void SameIdAsASkillTag_AddsNothing_UnlessDeclared()
        {
            // 'sword' is also a skill tag, but this item tag doesn't declare it.
            TagRegistry tags = Load(out ItemTagSkillTags map, F("item_tags/a.json", "'sword'"));

            Assert.That(map.TryGetSkillTag(tags.GetIndex("sword"), out _), Is.False);
            Assert.That(map.ToSkillTags(tags.ToSet("sword")).IsEmpty, Is.True);
        }

        [Test]
        public void ToSkillTags_IsTheUnionOfDeclaredSkillTags()
        {
            TagRegistry tags = Load(out ItemTagSkillTags map, F("item_tags/a.json",
                "{'id': 'axe', 'skill_tag': 'axe'}, {'id': 'one_hand', 'skill_tag': 'one_hand'}, 'melee_weapon', 'weapon'"));

            TagSet skillTags = map.ToSkillTags(tags.ToSet("axe", "one_hand", "melee_weapon", "weapon"));

            Assert.That(skillTags, Is.EqualTo(SkillTags.ToSet("axe", "one_hand")));
            Assert.That(map.ToSkillTags(TagSet.Empty).IsEmpty, Is.True);
        }

        [Test]
        public void TryGetSkillTag_OutOfRange_IsFalse()
        {
            Load(out ItemTagSkillTags map, F("item_tags/a.json", "'ring'"));

            Assert.That(map.TryGetSkillTag(-1, out _), Is.False);
            Assert.That(map.TryGetSkillTag(50, out _), Is.False);
        }

        [TestCase("1", "each tag must be a string, or an object with 'id' and 'skill_tag'")]
        [TestCase("'Ring'", "invalid tag id 'Ring'")]
        [TestCase("{'skill_tag': 'axe'}", "a tag object needs an 'id'")]
        [TestCase("{'id': 'axe'}", "tag 'axe': a tag object needs a 'skill_tag'")]
        [TestCase("{'id': 'axe', 'skill_tag': 'axe', 'note': 1}", "unknown property 'note'")]
        [TestCase("{'id': 'axe', 'skill_tag': 1}", "tag 'axe': 'skill_tag' must be a skill tag id")]
        [TestCase("{'id': 'axe', 'skill_tag': 'axes'}", "tag 'axe': unknown skill tag 'axes' in 'skill_tag'")]
        [TestCase("'ring', 'ring'", "duplicate tag 'ring'")]
        [TestCase("'ring', {'id': 'ring', 'skill_tag': 'axe'}", "duplicate tag 'ring'")]
        public void BadEntry_Fails(string entries, string expected)
        {
            var ex = LoadFails(F("item_tags/a.json", entries));

            Assert.That(ex.Message, Does.StartWith("Item tag data"));
            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("item_tags/a.json").And.Contain(expected));
        }

        [TestCase("[]", "root must be an object with a 'tags' array")]
        [TestCase("{'tags': [], 'extra': 1}", "unknown property 'extra'")]
        [TestCase("{'tags': {}}", "'tags' must be an array")]
        public void BadRoot_Fails(string json, string expected)
        {
            var ex = LoadFails(new DataFile("item_tags/a.json", J(json)));

            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain(expected));
        }

        [Test]
        public void DuplicateAcrossFiles_NamesTheFirst()
        {
            var ex = LoadFails(F("item_tags/b.json", "'ring'"), F("item_tags/a.json", "'ring'"));

            Assert.That(ex.Errors[0], Does.StartWith("item_tags/b.json").And.Contain("first defined in item_tags/a.json"));
        }

        [Test]
        public void ReportsEveryErrorFromEveryFile()
        {
            var ex = LoadFails(
                F("item_tags/a.json", "'Ring', {'id': 'axe', 'skill_tag': 'axes'}"),
                F("item_tags/b.json", "{'id': 'sword'}"));

            Assert.That(ex.Errors, Has.Count.EqualTo(3));
            Assert.That(ex.Errors[0], Does.StartWith("item_tags/a.json").And.Contain("invalid tag id 'Ring'"));
            Assert.That(ex.Errors[1], Does.StartWith("item_tags/a.json").And.Contain("unknown skill tag 'axes'"));
            Assert.That(ex.Errors[2], Does.StartWith("item_tags/b.json").And.Contain("needs a 'skill_tag'"));
        }

        [Test]
        public void NullArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => ItemTagLoader.Load(null!, SkillTags, out _));
            Assert.Throws<ArgumentNullException>(() => ItemTagLoader.Load(Array.Empty<DataFile>(), null!, out _));
        }

        // --- shipped data ---

        [Test]
        public void RepoData_WeaponTypeTags_AddSkillTags()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            foreach (string id in new[] { "axe", "sword", "mace", "bow", "wand", "staff", "one_hand", "two_hand" })
                Assert.That(data.ItemTagSkillTags.TryGetSkillTag(data.ItemTags.GetIndex(id), out _), Is.True, id);
            Assert.That(data.ItemTagSkillTags.TryGetSkillTag(data.ItemTags.GetIndex("melee_weapon"), out _), Is.False);
        }
    }
}
