using System.Collections.Generic;
using System.Linq;
using Game.Core.Data;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    /// <summary>ItemTooltip: structured tooltip lines with requirement colours, rarity from the snapshot, inactive state.</summary>
    public class ItemTooltipTests
    {
        private GameData _data = null!;

        [SetUp]
        public void SetUp() => _data = TestData.Load(ItemSnapshotTests.Folders);

        private Item New(string baseId)
            => new Item(_data.ItemBases[_data.ItemBases.GetIndex(baseId)], 30, 6, _data.Mods, _data.ModCategories);

        private RolledMod Rolled(string mod, int tier, params RolledValue[] values)
            => new RolledMod(_data.Mods.GetIndex(mod), tier, values);

        private static List<TooltipLineKind> Kinds(IReadOnlyList<TooltipLine> lines) => lines.Select(l => l.Kind).ToList();

        [Test]
        public void AnIdentifiedMagicRing_InOrder()
        {
            Item ring = New("coral_ring");
            ring.AddMod(Rolled("flat_life", 1, new RolledValue(25)));

            IReadOnlyList<TooltipLine> lines = ItemTooltip.Lines(ring, ring.Rarity, _data.Mods);

            Assert.That(Kinds(lines), Is.EqualTo(new[]
            {
                TooltipLineKind.Title, TooltipLineKind.ItemLevel, TooltipLineKind.Implicit, TooltipLineKind.Mod,
            }));
            Assert.That(lines[0].Text, Is.EqualTo("coral_ring (Magic)"));
            Assert.That(lines[1].Text, Is.EqualTo("item level 30"));
            Assert.That(lines[2].Text, Is.EqualTo("life: 20"));
            Assert.That(lines[3].Text, Is.EqualTo(ItemText.Mod(ring.Mods[0], _data.Mods)));
        }

        [Test]
        public void Requirements_OneLineEach_MetOrUnmet()
        {
            Item vest = New("plate_vest"); // level 10, 30 strength

            var lines = ItemTooltip.Lines(vest, vest.Rarity, _data.Mods, new CharacterAttributes(12, 25, 0, 0));
            var reqs = lines.Where(l => l.Kind == TooltipLineKind.RequirementMet || l.Kind == TooltipLineKind.RequirementUnmet).ToList();

            Assert.That(reqs, Has.Count.EqualTo(2));
            Assert.That(reqs[0].Kind, Is.EqualTo(TooltipLineKind.RequirementMet));
            Assert.That(reqs[0].Text, Is.EqualTo("requires level 10"));
            Assert.That(reqs[1].Kind, Is.EqualTo(TooltipLineKind.RequirementUnmet));
            Assert.That(reqs[1].Text, Is.EqualTo("requires 30 strength"));
        }

        [Test]
        public void Requirements_WithNothingToCompare_AreAllMet()
        {
            Item vest = New("plate_vest");

            var lines = ItemTooltip.Lines(vest, vest.Rarity, _data.Mods);

            Assert.That(lines.Count(l => l.Kind == TooltipLineKind.RequirementMet), Is.EqualTo(2));
            Assert.That(lines.Any(l => l.Kind == TooltipLineKind.RequirementUnmet), Is.False);
        }

        [Test]
        public void Properties_ModifiedOnesAreMarked()
        {
            Item plain = New("plate_vest");
            Item crafted = New("plate_vest");
            crafted.AddMod(Rolled("inc_armour", 0, new RolledValue(50)));

            TooltipLine plainArmour = ItemTooltip.Lines(plain, plain.Rarity, _data.Mods).Single(l => l.Text.StartsWith("local_armour"));
            TooltipLine craftedArmour = ItemTooltip.Lines(crafted, crafted.Rarity, _data.Mods).Single(l => l.Text.StartsWith("local_armour"));

            Assert.That(plainArmour.Kind, Is.EqualTo(TooltipLineKind.Property));
            Assert.That(plainArmour.Text, Is.EqualTo("local_armour: 100"));
            Assert.That(craftedArmour.Kind, Is.EqualTo(TooltipLineKind.ModifiedProperty));
            Assert.That(craftedArmour.Text, Is.EqualTo("local_armour: 150"));
        }

        [Test]
        public void AClientCopyOfAnUnidentifiedRare_ShowsTheGivenRarity_AndUnidentified()
        {
            // What the client builds from an unidentified snapshot: no mods, unidentified.
            Item copy = New("coral_ring");
            copy.MarkUnidentified();

            var lines = ItemTooltip.Lines(copy, ItemRarity.Rare, _data.Mods);

            Assert.That(lines[0].Text, Is.EqualTo("coral_ring (Rare, unidentified)"));
            Assert.That(lines.Last().Kind, Is.EqualTo(TooltipLineKind.Unidentified));
            Assert.That(lines.Last().Text, Is.EqualTo(ItemText.UnidentifiedLine));
            Assert.That(lines.Any(l => l.Kind == TooltipLineKind.Mod), Is.False);
        }

        [Test]
        public void AnUnidentifiedItemOnTheServer_NeverShowsItsMods()
        {
            Item ring = New("coral_ring");
            ring.AddMod(Rolled("flat_life", 1, new RolledValue(25)));
            ring.MarkUnidentified();

            var lines = ItemTooltip.Lines(ring, ring.Rarity, _data.Mods);

            Assert.That(lines.Any(l => l.Kind == TooltipLineKind.Mod), Is.False);
            Assert.That(lines.Count(l => l.Kind == TooltipLineKind.Unidentified), Is.EqualTo(1));
        }

        [Test]
        public void ANormalItem_HasNoModLines()
        {
            Item ring = New("coral_ring");

            var lines = ItemTooltip.Lines(ring, ring.Rarity, _data.Mods);

            Assert.That(lines.Any(l => l.Kind == TooltipLineKind.Mod || l.Kind == TooltipLineKind.Unidentified), Is.False);
            Assert.That(lines[0].Text, Is.EqualTo("coral_ring (Normal)"));
        }

        [Test]
        public void AnInactiveItem_SaysSo_RightAfterTheTitle()
        {
            Item vest = New("plate_vest");

            var lines = ItemTooltip.Lines(vest, vest.Rarity, _data.Mods, new CharacterAttributes(12, 20, 0, 0), inactive: true);

            Assert.That(lines[1].Kind, Is.EqualTo(TooltipLineKind.Inactive));
            Assert.That(lines[1].Text, Is.EqualTo(ItemTooltip.InactiveLine));
        }
    }
}
