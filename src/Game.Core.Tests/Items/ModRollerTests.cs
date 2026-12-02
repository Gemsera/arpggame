using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    public class ModRollerTests
    {
        private static string Mod(string id, string sources, string fields, string tiers)
            => "{'id': '" + id + "', 'sources': [" + sources + "], " + fields + ", 'tiers': [" + tiers + "]}";

        private const string Ring = "'spawn': [{'tag': 'ring', 'weight': 1000}]";

        private static readonly Dictionary<string, string> Folders = new Dictionary<string, string>
        {
            ["stats"] = "{'stats': [" +
                "{'id': 'life', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'armour', 'kind': 'flat', 'stage': 'defences'}," +
                "{'id': 'fire', 'kind': 'range', 'stage': 'offence'}]}",
            ["item_tags"] = "{'tags': ['belt', 'ring']}",
            ["item_classes"] = "{'classes': [{'id': 'ring', 'size': [1, 1]}]}",
            ["item_bases"] = "{'bases': [{'id': 'coral_ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1}]}",
            ["mod_tags"] = "{'tags': []}",
            ["mod_categories"] = "{'categories': {'life': 1}}",
            ["mods"] = "{'mods': [" + string.Join(",",
                Mod("flat_life", "'forge', 'drop'", "'categories': ['life'], " + Ring,
                    "{'level': 1, 'weight': 1000, 'grants': [{'stat': 'life', 'roll': [10, 19]}]}," +
                    "{'level': 20, 'weight': 500, 'grants': [{'stat': 'life', 'roll': [20, 34]}]}," +
                    "{'level': 50, 'weight': 100, 'grants': [{'stat': 'life', 'roll': [50, 60]}]}"),
                Mod("hybrid_life", "'forge'", "'categories': ['life'], " + Ring,
                    "{'level': 1, 'grants': [{'stat': 'life', 'roll': [1, 5]}, {'stat': 'armour', 'roll': [1, 5]}]}"),
                Mod("added_fire", "'forge'", Ring,
                    "{'level': 1, 'grants': [{'stat': 'fire', 'min': [1, 2], 'max': [3, 4]}]}"),
                Mod("drop_armour", "'drop'", Ring, "{'level': 1, 'grants': [{'stat': 'armour', 'roll': [1, 5]}]}"),
                Mod("sear_armour", "'sear'", Ring, "{'level': 1, 'grants': [{'stat': 'armour', 'value': 7}]}"),
                Mod("belt_armour", "'forge'", "'spawn': [{'tag': 'belt', 'weight': 1000}]",
                    "{'level': 1, 'grants': [{'stat': 'armour', 'roll': [1, 5]}]}"),
                Mod("blocked_armour", "'forge'", "'spawn': [{'tag': 'ring', 'weight': 0}]",
                    "{'level': 1, 'grants': [{'stat': 'armour', 'roll': [1, 5]}]}"),
                Mod("disabled_armour", "'forge'", Ring,
                    "{'level': 1, 'weight': 0, 'grants': [{'stat': 'armour', 'roll': [1, 5]}]}")) + "]}",
        };

        private GameData _data;

        [SetUp]
        public void SetUp()
        {
            _data = TestData.Load(Folders);
        }

        private int M(string id) => _data.Mods.GetIndex(id);

        private Item NewRing(int itemLevel = 60, int modCap = 6)
            => new Item(_data.ItemBases[0], itemLevel, modCap, _data.Mods, _data.ModCategories);

        private HashSet<string> RolledIds(Item item, ModSources sources, int trials, int seed = 1)
        {
            var random = new GameRandom((ulong)seed);
            var ids = new HashSet<string>();
            for (int i = 0; i < trials; i++)
            {
                Assert.That(ModRoller.TryRollMod(item, _data.Mods, sources, random, out RolledMod rolled), Is.True);
                ids.Add(_data.Mods[rolled.ModIndex].Id);
            }
            return ids;
        }

        // --- which mods ---

        [Test]
        public void ForgeOnly_SkipsOtherSources_UnspawnableAndDisabledMods()
        {
            HashSet<string> ids = RolledIds(NewRing(), ModSources.Forge, 500);

            Assert.That(ids, Is.EquivalentTo(new[] { "flat_life", "hybrid_life", "added_fire" }));
        }

        [Test]
        public void DropSource_IncludesDropOnlyMods()
        {
            HashSet<string> ids = RolledIds(NewRing(), ModSources.Drop, 200);

            Assert.That(ids, Is.EquivalentTo(new[] { "flat_life", "drop_armour" }));
        }

        [Test]
        public void SourcesCanBeCombined()
        {
            HashSet<string> ids = RolledIds(NewRing(), ModSources.Drop | ModSources.Sear, 300);

            Assert.That(ids, Does.Contain("sear_armour").And.Contain("drop_armour"));
            Assert.That(ids, Does.Not.Contain("hybrid_life"));
        }

        // --- which tier ---

        [Test]
        public void Tiers_AreLimitedByItemLevel()
        {
            var random = new GameRandom(2);
            var tiers = new HashSet<int>();
            Item item = NewRing(itemLevel: 30);
            for (int i = 0; i < 300; i++)
            {
                ModRoller.TryRollMod(item, _data.Mods, ModSources.Drop, random, out RolledMod rolled);
                if (rolled.ModIndex == M("flat_life"))
                    tiers.Add(rolled.TierIndex);
            }

            Assert.That(tiers, Is.EquivalentTo(new[] { 0, 1 }));
        }

        [Test]
        public void Tiers_FollowTierWeights()
        {
            // At item level 60 all three tiers are allowed: weights 1000 / 500 / 100.
            var random = new GameRandom(3);
            int[] counts = new int[3];
            int total = 0;
            Item item = NewRing();
            while (total < 8000)
            {
                ModRoller.TryRollMod(item, _data.Mods, ModSources.Drop, random, out RolledMod rolled);
                if (rolled.ModIndex != M("flat_life"))
                    continue;
                counts[rolled.TierIndex]++;
                total++;
            }

            Assert.That(counts[0] / (double)total, Is.EqualTo(1000.0 / 1600).Within(0.03));
            Assert.That(counts[2] / (double)total, Is.EqualTo(100.0 / 1600).Within(0.02));
        }

        // --- values ---

        [Test]
        public void Values_AreWholeNumbers_WithinTierBounds()
        {
            var random = new GameRandom(4);
            for (int i = 0; i < 500; i++)
            {
                RolledMod rolled = ModRoller.RollValues(_data.Mods, M("flat_life"), 1, random);
                float v = rolled.Values[0].Low;
                Assert.That(v, Is.InRange(20f, 34f));
                Assert.That(v, Is.EqualTo(MathF.Floor(v)));
            }
        }

        [Test]
        public void RangeValues_RollBothEnds()
        {
            var random = new GameRandom(5);
            for (int i = 0; i < 200; i++)
            {
                RolledValue v = ModRoller.RollValues(_data.Mods, M("added_fire"), 0, random).Values[0];
                Assert.That(v.Low, Is.InRange(1f, 2f));
                Assert.That(v.High, Is.InRange(3f, 4f));
            }
        }

        [Test]
        public void RollValues_OneValuePerGrant()
        {
            RolledMod rolled = ModRoller.RollValues(_data.Mods, M("hybrid_life"), 0, new GameRandom(6));

            Assert.That(rolled.ModIndex, Is.EqualTo(M("hybrid_life")));
            Assert.That(rolled.TierIndex, Is.EqualTo(0));
            Assert.That(rolled.Values, Has.Count.EqualTo(2));
        }

        [Test]
        public void RollValue_WholeBounds_AreInclusive()
        {
            var random = new GameRandom(7);
            bool sawLow = false, sawHigh = false;
            for (int i = 0; i < 1000; i++)
            {
                float v = ModRoller.RollValue(1f, 3f, random);
                sawLow |= v == 1f;
                sawHigh |= v == 3f;
            }
            Assert.That(sawLow && sawHigh, Is.True);
        }

        [Test]
        public void RollValue_DecimalBounds_UseHundredths()
        {
            var random = new GameRandom(8);
            for (int i = 0; i < 1000; i++)
            {
                float v = ModRoller.RollValue(0.5f, 1.5f, random);
                Assert.That(v, Is.InRange(0.5f, 1.5f));
                Assert.That(v * 100f, Is.EqualTo(MathF.Round(v * 100f)).Within(0.001f));
            }
        }

        [Test]
        public void RollValue_FixedAndBadBounds()
        {
            var random = new GameRandom(9);
            Assert.That(ModRoller.RollValue(7f, 7f, random), Is.EqualTo(7f));
            Assert.Throws<ArgumentException>(() => ModRoller.RollValue(5f, 4f, random));
        }

        // --- determinism ---

        [Test]
        public void SameSeed_SameMods()
        {
            Item a = NewRing(), b = NewRing();
            ModRoller.AddRandomMods(a, 3, _data.Mods, ModSources.Forge | ModSources.Drop, new GameRandom(42));
            ModRoller.AddRandomMods(b, 3, _data.Mods, ModSources.Forge | ModSources.Drop, new GameRandom(42));

            Assert.That(a.Mods, Has.Count.EqualTo(b.Mods.Count));
            for (int i = 0; i < a.Mods.Count; i++)
            {
                Assert.That(a.Mods[i].ModIndex, Is.EqualTo(b.Mods[i].ModIndex));
                Assert.That(a.Mods[i].TierIndex, Is.EqualTo(b.Mods[i].TierIndex));
                Assert.That(a.Mods[i].Values, Is.EqualTo(b.Mods[i].Values));
            }
        }

        // --- filling and limits ---

        [Test]
        public void AddRandomMods_StopsWhenNothingFits()
        {
            // Forge candidates: flat_life, hybrid_life (both "life", cap 1) and added_fire → at most 2.
            for (int seed = 0; seed < 20; seed++)
            {
                Item item = NewRing();
                int added = ModRoller.AddRandomMods(item, 5, _data.Mods, ModSources.Forge, new GameRandom((ulong)seed));

                Assert.That(added, Is.EqualTo(2));
                Assert.That(item.Mods, Has.Count.EqualTo(2));
            }
        }

        [Test]
        public void AddRandomMods_RespectsModCap()
        {
            Item item = NewRing(modCap: 1);
            Assert.That(ModRoller.AddRandomMods(item, 5, _data.Mods, ModSources.Forge, new GameRandom(10)), Is.EqualTo(1));
        }

        [Test]
        public void TryRollMod_FalseWhenFullOrNoCandidates()
        {
            var random = new GameRandom(11);

            Item full = NewRing(modCap: 0);
            Assert.That(ModRoller.TryRollMod(full, _data.Mods, ModSources.Forge, random, out RolledMod none), Is.False);
            Assert.That(none, Is.Null);

            Assert.That(ModRoller.TryRollMod(NewRing(), _data.Mods, ModSources.None, random, out _), Is.False);

            Item seared = NewRing();
            seared.AddMod(new RolledMod(M("sear_armour"), 0, new RolledValue(7f)));
            Assert.That(ModRoller.TryRollMod(seared, _data.Mods, ModSources.Sear, random, out _), Is.False);
        }

        [Test]
        public void TryRollMod_DoesNotChangeTheItem()
        {
            Item item = NewRing();
            ModRoller.TryRollMod(item, _data.Mods, ModSources.Forge, new GameRandom(12), out _);
            Assert.That(item.Mods, Is.Empty);
        }

        // --- replacement ---

        [Test]
        public void Replacement_FreesTheReplacedSlot()
        {
            // Mods: flat_life at 0, added_fire at 1. Replacing slot 0 can give either life mod,
            // never added_fire (its group is taken by slot 1).
            Item item = NewRing();
            item.AddMod(new RolledMod(M("flat_life"), 0, new RolledValue(12f)));
            item.AddMod(new RolledMod(M("added_fire"), 0, new RolledValue(1f, 3f)));

            var random = new GameRandom(13);
            var ids = new HashSet<string>();
            for (int i = 0; i < 300; i++)
            {
                Assert.That(ModRoller.TryRollReplacement(item, 0, _data.Mods, ModSources.Forge, random, out RolledMod rolled), Is.True);
                ids.Add(_data.Mods[rolled.ModIndex].Id);
            }

            Assert.That(ids, Is.EquivalentTo(new[] { "flat_life", "hybrid_life" }));
            Assert.That(item.Mods[0].ModIndex, Is.EqualTo(M("flat_life")), "the item is unchanged");
        }

        [Test]
        public void Replacement_WorksAtFullCap()
        {
            Item item = NewRing(modCap: 1);
            item.AddMod(new RolledMod(M("added_fire"), 0, new RolledValue(1f, 3f)));

            Assert.That(ModRoller.TryRollReplacement(item, 0, _data.Mods, ModSources.Forge, new GameRandom(14), out _), Is.True);
        }

        [Test]
        public void Replacement_BadIndex_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ModRoller.TryRollReplacement(NewRing(), 0, _data.Mods, ModSources.Forge, new GameRandom(15), out _));
        }

        // --- different replacement ---

        private Item LifeAndFire()
        {
            Item item = NewRing();
            item.AddMod(new RolledMod(M("flat_life"), 0, new RolledValue(12f)));
            item.AddMod(new RolledMod(M("added_fire"), 0, new RolledValue(1f, 3f)));
            return item;
        }

        [Test]
        public void DifferentReplacement_NeverRollsTheCurrentMod()
        {
            // Slot 0 (flat_life): fire's group is taken by slot 1, so only hybrid_life remains.
            Item item = LifeAndFire();
            var random = new GameRandom(17);
            for (int i = 0; i < 100; i++)
            {
                Assert.That(ModRoller.TryRollDifferentReplacement(item, 0, _data.Mods, ModSources.Forge, random, out RolledMod rolled), Is.True);
                Assert.That(rolled.ModIndex, Is.EqualTo(M("hybrid_life")));
            }
            Assert.That(ModRoller.HasDifferentReplacement(item, 0, _data.Mods, ModSources.Forge), Is.True);
        }

        [Test]
        public void DifferentReplacement_FalseWhenNothingElseFits()
        {
            // Slot 1 (added_fire): flat_life's group and the life category are taken by slot 0.
            Item item = LifeAndFire();

            Assert.That(ModRoller.HasDifferentReplacement(item, 1, _data.Mods, ModSources.Forge), Is.False);
            Assert.That(ModRoller.TryRollDifferentReplacement(item, 1, _data.Mods, ModSources.Forge, new GameRandom(18), out RolledMod rolled), Is.False);
            Assert.That(rolled, Is.Null);
        }

        [Test]
        public void DifferentReplacement_BadIndex_Throws()
        {
            Item item = LifeAndFire();
            Assert.Throws<ArgumentOutOfRangeException>(() => ModRoller.HasDifferentReplacement(item, 2, _data.Mods, ModSources.Forge));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ModRoller.TryRollDifferentReplacement(item, -1, _data.Mods, ModSources.Forge, new GameRandom(19), out _));
        }

        [Test]
        public void Nulls_Throw()
        {
            var random = new GameRandom(16);
            Item item = NewRing();
            Assert.Throws<ArgumentNullException>(() => ModRoller.TryRollMod(null, _data.Mods, ModSources.Forge, random, out _));
            Assert.Throws<ArgumentNullException>(() => ModRoller.TryRollMod(item, null, ModSources.Forge, random, out _));
            Assert.Throws<ArgumentNullException>(() => ModRoller.TryRollMod(item, _data.Mods, ModSources.Forge, null, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => ModRoller.AddRandomMods(item, -1, _data.Mods, ModSources.Forge, random));
        }
    }
}