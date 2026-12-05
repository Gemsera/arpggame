using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Skills;
using Newtonsoft.Json.Linq;

namespace Game.Core.Combat
{
    /// <summary>
    /// The effects one death plays, as indices into <see cref="DeathEffectTable.EffectIds"/>: a material burst (flesh
    /// chunks, bone shards...) and a damage overlay (embers, frost...). The client plays both together. Blittable.
    /// </summary>
    public readonly struct DeathEffect
    {
        /// <summary>The material burst's effect index; -1 when the overlay replaces it.</summary>
        public int Burst { get; }

        /// <summary>The damage overlay's effect index; -1 for no overlay ("none" in data).</summary>
        public int Overlay { get; }

        /// <summary>True when the overlay is the whole death (a frozen shatter, later); <see cref="Burst"/> is then -1.</summary>
        public bool OverlayReplacesBurst { get; }

        public bool HasBurst => Burst >= 0;
        public bool HasOverlay => Overlay >= 0;

        internal DeathEffect(int burst, int overlay, bool overlayReplacesBurst)
        {
            Burst = burst;
            Overlay = overlay;
            OverlayReplacesBurst = overlayReplacesBurst;
        }

        public override string ToString() => $"burst {Burst}, overlay {Overlay}{(OverlayReplacesBurst ? " (replaces burst)" : "")}";
    }

    /// <summary>
    /// Which effects a death plays, from data/death_effects: a burst chosen by the monster's gib set and an overlay chosen
    /// by the killing hit's main damage type. Every gib set and damage type pair is worked out at load time, so
    /// <see cref="Resolve"/> is one array read. The client resolves deaths; the server never needs effect ids.
    /// </summary>
    /// <remarks>
    /// Ailments will add a higher-priority key for overlays, and one more dimension to the lookup.
    /// Effect ids are only names here: the client maps them to prefabs.
    /// </remarks>
    public sealed class DeathEffectTable
    {
        /// <summary>The reserved overlay effect meaning "no overlay". Never a real effect id.</summary>
        public const string NoneEffect = "none";

        private readonly string[] _gibSets;
        private readonly Dictionary<string, int> _gibSetByName;
        private readonly string[] _effectIds;
        private readonly DeathEffect[] _lookup; // [gibSet * damage types + damage type]
        private readonly string[] _resolvableEffectIds;

        /// <summary>No table: no gib sets, nothing resolves. What no file gives.</summary>
        public static DeathEffectTable Empty { get; } =
            new DeathEffectTable(Array.Empty<string>(), -1, Array.Empty<string>(), Array.Empty<DeathEffect>());

        internal DeathEffectTable(string[] gibSets, int defaultGibSet, string[] effectIds, DeathEffect[] lookup)
        {
            _gibSets = gibSets;
            _effectIds = effectIds;
            _lookup = lookup;
            DefaultGibSet = defaultGibSet;
            _gibSetByName = new Dictionary<string, int>(gibSets.Length, StringComparer.Ordinal);
            for (int i = 0; i < gibSets.Length; i++)
                _gibSetByName.Add(gibSets[i], i);
            _resolvableEffectIds = FindResolvable(effectIds, lookup);
        }

        public bool IsEmpty => _gibSets.Length == 0;

        /// <summary>Gib set ids in file order (flesh, bone...). Indices are runtime-only.</summary>
        public IReadOnlyList<string> GibSets => _gibSets;

        /// <summary>The gib set of a monster that doesn't name one; -1 for an empty table.</summary>
        public int DefaultGibSet { get; }

        /// <summary>Every effect id the table uses, each once, in first-use order.</summary>
        public IReadOnlyList<string> EffectIds => _effectIds;

        /// <summary>
        /// Every effect id that <see cref="Resolve"/> can return for some gib set and damage type (bursts and overlays),
        /// each once, in <see cref="EffectIds"/> order; never "none". What the client needs a prefab for. Usually the same
        /// as <see cref="EffectIds"/>, but a burst that every damage type's overlay replaces is listed in the data and
        /// can never play, so it isn't here.
        /// </summary>
        public IReadOnlyList<string> ResolvableEffectIds => _resolvableEffectIds;

        public bool TryGetGibSet(string id, out int index)
        {
            if (id == null)
            {
                index = -1;
                return false;
            }
            return _gibSetByName.TryGetValue(id, out index);
        }

        /// <summary>An effect index's id.</summary>
        public string EffectId(int index) => _effectIds[index];

