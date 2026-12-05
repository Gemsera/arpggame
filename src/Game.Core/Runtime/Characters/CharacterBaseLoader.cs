using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;
using Newtonsoft.Json.Linq;

namespace Game.Core.Characters
{
    /// <summary>What every character starts with: the base grants, and the radius of a character's body.</summary>
    public sealed class CharacterBaseData
    {
        /// <summary>Grants every character starts with: attributes, base pools, attribute bonuses.</summary>
        public IReadOnlyList<StatGrant> Grants { get; }

        /// <summary>
        /// The radius of a character's body on the ground (world units), what hits test against. 0 when data gives none,
        /// and then the combat rules' default applies (<see cref="Game.Core.Combat.BodyRules.RadiusOr"/>).
        /// </summary>
        public double BodyRadius { get; }

        internal CharacterBaseData(IReadOnlyList<StatGrant> grants, double bodyRadius)
        {
            Grants = grants;
            BodyRadius = bodyRadius;
        }
    }

    /// <summary>
    /// Loads the character base from files shaped like
    /// <code>
    /// { "grants": [ { "stat": "maximum_life", "value": 50 } ], "body_radius": 0.5 }
    /// </code>
    /// "grants" (required) are read like any grants file. "body_radius" (optional, world units, finite, above 0) is the
    /// radius of a character's body; it may appear in only one file. Files are read in path order. Reports every error
    /// from every file at once.
    /// </summary>
    public static class CharacterBaseLoader
    {
        private const string Domain = "Character";
        private static readonly string[] RootProperties = { "grants", "body_radius" };

        public static CharacterBaseData Load(IEnumerable<DataFile> files, StatRegistry stats)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));

            var sorted = new List<DataFile>(files);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));

            var errors = new List<string>();
            var grants = new List<StatGrant>();
            double bodyRadius = 0.0;
            string bodyRadiusSource = null;

            foreach (DataFile file in sorted)
            {
                string source = file.Path;
                if (!DataJson.TryParse(file.Text, source, errors, out JToken root))
                    continue;
                if (!(root is JObject obj))
                {
                    errors.Add($"{DataJson.At(source, root)}: root must be an object with a 'grants' array.");
                    continue;
                }

                foreach (JProperty p in obj.Properties())
                {
                    if (Array.IndexOf(RootProperties, p.Name) < 0)
                        errors.Add($"{DataJson.At(source, p)}: unknown property '{p.Name}'.");
                }

                if (obj["grants"] is JArray array)
                    grants.AddRange(StatGrantReader.ReadArray(array, source, stats, errors, allowLocal: false));
                else
                    errors.Add($"{DataJson.At(source, obj)}: 'grants' must be an array.");

                JToken radiusToken = obj["body_radius"];
                if (radiusToken == null || radiusToken.Type == JTokenType.Null)
                    continue;
                double radius = radiusToken.Type == JTokenType.Integer || radiusToken.Type == JTokenType.Float
                    ? (double)radiusToken
                    : double.NaN;
                if (!(radius > 0.0) || double.IsInfinity(radius))
                    errors.Add($"{DataJson.At(source, radiusToken)}: 'body_radius' must be a finite number greater than 0 (leave it out for the default).");
                else if (bodyRadiusSource != null)
                    errors.Add($"{DataJson.At(source, radiusToken)}: 'body_radius' is already set in {bodyRadiusSource}; set it in one file only.");
                else
                {
                    bodyRadius = radius;
                    bodyRadiusSource = source;
                }
            }

            if (errors.Count > 0)
                throw new DataLoadException(Domain, errors);
            return new CharacterBaseData(grants, bodyRadius);
        }
    }
}
