using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Data
{
    /// <summary>
    /// Catches local/global mix-ups in data: on armour and weapon bases, a grant of a global
    /// stat that has a local twin (armour while local_armour exists) should use the local id;
    /// on every other base (jewellery), local stats don't belong.
    /// </summary>
    /// <remarks>
    /// Global stats with no local twin (maximum_life on body armour, and later "with this
    /// weapon" stats) are allowed anywhere.
    /// </remarks>
    public class LocalStatDataTests
    {
        private const string LocalPrefix = "local_";

        /// <summary>Every mix-up in mods (on bases they can spawn on) and implicits, one line each.</summary>
        public static List<string> FindMixUps(GameData data)
        {
            var problems = new List<string>();
            bool hasArmourTag = data.ItemTags.TryGetIndex("armour", out int armourTag);
            bool hasWeaponTag = data.ItemTags.TryGetIndex("weapon", out int weaponTag);

            foreach (ItemBaseDefinition b in data.ItemBases.All)
            {
                bool equipment = (hasArmourTag && b.Tags.Contains(armourTag)) || (hasWeaponTag && b.Tags.Contains(weaponTag));

                foreach (StatGrant grant in b.Implicits)
                    Check(data.Stats, equipment, grant.StatIndex, $"implicit on '{b.Id}'", problems);

                foreach (ModDefinition mod in data.Mods.All)
                {
                    if (mod.SpawnWeightFor(b.Tags) <= 0)
                        continue;
                    foreach (ModTier tier in mod.Tiers)
                    {
                        foreach (StatRoll roll in tier.Rolls)
                            Check(data.Stats, equipment, roll.StatIndex, $"mod '{mod.Id}' on '{b.Id}'", problems);
                    }
                }
            }

            // The same mod can hit a stat on several tiers; report it once.
            return new List<string>(new SortedSet<string>(problems, System.StringComparer.Ordinal));
        }

        private static void Check(StatRegistry stats, bool equipment, int statIndex, string where, List<string> problems)
        {
            StatDefinition def = stats[statIndex];
            if (equipment && !def.IsLocal && stats.TryGetIndex(LocalPrefix + def.Id, out _))
                problems.Add($"{where} grants '{def.Id}'; armour and weapons use '{LocalPrefix + def.Id}'.");
            else if (!equipment && def.IsLocal)
                problems.Add($"{where} grants local stat '{def.Id}'; only armour and weapons have local stats.");
        }

        [Test]
        public void RepoData_HasNoLocalGlobalMixUps()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            Assert.That(FindMixUps(data), Is.Empty);
        }

        [Test]
        public void FindMixUps_ReportsBothDirections()
        {
            GameData data = TestData.Load(new Dictionary<string, string>
            {
                ["stats"] = "{'stats': [" +
                    "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}," +
                    "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
                    "{'id': 'local_armour', 'kind': 'flat', 'stage': 'defences', 'local': true, 'global_target': 'armour'}]}",
                ["item_tags"] = "{'tags': ['armour', 'ring']}",
                ["item_classes"] = "{'classes': [{'id': 'body_armour', 'size': [2, 3]}, {'id': 'ring', 'size': [1, 1]}]}",
                ["item_bases"] = "{'bases': [" +
                    "{'id': 'vest', 'class': 'body_armour', 'tags': ['armour'], 'drop_level': 1}," +
                    "{'id': 'ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1}]}",
                ["mod_tags"] = "{'tags': ['defence']}",
                ["mod_categories"] = "{'categories': {'life': 1}}",
                ["mods"] = "{'mods': [" +
                    Mod("global_armour_on_vest", "armour", "armour") + "," +
                    Mod("local_armour_on_ring", "ring", "local_armour") + "," +
                    Mod("good_vest", "armour", "local_armour") + "," +
                    Mod("good_ring", "ring", "armour") + "," +
                    Mod("life_on_vest", "armour", "life") +
                    "]}",
            });

            List<string> problems = FindMixUps(data);

            Assert.That(problems, Has.Count.EqualTo(2));
            Assert.That(problems, Has.Some.Contains("mod 'global_armour_on_vest' on 'vest' grants 'armour'"));
            Assert.That(problems, Has.Some.Contains("mod 'local_armour_on_ring' on 'ring' grants local stat 'local_armour'"));
        }

        private static string Mod(string id, string spawnTag, string stat)
            => "{'id': '" + id + "', 'sources': ['drop'], 'spawn': [{'tag': '" + spawnTag + "', 'weight': 100}], " +
               "'tiers': [{'level': 1, 'grants': [{'stat': '" + stat + "', 'roll': [1, 2]}]}]}";
    }
}
