using Game.Core.Loot;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    /// <summary>PickUpMessages: the HUD text for each pick-up result.</summary>
    public class PickUpMessagesTests
    {
        [Test]
        public void PickedUp_NamesTheItem()
        {
            Assert.That(PickUpMessages.Text(PickUpResult.PickedUp, "iron_ring"), Is.EqualTo("Picked up iron_ring"));
            Assert.That(PickUpMessages.Text(PickUpResult.PickedUp, ""), Is.EqualTo("Picked up"));
        }

        [TestCase(PickUpResult.TooFar, "Too far")]
        [TestCase(PickUpResult.InventoryFull, "Inventory full")]
        [TestCase(PickUpResult.Gone, "Already taken")]
        public void Rejections_HaveShortMessages(PickUpResult result, string expected)
        {
            Assert.That(PickUpMessages.Text(result, "iron_ring"), Is.EqualTo(expected));
        }

        [TestCase(PickUpResult.Dead)]
        [TestCase(PickUpResult.NotAGroundItem)]
        public void UnansweredResults_ShowNothing(PickUpResult result)
        {
            Assert.That(PickUpMessages.Text(result, "iron_ring"), Is.Null);
        }
    }
}
