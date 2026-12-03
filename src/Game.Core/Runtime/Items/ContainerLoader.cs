using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;
using Newtonsoft.Json.Linq;

namespace Game.Core.Items
{
    /// <summary>
    /// Loads containers from files shaped like
    /// <code>
    /// { "containers": [
    ///     { "id": "equipment", "stats": "character", "slots": [
    ///         { "id": "main_hand", "accepts": ["one_hand_axe", "two_hand_axe"],
    ///           "blocks": [{ "slot": "off_hand", "when_tag": "two_hand" }] },
    ///         { "id": "off_hand", "accepts": ["one_hand_axe"] } ] } ] }
    /// </code>
    /// "stats" is "character" (active items add their stats to the character) or "none" (items are
    /// held and their requirements checked, but give no character stats). "slots" is a non-empty
    /// array in display order; slot ids are unique within their container. "accepts" is a non-empty
    /// array of item class ids. "blocks" (optional) lists other slots in the same container that an
    /// item with the given item tag blocks while it's in this slot. "role" (optional) names what game rules use
    /// the slot for, e.g. "main_hand" for the weapon attacks use; at most one slot across all containers may
    /// have each role. "display_order" (optional, a whole
    /// number, default 0) is where UIs list the container: lower first, ties by id.
    /// Containers are in ordinal id order whatever their display order; a slot's index is its position in "slots".
    /// No files give an empty registry. Reports every error from every file at once.
    /// </summary>
    public static class ContainerLoader
    {
        private const string Domain = "Container";

        private static readonly string[] ContainerProperties = { "id", "stats", "display_order", "slots" };
        private static readonly string[] SlotProperties = { "id", "accepts", "blocks", "role" };
        private static readonly string[] BlockProperties = { "slot", "when_tag" };

