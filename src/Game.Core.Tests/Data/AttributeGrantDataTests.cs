using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Data
{
    /// <summary>
    /// The requirement check assumes no item lowers an attribute (see <see cref="RequirementResolver"/>).
    /// Fails on any item grant (implicit or mod roll) that can be negative on strength, dexterity or
    /// intelligence, or on an increased or more stat that targets one of them.
    /// </summary>
    public class AttributeGrantDataTests
    {
        private static readonly string[] AttributeIds =
            { RequirementResolver.StrengthStat, RequirementResolver.DexterityStat, RequirementResolver.IntelligenceStat };

        /// <summary>Every item grant that could lower an attribute, one line each.</summary>
        public static List<string> FindAttributeLowering(GameData data)
        {
            var attributes = new List<int>();
            foreach (string id in AttributeIds)
            {
                if (data.Stats.TryGetIndex(id, out int index))
                    attributes.Add(index);
            }

            var problems = new List<string>();
            foreach (ItemBaseDefinition b in data.ItemBases.All)
            {
                foreach (StatGrant grant in b.Implicits)
                {
                    if (grant.Value < 0f && AffectsAttribute(data.Stats[grant.StatIndex], attributes))
                        problems.Add($"implicit on '{b.Id}' lowers an attribute: '{data.Stats[grant.StatIndex].Id}' {grant.Value}.");
                }
            }

            foreach (ModDefinition mod in data.Mods.All)
            {
                for (int t = 0; t < mod.Tiers.Count; t++)
                {
                    foreach (StatRoll roll in mod.Tiers[t].Rolls)
                    {
                        if (roll.LowFrom < 0f && AffectsAttribute(data.Stats[roll.StatIndex], attributes))
                            problems.Add($"mod '{mod.Id}' tier {t} can lower an attribute: '{data.Stats[roll.StatIndex].Id}' from {roll.LowFrom}.");
                    }
                }
            }
            return problems;
        }

        /// <summary>The stat is an attribute, or an increased or more stat that targets one.</summary>
        private static bool AffectsAttribute(StatDefinition def, List<int> attributes)
        {
            if (attributes.Contains(def.Index))
                return true;
            if (def.Kind != StatKind.Increased && def.Kind != StatKind.More)
                return false;
            foreach (int target in def.TargetIndices)
            {
                if (attributes.Contains(target))
                    return true;
            }
            return false;
        }

        [Test]
        public void RepoData_NoItemLowersAnAttribute()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            Assert.That(FindAttributeLowering(data), Is.Empty);
        }

        [Test]
        public void FindAttributeLowering_CatchesFlatIncreasedAndMore()
        {
            GameData data = TestData.Load(new Dictionary<string, string>
            {
                ["stats"] = "{'stats': [" +
                    "{'id': 'strength', 'kind': 'flat', 'stage': 'attributes'}," +
                    "{'id': 'dexterity', 'kind': 'flat', 'stage': 'attributes'}," +
                    "{'id': 'intelligence', 'kind': 'flat', 'stage': 'attributes'}," +
                    "{'id': 'dexterity_inc', 'kind': 'increased', 'stage': 'attributes', 'target': 'dexterity'}," +
                    "{'id': 'intelligence_more', 'kind': 'more', 'stage': 'attributes', 'target': 'intelligence'}," +
                    "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}]}",
                ["item_tags"] = "{'tags': ['ring']}",
                ["item_classes"] = "{'classes': [{'id': 'ring', 'size': [1, 1]}]}",
                ["item_bases"] = "{'bases': [" +
                    "{'id': 'cursed_ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1, 'implicits': [{'stat': 'intelligence_more', 'value': -10}]}," +
                    "{'id': 'fine_ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1, 'implicits': [{'stat': 'strength', 'value': 10}]}]}",
                ["mods"] = "{'mods': [" +
                    Mod("minus_strength", "{'stat': 'strength', 'roll': [-10, -5]}") + "," +
                    Mod("minus_dex_inc", "{'stat': 'dexterity_inc', 'roll': [-20, 10]}") + "," +
                    Mod("minus_life", "{'stat': 'life', 'roll': [-10, -5]}") + "," +
                    Mod("plus_strength", "{'stat': 'strength', 'roll': [5, 10]}") +
                    "]}",
            });

            List<string> problems = FindAttributeLowering(data);

            Assert.That(problems, Has.Count.EqualTo(3));
            Assert.That(problems, Has.Some.Contains("implicit on 'cursed_ring' lowers an attribute: 'intelligence_more' -10"));
            Assert.That(problems, Has.Some.Contains("mod 'minus_strength'"));
            Assert.That(problems, Has.Some.Contains("mod 'minus_dex_inc'"));
        }

        private static string Mod(string id, string grant)
            => "{'id': '" + id + "', 'sources': ['drop'], 'spawn': [{'tag': 'ring', 'weight': 100}], " +
               "'tiers': [{'level': 1, 'grants': [" + grant + "]}]}";
    }
}
