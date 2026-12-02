using System.Collections.Generic;
using Game.Core.Crafting;
using Game.Core.Data;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Crafting
{
    public class TemperTests
    {
        // life tiers: 0 (lvl 1), 1 (lvl 20), 2 (lvl 40, weight 0 = disabled), 3 (lvl 50).
        private static Dictionary<string, string> Folders(string odds) => new Dictionary<string, string>
        {
            ["stats"] = "{'stats': [{'id': 'life', 'kind': 'flat', 'stage': 'defences'}]}",
            ["item_tags"] = "{'tags': ['ring']}",
            ["item_classes"] = "{'classes': [{'id': 'ring', 'size': [1, 1]}]}",
            ["item_bases"] = "{'bases': [{'id': 'ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1}]}",
            ["mods"] = "{'mods': [" +
                "{'id': 'life', 'sources': ['forge', 'drop'], 'spawn': [{'tag': 'ring', 'weight': 1000}], 'tiers': [" +
                "  {'level': 1, 'grants': [{'stat': 'life', 'roll': [10, 19]}]}," +
                "  {'level': 20, 'grants': [{'stat': 'life', 'roll': [20, 34]}]}," +
                "  {'level': 40, 'weight': 0, 'grants': [{'stat': 'life', 'roll': [35, 40]}]}," +
                "  {'level': 50, 'grants': [{'stat': 'life', 'roll': [41, 60]}]}]}," +
                "{'id': 'drop_only', 'sources': ['drop'], 'spawn': [{'tag': 'ring', 'weight': 1000}], 'tiers': [" +
                "  {'level': 1, 'grants': [{'stat': 'life', 'roll': [1, 9]}]}," +
                "  {'level': 10, 'grants': [{'stat': 'life', 'roll': [10, 19]}]}]}," +
                "{'id': 'single', 'sources': ['forge'], 'spawn': [{'tag': 'ring', 'weight': 1000}], 'tiers': [" +
                "  {'level': 1, 'grants': [{'stat': 'life', 'roll': [1, 2]}]}]}]}",
            ["crafting"] = odds == null ? null : "{'temper': " + odds + "}",
        };

        private const string AlwaysSucceed = "{'success': 1, 'fail': 0, 'drop': 0}";
        private const string AlwaysFail = "{'success': 0, 'fail': 1, 'drop': 0}";
        private const string AlwaysDrop = "{'success': 0, 'fail': 0, 'drop': 1}";

        private GameData _data;

        private void Load(string odds)
        {
            Dictionary<string, string> folders = Folders(odds);
            if (odds == null)
                folders.Remove("crafting");
            _data = TestData.Load(folders);
        }

        private int M(string id) => _data.Mods.GetIndex(id);

        private Item Ring(int itemLevel, params (string id, int tier)[] mods)
        {
            var item = new Item(_data.ItemBases[0], itemLevel, 6, _data.Mods, _data.ModCategories);
            var random = new GameRandom(3);
            foreach ((string id, int tier) in mods)
                item.AddMod(ModRoller.RollValues(_data.Mods, M(id), tier, random));
            return item;
        }

        private CraftResult Temper(Item item, ulong seed = 1, int? target = null)
            => OrbCrafting.Apply(item, Orb.Temper, _data.Mods, _data.OrbSettings, new GameRandom(seed), target);

        private string Refusal(Item item, int? target = null)
        {
            Assert.That(OrbCrafting.CanApply(item, Orb.Temper, _data.Mods, _data.OrbSettings, target, out string reason), Is.False);
            return reason;
        }

        // --- success ---

        [Test]
        public void Success_RaisesToNextTier_WithNewValues()
        {
            Load(AlwaysSucceed);
            Item item = Ring(60, ("life", 0));

            CraftResult result = Temper(item);

            Assert.That(result.Orb, Is.EqualTo(Orb.Temper));
            Assert.That(result.Outcome, Is.EqualTo(CraftOutcome.Changed));
            Assert.That(result.OldMod.TierIndex, Is.EqualTo(0));
            Assert.That(result.NewMod.TierIndex, Is.EqualTo(1));
            Assert.That(result.NewMod.Values[0].Low, Is.InRange(20f, 34f));
            Assert.That(item.Mods[0], Is.SameAs(result.NewMod));
        }

        [Test]
        public void Success_SkipsDisabledTiers()
        {
            Load(AlwaysSucceed);
            Item item = Ring(60, ("life", 1));

            Assert.That(Temper(item).NewMod.TierIndex, Is.EqualTo(3));
        }

        [Test]
        public void ItemLevel_CapsTheTier()
        {
            // At item level 30 the next usable tier (3, level 50) is too high.
            Load(AlwaysSucceed);
            Item item = Ring(30, ("life", 1));

            Assert.That(Refusal(item, 0), Does.Contain("'life' is already at the highest tier this item allows"));
        }

        [Test]
        public void TopTier_IsRefused()
        {
            Load(AlwaysSucceed);
            Item item = Ring(60, ("life", 3), ("single", 0));

            Assert.That(Refusal(item, 0), Does.Contain("highest tier"));
            Assert.That(Refusal(item), Does.Contain("No mod on the item can be changed by Temper"));
        }

        [Test]
        public void RandomTarget_OnlyHitsModsThatCanRise()
        {
            Load(AlwaysSucceed);
            for (ulong seed = 0; seed < 30; seed++)
            {
                Item item = Ring(60, ("single", 0), ("life", 0));
                Assert.That(Temper(item, seed).ModPosition, Is.EqualTo(1));
            }
        }

        // --- fail ---

        [Test]
        public void Fail_ChangesNothing()
        {
            Load(AlwaysFail);
            Item item = Ring(60, ("life", 1));
            RolledMod before = item.Mods[0];

            CraftResult result = Temper(item);

            Assert.That(result.Outcome, Is.EqualTo(CraftOutcome.Failed));
            Assert.That(result.NewMod, Is.SameAs(before));
            Assert.That(item.Mods[0], Is.SameAs(before));
        }

        // --- drop ---

        [Test]
        public void Drop_LowersOneTier_WithNewValues()
        {
            Load(AlwaysDrop);
            Item item = Ring(60, ("life", 1));

            CraftResult result = Temper(item);

            Assert.That(result.Outcome, Is.EqualTo(CraftOutcome.Dropped));
            Assert.That(result.NewMod.TierIndex, Is.EqualTo(0));
            Assert.That(result.NewMod.Values[0].Low, Is.InRange(10f, 19f));
            Assert.That(item.Mods[0], Is.SameAs(result.NewMod));
        }

        [Test]
        public void Drop_AtLowestTier_CountsAsFail()
        {
            Load(AlwaysDrop);
            Item item = Ring(60, ("life", 0));
            RolledMod before = item.Mods[0];

            CraftResult result = Temper(item);

            Assert.That(result.Outcome, Is.EqualTo(CraftOutcome.Failed));
            Assert.That(item.Mods[0], Is.SameAs(before));
        }

        // --- odds ---

        [Test]
        public void Outcomes_FollowTheOdds()
        {
            Load("{'success': 50, 'fail': 35, 'drop': 15}");
            var counts = new Dictionary<CraftOutcome, int>
            {
                [CraftOutcome.Changed] = 0,
                [CraftOutcome.Failed] = 0,
                [CraftOutcome.Dropped] = 0,
            };
            for (ulong seed = 0; seed < 4000; seed++)
                counts[Temper(Ring(60, ("life", 1)), seed).Outcome]++;

            Assert.That(counts[CraftOutcome.Changed] / 4000.0, Is.EqualTo(0.50).Within(0.03));
            Assert.That(counts[CraftOutcome.Failed] / 4000.0, Is.EqualTo(0.35).Within(0.03));
            Assert.That(counts[CraftOutcome.Dropped] / 4000.0, Is.EqualTo(0.15).Within(0.03));
        }

        // --- other rules ---

        [Test]
        public void UncraftableMods_CanBeTempered_AndAreKept()
        {
            Load(AlwaysSucceed);
            Item item = Ring(60, ("drop_only", 0));

            Assert.That(OrbCrafting.CouldLoseUncraftableMod(item, Orb.Temper, _data.Mods, _data.OrbSettings, null), Is.False);

            CraftResult result = Temper(item);

            Assert.That(result.NewMod.ModIndex, Is.EqualTo(M("drop_only")));
            Assert.That(result.NewMod.TierIndex, Is.EqualTo(1));
            Assert.That(result.LostUncraftableMod, Is.False);
        }

        [Test]
        public void WithoutOdds_TemperIsRefused()
        {
            Load(null);
            Item item = Ring(60, ("life", 0));

            Assert.That(Refusal(item), Does.Contain("Temper odds weren't loaded"));
            Assert.That(OrbCrafting.CanApply(item, Orb.Temper, _data.Mods, null, out string reason), Is.False);
            Assert.That(reason, Does.Contain("Temper odds weren't loaded"));
        }

        [Test]
        public void SameSeed_SameResult()
        {
            Load("{'success': 50, 'fail': 35, 'drop': 15}");
            CraftResult a = Temper(Ring(60, ("life", 1)), 42);
            CraftResult b = Temper(Ring(60, ("life", 1)), 42);

            Assert.That(a.Outcome, Is.EqualTo(b.Outcome));
            Assert.That(a.NewMod.TierIndex, Is.EqualTo(b.NewMod.TierIndex));
            Assert.That(a.NewMod.Values, Is.EqualTo(b.NewMod.Values));
        }
    }
}