        public static ContainerRegistry Load(IEnumerable<DataFile> files, ItemClassRegistry itemClasses, TagRegistry itemTags)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));
            if (itemClasses == null)
                throw new ArgumentNullException(nameof(itemClasses));
            if (itemTags == null)
                throw new ArgumentNullException(nameof(itemTags));

            // Sorted so "first defined in" for duplicates doesn't depend on input order.
            var sorted = new List<DataFile>(files);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));

            var ctx = new Context
            {
                ItemClasses = itemClasses,
                ItemTags = itemTags,
                Errors = new List<string>(),
                Parsed = new List<Parsed>(),
                FirstSource = new Dictionary<string, string>(StringComparer.Ordinal),
                FirstRole = new Dictionary<string, string>(StringComparer.Ordinal),
            };

            foreach (DataFile file in sorted)
                ReadFile(file, ctx);

            if (ctx.Parsed.Count > SlotRef.MaxContainers)
                ctx.Errors.Add($"{ctx.Parsed.Count} containers; at most {SlotRef.MaxContainers} are allowed.");

            if (ctx.Errors.Count > 0)
                throw new DataLoadException(Domain, ctx.Errors);

            ctx.Parsed.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            var containers = new ContainerDefinition[ctx.Parsed.Count];
            for (int i = 0; i < containers.Length; i++)
                containers[i] = new ContainerDefinition(i, ctx.Parsed[i].Id, ctx.Parsed[i].Stats, ctx.Parsed[i].Slots,
                                                        ctx.Parsed[i].DisplayOrder);
            return new ContainerRegistry(containers);
        }

        private sealed class Context
        {
            public ItemClassRegistry ItemClasses;
            public TagRegistry ItemTags;
            public List<string> Errors;
            public List<Parsed> Parsed;
            public Dictionary<string, string> FirstSource;
            /// <summary>Role → "container 'x': slot 'y' (file:line)" of the first slot with it.</summary>
            public Dictionary<string, string> FirstRole;
        }

        private sealed class Parsed
        {
            public string Id;
            public ContainerStats Stats;
            public int DisplayOrder;
            public SlotDefinition[] Slots;
        }

        /// <summary>A slot read before its blocks are linked (they can name slots listed after it).</summary>
        private sealed class RawSlot
        {
            public string Id;
            public string Source;
            public int[] AcceptedClasses;
            public string Role;
            public JArray Blocks;
        }

        private static void ReadFile(DataFile file, Context ctx)
        {
            List<string> errors = ctx.Errors;
            if (!DataJson.TryParse(file.Text, file.Path, errors, out JToken root))
                return;

            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(file.Path, root)}: root must be an object with a 'containers' array.");
                return;
            }

            foreach (JProperty p in obj.Properties())
            {
                if (p.Name != "containers")
                    errors.Add($"{DataJson.At(file.Path, p)}: unknown property '{p.Name}'.");
            }

            if (!(obj["containers"] is JArray containers))
            {
                errors.Add($"{DataJson.At(file.Path, obj)}: 'containers' must be an array.");
                return;
            }

            foreach (JToken entry in containers)
                ReadContainer(entry, file.Path, ctx);
        }

        private static void ReadContainer(JToken entry, string source, Context ctx)
        {
            List<string> errors = ctx.Errors;
            string at = DataJson.At(source, entry);
            if (!(entry is JObject obj))
            {
                errors.Add($"{at}: each container must be an object with 'id', 'stats' and 'slots'.");
                return;
            }

            int errorsBefore = errors.Count;
            CheckProperties(obj, ContainerProperties, source, errors);

            string id = null;
            JToken idToken = obj["id"];
            if (idToken == null || idToken.Type != JTokenType.String)
                errors.Add($"{at}: missing 'id' (a string).");
            else if (!DataIds.IsValid((string)idToken))
                errors.Add($"{at}: invalid container id '{(string)idToken}' (use lowercase letters, digits and '_').");
            else if (ctx.FirstSource.TryGetValue((string)idToken, out string first))
                errors.Add($"{at}: duplicate container '{(string)idToken}' (first defined in {first}).");
            else
            {
                id = (string)idToken;
                ctx.FirstSource.Add(id, at);
            }

            string name = $"container '{id ?? "?"}'";
            ContainerStats stats = ReadStats(obj, at, name, errors);
            int displayOrder = ReadDisplayOrder(obj, at, name, errors);
            SlotDefinition[] slots = ReadSlots(obj, source, at, name, ctx);

            if (errors.Count == errorsBefore)
                ctx.Parsed.Add(new Parsed { Id = id, Stats = stats, DisplayOrder = displayOrder, Slots = slots });
        }

        private static ContainerStats ReadStats(JObject obj, string at, string name, List<string> errors)
        {
            JToken t = obj["stats"];
            string value = t != null && t.Type == JTokenType.String ? (string)t : null;
            switch (value)
            {
                case "character": return ContainerStats.Character;
                case "none": return ContainerStats.None;
                default:
                    errors.Add($"{at}: {name}: 'stats' must be \"character\" or \"none\".");
                    return ContainerStats.None;
            }
        }

        private static int ReadDisplayOrder(JObject obj, string at, string name, List<string> errors)
        {
            JToken t = obj["display_order"];
            if (t == null || t.Type == JTokenType.Null)
                return 0;
            // Integers too big for a long arrive as BigInteger, so check the stored type rather than casting.
            if (!(t is JValue v && v.Value is long n && n >= int.MinValue && n <= int.MaxValue))
            {
                errors.Add($"{at}: {name}: 'display_order' must be a whole number.");
                return 0;
            }
            return (int)n;
        }

        private static SlotDefinition[] ReadSlots(JObject obj, string source, string at, string name, Context ctx)
        {
            List<string> errors = ctx.Errors;
            if (!(obj["slots"] is JArray array) || array.Count == 0)
            {
                errors.Add($"{at}: {name}: 'slots' must be a non-empty array.");
                return Array.Empty<SlotDefinition>();
            }
            if (array.Count > SlotRef.MaxSlots)
            {
                errors.Add($"{at}: {name}: {array.Count} slots; at most {SlotRef.MaxSlots} are allowed.");
                return Array.Empty<SlotDefinition>();
            }

            // Pass 1: ids and accepted classes, so blocks can name any slot in the container.
            var raw = new List<RawSlot>(array.Count);
            var indexById = new Dictionary<string, int>(StringComparer.Ordinal);
            // Valid ids of slots that failed, so a block naming one isn't reported as unknown too.
            var brokenIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (JToken entry in array)
            {
                RawSlot slot = ReadSlot(entry, source, name, indexById, brokenIds, ctx);
                if (slot == null)
                    continue;
                indexById.Add(slot.Id, raw.Count);
                raw.Add(slot);
            }

            // Pass 2: link blocks.
            var slots = new SlotDefinition[raw.Count];
            for (int i = 0; i < raw.Count; i++)
            {
                SlotBlock[] blocks = ReadBlocks(raw[i], i, name, indexById, brokenIds, ctx);
                slots[i] = new SlotDefinition(i, raw[i].Id, raw[i].AcceptedClasses, blocks, raw[i].Role);
            }
            return slots;
        }

        private static RawSlot ReadSlot(JToken entry, string source, string name, Dictionary<string, int> indexById,
                                        HashSet<string> brokenIds, Context ctx)
        {
            List<string> errors = ctx.Errors;
            string at = DataJson.At(source, entry);
            if (!(entry is JObject obj))
            {
                errors.Add($"{at}: {name}: each slot must be an object with 'id' and 'accepts'.");
                return null;
            }

            int errorsBefore = errors.Count;
            CheckProperties(obj, SlotProperties, source, errors);

            string id = null;
            JToken idToken = obj["id"];
            if (idToken == null || idToken.Type != JTokenType.String)
                errors.Add($"{at}: {name}: slot is missing 'id' (a string).");
            else if (!DataIds.IsValid((string)idToken))
                errors.Add($"{at}: {name}: invalid slot id '{(string)idToken}' (use lowercase letters, digits and '_').");
            else if (indexById.ContainsKey((string)idToken))
                errors.Add($"{at}: {name}: slot '{(string)idToken}' is listed twice.");
            else
                id = (string)idToken;

            string slotName = $"{name}: slot '{id ?? "?"}'";
            int[] accepted = ReadAccepts(obj, at, slotName, ctx);

            JToken blocks = obj["blocks"];
            JArray blockArray = null;
            if (blocks != null && blocks.Type != JTokenType.Null)
            {
                blockArray = blocks as JArray;
                if (blockArray == null)
                    errors.Add($"{at}: {slotName}: 'blocks' must be an array.");
            }

            string role = ReadRole(obj, at, slotName, ctx);

            if (errors.Count != errorsBefore)
            {
                if (id != null)
                    brokenIds.Add(id);
                return null;
            }
            return new RawSlot { Id = id, Source = source, AcceptedClasses = accepted, Blocks = blockArray, Role = role };
        }

        /// <summary>Optional role id; at most one slot across all containers per role.</summary>
        private static string ReadRole(JObject obj, string at, string slotName, Context ctx)
        {
            JToken t = obj["role"];
            if (t == null || t.Type == JTokenType.Null)
                return null;
            if (t.Type != JTokenType.String || !DataIds.IsValid((string)t))
            {
                ctx.Errors.Add($"{at}: {slotName}: 'role' must be an id (lowercase letters, digits and '_').");
                return null;
            }

            string role = (string)t;
            if (ctx.FirstRole.TryGetValue(role, out string first))
            {
                ctx.Errors.Add($"{at}: {slotName}: role '{role}' is already on {first}; only one slot may have it.");
                return null;
            }
            ctx.FirstRole.Add(role, $"{slotName} ({at})");
            return role;
        }

        private static int[] ReadAccepts(JObject obj, string at, string slotName, Context ctx)
        {
            List<string> errors = ctx.Errors;
            if (!(obj["accepts"] is JArray array) || array.Count == 0)
            {
                errors.Add($"{at}: {slotName}: 'accepts' must be a non-empty array of item class ids.");
                return Array.Empty<int>();
            }

            var result = new List<int>(array.Count);
            foreach (JToken item in array)
            {
                if (item.Type != JTokenType.String)
                {
                    errors.Add($"{at}: {slotName}: 'accepts' must be a non-empty array of item class ids.");
                    continue;
                }

                string classId = (string)item;
                if (!ctx.ItemClasses.TryGetIndex(classId, out int index))
                    errors.Add($"{at}: {slotName}: unknown item class '{classId}' in accepts.");
                else if (result.Contains(index))
                    errors.Add($"{at}: {slotName}: item class '{classId}' is listed twice in accepts.");
                else
                    result.Add(index);
            }
            result.Sort();
            return result.ToArray();
        }

        private static SlotBlock[] ReadBlocks(RawSlot slot, int slotIndex, string name, Dictionary<string, int> indexById,
                                              HashSet<string> brokenIds, Context ctx)
        {
            if (slot.Blocks == null)
                return Array.Empty<SlotBlock>();

            List<string> errors = ctx.Errors;
            string slotName = $"{name}: slot '{slot.Id}'";
            var result = new List<SlotBlock>(slot.Blocks.Count);
            foreach (JToken entry in slot.Blocks)
            {
                string at = DataJson.At(slot.Source, entry);
                if (!(entry is JObject obj))
                {
                    errors.Add($"{at}: {slotName}: each block must be an object with 'slot' and 'when_tag'.");
                    continue;
                }

                int errorsBefore = errors.Count;
                foreach (JProperty p in obj.Properties())
                {
                    if (Array.IndexOf(BlockProperties, p.Name) < 0)
                        errors.Add($"{DataJson.At(slot.Source, p)}: unknown property '{p.Name}'.");
                }

                int blocked = -1;
                bool blocksBrokenSlot = false; // that slot's own errors are already reported
                JToken slotToken = obj["slot"];
                if (slotToken == null || slotToken.Type != JTokenType.String)
                    errors.Add($"{at}: {slotName}: block is missing 'slot' (a slot id in the same container).");
                else if (!indexById.TryGetValue((string)slotToken, out blocked))
                {
                    blocksBrokenSlot = brokenIds.Contains((string)slotToken);
                    if (!blocksBrokenSlot)
                        errors.Add($"{at}: {slotName}: blocks unknown slot '{(string)slotToken}'.");
                }
                else if (blocked == slotIndex)
                    errors.Add($"{at}: {slotName}: a slot can't block itself.");

                int tag = -1;
                JToken tagToken = obj["when_tag"];
                if (tagToken == null || tagToken.Type != JTokenType.String)
                    errors.Add($"{at}: {slotName}: block is missing 'when_tag' (an item tag).");
                else if (!ctx.ItemTags.TryGetIndex((string)tagToken, out tag))
                    errors.Add($"{at}: {slotName}: unknown item tag '{(string)tagToken}' in blocks.");

                if (errors.Count != errorsBefore || blocksBrokenSlot)
                    continue;
                if (result.Exists(b => b.SlotIndex == blocked && b.ItemTagIndex == tag))
                {
                    errors.Add($"{at}: {slotName}: block of '{(string)slotToken}' when '{(string)tagToken}' is listed twice.");
                    continue;
                }
                result.Add(new SlotBlock(blocked, tag));
            }
            return result.ToArray();
        }

        private static void CheckProperties(JObject obj, string[] allowed, string source, List<string> errors)
        {
            foreach (JProperty p in obj.Properties())
            {
                if (Array.IndexOf(allowed, p.Name) < 0)
                    errors.Add($"{DataJson.At(source, p)}: unknown property '{p.Name}'.");
            }
        }
    }
}
