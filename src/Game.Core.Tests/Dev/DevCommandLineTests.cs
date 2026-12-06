using Game.Core.Dev;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Dev
{
    /// <summary>DevCommandLine and DevItemOptions: splitting lines and reading give/drop options.</summary>
    public class DevCommandLineTests
    {
        private static DevItemOptions Options(params string[] args)
        {
            Assert.That(DevItemOptions.TryParse(args, 0, out DevItemOptions o, out string error), Is.True, error);
            return o;
        }

        private static string OptionError(params string[] args)
        {
            Assert.That(DevItemOptions.TryParse(args, 0, out _, out string error), Is.False);
            return error;
        }

        [Test]
        public void TryParse_SplitsOnWhitespace_AndLowerCasesTheCommand()
        {
            Assert.That(DevCommandLine.TryParse("  GIVE   iron_ring\trare ", out DevCommandLine line, out _), Is.True);
            Assert.That(line.Command, Is.EqualTo("give"));
            Assert.That(line.Args, Is.EqualTo(new[] { "iron_ring", "rare" }));
        }

        [Test]
        public void TryParse_ABlankLine_IsAnError()
        {
            Assert.That(DevCommandLine.TryParse("   ", out _, out string error), Is.False);
            Assert.That(error, Does.Contain("type a command"));
            Assert.That(DevCommandLine.TryParse(null!, out _, out _), Is.False);
        }

        [Test]
        public void TryNumber_ChecksTheRange_AndSaysWhatWasWrong()
        {
            Assert.That(DevCommandLine.TryNumber("7", "level", 1, 100, out int v, out _), Is.True);
            Assert.That(v, Is.EqualTo(7));
            Assert.That(DevCommandLine.TryNumber("0", "level", 1, 100, out _, out string low), Is.False);
            Assert.That(low, Is.EqualTo("'level' needs a number from 1 to 100; got '0'"));
            Assert.That(DevCommandLine.TryNumber("x", "level", 1, 100, out _, out _), Is.False);
            Assert.That(DevCommandLine.TryNumber("99999999999", "level", 1, 100, out _, out _), Is.False);
            Assert.That(DevCommandLine.TryNumber(null, "ilvl", 1, 100, out _, out string missing), Is.False);
            Assert.That(missing, Is.EqualTo("'ilvl' needs a number from 1 to 100"));
        }

        [Test]
        public void Options_InAnyOrder_WithDefaults()
        {
            DevItemOptions none = Options();
            Assert.That((none.Rarity, none.Unidentified, none.ItemLevel), Is.EqualTo((ItemRarity.Normal, false, 0)));

            DevItemOptions all = Options("ilvl", "40", "UNID", "Rare");
            Assert.That((all.Rarity, all.Unidentified, all.ItemLevel), Is.EqualTo((ItemRarity.Rare, true, 40)));

            Assert.That(Options("magic").Rarity, Is.EqualTo(ItemRarity.Magic));
        }

        [Test]
        public void Options_Errors()
        {
            Assert.That(OptionError("magic", "rare"), Is.EqualTo("rarity given twice: 'magic' and 'rare'"));
            Assert.That(OptionError("unid", "unid"), Is.EqualTo("'unid' given twice"));
            Assert.That(OptionError("ilvl", "5", "ilvl", "6"), Is.EqualTo("'ilvl' given twice"));
            Assert.That(OptionError("ilvl", "x"), Is.EqualTo("'ilvl' needs a number from 1 to 100; got 'x'"));
            Assert.That(OptionError("ilvl", "101"), Is.EqualTo("'ilvl' needs a number from 1 to 100; got '101'"));
            Assert.That(OptionError("ilvl"), Is.EqualTo("'ilvl' needs a number from 1 to 100"));
            Assert.That(OptionError("shiny"), Is.EqualTo("unknown option 'shiny' (expected normal, magic, rare, unid or ilvl N)"));
        }
    }
}
