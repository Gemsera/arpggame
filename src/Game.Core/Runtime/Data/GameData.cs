using System;
using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Combat;
using Game.Core.Crafting;
using Game.Core.Items;
using Game.Core.Loot;
using Game.Core.Monsters;
using Game.Core.Skills;
using Game.Core.Stats;

namespace Game.Core.Data
{
    /// <summary>All loaded game data registries. Grows as domains are added (items, skills, mods).</summary>
    public sealed class GameData
    {
        /// <summary>Source used for character base grants.</summary>
        public static readonly StatSource CharacterBaseSource = new StatSource(StatSourceKind.Base, 0);

        /// <summary>Source used for a character's class grants.</summary>
        public static readonly StatSource CharacterClassSource = new StatSource(StatSourceKind.Base, 1);

        public TagRegistry Tags { get; }
        public StatRegistry Stats { get; }

        /// <summary>Grants every character starts with: attributes, base pools, attribute bonuses.</summary>
        public IReadOnlyList<StatGrant> CharacterBase { get; }

        /// <summary>
        /// The radius of a character's body (world units) from the character base, what hits test against; 0 when data
        /// gives none, and then the combat rules' default applies.
        /// </summary>
        public double CharacterBodyRadius { get; }

        /// <summary>Character classes (ranger, warrior, witch) with the grants each adds on top of the base.</summary>
        public CharacterClassRegistry CharacterClasses { get; }

        /// <summary>Tags on item bases; decide which mods can spawn on a base.</summary>
        public TagRegistry ItemTags { get; }

        /// <summary>The skill tag each item tag adds when a skill uses an item with it (declared in data/item_tags).</summary>
        public ItemTagSkillTags ItemTagSkillTags { get; }

        /// <summary>Character inventory settings (grid size).</summary>
        public InventorySettings Inventory { get; }

        /// <summary>Item classes (ring, body_armour, gem_cluster...) with their default sizes. One per base.</summary>
        public ItemClassRegistry ItemClasses { get; }

        /// <summary>Item base types: class, item tags, drop level, implicits, size, requirements and base properties.</summary>
        public ItemBaseRegistry ItemBases { get; }

        /// <summary>
        /// Containers every character has (equipment, charms) with their slots, the item classes each
        /// slot accepts and which slots block others (a two-hander blocks the off hand).
        /// </summary>
        public ContainerRegistry Containers { get; }

        /// <summary>Skills (heavy_strike, fireball...) with their tags, delivery, weapon tags and level tables.</summary>
        public SkillRegistry Skills { get; }

        /// <summary>Monster level scaling: multiplier columns (life, damage...) by monster level.</summary>
        public MonsterLevelTable MonsterLevels { get; }

        /// <summary>Grants every monster gets, and grants by monster rarity.</summary>
        public MonsterBase MonsterBase { get; }

        /// <summary>Death effects: the material burst by gib set and the overlay by damage type. The client resolves deaths.</summary>
        public DeathEffectTable DeathEffects { get; }

        /// <summary>Monster types (zombie, cultist...) with their grants, attack base and skills.</summary>
        public MonsterRegistry Monsters { get; }

        /// <summary>Tags on mods; resonators target mods by these.</summary>
        public TagRegistry ModTags { get; }

        /// <summary>Mod categories and their per-item caps.</summary>
        public ModCategoryRegistry ModCategories { get; }

        /// <summary>All mods with their tiers, groups, sources and spawn weights.</summary>
        public ModRegistry Mods { get; }

        /// <summary>Loot drop numbers: items per kill, mod counts, mod caps, bonus caps.</summary>
        public DropRates DropRates { get; }

        /// <summary>Tuning numbers for action orbs (temper odds).</summary>
        public OrbSettings OrbSettings { get; }

        /// <summary>Hit resolution tuning: hit chance curve and limits, armour curve and cap, resistance floor.</summary>
        public CombatRules CombatRules { get; }

