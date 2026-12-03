using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Stats;
using Newtonsoft.Json.Linq;

namespace Game.Core.Monsters
{
    /// <summary>
    /// A stat grant from monster data, optionally scaled by a <see cref="MonsterLevelTable"/> column
    /// (<c>{ "stat": "maximum_life", "value": 60, "scale": "life" }</c>). Scaling multiplies a plain value, or both ends
    /// of a range, by the column's multiplier at the monster's level; per grants can't scale.
    /// </summary>
    public readonly struct MonsterGrant
    {
        public const int NoScale = -1;

        public StatGrant Grant { get; }

        /// <summary>The level table column this grant scales by, or <see cref="NoScale"/>.</summary>
        public int ScaleColumn { get; }

        public bool IsScaled => ScaleColumn != NoScale;

        public MonsterGrant(StatGrant grant, int scaleColumn = NoScale)
        {
            if (scaleColumn < NoScale)
                throw new ArgumentOutOfRangeException(nameof(scaleColumn), scaleColumn, "Not a column index or NoScale.");
            if (scaleColumn != NoScale && grant.Kind == StatGrantKind.Per)
                throw new ArgumentException("A per grant can't scale with level.", nameof(scaleColumn));
            Grant = grant;
            ScaleColumn = scaleColumn;
        }

        /// <summary>The grant as it is at a level: unchanged if it doesn't scale. Throws for a level the table doesn't have.</summary>
        public StatGrant At(MonsterLevelTable levels, int level)
        {
            if (!IsScaled)
                return Grant;
            if (levels == null)
                throw new ArgumentNullException(nameof(levels));

            double m = levels.Multiplier(level, ScaleColumn);
            switch (Grant.Kind)
            {
                case StatGrantKind.Range:
                    return StatGrant.Range(Grant.StatIndex, Scale(Grant.Value, m), Scale(Grant.Max, m));
                default:
                    return StatGrant.Plain(Grant.StatIndex, Scale(Grant.Value, m));
            }
        }

        /// <summary>Adds the grant, scaled for the level, to a collection under the given source.</summary>
        public void ApplyTo(StatCollection stats, StatSource source, MonsterLevelTable levels, int level)
            => At(levels, level).ApplyTo(stats, source);

        private static float Scale(float value, double multiplier) => (float)(StatFormula.Widen(value) * multiplier);

        public override string ToString() => IsScaled ? $"{Grant} × column {ScaleColumn}" : Grant.ToString();

        /// <summary>
        /// Reads an array of monster grants. With <paramref name="levels"/> a grant may have "scale" naming one of its
        /// columns; without (null), "scale" is an unknown property. Local and skill stats are refused: monster grants go
        /// into a monster's own collection. Bad grants are skipped and their errors added.
        /// </summary>
        internal static List<MonsterGrant> ReadArray(JArray array, string source, StatRegistry stats, MonsterLevelTable levels,
                                                     List<string> errors)
        {
            var result = new List<MonsterGrant>(array.Count);
            foreach (JToken token in array)
            {
                int errorsBefore = errors.Count;
                StatGrant? grant = levels == null
                    ? StatGrantReader.ReadOne(token, source, stats, errors, allowLocal: false, allowSkill: false)
                    : StatGrantReader.ReadOne(token, source, stats, errors, allowLocal: false, allowSkill: false, "scale");
                int column = NoScale;
                if (levels != null && token is JObject obj)
                    column = ReadScale(obj, grant, source, levels, errors);
                if (grant.HasValue && errors.Count == errorsBefore)
                    result.Add(new MonsterGrant(grant.Value, column));
            }
            return result;
        }

        private static int ReadScale(JObject obj, StatGrant? grant, string source, MonsterLevelTable levels, List<string> errors)
        {
            JToken t = obj["scale"];
            if (t == null || t.Type == JTokenType.Null)
                return NoScale;

            string at = DataJson.At(source, t);
            if (t.Type != JTokenType.String)
            {
                errors.Add($"{at}: 'scale' must be a monster level column (a string).");
                return NoScale;
            }
            string name = (string)t;
            if (levels.IsEmpty)
            {
                errors.Add($"{at}: 'scale' is '{name}', but there's no monster level table to scale by.");
                return NoScale;
            }
            if (!levels.TryGetColumn(name, out int column))
            {
                errors.Add($"{at}: unknown monster level column '{name}' in 'scale' (columns: {string.Join(", ", levels.Columns)}).");
                return NoScale;
            }
            if (grant.HasValue && grant.Value.Kind == StatGrantKind.Per)
            {
                errors.Add($"{at}: a per grant can't scale with level.");
                return NoScale;
            }
            return column;
        }
    }
}