        /// <summary>
        /// The effects a death plays: the burst for <paramref name="gibSet"/>, the overlay for the death's main damage
        /// type. Throws for an empty table or a gib set index the table doesn't have.
        /// </summary>
        public DeathEffect Resolve(int gibSet, in DeathInfo death)
        {
            if ((uint)gibSet >= (uint)_gibSets.Length)
                throw new ArgumentOutOfRangeException(nameof(gibSet), gibSet,
                    IsEmpty ? "There's no death effect table, so no death resolves." : "Not a gib set index of this table.");
            int type = (int)death.MainDamageType;
            int types = DamageTypes.All.Count;
            if ((uint)type >= (uint)types)
                throw new ArgumentOutOfRangeException(nameof(death), death.MainDamageType, "Unknown damage type.");
            return _lookup[gibSet * types + type];
        }

        private static string[] FindResolvable(string[] effectIds, DeathEffect[] lookup)
        {
            var used = new bool[effectIds.Length];
            foreach (DeathEffect e in lookup)
            {
                if (e.HasBurst)
                    used[e.Burst] = true;
                if (e.HasOverlay)
                    used[e.Overlay] = true;
            }
            var ids = new List<string>(effectIds.Length);
            for (int i = 0; i < effectIds.Length; i++)
            {
                if (used[i])
                    ids.Add(effectIds[i]);
            }
            return ids.ToArray();
        }
    }

    /// <summary>
    /// Loads the <see cref="DeathEffectTable"/> from one file shaped like
    /// <code>
    /// { "gib_sets": ["flesh", "bone"], "default_gib_set": "flesh",
    ///   "bursts":   [ { "gib_set": "bone", "effect": "burst_bone_shards" }, { "effect": "burst_generic" } ],
    ///   "overlays": [ { "damage_type": "fire", "effect": "overlay_embers" }, { "effect": "none" } ] }
    /// </code>
    /// Gib sets are unique ids, and the default is one of them. Each list needs exactly one fallback rule (without its
    /// key); a gib set or damage type may have at most one rule. Effects are ids; "none" is reserved for an overlay that
    /// plays nothing. An overlay rule may have "replaces_burst": true (not with "none"). No file gives
    /// <see cref="DeathEffectTable.Empty"/>; more than one is an error. Reports every error at once.
    /// </summary>
    public static class DeathEffectsLoader
    {
        private const string Domain = "Death effects";

        private static readonly string[] RootProperties = { "gib_sets", "default_gib_set", "bursts", "overlays" };
        private static readonly string[] BurstProperties = { "gib_set", "effect" };
        private static readonly string[] OverlayProperties = { "damage_type", "effect", "replaces_burst" };

