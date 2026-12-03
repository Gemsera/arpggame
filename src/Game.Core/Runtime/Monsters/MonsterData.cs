using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Loot;
using Newtonsoft.Json.Linq;

namespace Game.Core.Monsters
{
    /// <summary>JSON helpers shared by the monster loaders.</summary>
    internal static class MonsterData
    {
        /// <summary>Rarity ids by <see cref="MonsterRarity"/>, the same names data/drop_rates uses.</summary>
        public static readonly string[] RarityIds = { "normal", "magic", "rare", "unique" };

        public static void CheckProperties(JObject obj, string[] allowed, string source, List<string> errors)
        {
            foreach (JProperty p in obj.Properties())
            {
                if (Array.IndexOf(allowed, p.Name) < 0)
                    errors.Add($"{DataJson.At(source, p)}: unknown property '{p.Name}'.");
            }
        }

        /// <summary>A finite JSON number as a double.</summary>
        public static bool TryGetNumber(JToken t, out double value)
        {
            value = 0.0;
            if (t == null || (t.Type != JTokenType.Integer && t.Type != JTokenType.Float))
                return false;
            value = (double)t;
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
