using Game.Core.Dev;
using NUnit.Framework;

namespace Game.Core.Tests.Dev
{
    /// <summary>DevConsoleHistory: up and down through sent lines, keeping the unsent draft.</summary>
    public class DevConsoleHistoryTests
    {
        [Test]
        public void UpWalksBack_DownWalksForward_ThenReturnsTheDraft()
        {
            var h = new DevConsoleHistory();
            h.Add("give a");
            h.Add("give b");

            Assert.That(h.Older("lev"), Is.EqualTo("give b"));
            Assert.That(h.Older("ignored"), Is.EqualTo("give a"));
            Assert.That(h.Older("ignored"), Is.EqualTo("give a"), "the oldest stays put");
            Assert.That(h.Newer(), Is.EqualTo("give b"));
            Assert.That(h.Newer(), Is.EqualTo("lev"), "past the newest: the draft");
            Assert.That(h.Newer(), Is.EqualTo("lev"));
        }

        [Test]
        public void BlankLinesAndRepeatsOfTheNewest_AreNotStored()
        {
            var h = new DevConsoleHistory();
            h.Add("help");
            h.Add("help");
            h.Add("   ");
            h.Add("clear");
            h.Add("help");

            Assert.That(h.Count, Is.EqualTo(3));
        }

        [Test]
        public void AnEmptyHistory_GivesTheCurrentTextBack()
        {
            var h = new DevConsoleHistory();
            Assert.That(h.Older("draft"), Is.EqualTo("draft"));
            Assert.That(h.Newer(), Is.EqualTo(""));
        }

        [Test]
        public void ItKeepsAtMostCapacityLines_DroppingTheOldest()
        {
            var h = new DevConsoleHistory();
            for (int i = 0; i < DevConsoleHistory.Capacity + 5; i++)
                h.Add("line " + i);

            Assert.That(h.Count, Is.EqualTo(DevConsoleHistory.Capacity));
            string oldest = "";
            for (int i = 0; i < DevConsoleHistory.Capacity + 2; i++)
                oldest = h.Older("");
            Assert.That(oldest, Is.EqualTo("line 5"));
        }

        [Test]
        public void SendingALine_StopsWalking()
        {
            var h = new DevConsoleHistory();
            h.Add("a");
            h.Add("b");
            h.Older("");
            h.Older("");

            h.Add("c");

            Assert.That(h.Older("x"), Is.EqualTo("c"));
        }
    }
}
