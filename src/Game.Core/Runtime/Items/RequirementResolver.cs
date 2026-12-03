using System;
using System.Collections.Generic;
using Game.Core.Stats;

namespace Game.Core.Items
{
    /// <summary>An item the character has equipped, with the stat source its stats go under (its slot).</summary>
    public readonly struct EquippedItem
    {
        public Item Item { get; }
        public StatSource Source { get; }

        /// <summary>
        /// False for items whose requirements are checked but whose stats never reach the character
        /// (charms: their mods adjust the charm itself). Such an item can be active or inactive, but
        /// it never counts toward any requirement.
        /// </summary>
        public bool AppliesStats { get; }

        public EquippedItem(Item item, StatSource source, bool appliesStats = true)
        {
            Item = item ?? throw new ArgumentNullException(nameof(item));
            Source = source;
            AppliesStats = appliesStats;
        }

        /// <summary>Adds the item's stats under its source, if it applies stats.</summary>
        internal void ApplyTo(StatCollection stats)
        {
            if (AppliesStats)
                Item.ApplyTo(stats, Source);
        }
    }

    /// <summary>A requirement an item has that the character doesn't meet.</summary>
    public enum RequirementKind : byte
    {
        Level,
        Strength,
        Dexterity,
        Intelligence,
    }

    /// <summary>One unmet requirement: what the item needs and what the character had when it was checked.</summary>
    public readonly struct UnmetRequirement
    {
        public RequirementKind Kind { get; }
        public int Required { get; }

        /// <summary>The character's level, or the compiled (rounded) attribute without this item.</summary>
        public double Actual { get; }

        public UnmetRequirement(RequirementKind kind, int required, double actual)
        {
            Kind = kind;
            Required = required;
            Actual = actual;
        }

        public override string ToString() => $"requires {Required} {Kind.ToString().ToLowerInvariant()}, has {Actual}";
    }

    /// <summary>Why an equipped item gives nothing.</summary>
    public enum InactiveReason : byte
    {
        /// <summary>The item is active.</summary>
        None,
        /// <summary>The character doesn't meet the item's requirements (see <see cref="EquippedItemStatus.Unmet"/>).</summary>
        Requirements,
        // Later: items socketed inside an inactive item go inactive with their own reason.
    }

    /// <summary>Whether one equipped item is active, and if not, why.</summary>
    public sealed class EquippedItemStatus
    {
        public EquippedItem Equipped { get; }
        public Item Item => Equipped.Item;
        public StatSource Source => Equipped.Source;

        public InactiveReason Reason { get; }
        public bool IsActive => Reason == InactiveReason.None;

        /// <summary>Every unmet requirement, from the round the item was switched off. Empty when active.</summary>
        public IReadOnlyList<UnmetRequirement> Unmet { get; }

        /// <summary>The check round that switched the item off (1 = the first), or 0 if it's active.</summary>
        public int DeactivatedInRound { get; }

        internal EquippedItemStatus(EquippedItem equipped, InactiveReason reason, IReadOnlyList<UnmetRequirement> unmet,
                                    int deactivatedInRound)
        {
            Equipped = equipped;
            Reason = reason;
            Unmet = unmet;
            DeactivatedInRound = deactivatedInRound;
        }
    }

    /// <summary>The outcome of <see cref="RequirementResolver.Resolve"/>: one status per equipped item, in input order.</summary>
    public sealed class RequirementResult
    {
        public IReadOnlyList<EquippedItemStatus> Items { get; }

        /// <summary>Check rounds run (the last one switched nothing off); 0 with no items.</summary>
        public int Rounds { get; }

        internal RequirementResult(IReadOnlyList<EquippedItemStatus> items, int rounds)
        {
            Items = items;
            Rounds = rounds;
        }

        public bool IsActive(int index) => Items[index].IsActive;
    }

    /// <summary>
    /// Decides which equipped items are active, the PoE way: an item whose requirements aren't met
    /// stays equipped but gives nothing, and an item never counts toward its own requirement.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every item starts active. Each round checks every active item against the character's level
    /// and compiled strength, dexterity and intelligence, compiled from the character's stats plus
    /// every other active item, never the item itself. Compiled attributes are already rounded down
    /// to their decimals (0 in the shipped data), so 29.99 strength fails a 30 strength requirement,
    /// and <see cref="UnmetRequirement.Actual"/> shows the same number as the character sheet. Every item that fails is switched off at once,
    /// and rounds repeat until one switches nothing off. Switching items off can only lower
    /// attributes, so this ends within as many rounds as there are items.
    /// </para>
    /// <para>
    /// The result is the largest set of items that can all be active together, and it doesn't depend
    /// on equip order. That allows mutual support: two items that each meet their requirement only
    /// with the other's attributes both stay active.
    /// </para>
    /// <para>
    /// Assumes no item lowers an attribute (no negative flat, increased or more on strength,
    /// dexterity or intelligence); switching such an item off would raise attributes, and an item
    /// switched off earlier would not be switched back on. The shipped-data tests enforce this.
    /// </para>
    /// <para>
    /// Items with <see cref="EquippedItem.AppliesStats"/> false (charms) are checked the same way
    /// but never add stats, so they never help another item meet its requirements.
    /// </para>
    /// <para>
    /// The resolver only decides. It adds items to the caller's collection while checking and always
    /// removes them again (also when something throws), so the collection comes back unchanged;
    /// the caller then applies the active items itself.
    /// </para>
    /// </remarks>
    public static class RequirementResolver
    {
        public const string StrengthStat = "strength";
        public const string DexterityStat = "dexterity";
        public const string IntelligenceStat = "intelligence";

