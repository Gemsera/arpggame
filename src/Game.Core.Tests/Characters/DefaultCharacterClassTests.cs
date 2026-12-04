using System;
using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Data;
using NUnit.Framework;

namespace Game.Core.Tests.Characters
{
    /// <summary>DefaultCharacterClass: the configured class, the first class when none is configured, and bad ids.</summary>
    public class DefaultCharacterClassTests
    {
        private static CharacterClassRegistry Classes(string classes) => TestData.Load(new Dictionary<string, string>
        {
            ["character_classes"] = "{'classes': [" + classes + "]}",
        }).CharacterClasses;

        private static readonly string Three = "{'id': 'ranger'}, {'id': 'warrior'}, {'id': 'witch'}";

        [Test]
        public void KnownId_IsUsed()
        {
            int index = DefaultCharacterClass.Resolve(Classes(Three), "witch", out string? error);

            Assert.That(index, Is.EqualTo(2));
            Assert.That(error, Is.Null);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void NoId_UsesTheFirstClass_WithoutAnError(string? id)
        {
            int index = DefaultCharacterClass.Resolve(Classes(Three), id!, out string? error);

            Assert.That(index, Is.EqualTo(0));
            Assert.That(error, Is.Null);
        }

        [Test]
        public void UnknownId_FallsBackToTheFirstClass_WithAnErrorNamingIt()
        {
            int index = DefaultCharacterClass.Resolve(Classes(Three), "paladin", out string? error);

            Assert.That(index, Is.EqualTo(0));
            Assert.That(error, Does.Contain("'paladin'"));
            Assert.That(error, Does.Contain("'ranger'"));
        }

        [Test]
        public void NoClasses_GivesMinusOne_AndAnError()
        {
            CharacterClassRegistry none = TestData.Load(new Dictionary<string, string>()).CharacterClasses;

            int index = DefaultCharacterClass.Resolve(none, "", out string? error);

            Assert.That(index, Is.EqualTo(-1));
            Assert.That(error, Does.Contain("no character classes"));
        }

        [Test]
        public void NullRegistry_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => DefaultCharacterClass.Resolve(null!, "witch", out _));
        }
    }
}
