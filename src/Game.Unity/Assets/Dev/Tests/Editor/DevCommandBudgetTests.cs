using NUnit.Framework;

namespace Game.Dev.Tests
{
    /// <summary>DevCommandBudget: a few commands per connection per tick, the sender told once about the rest.</summary>
    public class DevCommandBudgetTests
    {
        [Test]
        public void EachConnection_GetsItsOwnBudget_AndTheFirstRefusalIsFlagged()
        {
            var budget = new DevCommandBudget();
            for (int i = 0; i < DevCommandBudget.PerConnectionPerTick; i++)
            {
                Assert.That(budget.TryTake(1, out bool first), Is.True);
                Assert.That(first, Is.False);
            }

            Assert.That(budget.TryTake(1, out bool firstRefusal), Is.False);
            Assert.That(firstRefusal, Is.True);
            Assert.That(budget.TryTake(1, out bool secondRefusal), Is.False);
            Assert.That(secondRefusal, Is.False, "told once per tick");

            Assert.That(budget.TryTake(2, out _), Is.True, "another connection is unaffected");
        }

        [Test]
        public void NextTick_GivesTheBudgetBack()
        {
            var budget = new DevCommandBudget();
            for (int i = 0; i <= DevCommandBudget.PerConnectionPerTick; i++)
                budget.TryTake(1, out _);

            budget.NextTick();

            Assert.That(budget.TryTake(1, out bool first), Is.True);
            Assert.That(first, Is.False);
        }
    }
}