        /// <param name="characterStats">
        /// Everything the character has except equipped items (base, passives, buffs). Must use the
        /// items' stat registry and must not already contain any of the equipped sources.
        /// </param>
        /// <param name="characterLevel">1 or higher.</param>
        /// <param name="equipped">Equipped items with distinct sources.</param>
        /// <param name="compiler">A compiler for the collection's registry.</param>
        public static RequirementResult Resolve(StatCollection characterStats, int characterLevel,
                                                IReadOnlyList<EquippedItem> equipped, StatCompiler compiler)
        {
            if (characterStats == null)
                throw new ArgumentNullException(nameof(characterStats));
            if (equipped == null)
                throw new ArgumentNullException(nameof(equipped));
            if (compiler == null)
                throw new ArgumentNullException(nameof(compiler));
            if (characterLevel < 1)
                throw new ArgumentOutOfRangeException(nameof(characterLevel), characterLevel, "Character level must be 1 or higher.");

            StatRegistry registry = characterStats.Registry;
            var attributes = new Attributes(
                AttributeIndex(registry, StrengthStat),
                AttributeIndex(registry, DexterityStat),
                AttributeIndex(registry, IntelligenceStat));

            int n = equipped.Count;
            for (int i = 0; i < n; i++)
            {
                if (equipped[i].Item == null)
                    throw new ArgumentException($"Equipped item {i} has no item.", nameof(equipped));
                for (int j = 0; j < i; j++)
                {
                    if (equipped[j].Source == equipped[i].Source)
                        throw new ArgumentException($"Equipped items {j} and {i} share source {equipped[i].Source}.", nameof(equipped));
                }
                if (characterStats.ContainsSource(equipped[i].Source))
                    throw new ArgumentException($"The collection already has stats from {equipped[i].Source}.", nameof(characterStats));
            }

            var active = new bool[n];
            var unmet = new UnmetRequirement[n][];
            var round = new int[n];
            int rounds = 0;

            try
            {
                for (int i = 0; i < n; i++)
                {
                    active[i] = true;
                    equipped[i].ApplyTo(characterStats);
                }

                var failed = new List<int>();
                while (n > 0)
                {
                    rounds++;
                    failed.Clear();

                    for (int i = 0; i < n; i++)
                    {
                        if (!active[i])
                            continue;

                        ItemRequirements req = equipped[i].Item.Base.Requirements;
                        if (!NeedsCompile(req, characterLevel))
                            continue; // nothing it needs can be unmet

                        // The item never counts toward its own requirement.
                        characterStats.RemoveSource(equipped[i].Source);
                        CompiledStats compiled = compiler.Compile(characterStats);
                        UnmetRequirement[] u = Check(req, characterLevel, compiled, attributes);
                        equipped[i].ApplyTo(characterStats);

                        if (u.Length > 0)
                        {
                            failed.Add(i);
                            unmet[i] = u;
                        }
                    }

                    if (failed.Count == 0)
                        break;

                    // Everything that failed this round goes off together, so the order doesn't matter.
                    foreach (int i in failed)
                    {
                        active[i] = false;
                        round[i] = rounds;
                        characterStats.RemoveSource(equipped[i].Source);
                    }
                }
            }
            finally
            {
                foreach (EquippedItem e in equipped)
                    characterStats.RemoveSource(e.Source);
            }

            var statuses = new EquippedItemStatus[n];
            for (int i = 0; i < n; i++)
            {
                statuses[i] = active[i]
                    ? new EquippedItemStatus(equipped[i], InactiveReason.None, Array.Empty<UnmetRequirement>(), 0)
                    : new EquippedItemStatus(equipped[i], InactiveReason.Requirements, unmet[i], round[i]);
            }
            return new RequirementResult(statuses, rounds);
        }

        private readonly struct Attributes
        {
            public readonly int Strength, Dexterity, Intelligence;

            public Attributes(int strength, int dexterity, int intelligence)
            {
                Strength = strength;
                Dexterity = dexterity;
                Intelligence = intelligence;
            }
        }

        private static int AttributeIndex(StatRegistry registry, string id)
        {
            if (!registry.TryGetIndex(id, out int index))
                throw new InvalidOperationException($"Requirement checks need the '{id}' stat, which isn't in the stat data.");
            return index;
        }

        /// <summary>False when the item needs no attributes and its level is met: no compile needed.</summary>
        private static bool NeedsCompile(ItemRequirements req, int characterLevel)
            => req.Level > characterLevel || req.Strength > 0 || req.Dexterity > 0 || req.Intelligence > 0;

        /// <summary>Every unmet requirement, in level, strength, dexterity, intelligence order.</summary>
        private static UnmetRequirement[] Check(ItemRequirements req, int characterLevel, CompiledStats compiled,
                                                Attributes attributes)
        {
            var result = new List<UnmetRequirement>(4);
            if (req.Level > characterLevel)
                result.Add(new UnmetRequirement(RequirementKind.Level, req.Level, characterLevel));
            CheckAttribute(RequirementKind.Strength, req.Strength, compiled[attributes.Strength], result);
            CheckAttribute(RequirementKind.Dexterity, req.Dexterity, compiled[attributes.Dexterity], result);
            CheckAttribute(RequirementKind.Intelligence, req.Intelligence, compiled[attributes.Intelligence], result);
            return result.ToArray();
        }

        private static void CheckAttribute(RequirementKind kind, int required, double actual, List<UnmetRequirement> result)
        {
            if (required > 0 && actual < required)
                result.Add(new UnmetRequirement(kind, required, actual));
        }
    }
}