        internal GameData(TagRegistry tags, StatRegistry stats, IReadOnlyList<StatGrant> characterBase,
                          CharacterClassRegistry characterClasses,
                          TagRegistry itemTags, ItemTagSkillTags itemTagSkillTags, InventorySettings inventory, ItemClassRegistry itemClasses,
                          ItemBaseRegistry itemBases, ContainerRegistry containers, SkillRegistry skills,
                          MonsterLevelTable monsterLevels, MonsterBase monsterBase, DeathEffectTable deathEffects,
                          MonsterRegistry monsters,
                          TagRegistry modTags, ModCategoryRegistry modCategories, ModRegistry mods,
                          DropRates dropRates, OrbSettings orbSettings, CombatRules combatRules,
                          double characterBodyRadius = 0.0)
        {
            Tags = tags;
            Stats = stats;
            CharacterBase = characterBase;
            CharacterClasses = characterClasses;
            ItemTags = itemTags;
            ItemTagSkillTags = itemTagSkillTags;
            Inventory = inventory;
            ItemClasses = itemClasses;
            ItemBases = itemBases;
            Containers = containers;
            Skills = skills;
            MonsterLevels = monsterLevels;
            MonsterBase = monsterBase;
            DeathEffects = deathEffects;
            Monsters = monsters;
            ModTags = modTags;
            ModCategories = modCategories;
            Mods = mods;
            DropRates = dropRates;
            OrbSettings = orbSettings;
            CombatRules = combatRules;
            CharacterBodyRadius = characterBodyRadius;
        }

        /// <summary>Adds the character base grants to a collection under <see cref="CharacterBaseSource"/>.</summary>
        public void ApplyCharacterBase(StatCollection stats)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            if (!ReferenceEquals(stats.Registry, Stats))
                throw new ArgumentException("The collection must use this GameData's stat registry.", nameof(stats));

            foreach (StatGrant grant in CharacterBase)
                grant.ApplyTo(stats, CharacterBaseSource);
        }

        /// <summary>Adds one class's grants to a collection under <see cref="CharacterClassSource"/>.</summary>
        public void ApplyCharacterClass(StatCollection stats, int classIndex)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            if (!ReferenceEquals(stats.Registry, Stats))
                throw new ArgumentException("The collection must use this GameData's stat registry.", nameof(stats));
            if ((uint)classIndex >= (uint)CharacterClasses.Count)
                throw new ArgumentOutOfRangeException(nameof(classIndex), classIndex, "Not a character class index.");

