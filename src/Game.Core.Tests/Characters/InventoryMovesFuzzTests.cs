using System;
using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Items;
using NUnit.Framework;

namespace Game.Core.Tests.Characters
{
    /// <summary>
    /// InventoryMoves under random moves: random items (two-handers, requirement items, charms), random targets (cells
    /// in and out of the grid, every slot, auto) and random level changes. After every step: the item count is unchanged,
    /// no item is in two places, backpack items stay inside the grid without overlapping, slots hold only items they
    /// accept, blocked slots are empty, a refused move changes nothing, and an equipped item is active exactly when its
    /// requirements are met.
    /// </summary>
    public class InventoryMovesFuzzTests
    {
        private const int Seeds = 20;
        private const int StepsPerSeed = 500; // 10 000 steps in all

        // The only attribute grant that counts toward requirements in the fixture: str_ring's +10 strength.
        private static int OwnStrength(Item item) => item.Base.Id == "str_ring" ? 10 : 0;

        [Test]
        public void RandomMoves_KeepEveryInvariant([Range(1, Seeds)] int seed)
        {
            var f = new InventoryFixture();
            var random = new Random(seed);
            Character c = f.Witch(random.Next(1, 13));

            var all = new List<Item>();
            for (int i = 0; i < 16; i++)
            {
                Item item = f.New(InventoryFixture.BaseIds[random.Next(InventoryFixture.BaseIds.Length)]);
                if (c.Inventory.TryAutoPlace(item, out _, out _))
                    all.Add(item);
            }
            Assert.That(all.Count, Is.GreaterThan(4), "the starting backpack should hold several items");

            var slots = new List<SlotRef>();
            foreach (SlotStatus s in c.Slots)
                slots.Add(s.Slot);

            var counts = new Dictionary<MoveOutcome, int>();
            for (int step = 0; step < StepsPerSeed; step++)
            {
                string context = $"seed {seed}, step {step}";
                if (random.Next(20) == 0)
                {
                    c.SetLevel(random.Next(1, 13));
                    CheckInvariants(c, all, context + " (level change)");
                    continue;
                }

                Item item = all[random.Next(all.Count)];
                MoveTarget target = RandomTarget(random, slots);
                var before = InventoryFixture.Places(c);

                MoveResult r = InventoryMoves.Move(c, item, target);
                counts[r.Outcome] = counts.TryGetValue(r.Outcome, out int n) ? n + 1 : 1;

                if (!r.Succeeded)
                    Assert.That(InventoryFixture.Places(c), Is.EquivalentTo(before), $"{context}: {r.Outcome} changed something");
                if (r.Outcome == MoveOutcome.RequirementsNotMet)
                    Assert.That(r.Unmet, Is.Not.Empty, context);
                CheckInvariants(c, all, $"{context}: {item.Base.Id} to {target} gave {r.Outcome}");
            }

            // The run must actually exercise the rules, not just bounce off them.
            Assert.That(counts.TryGetValue(MoveOutcome.Moved, out int moved) ? moved : 0, Is.GreaterThan(StepsPerSeed / 20),
                        "too few successful moves for the run to mean much");
        }

        private static MoveTarget RandomTarget(Random random, List<SlotRef> slots)
        {
            switch (random.Next(10))
            {
                case 0:
                    return MoveTarget.Auto;
                case 1:
                    return MoveTarget.Grid(random.Next(-2, 15), random.Next(-2, 8)); // sometimes outside
                case 2:
                case 3:
                case 4:
                    return MoveTarget.Grid(random.Next(12), random.Next(5));
                default:
                    return MoveTarget.InSlot(slots[random.Next(slots.Count)]);
            }
        }

        private static void CheckInvariants(Character c, List<Item> all, string context)
        {
            // Every item in exactly one place, and nothing else held.
            var seen = new HashSet<Item>(ReferenceComparer.Instance);
            foreach (GridPlacement<Item> p in c.Inventory.Items)
                Assert.That(seen.Add(p.Item), Is.True, $"{context}: {p.Item.Base.Id} is in the backpack twice");
            foreach (SlotStatus s in c.Slots)
            {
                if (s.Item != null)
                    Assert.That(seen.Add(s.Item), Is.True, $"{context}: {s.Item.Base.Id} is in two places");
            }
            Assert.That(seen.Count, Is.EqualTo(all.Count), $"{context}: the item count changed");
            foreach (Item item in all)
                Assert.That(seen.Contains(item), Is.True, $"{context}: {item.Base.Id} went missing");

            // Backpack: inside the grid, no overlap.
            InventoryGrid grid = c.Inventory;
            var cells = new Item?[grid.Width, grid.Height];
            foreach (GridPlacement<Item> p in grid.Items)
            {
                Assert.That(p.X >= 0 && p.Y >= 0 && p.X + p.Size.Width <= grid.Width && p.Y + p.Size.Height <= grid.Height,
                            Is.True, $"{context}: {p.Item.Base.Id} at {p} sticks out of the grid");
                for (int x = p.X; x < p.X + p.Size.Width; x++)
                {
                    for (int y = p.Y; y < p.Y + p.Size.Height; y++)
                    {
                        Assert.That(cells[x, y], Is.Null, $"{context}: cell ({x}, {y}) is covered twice");
                        cells[x, y] = p.Item;
                    }
                }
            }

            // Slots: accepted classes, blocked slots empty, activity matches requirements.
            double strength = c.Stats.Get("strength");
            foreach (SlotStatus s in c.Slots)
            {
                if (s.BlockedBy != null)
                    Assert.That(s.Item, Is.Null, $"{context}: blocked slot {s.Definition.Id} holds an item");
                if (s.Item == null)
                    continue;
                Assert.That(s.Definition.Accepts(s.Item.Base.ClassIndex), Is.True,
                            $"{context}: {s.Definition.Id} holds {s.Item.Base.Id}, which it doesn't accept");

                // An active item's own strength counts in the compiled total but never toward its own requirement.
                bool counts = s.IsActive && s.Container.Stats == ContainerStats.Character;
                double without = strength - (counts ? OwnStrength(s.Item) : 0);
                ItemRequirements req = s.Item.Base.Requirements;
                bool met = c.Level >= req.Level && without >= req.Strength;
                Assert.That(s.IsActive, Is.EqualTo(met),
                            $"{context}: {s.Item.Base.Id} in {s.Definition.Id} is {(s.IsActive ? "active" : "inactive")} " +
                            $"with level {c.Level} and {without} strength without it");
            }
        }

        private sealed class ReferenceComparer : IEqualityComparer<Item>
        {
            public static readonly ReferenceComparer Instance = new ReferenceComparer();
            public bool Equals(Item? a, Item? b) => ReferenceEquals(a, b);
            public int GetHashCode(Item obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
        }
    }
}