        public static DeathEffectTable Load(IEnumerable<DataFile> files)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));

            var list = new List<DataFile>(files);
            if (list.Count == 0)
                return DeathEffectTable.Empty;

            var errors = new List<string>();
            if (list.Count > 1)
            {
                list.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
                var paths = new List<string>();
                foreach (DataFile f in list)
                    paths.Add(f.Path);
                errors.Add($"Expected one death effects file, found {list.Count}: {string.Join(", ", paths)}.");
                throw new DataLoadException(Domain, errors);
            }

            DeathEffectTable table = ReadFile(list[0], errors);
            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);
            return table;
        }

        private sealed class Effects
        {
            public readonly List<string> Ids = new List<string>();

            public int IndexOf(string id)
            {
                int i = Ids.IndexOf(id);
                if (i >= 0)
                    return i;
                Ids.Add(id);
                return Ids.Count - 1;
            }
        }

        private static DeathEffectTable ReadFile(DataFile file, List<string> errors)
        {
            string source = file.Path;
            if (!DataJson.TryParse(file.Text, source, errors, out JToken root))
                return null;
            if (!(root is JObject obj))
            {
                errors.Add($"{DataJson.At(source, root)}: root must be an object with 'gib_sets', 'default_gib_set', 'bursts' and 'overlays'.");
                return null;
            }
            string at = DataJson.At(source, obj);
            CheckProperties(obj, RootProperties, source, errors);

            List<string> gibSets = ReadGibSets(obj, source, at, errors);
            int defaultGibSet = -1;
            JToken def = obj["default_gib_set"];
            if (def == null || def.Type != JTokenType.String)
                errors.Add($"{at}: missing 'default_gib_set' (one of the gib sets).");
            else if (gibSets != null && (defaultGibSet = gibSets.IndexOf((string)def)) < 0)
                errors.Add($"{DataJson.At(source, def)}: 'default_gib_set' '{(string)def}' isn't one of the gib sets.");

            var effects = new Effects();
            int[] burstByGibSet = ReadBursts(obj, source, at, gibSets, effects, errors);
            ReadOverlays(obj, source, at, effects, errors, out int[] overlayByType, out bool[] replacesByType);

            if (errors.Count > 0)
                return null;

            int types = DamageTypes.All.Count;
            var lookup = new DeathEffect[gibSets.Count * types];
            for (int g = 0; g < gibSets.Count; g++)
            {
                for (int t = 0; t < types; t++)
                {
                    bool replaces = replacesByType[t];
                    lookup[g * types + t] = new DeathEffect(replaces ? -1 : burstByGibSet[g], overlayByType[t], replaces);
                }
            }
            return new DeathEffectTable(gibSets.ToArray(), defaultGibSet, effects.Ids.ToArray(), lookup);
        }

        private static List<string> ReadGibSets(JObject obj, string source, string at, List<string> errors)
        {
            if (!(obj["gib_sets"] is JArray array) || array.Count == 0)
            {
                errors.Add($"{at}: 'gib_sets' must be a non-empty array of gib set ids.");
                return null;
            }
            int before = errors.Count;
            var sets = new List<string>();
            foreach (JToken t in array)
            {
                string tAt = DataJson.At(source, t);
                if (t.Type != JTokenType.String || !DataIds.IsValid((string)t))
                    errors.Add($"{tAt}: each gib set must be an id (lowercase letters, digits and '_').");
                else if (sets.Contains((string)t))
                    errors.Add($"{tAt}: gib set '{(string)t}' is listed twice.");
                else
                    sets.Add((string)t);
            }
            return errors.Count == before ? sets : null;
        }

        /// <summary>Each gib set's burst effect index (its own rule, or the fallback); null if anything is wrong.</summary>
        private static int[] ReadBursts(JObject obj, string source, string at, List<string> gibSets, Effects effects,
                                        List<string> errors)
        {
            if (!(obj["bursts"] is JArray array) || array.Count == 0)
            {
                errors.Add($"{at}: 'bursts' must be a non-empty array of burst rules, with one fallback (no 'gib_set').");
                return null;
            }

            int before = errors.Count;
            bool hasFallback = false;
            int fallback = -1;
            var bySet = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (JToken entry in array)
            {
                string eAt = DataJson.At(source, entry);
                if (!(entry is JObject rule))
                {
                    errors.Add($"{eAt}: each burst rule must be an object with an 'effect'.");
                    continue;
                }
                CheckProperties(rule, BurstProperties, source, errors);
                int effect = ReadEffect(rule, eAt, "burst", allowNone: false, effects, errors);

                JToken setToken = rule["gib_set"];
                if (setToken == null || setToken.Type == JTokenType.Null)
                {
                    if (hasFallback)
                        errors.Add($"{eAt}: there's already a fallback burst (a rule without 'gib_set').");
                    hasFallback = true;
                    fallback = effect;
                    continue;
                }
                if (setToken.Type != JTokenType.String)
                {
                    errors.Add($"{eAt}: 'gib_set' must be a gib set id.");
                    continue;
                }
                string set = (string)setToken;
                if (gibSets != null && !gibSets.Contains(set))
                    errors.Add($"{eAt}: unknown gib set '{set}' (gib sets: {string.Join(", ", gibSets)}).");
                else if (bySet.ContainsKey(set))
                    errors.Add($"{eAt}: gib set '{set}' already has a burst rule.");
                else
                    bySet.Add(set, effect);
            }
            if (!hasFallback)
                errors.Add($"{at}: 'bursts' needs one fallback rule (without 'gib_set'), so every gib set has a burst.");

            if (errors.Count > before || gibSets == null)
                return null;

            var result = new int[gibSets.Count];
            for (int g = 0; g < gibSets.Count; g++)
                result[g] = bySet.TryGetValue(gibSets[g], out int e) ? e : fallback;
            return result;
        }

        /// <summary>Each damage type's overlay index (-1 for "none") and whether it replaces the burst.</summary>
        private static void ReadOverlays(JObject obj, string source, string at, Effects effects, List<string> errors,
                                         out int[] overlayByType, out bool[] replacesByType)
        {
            int types = DamageTypes.All.Count;
            overlayByType = new int[types];
            replacesByType = new bool[types];
            if (!(obj["overlays"] is JArray array) || array.Count == 0)
            {
                errors.Add($"{at}: 'overlays' must be a non-empty array of overlay rules, with one fallback (no 'damage_type').");
                return;
            }

            bool hasFallback = false;
            int fallbackEffect = -1;
            bool fallbackReplaces = false;
            var byType = new Dictionary<DamageType, (int effect, bool replaces)>();
            foreach (JToken entry in array)
            {
                string eAt = DataJson.At(source, entry);
                if (!(entry is JObject rule))
                {
                    errors.Add($"{eAt}: each overlay rule must be an object with an 'effect'.");
                    continue;
                }
                CheckProperties(rule, OverlayProperties, source, errors);
                int effect = ReadEffect(rule, eAt, "overlay", allowNone: true, effects, errors);

                bool replaces = false;
                JToken rep = rule["replaces_burst"];
                if (rep != null && rep.Type != JTokenType.Null)
                {
                    if (rep.Type != JTokenType.Boolean)
                        errors.Add($"{eAt}: 'replaces_burst' must be true or false.");
                    else
                        replaces = (bool)rep;
                }
                if (replaces && effect == -1 && IsNone(rule))
                    errors.Add($"{eAt}: an overlay of \"none\" can't replace the burst; the death would play nothing.");

                JToken typeToken = rule["damage_type"];
                if (typeToken == null || typeToken.Type == JTokenType.Null)
                {
                    if (hasFallback)
                        errors.Add($"{eAt}: there's already a fallback overlay (a rule without 'damage_type').");
                    hasFallback = true;
                    fallbackEffect = effect;
                    fallbackReplaces = replaces;
                    continue;
                }
                if (typeToken.Type != JTokenType.String || !TryParseDamageType((string)typeToken, out DamageType type))
                {
                    errors.Add($"{eAt}: 'damage_type' must be a damage type ({DamageTypeNames()}).");
                    continue;
                }
                if (byType.ContainsKey(type))
                    errors.Add($"{eAt}: damage type '{(string)typeToken}' already has an overlay rule.");
                else
                    byType.Add(type, (effect, replaces));
            }
            if (!hasFallback)
                errors.Add($"{at}: 'overlays' needs one fallback rule (without 'damage_type'); use \"effect\": \"none\" for no overlay.");

            foreach (DamageType t in DamageTypes.All)
            {
                (int effect, bool replaces) = byType.TryGetValue(t, out var r) ? r : (fallbackEffect, fallbackReplaces);
                overlayByType[(int)t] = effect;
                replacesByType[(int)t] = replaces;
            }
        }

        private static bool IsNone(JObject rule)
        {
            JToken t = rule["effect"];
            return t != null && t.Type == JTokenType.String && (string)t == DeathEffectTable.NoneEffect;
        }

        /// <summary>The rule's effect index; -1 for "none" (overlays only) or a bad effect (with an error).</summary>
        private static int ReadEffect(JObject rule, string at, string what, bool allowNone, Effects effects, List<string> errors)
        {
            JToken t = rule["effect"];
            if (t == null || t.Type != JTokenType.String)
            {
                errors.Add($"{at}: each {what} rule needs an 'effect' (an effect id).");
                return -1;
            }
            string id = (string)t;
            if (id == DeathEffectTable.NoneEffect)
            {
                if (!allowNone)
                    errors.Add($"{at}: \"none\" is only for overlays; every death needs a burst (or an overlay that replaces it).");
                return -1;
            }
            if (!DataIds.IsValid(id))
            {
                errors.Add($"{at}: invalid effect id '{id}' (use lowercase letters, digits and '_').");
                return -1;
            }
            return effects.IndexOf(id);
        }

        private static bool TryParseDamageType(string name, out DamageType type)
        {
            foreach (DamageType t in DamageTypes.All)
            {
                if (string.Equals(t.ToString().ToLowerInvariant(), name, StringComparison.Ordinal))
                {
                    type = t;
                    return true;
                }
            }
            type = default;
            return false;
        }

        private static string DamageTypeNames()
        {
            var names = new List<string>();
            foreach (DamageType t in DamageTypes.All)
                names.Add(t.ToString().ToLowerInvariant());
            return string.Join(", ", names);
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
