using System.Collections.Generic;
using NUnit.Framework;
using Entry = Game.Presentation.DeathEffectLibraryCheck.EntryInfo;

namespace Game.Presentation.Tests
{
    /// <summary>DeathEffectLibraryCheck: a library against the effect ids the data can play.</summary>
    public class DeathEffectLibraryCheckTests
    {
        private static readonly string[] DataIds = { "burst_flesh_chunks", "burst_generic", "overlay_embers" };

        private static List<string> Check(out List<string> missing, params Entry[] entries)
            => DeathEffectLibraryCheck.Check(DataIds, entries, out missing);

        [Test]
        public void ACompleteLibrary_HasNoProblems()
        {
            List<string> problems = Check(out List<string> missing,
                new Entry("burst_flesh_chunks", true), new Entry("burst_generic", true), new Entry("overlay_embers", true));

            Assert.That(problems, Is.Empty);
            Assert.That(missing, Is.Empty);
        }

        [Test]
        public void AnEffectWithoutAPrefab_IsReportedAndMissing()
        {
            List<string> problems = Check(out List<string> missing,
                new Entry("burst_flesh_chunks", true), new Entry("overlay_embers", true));

            Assert.That(missing, Is.EqualTo(new[] { "burst_generic" }));
            Assert.That(problems, Has.Count.EqualTo(1));
            Assert.That(problems[0], Does.Contain("burst_generic").And.Contain("no prefab"));
        }

        [Test]
        public void AnEntryWithAnEmptyPrefab_IsReported_AndItsEffectIsMissing()
        {
            List<string> problems = Check(out List<string> missing,
                new Entry("burst_flesh_chunks", false), new Entry("burst_generic", true), new Entry("overlay_embers", true));

            Assert.That(missing, Is.EqualTo(new[] { "burst_flesh_chunks" }));
            Assert.That(problems, Has.Count.EqualTo(2)); // the entry, and the effect left without a prefab
            Assert.That(problems[0], Does.Contain("Entry 0").And.Contain("no prefab"));
        }

        [Test]
        public void AnIdTheDataNeverPlays_IsReported()
        {
            List<string> problems = Check(out List<string> missing,
                new Entry("burst_flesh_chunks", true), new Entry("burst_generic", true), new Entry("overlay_embers", true),
                new Entry("overlay_glitter", true));

            Assert.That(missing, Is.Empty);
            Assert.That(problems, Has.Count.EqualTo(1));
            Assert.That(problems[0], Does.Contain("overlay_glitter").And.Contain("no death in the data"));
        }

        [Test]
        public void ADuplicateOrEmptyId_IsReported()
        {
            List<string> problems = Check(out _,
                new Entry("burst_flesh_chunks", true), new Entry("burst_generic", true), new Entry("overlay_embers", true),
                new Entry("burst_generic", true), new Entry("", true), new Entry(null, false));

            Assert.That(problems, Has.Count.EqualTo(3));
            Assert.That(problems[0], Does.Contain("Entry 3").And.Contain("more than once"));
            Assert.That(problems[1], Does.Contain("Entry 4").And.Contain("no effect id"));
            Assert.That(problems[2], Does.Contain("Entry 5").And.Contain("no effect id"));
        }

        [Test]
        public void EveryProblem_IsReportedAtOnce()
        {
            List<string> problems = Check(out List<string> missing,
                new Entry("burst_flesh_chunks", false), new Entry("wrong_id", true));

            Assert.That(missing, Is.EqualTo(DataIds));
            // entry 0 no prefab, entry 1 unknown id, then each of the three data ids without a prefab
            Assert.That(problems, Has.Count.EqualTo(5));
        }

        [Test]
        public void AnEmptyLibrary_ReportsEveryDataId()
        {
            List<string> problems = Check(out List<string> missing);

            Assert.That(missing, Is.EqualTo(DataIds));
            Assert.That(problems, Has.Count.EqualTo(3));
        }
    }
}
