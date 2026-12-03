using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;
using Newtonsoft.Json.Linq;

namespace Game.Core.Items
{
    /// <summary>
    /// Which skill tag each item tag adds when a skill uses an item with it (a weapon's "axe" item tag adds the
    /// "axe" skill tag, so "increased damage with axes" applies). Declared explicitly in data/item_tags; an item
    /// tag that declares none adds nothing, even if a skill tag has the same id.
    /// </summary>
    public sealed class ItemTagSkillTags
    {
        private readonly int[] _skillTagByItemTag; // -1: none

        internal ItemTagSkillTags(int[] skillTagByItemTag)
        {
            _skillTagByItemTag = skillTagByItemTag ?? Array.Empty<int>();
        }

        /// <summary>The skill tag an item tag adds, if it declares one.</summary>
        public bool TryGetSkillTag(int itemTagIndex, out int skillTagIndex)
        {
            skillTagIndex = (uint)itemTagIndex < (uint)_skillTagByItemTag.Length ? _skillTagByItemTag[itemTagIndex] : -1;
            return skillTagIndex >= 0;
        }

        /// <summary>Every skill tag the given item tags add (e.g. a weapon's tags → "axe", "one_hand").</summary>
        public TagSet ToSkillTags(TagSet itemTags)
        {
            TagSet result = TagSet.Empty;
            for (int i = 0; i < _skillTagByItemTag.Length; i++)
            {
                if (_skillTagByItemTag[i] >= 0 && itemTags.Contains(i))
                    result = result.With(_skillTagByItemTag[i]);
            }
            return result;
        }
    }

    /// <summary>
    /// Loads item tags from files shaped like
    /// <code>{ "tags": ["ring", "belt", { "id": "axe", "skill_tag": "axe" }] }</code>
    /// Each entry is an item tag id, or an object with "id" and "skill_tag": the skill tag (data/tags) the item
    /// tag adds when a skill uses an item with it. Item tags are in ordinal id order. Reports every error from
    /// every file at once; errors read "Item tag data has ...".
    /// </summary>
    public static class ItemTagLoader
    {
        private const string Domain = "Item tag";
        private static readonly string[] EntryProperties = { "id", "skill_tag" };

        /// <param name="files">The item_tags folder's files.</param>
        /// <param name="skillTags">Skill tags, to check each "skill_tag".</param>
        /// <param name="skillTagMap">Which skill tag each item tag adds.</param>
        public static TagRegistry Load(IEnumerable<DataFile> files, TagRegistry skillTags, out ItemTagSkillTags skillTagMap)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));
            if (skillTags == null)
                throw new ArgumentNullException(nameof(skillTags));

            // Sorted so "first defined in" for duplicates doesn't depend on input order.
            var sorted = new List<DataFile>(files);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));

            var errors = new List<string>();
            var firstSource = new Dictionary<string, string>(StringComparer.Ordinal);
            var skillTagOf = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach (DataFile file in sorted)
                ReadFile(file, skillTags, errors, firstSource, skillTagOf);

            if (firstSource.Count > TagSet.Capacity)
                errors.Add($"{firstSource.Count} tags are defined; the limit is {TagSet.Capacity}.");

            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);

            var ids = new List<string>(firstSource.Keys);
            ids.Sort(string.CompareOrdinal);
            var map = new int[ids.Count];
            for (int i = 0; i < ids.Count; i++)
                map[i] = skillTagOf.TryGetValue(ids[i], out int skillTag) ? skillTag : -1;

            skillTagMap = new ItemTagSkillTags(map);
            return new TagRegistry(ids.ToArray());
        }

        private static void ReadFile(DataFile file, TagRegistry skillTags, List<string> errors,
                                     Dictionary<string, string> firstSource, Dictionary<string, int> skillTagOf)
        {
            if (!DataJson.TryParse(file.Text, file.Path, errors, out JToken root))
                return;

            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(file.Path, root)}: root must be an object with a 'tags' array.");
                return;
            }

            foreach (JProperty p in obj.Properties())
            {
                if (p.Name != "tags")
                    errors.Add($"{DataJson.At(file.Path, p)}: unknown property '{p.Name}'.");
            }

            if (!(obj["tags"] is JArray list))
            {
                errors.Add($"{DataJson.At(file.Path, obj)}: 'tags' must be an array.");
                return;
            }

            foreach (JToken t in list)
                ReadEntry(t, file.Path, skillTags, errors, firstSource, skillTagOf);
        }

        private static void ReadEntry(JToken t, string source, TagRegistry skillTags, List<string> errors,
                                      Dictionary<string, string> firstSource, Dictionary<string, int> skillTagOf)
        {
            string at = DataJson.At(source, t);
            JToken idToken;
            JToken skillTagToken = null;

            if (t.Type == JTokenType.String)
            {
                idToken = t;
            }
            else if (t is JObject entry)
            {
                foreach (JProperty p in entry.Properties())
                {
                    if (Array.IndexOf(EntryProperties, p.Name) < 0)
                        errors.Add($"{DataJson.At(source, p)}: unknown property '{p.Name}'.");
                }
                idToken = entry["id"];
                skillTagToken = entry["skill_tag"];
                if (idToken == null || idToken.Type != JTokenType.String)
                {
                    errors.Add($"{at}: a tag object needs an 'id' (a string).");
                    return;
                }
                if (skillTagToken == null || skillTagToken.Type == JTokenType.Null)
                {
                    errors.Add($"{at}: tag '{(string)idToken}': a tag object needs a 'skill_tag'; write the tag as a plain string if it adds none.");
                    skillTagToken = null;
                }
            }
            else
            {
                errors.Add($"{at}: each tag must be a string, or an object with 'id' and 'skill_tag'.");
                return;
            }

            string id = (string)idToken;
            if (!DataIds.IsValid(id))
            {
                errors.Add($"{at}: invalid tag id '{id}' (use lowercase letters, digits and '_').");
                return;
            }
            if (firstSource.TryGetValue(id, out string first))
            {
                errors.Add($"{at}: duplicate tag '{id}' (first defined in {first}).");
                return;
            }
            firstSource.Add(id, at);

            if (skillTagToken == null)
                return;
            if (skillTagToken.Type != JTokenType.String)
            {
                errors.Add($"{at}: tag '{id}': 'skill_tag' must be a skill tag id (a string).");
                return;
            }
            string skillTag = (string)skillTagToken;
            if (!skillTags.TryGetIndex(skillTag, out int skillTagIndex))
            {
                errors.Add($"{at}: tag '{id}': unknown skill tag '{skillTag}' in 'skill_tag'.");
                return;
            }
            skillTagOf.Add(id, skillTagIndex);
        }
    }
}
