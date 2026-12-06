using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Dev;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Dev
{
    /// <summary>
    /// The dev commands, run on a witch (20 of every attribute) with <see cref="DevTestData"/>. Every refusal must come back
    /// as an error result whose text says what was wrong, and leave the character unchanged.
    /// </summary>
    public class DevCommandsTests
    {
        /// <summary>Records drops and forgotten items; can refuse drops or throw.</summary>
        private sealed class FakeWorld : IDevWorld
        {
            public readonly List<Item> Dropped = new List<Item>();
            public readonly List<Item> Forgotten = new List<Item>();
            public string? RefuseWith;
            public bool Throw;

            public bool TryDropAtFeet(Item item, out string error)
            {
                if (Throw)
                    throw new InvalidOperationException("boom");
                if (RefuseWith != null)
                {
                    error = RefuseWith;
                    return false;
                }
                Dropped.Add(item);
                error = null!;
                return true;
            }

            public void Forget(Item item) => Forgotten.Add(item);
        }

        private GameData _data = null!;
        private Character _witch = null!;
        private FakeWorld _world = null!;
        private DevContext _context = null!;

        [SetUp]
        public void SetUp()
        {
            _data = DevTestData.Load();
            _witch = new Character(_data, "witch", 1);
            _world = new FakeWorld();
            _context = new DevContext(_witch, _data, new GameRandom(12345, 3), _world);
        }

        private DevResult Run(string line) => DevCommands.Run(line, _context);

        private DevResult Ok(string line)
        {
            DevResult r = Run(line);
            Assert.That(r.Ok, Is.True, $"'{line}' should work: {r}");
            return r;
        }

        private string Error(string line)
        {
            DevResult r = Run(line);
            Assert.That(r.Ok, Is.False, $"'{line}' should be refused: {r}");
            Assert.That(r.Lines, Has.Count.EqualTo(1));
            return r.Lines[0];
        }

        private Item New(string baseId) => new Item(DevTestData.Base(_data, baseId), 1, 6, _data.Mods, _data.ModCategories);

        private SlotRef Slot(string slotId) => _data.Containers.FindSlot("equipment", slotId);

        private void Equip(string baseId, string slotId)
        {
            EquipResult r = _witch.Equip(Slot(slotId), New(baseId));
            Assert.That(r.Succeeded, Is.True, $"{baseId} should equip ({r.Failure})");
        }

        private Item OnlyBackpackItem()
        {
            Assert.That(_witch.Inventory.Items, Has.Count.EqualTo(1));
            return _witch.Inventory.Items[0].Item;
        }

        private int Cells => _witch.Inventory.Width * _witch.Inventory.Height;

        // --- give ---

        [Test]
        public void Give_RollsTheItemIntoTheBackpack_Identified()
        {
            DevResult r = Ok("give life_ring rare");

            Item ring = OnlyBackpackItem();
            Assert.That(ring.Base.Id, Is.EqualTo("life_ring"));
            Assert.That(ring.Rarity, Is.EqualTo(ItemRarity.Rare));
            Assert.That(ring.IsIdentified, Is.True);
            Assert.That(r.Lines.Single(), Is.EqualTo($"gave life_ring (Rare, {ring.Mods.Count} mods, item level 1) at (0, 0)"));
        }

        [Test]
        public void Give_DefaultsToNormal()
        {
            Ok("give life_ring");
            Assert.That(OnlyBackpackItem().Mods, Is.Empty);
        }

        [Test]
        public void Give_Unid_MakesItUnidentified_AndSaysSo()
        {
            DevResult r = Ok("give life_ring magic unid");

            Assert.That(OnlyBackpackItem().IsIdentified, Is.False);
            Assert.That(r.Lines.Single(), Does.Contain(", unidentified)"));
        }

        [Test]
        public void Give_ItemLevel_IsTheCharactersLevel_RaisedToTheBasesDropLevel_UnlessGiven()
        {
            _witch.SetLevel(5);
            Ok("give high_ring");                      // drops from 30
            Ok("give life_ring");                      // drops from 1
            Ok("give high_ring ilvl 7");               // asked for
            _witch.SetLevel(40);
            Ok("give high_ring");

            int[] levels = _witch.Inventory.Items.Select(p => p.Item.ItemLevel).ToArray();
            Assert.That(levels, Is.EqualTo(new[] { 30, 5, 7, 40 }));
        }

        [Test]
        public void Give_ABaseThatCantHoldTheMods_SaysFewerRolled()
        {
            DevResult r = Ok("give plain_vest rare");

            Assert.That(r.Lines.Single(),
                Is.EqualTo("gave plain_vest (Normal, 0 mods, item level 1) at (0, 0); only 0 mods could roll on this base"));
            Assert.That(Ok("drop plain_vest magic").Lines.Single(),
                Is.EqualTo("dropped plain_vest (Normal, 0 mods, item level 1) at your feet; only 0 mods could roll on this base"));
        }

        [Test]
        public void Give_Errors_SayWhatWasWrong_AndChangeNothing()
        {
            Assert.That(Error("give"), Is.EqualTo("give needs a base id, e.g. 'give iron_ring rare'"));
            Assert.That(Error("give nope"), Is.EqualTo("unknown base 'nope'"));
            Assert.That(Error("give life_ring shiny"), Is.EqualTo("unknown option 'shiny' (expected normal, magic, rare, unid or ilvl N)"));
            Assert.That(Error("give life_ring ilvl 0"), Is.EqualTo("'ilvl' needs a number from 1 to 100; got '0'"));
            Assert.That(_witch.Inventory.Count, Is.Zero);
        }

        [Test]
        public void Give_WithNoRoom_IsRefused_AndNothingIsDropped()
        {
            Ok("fill");

            Assert.That(Error("give great_sword"), Is.EqualTo("no room in the backpack for great_sword (2x4)"));
            Assert.That(Error("give life_ring rare"), Is.EqualTo("no room in the backpack for life_ring (1x1)"));
            Assert.That(_witch.Inventory.Count, Is.EqualTo(Cells));
            Assert.That(_world.Dropped, Is.Empty);
        }

        // --- drop ---

        [Test]
        public void Drop_HandsTheItemToTheWorld_NotTheBackpack()
        {
            DevResult r = Ok("drop life_ring magic");

            Assert.That(_world.Dropped, Has.Count.EqualTo(1));
            Item ring = _world.Dropped[0];
            Assert.That(ring.Rarity, Is.EqualTo(ItemRarity.Magic));
            Assert.That(_witch.Inventory.Count, Is.Zero);
            Assert.That(r.Lines.Single(), Does.StartWith("dropped life_ring (Magic, ").And.EndsWith(" at your feet"));
        }

        [Test]
        public void Drop_RefusedByTheWorld_GivesItsReason()
        {
            _world.RefuseWith = "too many items on the ground";

            Assert.That(Error("drop life_ring"), Is.EqualTo("couldn't drop life_ring: too many items on the ground"));
        }

        [Test]
        public void ACommandThatThrows_IsAnsweredWithTheError_NotThrown()
        {
            _world.Throw = true;

            Assert.That(Error("drop life_ring"), Is.EqualTo("drop failed: boom"));
        }

        // --- level ---

        [Test]
        public void Level_SetsIt_AndReportsItemsThatTurnOffAndOn()
        {
            Assert.That(Ok("level 10").Lines, Is.EqualTo(new[] { "level 10 (was 1)" }));
            Equip("level_vest", "body_armour");

            Assert.That(Ok("level 1").Lines, Is.EqualTo(new[] { "level 1 (was 10)", "now inactive: level_vest (body_armour)" }));
            Assert.That(_witch.Level, Is.EqualTo(1));
            Assert.That(Ok("LEVEL 12").Lines, Is.EqualTo(new[] { "level 12 (was 1)", "now active again: level_vest (body_armour)" }));
        }

        [Test]
        public void Level_Errors()
        {
            Assert.That(Error("level"), Is.EqualTo("level needs one number from 1 to 100, e.g. 'level 20'"));
            Assert.That(Error("level 5 6"), Is.EqualTo("level needs one number from 1 to 100, e.g. 'level 20'"));
            Assert.That(Error("level 0"), Is.EqualTo("'level' needs a number from 1 to 100; got '0'"));
            Assert.That(Error("level 101"), Is.EqualTo("'level' needs a number from 1 to 100; got '101'"));
            Assert.That(Error("level ten"), Is.EqualTo("'level' needs a number from 1 to 100; got 'ten'"));
            Assert.That(_witch.Level, Is.EqualTo(1));
        }

        // --- str / dex / int ---

        [Test]
        public void Str_SetsReplacesAndRemovesTheBonus_AndReportsActivity()
        {
            Assert.That(Ok("str 10").Lines, Is.EqualTo(new[] { "dev strength bonus +10 (strength now 30)" }));
            Equip("needy_ring", "ring_1"); // needs 30 strength

            Assert.That(Ok("str 0").Lines,
                Is.EqualTo(new[] { "removed the dev strength bonus (strength now 20)", "now inactive: needy_ring (ring_1)" }));
            Assert.That(Ok("str 0").Lines, Is.EqualTo(new[] { "no dev strength bonus to remove (strength now 20)" }));
            Assert.That(Ok("str 25").Lines,
                Is.EqualTo(new[] { "dev strength bonus +25 (strength now 45)", "now active again: needy_ring (ring_1)" }));
            Assert.That(Ok("str 15").Lines, Is.EqualTo(new[] { "dev strength bonus +15 (strength now 35)" }), "replaces, not adds");
        }

        [Test]
        public void Str_Negative_LowersStrength_AndTurnsAStrengthItemOffUntilRemoved()
        {
            Equip("mid_ring", "ring_1"); // needs 15; the witch has 20

            Assert.That(Ok("str -10").Lines,
                Is.EqualTo(new[] { "dev strength bonus -10 (strength now 10)", "now inactive: mid_ring (ring_1)" }));
            Assert.That(Ok("str 0").Lines,
                Is.EqualTo(new[] { "removed the dev strength bonus (strength now 20)", "now active again: mid_ring (ring_1)" }));
        }

        [Test]
        public void Attributes_GoBelowZero_WithNoFloor()
        {
            Assert.That(Ok("str -30").Lines.Single(), Is.EqualTo("dev strength bonus -30 (strength now -10)"));
            Assert.That(Ok("int -10000").Lines.Single(), Is.EqualTo("dev intelligence bonus -10000 (intelligence now -9980)"));
        }

        [Test]
        public void DexAndInt_HaveTheirOwnBonuses()
        {
            Ok("str 100");

            Assert.That(Ok("dex 5").Lines.Single(), Is.EqualTo("dev dexterity bonus +5 (dexterity now 25)"));
            Assert.That(Ok("int 7").Lines.Single(), Is.EqualTo("dev intelligence bonus +7 (intelligence now 27)"));
            Assert.That(Ok("dex 0").Lines.Single(), Is.EqualTo("removed the dev dexterity bonus (dexterity now 20)"));
            Assert.That(_witch.Stats[_data.Stats.GetIndex("strength")], Is.EqualTo(120));
            Assert.That(_witch.Stats[_data.Stats.GetIndex("intelligence")], Is.EqualTo(27));
        }

        [Test]
        public void Attribute_Errors()
        {
            Assert.That(Error("str"), Is.EqualTo("str needs one number from -10000 to 10000, e.g. 'str 50'"));
            Assert.That(Error("dex 1 2"), Is.EqualTo("dex needs one number from -10000 to 10000, e.g. 'dex 50'"));
            Assert.That(Error("int -10001"), Is.EqualTo("'int' needs a number from -10000 to 10000; got '-10001'"));
            Assert.That(Error("str 10001"), Is.EqualTo("'str' needs a number from -10000 to 10000; got '10001'"));
            Assert.That(Error("str --5"), Is.EqualTo("'str' needs a number from -10000 to 10000; got '--5'"));
            Assert.That(_witch.Stats[_data.Stats.GetIndex("strength")], Is.EqualTo(20));
        }

        // --- fill ---

        [Test]
        public void Fill_FillsEveryCell_WithTheFirstDroppable1x1Base()
        {
            Assert.That(Ok("fill").Lines.Single(), Is.EqualTo($"filled {Cells} cells with high_ring"));
            Assert.That(_witch.Inventory.Count, Is.EqualTo(Cells));
            Item first = _witch.Inventory.Items[0].Item;
            Assert.That(first.Mods, Is.Empty);
            Assert.That(first.ItemLevel, Is.EqualTo(30), "the base's drop level, above the character's");

            Assert.That(Error("fill"), Is.EqualTo("the backpack has no empty cell"));
        }

        [Test]
        public void Fill_ANamedBase_FillsOnlyTheFreeCells()
        {
            Assert.That(_witch.Inventory.TryPlace(New("plain_vest"), 0, 0), Is.True); // 2x3

            Assert.That(Ok("fill life_charm").Lines.Single(), Is.EqualTo($"filled {Cells - 6} cells with life_charm"));
        }

        [Test]
        public void Fill_Errors()
        {
            Assert.That(Error("fill great_sword"), Is.EqualTo("fill needs a 1x1 base; great_sword is 2x4"));
            Assert.That(Error("fill nope"), Is.EqualTo("unknown base 'nope'"));
            Assert.That(Error("fill a b"), Is.EqualTo("fill takes at most one base id, e.g. 'fill iron_ring'"));
            Assert.That(_witch.Inventory.Count, Is.Zero);
        }

        [Test]
        public void Fill_WithoutADroppable1x1Base_UsesAny1x1Base_OrSaysToNameOne()
        {
            var folders = DevTestData.Folders();
            folders["item_bases"] = "{'bases': [" +
                "{'id': 'plain_vest', 'class': 'body_armour', 'tags': ['armour'], 'drop_level': 1}," +
                "{'id': 'mold_ring', 'class': 'ring', 'tags': ['ring'], 'drop_level': 1, 'drop_weight': 0}]}";
            GameData moldOnly = TestData.Load(folders);
            var c = new DevContext(new Character(moldOnly, "witch", 1), moldOnly, new GameRandom(1, 3), _world);
            Assert.That(DevCommands.Run("fill", c).Lines.Single(), Does.EndWith("cells with mold_ring"));

            folders["item_bases"] = "{'bases': [{'id': 'plain_vest', 'class': 'body_armour', 'tags': ['armour'], 'drop_level': 1}]}";
            GameData vestOnly = TestData.Load(folders);
            c = new DevContext(new Character(vestOnly, "witch", 1), vestOnly, new GameRandom(1, 3), _world);
            DevResult r = DevCommands.Run("fill", c);
            Assert.That(r.Ok, Is.False);
            Assert.That(r.Lines.Single(), Is.EqualTo("no 1x1 base in the data; name one, e.g. 'fill <base>'"));
        }

        // --- clear ---

        [Test]
        public void Clear_EmptiesOnlyTheBackpack_AndForgetsEachItem()
        {
            Ok("give life_ring");
            Ok("give plain_vest");
            List<Item> held = _witch.Inventory.Items.Select(p => p.Item).ToList();
            Equip("life_ring", "ring_1");

            Assert.That(Ok("clear").Lines.Single(), Is.EqualTo("cleared 2 items from the backpack"));
            Assert.That(_witch.Inventory.Count, Is.Zero);
            Assert.That(_world.Forgotten, Is.EquivalentTo(held));
            Assert.That(_witch.GetItem(Slot("ring_1")), Is.Not.Null, "equipment stays");

            Assert.That(Ok("clear").Lines.Single(), Is.EqualTo("the backpack is already empty"));
            Assert.That(Error("clear all"), Is.EqualTo("clear takes no arguments"));
        }

        // --- bases ---

        [Test]
        public void Bases_ListsEveryBase_WithClassSizeTagsAndRequirements()
        {
            DevResult all = Ok("bases");

            Assert.That(all.Lines, Has.Count.EqualTo(_data.ItemBases.Count));
            Assert.That(all.Lines, Has.Member("great_sword  great_sword  2x4  two_hand,weapon  no requirements"),
                "tags in registry order, which is sorted by id");
            Assert.That(all.Lines, Has.Member("needy_ring  ring  1x1  ring  str 30"));
            Assert.That(all.Lines, Has.Member("level_vest  body_armour  2x3  armour  level 10"));
            Assert.That(all.Lines.Select(l => l.Split(' ')[0]), Is.Ordered.Using((IComparer<string>)StringComparer.Ordinal),
                "registry order, which is sorted by id");
        }

        [Test]
        public void Bases_Filter_MatchesPartOfTheIdClassOrATag_IgnoringCase()
        {
            Assert.That(Ok("bases needy").Lines, Is.EqualTo(new[] { "needy_ring  ring  1x1  ring  str 30" }));
            Assert.That(Ok("bases TWO_HAND").Lines.Single(), Does.StartWith("great_sword  "), "a tag");
            Assert.That(Ok("bases body_armour").Lines, Has.Count.EqualTo(3), "a class: three vests");
            Assert.That(Ok("bases ring").Lines.Select(l => l.Split(' ')[0]),
                Is.EqualTo(new[] { "high_ring", "life_ring", "mid_ring", "needy_ring", "str_ring" }));
        }

        [Test]
        public void Bases_Errors()
        {
            Assert.That(Error("bases nope"), Is.EqualTo("no base matches 'nope'"));
            Assert.That(Error("bases ring vest"), Is.EqualTo("bases takes at most one filter, e.g. 'bases axe'"));
        }

        // --- help, unknown, robustness ---

        [Test]
        public void Help_ListsEveryCommand_OrShowsOne()
        {
            DevResult all = Ok("help");
            Assert.That(all.Lines, Has.Count.EqualTo(DevCommands.All.Count));
            Assert.That(all.Lines[0], Is.EqualTo("give <base> [normal|magic|rare] [unid] [ilvl N]: rolls an item into your backpack"));
            foreach (string name in new[] { "give", "drop", "level", "str", "dex", "int", "fill", "clear", "bases", "help" })
                Assert.That(DevCommands.All.Any(i => i.Name == name), Is.True, name);

            Assert.That(Ok("help LEVEL").Lines, Is.EqualTo(new[] { "level N: sets your level (1 to 100)" }));
            Assert.That(Error("help dance"), Is.EqualTo("unknown command 'dance' (try 'help')"));
            Assert.That(Error("help give drop"), Is.EqualTo("help takes at most one command name, e.g. 'help give'"));
        }

        [Test]
        public void UnknownAndEmptyLines_AreAnswered()
        {
            Assert.That(Error("dance"), Is.EqualTo("unknown command 'dance' (try 'help')"));
            Assert.That(Error(""), Is.EqualTo("type a command (try 'help')"));
            Assert.That(Error(null!), Is.EqualTo("type a command (try 'help')"));
        }

        [Test]
        public void NoInput_Throws_AndEveryLineGetsAnAnswer()
        {
            string[] lines =
            {
                "give", "give ''", "give life_ring rare rare", "give life_ring ilvl", "give life_ring ilvl -5 unid",
                "drop great_sword rare unid ilvl 100", "level 2147483648", "level 1e3", "str ０", "int 9999999999",
                "fill life_ring", "give great_sword", "clear", "clear", "help help help", "\t\n", "😀", new string('x', 5000),
                "give life_ring " + string.Join(" ", Enumerable.Repeat("unid", 200)),
            };
            foreach (string line in lines)
            {
                DevResult r = null!;
                Assert.DoesNotThrow(() => r = DevCommands.Run(line, _context), line);
                Assert.That(r.Lines, Is.Not.Empty, line);
                Assert.That(r.Lines.All(l => !string.IsNullOrEmpty(l)), Is.True, line);
            }
        }

        [Test]
        public void TheContext_NeedsEveryPart()
        {
            var random = new GameRandom(1);
            Assert.Throws<ArgumentNullException>(() => new DevContext(null!, _data, random, _world));
            Assert.Throws<ArgumentNullException>(() => new DevContext(_witch, null!, random, _world));
            Assert.Throws<ArgumentNullException>(() => new DevContext(_witch, _data, null!, _world));
            Assert.Throws<ArgumentNullException>(() => new DevContext(_witch, _data, random, null!));
        }
    }
}
