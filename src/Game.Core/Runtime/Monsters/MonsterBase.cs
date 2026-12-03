using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Loot;
using Game.Core.Stats;
using Newtonsoft.Json.Linq;

namespace Game.Core.Monsters
{
    /// <summary>
    /// Grants every monster gets (which may scale with level), and grants by rarity (magic, rare and unique monsters'
    /// extra life...). Monster mods will come on top of these later.
    /// </summary>
    public sealed class MonsterBase
    {
        private readonly MonsterGrant[] _grants;
        private readonly StatGrant[][] _byRarity;

        /// <summary>No grants at all. What no file gives.</summary>
        public static MonsterBase Empty { get; } = new MonsterBase(Array.Empty<MonsterGrant>(), new[]
        {
            Array.Empty<StatGrant>(), Array.Empty<StatGrant>(), Array.Empty<StatGrant>(), Array.Empty<StatGrant>(),
        });

        internal MonsterBase(MonsterGrant[] grants, StatGrant[][] byRarity)
        {
            _grants = grants;
            _byRarity = byRarity;
        }

        /// <summary>Grants every monster gets.</summary>
        public IReadOnlyList<MonsterGrant> Grants => _grants;

        /// <summary>The extra grants a monster of this rarity gets; empty for none.</summary>
        public IReadOnlyList<StatGrant> RarityGrants(MonsterRarity rarity)
        {
            if ((uint)rarity >= (uint)_byRarity.Length)
                throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "Unknown monster rarity.");
            return _byRarity[(int)rarity];
        }
    }

    /// <summary>
    /// Loads <see cref="MonsterBase"/> from one file shaped like
    /// <code>
    /// { "grants": [ { "stat": "critical_multiplier", "value": 150 } ],
    ///   "rarities": { "normal": [], "magic": [ { "stat": "maximum_life_more_percent", "value": 50 } ],
    ///                 "rare": [ ... ], "unique": [ ... ] } }
    /// </code>
    /// Both keys are required, and all four rarities; each list may be empty. "grants" may scale with a level table
    /// column ("scale"); rarity grants don't. Local and skill stats are refused. No file gives
    /// <see cref="MonsterBase.Empty"/>; more than one is an error. Reports every error at once.
    /// </summary>
    public static class MonsterBaseLoader
    {
        private const string Domain = "Monster base";
        private static readonly string[] RootProperties = { "grants", "rarities" };

        public static MonsterBase Load(IEnumerable<DataFile> files, StatRegistry stats, MonsterLevelTable levels)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));
            if (levels == null)
                throw new ArgumentNullException(nameof(levels));

            var list = new List<DataFile>(files);
            if (list.Count == 0)
                return MonsterBase.Empty;

            var errors = new List<string>();
            if (list.Count > 1)
            {
                list.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
                var paths = new List<string>();
                foreach (DataFile f in list)
                    paths.Add(f.Path);
                errors.Add($"Expected one monster base file, found {list.Count}: {string.Join(", ", paths)}.");
                throw new DataLoadException(Domain, errors);
            }

            MonsterBase result = ReadFile(list[0], stats, levels, errors);
            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);
            return result;
        }

        private static MonsterBase ReadFile(DataFile file, StatRegistry stats, MonsterLevelTable levels, List<string> errors)
        {
            string source = file.Path;
            if (!DataJson.TryParse(file.Text, source, errors, out JToken root))
                return null;
            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(source, root)}: root must be an object with 'grants' and 'rarities'.");
                return null;
            }
            string at = DataJson.At(source, obj);
            MonsterData.CheckProperties(obj, RootProperties, source, errors);

            MonsterGrant[] grants = Array.Empty<MonsterGrant>();
            if (!(obj["grants"] is JArray grantArray))
                errors.Add($"{at}: 'grants' must be an array of grants (it may be empty).");
            else
                grants = MonsterGrant.ReadArray(grantArray, source, stats, levels, errors).ToArray();

            var byRarity = new StatGrant[MonsterData.RarityIds.Length][];
            for (int r = 0; r < byRarity.Length; r++)
                byRarity[r] = Array.Empty<StatGrant>();

            if (!(obj["rarities"] is JObject rarities))
            {
                errors.Add($"{at}: 'rarities' must be an object with {string.Join(", ", MonsterData.RarityIds)}.");
                return null;
            }
            foreach (JProperty p in rarities.Properties())
            {
                if (Array.IndexOf(MonsterData.RarityIds, p.Name) < 0)
                    errors.Add($"{DataJson.At(source, p)}: unknown monster rarity '{p.Name}' ({string.Join(", ", MonsterData.RarityIds)}).");
            }
            string raritiesAt = DataJson.At(source, rarities);
            for (int r = 0; r < byRarity.Length; r++)
            {
                string id = MonsterData.RarityIds[r];
                JToken t = rarities[id];
                if (t == null || t.Type == JTokenType.Null)
                    errors.Add($"{raritiesAt}: missing rarity '{id}' (an array of grants, which may be empty).");
                else if (!(t is JArray array))
                    errors.Add($"{DataJson.At(source, t)}: rarity '{id}' must be an array of grants.");
                else
                    byRarity[r] = StatGrantReader.ReadArray(array, source, stats, errors, allowLocal: false).ToArray();
            }

            return errors.Count > 0 ? null : new MonsterBase(grants, byRarity);
        }
    }
}
