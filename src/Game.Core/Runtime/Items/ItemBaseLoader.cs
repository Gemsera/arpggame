using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;
using Newtonsoft.Json.Linq;

namespace Game.Core.Items
{
    /// <summary>
    /// Loads item bases from files shaped like:
    /// <code>
    /// { "bases": [ { "id": "iron_ring", "class": "ring", "tags": ["ring", "jewellery"],
    ///                "drop_level": 1, "drop_weight": 1000,
    ///                "implicits": [ { "stat": "physical_damage", "min": 1, "max": 4 } ] } ] }
    /// </code>
    /// "tags", "drop_weight" (default 1000; 0 never drops) and "implicits" are optional. Classes, item tags and implicit stats are checked
    /// against already-loaded registries. Reports every error from every file at once.
    /// </summary>
    public static class ItemBaseLoader
    {
        private const string Domain = "Item base";
        public const int DefaultDropWeight = 1000;

        private static readonly string[] AllowedProperties = { "id", "class", "tags", "drop_level", "drop_weight", "implicits" };

        public static ItemBaseRegistry Load(IEnumerable<DataFile> files, ItemClassRegistry classes,
                                            TagRegistry itemTags, StatRegistry stats)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));
            if (classes == null)
                throw new ArgumentNullException(nameof(classes));
            if (itemTags == null)
                throw new ArgumentNullException(nameof(itemTags));
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));

            // Sorted so "first defined in" for duplicates doesn't depend on input order.
            var sorted = new List<DataFile>(files);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));

            var errors = new List<string>();
            var parsed = new List<Parsed>();
            var firstSource = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (DataFile file in sorted)
                ReadFile(file, classes, itemTags, stats, errors, parsed, firstSource);

            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);

            parsed.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            var bases = new ItemBaseDefinition[parsed.Count];
            for (int i = 0; i < parsed.Count; i++)
            {
                Parsed p = parsed[i];
                bases[i] = new ItemBaseDefinition(i, p.Id, p.ClassIndex, p.Tags, p.DropLevel, p.DropWeight, p.Implicits);
            }
            return new ItemBaseRegistry(bases);
        }

        private sealed class Parsed
        {
            public string Id;
            public int ClassIndex;
            public TagSet Tags;
            public int DropLevel;
            public int DropWeight;
            public List<StatGrant> Implicits;
        }

        private static void ReadFile(DataFile file, ItemClassRegistry classes, TagRegistry itemTags, StatRegistry stats,
                                     List<string> errors, List<Parsed> parsed, Dictionary<string, string> firstSource)
        {
            if (!DataJson.TryParse(file.Text, file.Path, errors, out JToken root))
                return;

            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(file.Path, root)}: root must be an object with a 'bases' array.");
                return;
            }

            foreach (JProperty p in obj.Properties())
            {
                if (p.Name != "bases")
                    errors.Add($"{DataJson.At(file.Path, p)}: unknown property '{p.Name}'.");
            }

            if (!(obj["bases"] is JArray bases))
            {
                errors.Add($"{DataJson.At(file.Path, obj)}: 'bases' must be an array.");
                return;
            }

            foreach (JToken entry in bases)
            {
                Parsed p = ReadBase(entry, file.Path, classes, itemTags, stats, errors, firstSource);
                if (p != null)
                    parsed.Add(p);
            }
        }

        private static Parsed ReadBase(JToken entry, string source, ItemClassRegistry classes, TagRegistry itemTags,
                                       StatRegistry stats, List<string> errors, Dictionary<string, string> firstSource)
        {
            string at = DataJson.At(source, entry);
            if (!(entry is JObject obj))
            {
                errors.Add($"{at}: each base must be an object.");
                return null;
            }

            int errorsBefore = errors.Count;

            foreach (JProperty p in obj.Properties())
            {
                if (Array.IndexOf(AllowedProperties, p.Name) < 0)
                    errors.Add($"{DataJson.At(source, p)}: unknown property '{p.Name}'.");
            }

            string id = ReadId(obj, at, errors, firstSource);
            int classIndex = ReadClass(obj, at, classes, errors);
            TagSet tags = ReadTags(obj, at, itemTags, errors);
            int dropLevel = ReadDropLevel(obj, at, errors);
            int dropWeight = ReadDropWeight(obj, at, errors);
            List<StatGrant> implicits = ReadImplicits(obj, source, at, stats, errors);

            if (errors.Count > errorsBefore)
                return null;

            return new Parsed
            {
                Id = id,
                ClassIndex = classIndex,
                Tags = tags,
                DropLevel = dropLevel,
                DropWeight = dropWeight,
                Implicits = implicits,
            };
        }

        private static string ReadId(JObject obj, string at, List<string> errors, Dictionary<string, string> firstSource)
        {
            JToken t = obj["id"];
            if (t == null || t.Type != JTokenType.String)
            {
                errors.Add($"{at}: missing 'id' (a string).");
                return null;
            }

            string id = (string)t;
            if (!DataIds.IsValid(id))
            {
                errors.Add($"{at}: invalid base id '{id}' (use lowercase letters, digits and '_').");
                return null;
            }
            if (firstSource.TryGetValue(id, out string first))
            {
                errors.Add($"{at}: duplicate base '{id}' (first defined in {first}).");
                return null;
            }
            firstSource.Add(id, at);
            return id;
        }

        private static int ReadClass(JObject obj, string at, ItemClassRegistry classes, List<string> errors)
        {
            JToken t = obj["class"];
            if (t == null || t.Type != JTokenType.String)
            {
                errors.Add($"{at}: missing 'class' (a string).");
                return -1;
            }

            string id = (string)t;
            if (!classes.TryGetIndex(id, out int index))
            {
                errors.Add($"{at}: unknown item class '{id}'.");
                return -1;
            }
            return index;
        }

        private static TagSet ReadTags(JObject obj, string at, TagRegistry itemTags, List<string> errors)
        {
            JToken t = obj["tags"];
            if (t == null || t.Type == JTokenType.Null)
                return TagSet.Empty;

            if (!(t is JArray array))
            {
                errors.Add($"{at}: 'tags' must be an array of strings.");
                return TagSet.Empty;
            }

            TagSet set = TagSet.Empty;
            foreach (JToken item in array)
            {
                if (item.Type != JTokenType.String)
                {
                    errors.Add($"{at}: 'tags' must be an array of strings.");
                    continue;
                }

                string tag = (string)item;
                if (!itemTags.TryGetIndex(tag, out int index))
                    errors.Add($"{at}: unknown item tag '{tag}'.");
                else if (set.Contains(index))
                    errors.Add($"{at}: item tag '{tag}' is listed twice.");
                else
                    set = set.With(index);
            }
            return set;
        }

        private static int ReadDropLevel(JObject obj, string at, List<string> errors)
        {
            JToken t = obj["drop_level"];
            if (t == null || t.Type == JTokenType.Null)
            {
                errors.Add($"{at}: missing 'drop_level'.");
                return 0;
            }
            if (t.Type != JTokenType.Integer)
            {
                errors.Add($"{at}: 'drop_level' must be a whole number.");
                return 0;
            }

            long level = (long)t;
            if (level < 1 || level > int.MaxValue)
            {
                errors.Add($"{at}: 'drop_level' must be 1 or higher.");
                return 0;
            }
            return (int)level;
        }

        private static int ReadDropWeight(JObject obj, string at, List<string> errors)
        {
            JToken t = obj["drop_weight"];
            if (t == null || t.Type == JTokenType.Null)
                return DefaultDropWeight;
            if (t.Type != JTokenType.Integer || (long)t < 0 || (long)t > int.MaxValue)
            {
                errors.Add($"{at}: 'drop_weight' must be a whole number, 0 or higher.");
                return 0;
            }
            return (int)(long)t;
        }

        private static List<StatGrant> ReadImplicits(JObject obj, string source, string at, StatRegistry stats, List<string> errors)
        {
            JToken t = obj["implicits"];
            if (t == null || t.Type == JTokenType.Null)
                return new List<StatGrant>();

            if (!(t is JArray array))
            {
                errors.Add($"{at}: 'implicits' must be an array of grants.");
                return new List<StatGrant>();
            }

            return StatGrantReader.ReadArray(array, source, stats, errors, allowLocal: true);
        }
    }
}