using System;
using System.Collections.Generic;
using Game.Core.Items;
using Game.Core.Stats;

namespace Game.Core.Data
{
    /// <summary>All loaded game data registries. Grows as domains are added (items, skills, mods).</summary>
    public sealed class GameData
    {
        /// <summary>Source used for character base grants.</summary>
        public static readonly StatSource CharacterBaseSource = new StatSource(StatSourceKind.Base, 0);

        public TagRegistry Tags { get; }
        public StatRegistry Stats { get; }

        /// <summary>Grants every character starts with: attributes, base pools, attribute bonuses.</summary>
        public IReadOnlyList<StatGrant> CharacterBase { get; }

        /// <summary>Tags on item bases; decide which mods can spawn on a base.</summary>
        public TagRegistry ItemTags { get; }

        /// <summary>Item classes (ring, body_armour, gem_cluster...). One per base.</summary>
        public IdRegistry ItemClasses { get; }

        /// <summary>Item base types: class, item tags, drop level and fixed implicits.</summary>
        public ItemBaseRegistry ItemBases { get; }

        internal GameData(TagRegistry tags, StatRegistry stats, IReadOnlyList<StatGrant> characterBase,
                          TagRegistry itemTags, IdRegistry itemClasses, ItemBaseRegistry itemBases)
        {
            Tags = tags;
            Stats = stats;
            CharacterBase = characterBase;
            ItemTags = itemTags;
            ItemClasses = itemClasses;
            ItemBases = itemBases;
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
    }

    /// <summary>
    /// Loads every data domain in dependency order: tags, stats (which resolve "requires"
    /// against the tags), the character base (grants checked against the stats),
    /// item tags, item classes, then item bases (checked against classes, item tags and stats).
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
        public const string ItemTagsFolder = "item_tags";
        public const string ItemClassesFolder = "item_classes";
        public const string ItemBasesFolder = "item_bases";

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
            List<StatGrant> characterBase = LoadGrants(Read(readFolder, CharactersFolder), stats, "Character");
            TagRegistry itemTags = TagDataLoader.Load(Read(readFolder, ItemTagsFolder), "Item tag");
            var itemClasses = new IdRegistry("item class",
                IdListLoader.Load(Read(readFolder, ItemClassesFolder), "classes", "item class", "Item class"));
            ItemBaseRegistry itemBases = ItemBaseLoader.Load(Read(readFolder, ItemBasesFolder), itemClasses, itemTags, stats);
            return new GameData(tags, stats, characterBase, itemTags, itemClasses, itemBases);
        }

        /// <summary>Loads from a data folder on disk (tests, tools, server, desktop builds).</summary>
        public static GameData LoadFromDisk(string dataRoot)
        {
            if (dataRoot == null)
                throw new ArgumentNullException(nameof(dataRoot));
            return Load(folder => DataFiles.ReadFolder(dataRoot, folder));
        }

        /// <summary>Reads every grants file in a folder, in path order; throws with all errors.</summary>
        private static List<StatGrant> LoadGrants(IReadOnlyList<DataFile> files, StatRegistry stats, string domain)
        {
            var sorted = new List<DataFile>(files);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));

            var errors = new List<string>();
            var grants = new List<StatGrant>();
            foreach (DataFile file in sorted)
                grants.AddRange(StatGrantReader.ReadFile(file.Text, file.Path, stats, errors));

            if (errors.Count > 0)
                throw new DataLoadException(domain, errors);
            return grants;
        }

        private static IReadOnlyList<DataFile> Read(Func<string, IReadOnlyList<DataFile>> readFolder, string folder)
        {
            return readFolder(folder)
                ?? throw new InvalidOperationException($"readFolder returned null for '{folder}'.");
        }
    }
}