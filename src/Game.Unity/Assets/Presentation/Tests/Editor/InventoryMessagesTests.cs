using System;
using Game.Core.Characters;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    /// <summary>InventoryMessages: a HUD text for every refusal, nothing for success.</summary>
    public class InventoryMessagesTests
    {
        [Test]
        public void EveryOutcome_HasATextExceptMovedAndNoChange()
        {
            foreach (MoveOutcome outcome in Enum.GetValues(typeof(MoveOutcome)))
            {
                string text = InventoryMessages.Text(outcome);
                if (outcome == MoveOutcome.Moved || outcome == MoveOutcome.NoChange)
                    Assert.That(text, Is.Null, outcome.ToString());
                else
                    Assert.That(text, Is.Not.Null.And.Not.Empty, $"MoveOutcome.{outcome} needs a message in InventoryMessages.");
            }
        }

        [Test]
        public void UnmetRequirements_ReadAsRequiresWithWhatYouHave()
        {
            string text = InventoryMessages.Text(MoveOutcome.RequirementsNotMet, new[]
            {
                new UnmetRequirement(RequirementKind.Level, 10, 9),
                new UnmetRequirement(RequirementKind.Strength, 30, 20),
            });

            Assert.That(text, Is.EqualTo("Requires level 10 (you are 9), 30 strength (you have 20)"));
        }

        [Test]
        public void ShortTexts_ForTheCommonRefusals()
        {
            Assert.That(InventoryMessages.Text(MoveOutcome.NoRoom), Is.EqualTo("No room in the backpack"));
            Assert.That(InventoryMessages.Text(MoveOutcome.CellsOccupied), Is.EqualTo("Something is in the way"));
            Assert.That(InventoryMessages.Text(MoveOutcome.Dead), Is.EqualTo("Can't move items while dead"));
            Assert.That(InventoryMessages.Text(MoveOutcome.RequirementsNotMet), Is.EqualTo("Requirements not met"));
            Assert.That(InventoryMessages.Text(MoveOutcome.Blocked), Is.EqualTo("Another item blocks that slot"));
        }
    }
}
