using System.Collections.Generic;
using System.Linq;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Tests.Characters;

namespace Game.Core.Tests.Dev
{
    /// <summary>
    /// Data for the dev command and RollItem tests: the inventory fixture's bases, stats and containers, plus a ring that
    /// drops from level 30 (high_ring: bases are sorted by id, and it comes before every other 1x1 base, so it is the
    /// first 1x1 base that can drop), a ring that needs 15
    /// strength (mid_ring: a witch's 20 is enough until a negative bonus), six drop mods for rings
    /// (so a rare can roll 3 to 6), and drop rates whose most mods and highest cap are both 6.
    /// </summary>
    internal static class DevTestData
    {
        private static string RingMod(string id)
            => "{'id': '" + id + "', 'sources': ['drop'], 'spawn': [{'tag': 'ring', 'weight': 1000}]," +
               " 'tiers': [{'level': 1, 'grants': [{'stat': 'life', 'roll': [1, 9]}]}]}";

        public static Dictionary<string, string> Folders()
        {
            var folders = new Dictionary<string, string>(InventoryFixture.Folders);
            folders["item_bases"] = folders["item_bases"].Replace(
                "{'bases': [",
                "{'bases': [{'id': 'high_ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 30}," +
                "{'id': 'mid_ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1, 'requirements': {'strength': 15}},");
            folders["mods"] = "{'mods': [" +
                string.Join(",", Enumerable.Range(1, 6).Select(i => RingMod("ring_mod_" + i))) + "]}";
            folders["drop_rates"] = "{'monster_rarities': {" +
                "'normal': {'items': 1.5, 'mod_counts': [3, 1]}," +
                "'magic': {'items': 1, 'mod_counts': [0, 1, 1]}," +
                "'rare': {'items': 2, 'mod_counts': [0, 0, 0, 1, 1, 1, 1]}," +
                "'unique': {'items': 0, 'mod_counts': [1]}}," +
                " 'mod_caps': [0, 0, 0, 1, 1, 1, 1]," +
                " 'max_quantity_bonus': 100, 'max_rarity_bonus': 100}";
            return folders;
        }

        public static GameData Load() => TestData.Load(Folders());

        public static ItemBaseDefinition Base(GameData data, string id) => data.ItemBases[data.ItemBases.GetIndex(id)];
    }
}