            foreach (StatGrant grant in CharacterClasses[classIndex].Grants)
                grant.ApplyTo(stats, CharacterClassSource);
        }
    }

    /// <summary>
    /// Loads every data domain in dependency order: tags, stats (which resolve "requires"
    /// against the tags), the character base (grants checked against the stats), character
    /// classes (grants checked against the stats),
    /// item tags (each "skill_tag" checked against the tags), inventory settings, item classes (sizes checked against the inventory grid,
    /// property stats against the stats), item bases (checked against classes, item tags, stats
    /// and the inventory grid), containers (slots checked against item classes and item tags),
    /// skills (tags, weapon tags and level-table stats checked against tags, item tags and stats),
    /// the monster level table, the monster base (grants checked against the stats and level columns), death effects,
    /// monsters (grants, attack weapon tags, skills and gib sets checked against stats, level columns, item tags, skills
    /// and death effects),
    /// mod tags, mod categories, mods (checked against all of the above), drop rates, orb settings, then combat rules.
    /// The single entry point for the game, server, tools and tests.
    /// </summary>
    /// <remarks>
    /// If a domain fails, loading stops there and its <see cref="DataLoadException"/> is thrown
    /// with all of that domain's errors. Later domains depend on it, so their errors would be
    /// noise (every reference would read as unknown).
    /// </remarks>
    public static class GameDataLoader
    {
        public const string TagsFolder = "tags";
        public const string StatsFolder = "stats";
        public const string CharactersFolder = "characters";
        public const string CharacterClassesFolder = "character_classes";
        public const string ItemTagsFolder = "item_tags";
        public const string InventoryFolder = "inventory";
        public const string ItemClassesFolder = "item_classes";
        public const string ItemBasesFolder = "item_bases";
        public const string ContainersFolder = "containers";
        public const string SkillsFolder = "skills";
        public const string MonsterLevelsFolder = "monster_levels";
        public const string MonsterBaseFolder = "monster_base";
        public const string DeathEffectsFolder = "death_effects";
        public const string MonstersFolder = "monsters";
        public const string ModTagsFolder = "mod_tags";
        public const string ModCategoriesFolder = "mod_categories";
        public const string ModsFolder = "mods";
        public const string DropRatesFolder = "drop_rates";
        public const string CraftingFolder = "crafting";
        public const string CombatFolder = "combat";

        /// <summary>
        /// Loads using a function that returns the files in one domain folder
        /// (see the *Folder constants), with paths relative to the data root.
        /// </summary>
        public static GameData Load(Func<string, IReadOnlyList<DataFile>> readFolder)
        {
            if (readFolder == null)
                throw new ArgumentNullException(nameof(readFolder));

            TagRegistry tags = TagDataLoader.Load(Read(readFolder, TagsFolder));
            StatRegistry stats = StatDataLoader.Load(Read(readFolder, StatsFolder), tags);
            CharacterBaseData characterBase = CharacterBaseLoader.Load(Read(readFolder, CharactersFolder), stats);
            CharacterClassRegistry characterClasses = CharacterClassLoader.Load(Read(readFolder, CharacterClassesFolder), stats);
            TagRegistry itemTags = ItemTagLoader.Load(Read(readFolder, ItemTagsFolder), tags, out ItemTagSkillTags itemTagSkillTags);
            InventorySettings inventory = InventorySettingsLoader.Load(Read(readFolder, InventoryFolder));
            ItemClassRegistry itemClasses = ItemClassLoader.Load(Read(readFolder, ItemClassesFolder), inventory, stats);
            ItemBaseRegistry itemBases = ItemBaseLoader.Load(Read(readFolder, ItemBasesFolder), itemClasses, itemTags, stats,
                                                             inventory);
            CheckInventoryForItems(inventory, itemBases);
            ContainerRegistry containers = ContainerLoader.Load(Read(readFolder, ContainersFolder), itemClasses, itemTags);
            SkillRegistry skills = SkillLoader.Load(Read(readFolder, SkillsFolder), stats, tags, itemTags);
            MonsterLevelTable monsterLevels = MonsterLevelTableLoader.Load(Read(readFolder, MonsterLevelsFolder));
            MonsterBase monsterBase = MonsterBaseLoader.Load(Read(readFolder, MonsterBaseFolder), stats, monsterLevels);
            DeathEffectTable deathEffects = DeathEffectsLoader.Load(Read(readFolder, DeathEffectsFolder));
            MonsterRegistry monsters = MonsterLoader.Load(Read(readFolder, MonstersFolder), stats, skills, itemTags, monsterLevels,
                                                          deathEffects);
            TagRegistry modTags = TagDataLoader.Load(Read(readFolder, ModTagsFolder), "Mod tag");
            ModCategoryRegistry modCategories = ModCategoryLoader.Load(Read(readFolder, ModCategoriesFolder));
            ModRegistry mods = ModLoader.Load(Read(readFolder, ModsFolder), modTags, modCategories, itemTags, stats);
            DropRates dropRates = DropRatesLoader.Load(Read(readFolder, DropRatesFolder));
            OrbSettings orbSettings = OrbSettingsLoader.Load(Read(readFolder, CraftingFolder));
            CombatRules combatRules = CombatRulesLoader.Load(Read(readFolder, CombatFolder));
            return new GameData(tags, stats, characterBase.Grants, characterClasses, itemTags, itemTagSkillTags, inventory, itemClasses, itemBases, containers, skills,
                                monsterLevels, monsterBase, deathEffects, monsters, modTags, modCategories, mods, dropRates, orbSettings, combatRules,
                                characterBase.BodyRadius);
        }

        /// <summary>
        /// Item sizes are only checked, and backpacks only sized, against the inventory grid; a data set with item bases
        /// but no inventory file would give every character a 0 × 0 backpack. That is an error. Without item bases (test
        /// fixtures and tools that load none) no inventory file is fine.
        /// </summary>
        internal static void CheckInventoryForItems(InventorySettings inventory, ItemBaseRegistry itemBases)
        {
            if (inventory.IsEmpty && itemBases.Count > 0)
                throw new DataLoadException("Inventory", new[]
                {
                    $"{InventoryFolder}: no inventory settings file, but {itemBases.Count} item base(s) were loaded. " +
                    "Items need the grid size, e.g. { \"grid\": [12, 5] }.",
                });
        }

        /// <summary>Loads from a data folder on disk (tests, tools, server, desktop builds).</summary>
        public static GameData LoadFromDisk(string dataRoot)
        {
            if (dataRoot == null)
                throw new ArgumentNullException(nameof(dataRoot));
            return Load(folder => DataFiles.ReadFolder(dataRoot, folder));
        }

        private static IReadOnlyList<DataFile> Read(Func<string, IReadOnlyList<DataFile>> readFolder, string folder)
        {
            return readFolder(folder)
                ?? throw new InvalidOperationException($"readFolder returned null for '{folder}'.");
        }
    }
}