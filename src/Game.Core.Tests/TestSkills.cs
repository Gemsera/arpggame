using System.Collections.Generic;

namespace Game.Core.Tests
{
    /// <summary>
    /// Builds skill JSON for tests, in the single-quote style the tests use (turned into real JSON by their J helpers or
    /// <see cref="TestData.Load"/>), with sensible defaults for everything a test doesn't care about: the delivery object,
    /// the tags, weapon tags and one empty level. When the skill format changes, this is the one place to update.
    /// </summary>
    /// <remarks>
    /// The constants (<see cref="Melee"/>, <see cref="Projectile"/>, <see cref="OneEmptyLevel"/>) can go into
    /// <c>[TestCase]</c> strings too, since attribute arguments must be constants.
    /// </remarks>
    internal static class TestSkills
    {
        /// <summary>A valid melee delivery.</summary>
        public const string Melee = "{'type': 'melee', 'range': 1.5, 'arc_degrees': 90}";

        /// <summary>A valid projectile delivery.</summary>
        public const string Projectile = "{'type': 'projectile', 'speed': 10, 'radius': 0.5, 'max_distance': 20}";

        /// <summary>A level table with one level and no stats.</summary>
        public const string OneEmptyLevel = "[{'level': 1, 'stats': []}]";

        public const string AttackTags = "'attack', 'melee', 'physical'";
        public const string SpellTags = "'spell', 'projectile'";
        public const string MeleeWeapon = "'melee_weapon'";

        /// <summary>
        /// An attack skill. Defaults: tags attack, melee and physical; weapon tag melee_weapon; melee delivery; one empty
        /// level. <paramref name="stats"/> is the inside of the constant "stats" array (omitted when null);
        /// <paramref name="levels"/> is the whole "levels" array, e.g. from <see cref="Levels"/>.
        /// </summary>
        public static string Attack(string id, string tags = AttackTags, string weaponTags = MeleeWeapon, string delivery = Melee,
                                    string stats = null, string levels = OneEmptyLevel)
            => Skill(id, tags, delivery, weaponTags, stats, levels);

        /// <summary>A spell skill. Defaults: tags spell and projectile; projectile delivery; one empty level; no weapon tags.</summary>
        public static string Spell(string id, string tags = SpellTags, string delivery = Projectile, string stats = null,
                                   string levels = OneEmptyLevel)
            => Skill(id, tags, delivery, null, stats, levels);

        /// <summary>
        /// Any skill, part by part. A null part is left out (to test what's missing); <paramref name="extra"/> is added at
        /// the end as is, e.g. <c>", 'gem': 1"</c>. <paramref name="tags"/> and <paramref name="weaponTags"/> are the inside
        /// of their arrays.
        /// </summary>
        public static string Skill(string id, string tags, string delivery, string weaponTags = null, string stats = null,
                                   string levels = OneEmptyLevel, string extra = "")
        {
            var parts = new List<string>();
            if (id != null)
                parts.Add($"'id': '{id}'");
            if (tags != null)
                parts.Add($"'tags': [{tags}]");
            if (delivery != null)
                parts.Add($"'delivery': {delivery}");
            if (weaponTags != null)
                parts.Add($"'weapon_tags': [{weaponTags}]");
            if (stats != null)
                parts.Add($"'stats': [{stats}]");
            if (levels != null)
                parts.Add($"'levels': {levels}");
            return "{" + string.Join(", ", parts) + extra + "}";
        }

        /// <summary>
        /// A level table: one row per argument, numbered from 1, each argument the inside of that level's "stats" array
        /// (empty string for none). <c>Levels("", "{'stat': 'damage_effectiveness', 'value': 200}")</c>.
        /// </summary>
        public static string Levels(params string[] statsPerLevel)
        {
            var rows = new List<string>();
            for (int i = 0; i < statsPerLevel.Length; i++)
                rows.Add($"{{'level': {i + 1}, 'stats': [{statsPerLevel[i]}]}}");
            return "[" + string.Join(", ", rows) + "]";
        }

        /// <summary>A whole skills file: <c>{'skills': [ ... ]}</c>.</summary>
        public static string File(params string[] skills) => "{'skills': [" + string.Join(", ", skills) + "]}";
    }
}
