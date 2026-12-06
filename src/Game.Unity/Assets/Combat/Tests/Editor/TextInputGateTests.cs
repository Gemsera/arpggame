using System;
using NUnit.Framework;

namespace Game.Combat.Tests
{
    /// <summary>TextInputGate: typing while any registered check says so; registering twice or unregistering is safe.</summary>
    public class TextInputGateTests
    {
        [SetUp]
        public void SetUp() => TextInputGate.Clear();

        [TearDown]
        public void TearDown() => TextInputGate.Clear();

        [Test]
        public void NotTyping_WithoutChecks()
        {
            Assert.That(TextInputGate.IsTyping, Is.False);
        }

        [Test]
        public void Typing_WhileAnyCheckSaysSo()
        {
            bool consoleOpen = false, chatOpen = false;
            Func<bool> console = () => consoleOpen, chat = () => chatOpen;
            TextInputGate.Register(console);
            TextInputGate.Register(chat);

            Assert.That(TextInputGate.IsTyping, Is.False);
            consoleOpen = true;
            Assert.That(TextInputGate.IsTyping, Is.True);
            consoleOpen = false;
            chatOpen = true;
            Assert.That(TextInputGate.IsTyping, Is.True);
        }

        [Test]
        public void Unregister_RemovesTheCheck_AndRegisteringTwiceAddsItOnce()
        {
            Func<bool> open = () => true;
            TextInputGate.Register(open);
            TextInputGate.Register(open);
            TextInputGate.Register(null);

            TextInputGate.Unregister(open);

            Assert.That(TextInputGate.IsTyping, Is.False);
        }
    }
}
