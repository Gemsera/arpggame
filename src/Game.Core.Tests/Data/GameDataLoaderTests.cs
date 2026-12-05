using System;
using System.Collections.Generic;
using System.IO;
using Game.Core.Crafting;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Loot;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Data
{
    public class GameDataLoaderTests
    {
        private const float Tol = 1e-4f;

        private static string J(string s) => s.Replace('\'', '"');

        private const string Tags = "{'tags': ['projectile', 'spell']}";

        private const string Stats =
            "{'stats': [" +
            "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
            "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}," +
            "{'id': 'damage', 'kind': 'flat', 'stage': 'offence'}," +
            "{'id': 'projectile_damage_inc', 'kind': 'increased', 'stage': 'offence', 'target': 'damage', 'requires': ['projectile']}" +
            "]}";

        private const string ClassesJson =
            "{'classes': [{'id': 'warrior', 'grants': [{'stat': 'strength', 'value': 10}]}, {'id': 'witch'}]}";
        private const string ItemTags = "{'tags': ['ring', 'jewellery']}";
        private const string InventoryJson = "{'grid': [12, 5]}";
        private const string ItemClasses = "{'classes': [{'id': 'ring', 'size': [1, 1]}, {'id': 'amulet', 'size': [1, 1]}]}";
        private const string ContainersJson =
            "{'containers': [{'id': 'equipment', 'stats': 'character', 'slots': [" +
            "{'id': 'amulet', 'accepts': ['amulet']}, {'id': 'ring_1', 'accepts': ['ring']}]}]}";
        private static readonly string SkillsJson =
            TestSkills.File(TestSkills.Spell("zap"));
        private const string MonsterLevelsJson = "{'columns': ['life', 'damage'], 'levels': [{'level': 1, 'life': 1, 'damage': 1}]}";
        private const string MonsterBaseJson = "{'grants': [], 'rarities': {'normal': [], 'magic': [], 'rare': [], 'unique': [{'stat': 'life', 'value': 5}]}}";
        private const string MonstersJson = "{'monsters': [{'id': 'imp', 'stats': [{'stat': 'life', 'value': 10, 'scale': 'life'}], 'skills': [{'skill': 'zap', 'level': 1}]}]}";
        private const string DeathEffectsJson =
            "{'gib_sets': ['flesh'], 'default_gib_set': 'flesh', 'bursts': [{'effect': 'burst_generic'}], 'overlays': [{'effect': 'none'}]}";
        private const string ModTags = "{'tags': ['life', 'defence']}";
        private const string ModCategories = "{'categories': {'life': 2}}";
        private const string Mods =
            "{'mods': [{'id': 'flat_life', 'tags': ['life'], 'categories': ['life'], 'sources': ['forge', 'drop']," +
            " 'spawn': [{'tag': 'ring', 'weight': 1000}]," +
            " 'tiers': [{'level': 1, 'grants': [{'stat': 'life', 'roll': [10, 19]}]}]}]}";

        private const string DropRatesJson =
            "{'monster_rarities': {" +
            "'normal': {'items': 0.2, 'mod_counts': [1]}, 'magic': {'items': 0.5, 'mod_counts': [1]}," +
            "'rare': {'items': 1, 'mod_counts': [1]}, 'unique': {'items': 5, 'mod_counts': [1]}}," +
            " 'mod_caps': [1], 'max_quantity_bonus': 100, 'max_rarity_bonus': 100}";

        private const string OrbsJson = "{'temper': {'success': 50, 'fail': 35, 'drop': 15}}";

        private const string CombatJson =
            "{'hit_chance': {'min': 5, 'max': 100, 'accuracy_factor': 1.25, 'evasion_factor': 0.2, 'evasion_exponent': 0.9}," +
            " 'armour': {'damage_factor': 5, 'max_reduction': 90}, 'resistance': {'floor': -200}," +
            " 'monster_ai': {'deaggro_multiplier': 2, 'approach_fraction': 0.9}, 'skill_use': {'release_fraction': 0.5}," +
            " 'bodies': {'default_radius': 0.5}, 'player': {'respawn_seconds': 3}," +
            " 'loot': {'drop_spacing': 0.8, 'pickup_range': 2.5}}";

        private const string ItemBases =
            "{'bases': [{'id': 'coral_ring', 'class': 'ring', 'tags': ['ring', 'jewellery'], 'drop_level': 1, " +
            "'implicits': [{'stat': 'life', 'value': 20}]}]}";

        private const string Base =
            "{'grants': [" +
            "{'stat': 'strength', 'value': 20}," +
            "{'stat': 'life', 'value': 50}," +
            "{'stat': 'life', 'value': 1, 'per': {'stat': 'strength', 'amount': 2}}" +
            "]}";

        /// <summary>A fake data folder: folder name → files. Records which folders were read.</summary>
        private sealed class FakeFolders
        {
            private readonly Dictionary<string, List<DataFile>> _folders = new Dictionary<string, List<DataFile>>();
            public readonly List<string> Reads = new List<string>();

            public FakeFolders With(string folder, string file, string json)
            {
                if (!_folders.TryGetValue(folder, out List<DataFile> files))
                    _folders[folder] = files = new List<DataFile>();
                files.Add(new DataFile($"{folder}/{file}", J(json)));
                return this;
            }

            public FakeFolders Without(string folder)
            {
                _folders.Remove(folder);
                return this;
            }

            public IReadOnlyList<DataFile> Read(string folder)
            {
                Reads.Add(folder);
                return _folders.TryGetValue(folder, out List<DataFile> files) ? files : new List<DataFile>();
            }
        }

        private static FakeFolders Valid()
            => new FakeFolders()
                .With("tags", "core.json", Tags)
                .With("stats", "core.json", Stats)
                .With("characters", "base.json", Base)
                .With("character_classes", "core.json", ClassesJson)
                .With("item_tags", "core.json", ItemTags)
                .With("inventory", "core.json", InventoryJson)
                .With("item_classes", "core.json", ItemClasses)
                .With("item_bases", "rings.json", ItemBases)
                .With("containers", "core.json", ContainersJson)
                .With("skills", "core.json", SkillsJson)
                .With("mod_tags", "core.json", ModTags)
                .With("mod_categories", "core.json", ModCategories)
                .With("mods", "core.json", Mods)
                .With("drop_rates", "drops.json", DropRatesJson)
                .With("crafting", "orbs.json", OrbsJson)
                .With("combat", "core.json", CombatJson);

        [Test]
        public void LoadsDomainsInOrder_AndResolvesRequires()
        {
            FakeFolders fake = Valid();

            GameData data = GameDataLoader.Load(fake.Read);

            Assert.That(fake.Reads, Is.EqualTo(new[]
            {
                "tags", "stats", "characters", "character_classes", "item_tags", "inventory", "item_classes", "item_bases", "containers", "skills",
                "monster_levels", "monster_base", "death_effects", "monsters", "mod_tags", "mod_categories", "mods", "drop_rates", "crafting", "combat",
            }));
            Assert.That(data.Tags.Count, Is.EqualTo(2));
            Assert.That(data.ItemTags.All, Is.EqualTo(new[] { "jewellery", "ring" }));
            Assert.That(data.ItemTagSkillTags.TryGetSkillTag(data.ItemTags.GetIndex("ring"), out _), Is.False);
            Assert.That(data.Inventory.GridWidth, Is.EqualTo(12));
            Assert.That(data.Inventory.GridHeight, Is.EqualTo(5));
            Assert.That(data.ItemClasses.Count, Is.EqualTo(2));
            Assert.That(data.ItemClasses[0].Id, Is.EqualTo("amulet"));
            Assert.That(data.ItemClasses[1].Id, Is.EqualTo("ring"));
            Assert.That(data.ItemClasses[1].DefaultSize, Is.EqualTo(new ItemSize(1, 1)));
            ItemBaseDefinition ring = data.ItemBases[data.ItemBases.GetIndex("coral_ring")];
            Assert.That(ring.ClassIndex, Is.EqualTo(data.ItemClasses.GetIndex("ring")));
            Assert.That(ring.Tags, Is.EqualTo(data.ItemTags.ToSet("ring", "jewellery")));
            Assert.That(ring.Implicits[0].StatIndex, Is.EqualTo(data.Stats.GetIndex("life")));
            Assert.That(data.Skills.Count, Is.EqualTo(1));
            Assert.That(data.Skills[0].Tags, Is.EqualTo(data.Tags.ToSet("spell", "projectile")));
            SlotRef ring1 = data.Containers.FindSlot("equipment", "ring_1");
            Assert.That(data.Containers[ring1].Accepts(ring.ClassIndex), Is.True);
            Assert.That(data.Containers.Describe(ring1), Is.EqualTo("equipment/ring_1"));
            Assert.That(data.ModTags.All, Is.EqualTo(new[] { "defence", "life" }));
            Assert.That(data.ModCategories.Cap(data.ModCategories.GetIndex("life")), Is.EqualTo(2));
            ModDefinition mod = data.Mods[data.Mods.GetIndex("flat_life")];
            Assert.That(mod.SpawnWeightFor(ring.Tags), Is.EqualTo(1000));
            Assert.That(mod.Tiers[0].Rolls[0].StatIndex, Is.EqualTo(data.Stats.GetIndex("life")));
            Assert.That(data.DropRates.For(MonsterRarity.Unique).Items, Is.EqualTo(5f));
            Assert.That(data.OrbSettings.Temper.Success, Is.EqualTo(50));
            Assert.That(data.CombatRules.ResistanceFloor, Is.EqualTo(-200.0));
            StatDefinition def = data.Stats[data.Stats.GetIndex("projectile_damage_inc")];
            Assert.That(def.Requires, Is.EqualTo(data.Tags.ToSet("projectile")));
            Assert.That(data.CharacterBase, Has.Count.EqualTo(3));
            Assert.That(data.CharacterClasses.Count, Is.EqualTo(2));
            Assert.That(data.CharacterClasses[data.CharacterClasses.GetIndex("warrior")].Grants, Has.Count.EqualTo(1));
        }

        [Test]
        public void CharacterBase_AppliesAndCompiles()
        {
            // life: 50 + floor(20 / 2) × 1 = 60
            GameData data = GameDataLoader.Load(Valid().Read);
            var stats = new StatCollection(data.Stats);

            data.ApplyCharacterBase(stats);
            CompiledStats c = new StatCompiler(data.Stats).Compile(stats);

            Assert.That(c.Get("life"), Is.EqualTo(60f).Within(Tol));
            Assert.That(stats.EntriesFor(data.Stats.GetIndex("life"))[0].Source, Is.EqualTo(GameData.CharacterBaseSource));
        }

        [Test]
        public void CharacterBase_RemovableBySource()
        {
            GameData data = GameDataLoader.Load(Valid().Read);
            var stats = new StatCollection(data.Stats);
            data.ApplyCharacterBase(stats);

            Assert.That(stats.RemoveSource(GameData.CharacterBaseSource), Is.EqualTo(3));
        }

        [Test]
        public void CharacterFiles_AreMergedInPathOrder()
        {
            FakeFolders fake = new FakeFolders()
                .With("tags", "core.json", Tags)
                .With("stats", "core.json", Stats)
                .With("characters", "b.json", "{'grants': [{'stat': 'life', 'value': 2}]}")
                .With("characters", "a.json", "{'grants': [{'stat': 'life', 'value': 1}]}");

            GameData data = GameDataLoader.Load(fake.Read);

            Assert.That(data.CharacterBase[0].Value, Is.EqualTo(1f));
            Assert.That(data.CharacterBase[1].Value, Is.EqualTo(2f));
        }

        [Test]
        public void TagErrors_StopBeforeStats()
        {
            FakeFolders fake = Valid().With("tags", "bad.json", "{'tags': ['Bad']}");

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Tag data"));
            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(fake.Reads, Is.EqualTo(new[] { "tags" }));
        }

        [Test]
        public void StatErrors_StopBeforeCharacters()
        {
            FakeFolders fake = Valid()
                .With("stats", "bad.json", "{'stats': [{'id': 'fork', 'kind': 'flag', 'stage': 'offence', 'requires': ['proj']}]}");

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Stat data"));
            Assert.That(ex.Errors[0], Does.StartWith("stats/bad.json").And.Contain("unknown tag 'proj'"));
            Assert.That(fake.Reads, Is.EqualTo(new[] { "tags", "stats" }));
        }

        [Test]
        public void CharacterErrors_AreReportedFromEveryFile()
        {
            FakeFolders fake = Valid()
                .With("characters", "x.json", "{'grants': [{'stat': 'mana', 'value': 1}]}")
                .With("characters", "y.json", "{'grants': [{'stat': 'life'}]}");

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Character data"));
            Assert.That(ex.Errors, Has.Count.EqualTo(2));
            Assert.That(ex.Errors[0], Does.StartWith("characters/x.json").And.Contain("unknown stat 'mana'"));
            Assert.That(ex.Errors[1], Does.StartWith("characters/y.json").And.Contain("missing 'value'"));
        }

        [Test]
        public void CharacterClassErrors_StopBeforeItemTags()
        {
            FakeFolders fake = Valid()
                .With("character_classes", "bad.json", "{'classes': [{'id': 'ranger', 'grants': [{'stat': 'mana', 'value': 1}]}]}");

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Character class data"));
            Assert.That(ex.Errors[0], Does.StartWith("character_classes/bad.json").And.Contain("unknown stat 'mana'"));
            Assert.That(fake.Reads, Is.EqualTo(new[] { "tags", "stats", "characters", "character_classes" }));
        }

        [Test]
        public void CharacterClass_AppliesOnTopOfTheBase_AndIsRemovableBySource()
        {
            // strength: 20 base + 10 warrior; life: 50 + floor(30 / 2) = 65
            GameData data = GameDataLoader.Load(Valid().Read);
            var stats = new StatCollection(data.Stats);
            data.ApplyCharacterBase(stats);
            data.ApplyCharacterClass(stats, data.CharacterClasses.GetIndex("warrior"));

            var compiler = new StatCompiler(data.Stats);
            Assert.That(compiler.Compile(stats).Get("strength"), Is.EqualTo(30f));
            Assert.That(compiler.Compile(stats).Get("life"), Is.EqualTo(65f));

            Assert.That(stats.RemoveSource(GameData.CharacterClassSource), Is.EqualTo(1));
            Assert.That(compiler.Compile(stats).Get("strength"), Is.EqualTo(20f));
        }

        [Test]
        public void ApplyCharacterClass_BadArguments_Throw()
        {
            GameData data = GameDataLoader.Load(Valid().Read);
            var stats = new StatCollection(data.Stats);
            StatRegistry other = StatDataLoader.Load(new[]
                { new DataFile("stats/x.json", J("{'stats': [{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}]}")) });

            Assert.Throws<ArgumentNullException>(() => data.ApplyCharacterClass(null, 0));
            Assert.Throws<ArgumentException>(() => data.ApplyCharacterClass(new StatCollection(other), 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => data.ApplyCharacterClass(stats, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => data.ApplyCharacterClass(stats, 2));
        }

        [Test]
        public void ItemTagErrors_AreNamedAsItemTags()
        {
            FakeFolders fake = Valid().With("item_tags", "bad.json", "{'tags': ['Ring']}");

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Item tag data"));
            Assert.That(ex.Errors[0], Does.StartWith("item_tags/bad.json").And.Contain("invalid tag id 'Ring'"));
        }

        [Test]
        public void ItemTagSkillTags_AreCheckedAgainstTheSkillTags()
        {
            FakeFolders fake = Valid().With("item_tags", "weapons.json", "{'tags': [{'id': 'wand', 'skill_tag': 'spell'}, {'id': 'axe', 'skill_tag': 'axe'}]}");

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Item tag data"));
            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.StartWith("item_tags/weapons.json").And.Contain("unknown skill tag 'axe'"));
        }

        [Test]
        public void ItemTags_AreSeparateFromSkillTags()
        {
            // 'ring' is only an item tag; skill tags don't know it.
            GameData data = GameDataLoader.Load(Valid().Read);

            Assert.That(data.ItemTags.TryGetIndex("ring", out _), Is.True);
            Assert.That(data.Tags.TryGetIndex("ring", out _), Is.False);
        }

        [Test]
        public void ItemClassErrors_AreReported()
        {
            FakeFolders fake = Valid().With("item_classes", "bad.json", "{'classes': [{'id': 'ring', 'size': [1, 1]}]}");

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Item class data"));
            Assert.That(ex.Errors[0], Does.Contain("duplicate item class 'ring'"));
        }

        [Test]
        public void ContainerErrors_StopBeforeModTags()
        {
            FakeFolders fake = Valid()
                .With("containers", "bad.json", "{'containers': [{'id': 'charms', 'stats': 'none', 'slots': [{'id': 'charm_1', 'accepts': ['charm']}]}]}");

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Container data"));
            Assert.That(ex.Errors[0], Does.StartWith("containers/bad.json").And.Contain("unknown item class 'charm'"));
            Assert.That(fake.Reads[fake.Reads.Count - 1], Is.EqualTo("containers"));
        }

        [Test]
        public void SkillErrors_StopBeforeModTags()
        {
            FakeFolders fake = Valid()
                .With("skills", "bad.json", TestSkills.File(TestSkills.Spell("bolt", tags: "'projectile'")));

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Skill data"));
            Assert.That(ex.Errors[0], Does.StartWith("skills/bad.json").And.Contain("exactly one of 'attack' and 'spell'"));
            Assert.That(fake.Reads[fake.Reads.Count - 1], Is.EqualTo("skills"));
        }

        [Test]
        public void MonsterErrors_StopBeforeModTags()
        {
            FakeFolders fake = Valid()
                .With("monster_levels", "core.json", MonsterLevelsJson)
                .With("monsters", "bad.json", "{'monsters': [{'id': 'imp', 'skills': [{'skill': 'nope', 'level': 1}]}]}");

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Monster data"));
            Assert.That(ex.Errors[0], Does.StartWith("monsters/bad.json").And.Contain("unknown skill 'nope'"));
            Assert.That(fake.Reads[fake.Reads.Count - 1], Is.EqualTo("monsters"));
        }

        [Test]
        public void Monsters_LoadWithTheirLevelTableAndBase()
        {
            FakeFolders fake = Valid()
                .With("monster_levels", "core.json", MonsterLevelsJson)
                .With("monster_base", "base.json", MonsterBaseJson)
                .With("monsters", "core.json", MonstersJson);

            GameData data = GameDataLoader.Load(fake.Read);

            Assert.That(data.MonsterLevels.MaxLevel, Is.EqualTo(1));
            Assert.That(data.MonsterBase.RarityGrants(MonsterRarity.Unique), Has.Count.EqualTo(1));
            Assert.That(data.Monsters.Count, Is.EqualTo(1));
            Assert.That(data.Monsters[0].Skills[0].Skill, Is.SameAs(data.Skills[0]));
        }

        [Test]
        public void NoMonsterFiles_GiveEmptyMonsterData()
        {
            GameData data = GameDataLoader.Load(Valid().Read);

            Assert.That(data.MonsterLevels.IsEmpty, Is.True);
            Assert.That(data.MonsterBase.Grants, Is.Empty);
            Assert.That(data.Monsters.Count, Is.EqualTo(0));
        }

        [Test]
        public void NoContainerFiles_GiveAnEmptyRegistry()
        {
            var fake = new FakeFolders()
                .With("tags", "core.json", Tags)
                .With("stats", "core.json", Stats);

            Assert.That(GameDataLoader.Load(fake.Read).Containers.Count, Is.EqualTo(0));
        }

        [Test]
        public void InventoryErrors_AreReported()
        {
            FakeFolders fake = Valid().With("inventory", "extra.json", InventoryJson);

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Inventory data"));
            Assert.That(ex.Errors[0], Does.Contain("Expected one inventory file"));
        }

        [Test]
        public void ItemClassSizes_AreCheckedAgainstTheInventory()
        {
            FakeFolders fake = Valid().With("item_classes", "big.json", "{'classes': [{'id': 'banner', 'size': [2, 6]}]}");

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Item class data"));
            Assert.That(ex.Errors[0], Does.Contain("size 2x6 doesn't fit the 12x5 inventory"));
        }

        [Test]
        public void ItemBaseErrors_AreReported()
        {
            FakeFolders fake = Valid().With("item_bases", "bad.json", "{'bases': [{'id': 'r', 'class': 'amulet', 'drop_level': 1, 'tags': ['amulet']}]}");

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Item base data"));
            Assert.That(ex.Errors[0], Does.StartWith("item_bases/bad.json").And.Contain("unknown item tag 'amulet'"));
        }

        [Test]
        public void ModTagErrors_AreNamedAsModTags()
        {
            FakeFolders fake = Valid().With("mod_tags", "bad.json", "{'tags': ['Life']}");

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Mod tag data"));
        }

        [Test]
        public void ModCategoryErrors_AreReported()
        {
            FakeFolders fake = Valid().With("mod_categories", "bad.json", "{'categories': {'speed': 0}}");

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Mod category data"));
            Assert.That(ex.Errors[0], Does.StartWith("mod_categories/bad.json"));
        }

        [Test]
        public void ModErrors_AreReported()
        {
            FakeFolders fake = Valid().With("mods", "bad.json",
                "{'mods': [{'id': 'm', 'sources': ['forge'], 'tiers': [{'level': 1, 'grants': [{'stat': 'mana', 'roll': [1, 2]}]}]}]}");

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Mod data"));
            Assert.That(ex.Errors[0], Does.StartWith("mods/bad.json").And.Contain("unknown stat 'mana'"));
        }

        [Test]
        public void DropRateErrors_AreReported()
        {
            FakeFolders fake = Valid().With("drop_rates", "extra.json", DropRatesJson);

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Drop rate data"));
            Assert.That(ex.Errors[0], Does.Contain("Expected one drop-rate file"));
        }

        [Test]
        public void OrbSettingsErrors_AreReported()
        {
            FakeFolders fake = Valid().With("crafting", "extra.json", OrbsJson);

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Orb settings data"));
        }

        [Test]
        public void CombatRulesErrors_AreReported()
        {
            FakeFolders fake = Valid().With("combat", "extra.json", CombatJson);

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex.Message, Does.StartWith("Combat rules data"));
            Assert.That(fake.Reads[fake.Reads.Count - 1], Is.EqualTo("combat"));
        }

        [Test]
        public void ItemBasesWithoutInventorySettings_IsAnError()
        {
            FakeFolders fake = Valid().Without("inventory");

            var ex = Assert.Throws<DataLoadException>(() => GameDataLoader.Load(fake.Read));

            Assert.That(ex!.Message, Does.StartWith("Inventory data"));
            Assert.That(ex.Errors, Has.Count.EqualTo(1));
            Assert.That(ex.Errors[0], Does.Contain("no inventory settings file").And.Contain("item base"));
        }

        [Test]
        public void NoItemBasesAndNoInventorySettings_IsFine()
        {
            FakeFolders fake = new FakeFolders().With("tags", "core.json", Tags).With("stats", "core.json", Stats);

            GameData data = GameDataLoader.Load(fake.Read);

            Assert.That(data.ItemBases.Count, Is.EqualTo(0));
            Assert.That(data.Inventory.IsEmpty, Is.True);
        }

        [Test]
        public void ItemBasesWithInventorySettings_Load()
        {
            GameData data = GameDataLoader.Load(Valid().Read);

            Assert.That(data.ItemBases.Count, Is.GreaterThan(0));
            Assert.That(data.Inventory.IsEmpty, Is.False);
        }

        [Test]
        public void EmptyFolders_GiveEmptyData()
        {
            GameData data = GameDataLoader.Load(new FakeFolders().Read);

            Assert.That(data.Tags.Count, Is.EqualTo(0));
            Assert.That(data.Stats.Count, Is.EqualTo(0));
            Assert.That(data.CharacterBase, Is.Empty);
            Assert.That(data.ItemTags.Count, Is.EqualTo(0));
            Assert.That(data.Inventory.IsEmpty, Is.True);
            Assert.That(data.ItemClasses.Count, Is.EqualTo(0));
            Assert.That(data.ItemBases.Count, Is.EqualTo(0));
            Assert.That(data.ModTags.Count, Is.EqualTo(0));
            Assert.That(data.ModCategories.Count, Is.EqualTo(0));
            Assert.That(data.Mods.Count, Is.EqualTo(0));
            Assert.That(data.MonsterLevels.IsEmpty, Is.True);
            Assert.That(data.MonsterBase.Grants, Is.Empty);
            Assert.That(data.DeathEffects.IsEmpty, Is.True);
            Assert.That(data.Monsters.Count, Is.EqualTo(0));
            Assert.That(data.DropRates.IsEmpty, Is.True);
            Assert.That(data.OrbSettings.IsEmpty, Is.True);
            Assert.That(data.CombatRules.IsEmpty, Is.True);
        }

        [Test]
        public void ApplyCharacterBase_ChecksCollection()
        {
            GameData data = GameDataLoader.Load(Valid().Read);
            GameData other = GameDataLoader.Load(Valid().Read);

            Assert.Throws<ArgumentNullException>(() => data.ApplyCharacterBase(null));
            Assert.Throws<ArgumentException>(() => data.ApplyCharacterBase(new StatCollection(other.Stats)));
        }

        [Test]
        public void NullReadFolder_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => GameDataLoader.Load(null));
            Assert.Throws<ArgumentNullException>(() => GameDataLoader.LoadFromDisk(null));
        }

        [Test]
        public void ReadFolderReturningNull_Throws()
        {
            var ex = Assert.Throws<InvalidOperationException>(() => GameDataLoader.Load(_ => null));
            Assert.That(ex.Message, Does.Contain("'tags'"));
        }

        [Test]
        public void LoadFromDisk_ReadsDomainFolders()
        {
            string root = Path.Combine(Path.GetTempPath(), "game-core-tests-" + Guid.NewGuid().ToString("N"));
            try
            {
                Write(root, "tags/core.json", Tags);
                Write(root, "stats/core.json", Stats);
                Write(root, "characters/base.json", Base);
                Write(root, "character_classes/core.json", ClassesJson);
                Write(root, "item_tags/core.json", ItemTags);
                Write(root, "inventory/core.json", InventoryJson);
                Write(root, "item_classes/core.json", ItemClasses);
                Write(root, "item_bases/rings.json", ItemBases);
                Write(root, "containers/core.json", ContainersJson);
                Write(root, "skills/core.json", SkillsJson);
                Write(root, "monster_levels/core.json", MonsterLevelsJson);
                Write(root, "monster_base/base.json", MonsterBaseJson);
                Write(root, "death_effects/core.json", DeathEffectsJson);
                Write(root, "monsters/core.json", MonstersJson);
                Write(root, "mod_tags/core.json", ModTags);
                Write(root, "mod_categories/core.json", ModCategories);
                Write(root, "mods/core.json", Mods);
                Write(root, "drop_rates/drops.json", DropRatesJson);
                Write(root, "crafting/orbs.json", OrbsJson);
                Write(root, "combat/core.json", CombatJson);

                GameData data = GameDataLoader.LoadFromDisk(root);

                Assert.That(data.Stats.Count, Is.EqualTo(4));
                Assert.That(data.CharacterBase, Has.Count.EqualTo(3));
                Assert.That(data.Containers.Count, Is.EqualTo(1));
                Assert.That(data.Skills.Count, Is.EqualTo(1));
                Assert.That(data.Monsters.Count, Is.EqualTo(1));
                Assert.That(data.Monsters[0].GibSet, Is.EqualTo(data.DeathEffects.DefaultGibSet));
                Assert.That(data.CombatRules.IsEmpty, Is.False);
                Assert.That(data.CharacterClasses.Count, Is.EqualTo(2));
            }
            finally
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
        }

        private static void Write(string root, string relative, string json)
        {
            string path = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, J(json));
        }

        [Test]
        public void RepoData_Loads()
        {
            // Validates the real data folder, so broken data fails the test run.
            // Checks shape only, not tuning numbers, so changing values doesn't break it.
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            Assert.That(data.Tags.Count, Is.GreaterThan(0));
            Assert.That(data.Stats.Count, Is.GreaterThan(0));
            Assert.That(data.CharacterBase, Is.Not.Empty);
            Assert.That(data.CharacterClasses.Count, Is.GreaterThan(0));
            Assert.That(data.ItemTags.Count, Is.GreaterThan(0));
            Assert.That(data.Inventory.IsEmpty, Is.False);
            Assert.That(data.ItemClasses.Count, Is.GreaterThan(0));
            Assert.That(data.ItemBases.Count, Is.GreaterThan(0));
            Assert.That(data.Containers.Count, Is.GreaterThan(0));
            Assert.That(data.Skills.Count, Is.GreaterThan(0));
            Assert.That(data.MonsterLevels.IsEmpty, Is.False);
            Assert.That(data.Monsters.Count, Is.GreaterThan(0));
            Assert.That(data.DeathEffects.IsEmpty, Is.False);
            Assert.That(data.ModTags.Count, Is.GreaterThan(0));
            Assert.That(data.ModCategories.Count, Is.GreaterThan(0));
            Assert.That(data.Mods.Count, Is.GreaterThan(0));
            Assert.That(data.DropRates.IsEmpty, Is.False);
            Assert.That(data.OrbSettings.IsEmpty, Is.False);
            Assert.That(data.CombatRules.IsEmpty, Is.False);

            var stats = new StatCollection(data.Stats);
            data.ApplyCharacterBase(stats);
            CompiledStats c = new StatCompiler(data.Stats).Compile(stats);
            Assert.That(c.Get("maximum_life"), Is.GreaterThan(0f));
            Assert.That(c.Get("critical_multiplier"), Is.GreaterThan(0f));
        }
    }
}