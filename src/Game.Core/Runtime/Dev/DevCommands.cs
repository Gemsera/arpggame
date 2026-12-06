using System;
using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Loot;
using Game.Core.Stats;

namespace Game.Core.Dev
{
    /// <summary>One dev command's name, syntax and one-line summary, for help.</summary>
    public sealed class DevCommandInfo
    {
        public string Name { get; }
        public string Syntax { get; }
        public string Summary { get; }

        public DevCommandInfo(string name, string syntax, string summary)
        {
            Name = name;
            Syntax = syntax;
            Summary = summary;
        }
    }

    /// <summary>
    /// The dev console's commands. <see cref="Run"/> parses a line and runs it on the context's character; it never throws:
    /// bad input and refusals come back as an error result with a message that says what was wrong.
    /// </summary>
    /// <remarks>
    /// Pure C#: the server's dev system supplies the context (the sender's own character, the data, the dev random stream
    /// and the world hooks) and sends the result's lines back to the sender. Only reachable in editor and development
    /// builds, and only when the server allows dev commands.
    /// </remarks>
    public static class DevCommands
    {
        public const int MaxLevel = 100;

        /// <summary>Largest dev attribute bonus either way: str/dex/int take -10000 to 10000 (0 removes the bonus).</summary>
        public const int MaxAttributeBonus = 10000;

        /// <summary>
        /// Buff source ids reserved for the dev attribute bonuses (strength, dexterity, intelligence, in that order).
        /// High ids, so they never meet real buff instances.
        /// </summary>
        public const int DevBuffIdBase = 0x7FFF0000;

        private static readonly DevCommandInfo[] Infos =
        {
            new DevCommandInfo("give", "give <base> [normal|magic|rare] [unid] [ilvl N]", "rolls an item into your backpack"),
            new DevCommandInfo("drop", "drop <base> [normal|magic|rare] [unid] [ilvl N]", "rolls an item onto the ground at your feet"),
            new DevCommandInfo("level", "level N", $"sets your level (1 to {MaxLevel})"),
            new DevCommandInfo("str", "str N", $"sets a dev bonus to strength, -{MaxAttributeBonus} to {MaxAttributeBonus} (0 removes it)"),
            new DevCommandInfo("dex", "dex N", $"sets a dev bonus to dexterity, -{MaxAttributeBonus} to {MaxAttributeBonus} (0 removes it)"),
            new DevCommandInfo("int", "int N", $"sets a dev bonus to intelligence, -{MaxAttributeBonus} to {MaxAttributeBonus} (0 removes it)"),
            new DevCommandInfo("fill", "fill [base]", "fills every empty backpack cell with 1x1 items"),
            new DevCommandInfo("clear", "clear", "empties the backpack (not your equipment)"),
            new DevCommandInfo("bases", "bases [filter]", "lists item bases: id, class, size, tags, requirements (filter: part of an id, class or tag)"),
            new DevCommandInfo("help", "help [command]", "lists the commands, or shows one"),
        };

        public static IReadOnlyList<DevCommandInfo> All => Infos;

        /// <summary>Runs one console line. Never throws.</summary>
        public static DevResult Run(string line, DevContext context)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));
            if (!DevCommandLine.TryParse(line, out DevCommandLine parsed, out string error))
                return DevResult.Error(error);

            try
            {
                switch (parsed.Command)
                {
                    case "give": return Give(parsed.Args, context, false);
                    case "drop": return Give(parsed.Args, context, true);
                    case "level": return Level(parsed.Args, context);
                    case "str": return Attribute(parsed.Args, context, 0, RequirementResolver.StrengthStat);
                    case "dex": return Attribute(parsed.Args, context, 1, RequirementResolver.DexterityStat);
                    case "int": return Attribute(parsed.Args, context, 2, RequirementResolver.IntelligenceStat);
                    case "fill": return Fill(parsed.Args, context);
                    case "clear": return Clear(parsed.Args, context);
                    case "bases": return Bases(parsed.Args, context);
                    case "help": return Help(parsed.Args);
                    default: return DevResult.Error($"unknown command '{parsed.Command}' (try 'help')");
                }
            }
            catch (Exception e) // a bug in a command must not take the server down; say what happened instead
            {
                return DevResult.Error($"{parsed.Command} failed: {e.Message}");
            }
        }

        // --- give / drop ---

        private static DevResult Give(IReadOnlyList<string> args, DevContext c, bool drop)
        {
            string verb = drop ? "drop" : "give";
            if (args.Count == 0)
                return DevResult.Error($"{verb} needs a base id, e.g. '{verb} iron_ring rare'");
            if (!c.Data.ItemBases.TryGetIndex(args[0], out int baseIndex))
                return DevResult.Error($"unknown base '{args[0]}'");
            if (!DevItemOptions.TryParse(args, 1, out DevItemOptions options, out string error))
                return DevResult.Error(error);

            ItemBaseDefinition itemBase = c.Data.ItemBases[baseIndex];
            int itemLevel = options.ItemLevel > 0 ? options.ItemLevel : Math.Max(c.Character.Level, itemBase.DropLevel);
            Item item = LootGenerator.RollItem(itemBase, itemLevel, options.Rarity, c.Data, c.Random, options.Unidentified);
            string what = Describe(item);
            string note = FewerModsNote(item, options.Rarity);

            if (drop)
            {
                if (!c.World.TryDropAtFeet(item, out string dropError))
                    return DevResult.Error($"couldn't drop {itemBase.Id}: {dropError}");
                return DevResult.Success($"dropped {what} at your feet{note}");
            }

            if (!c.Character.Inventory.TryAutoPlace(item, out int x, out int y))
                return DevResult.Error($"no room in the backpack for {itemBase.Id} ({itemBase.Size.Width}x{itemBase.Size.Height})");
            return DevResult.Success($"gave {what} at ({x}, {y}){note}");
        }

        /// <summary>"iron_ring (Rare, 4 mods, item level 12, unidentified)".</summary>
        private static string Describe(Item item)
            => $"{item.Base.Id} ({item.Rarity}, {item.Mods.Count} mod{(item.Mods.Count == 1 ? "" : "s")}, " +
               $"item level {item.ItemLevel}{(item.IsIdentified ? "" : ", unidentified")})";

        /// <summary>"; only 2 mods could roll on this base" when the item came out a lower rarity than asked; "" otherwise.</summary>
        private static string FewerModsNote(Item item, ItemRarity asked)
            => item.Rarity < asked
                ? $"; only {item.Mods.Count} mod{(item.Mods.Count == 1 ? "" : "s")} could roll on this base"
                : "";

        // --- level / attributes ---

        private static DevResult Level(IReadOnlyList<string> args, DevContext c)
        {
            if (args.Count != 1)
                return DevResult.Error($"level needs one number from 1 to {MaxLevel}, e.g. 'level 20'");
            if (!DevCommandLine.TryNumber(args[0], "level", 1, MaxLevel, out int level, out string error))
                return DevResult.Error(error);

            int was = c.Character.Level;
            List<(string Name, bool Active)> before = Activity(c.Character);
            c.Character.SetLevel(level);
            var lines = new List<string> { $"level {level} (was {was})" };
            AddActivityChanges(before, Activity(c.Character), lines);
            return DevResult.Success(lines);
        }

        private static DevResult Attribute(IReadOnlyList<string> args, DevContext c, int slot, string statId)
        {
            string name = statId == RequirementResolver.StrengthStat ? "str" : statId == RequirementResolver.DexterityStat ? "dex" : "int";
            if (args.Count != 1)
                return DevResult.Error($"{name} needs one number from -{MaxAttributeBonus} to {MaxAttributeBonus}, e.g. '{name} 50'");
            if (!DevCommandLine.TryNumber(args[0], name, -MaxAttributeBonus, MaxAttributeBonus, out int bonus, out string error))
                return DevResult.Error(error);
            if (!c.Data.Stats.TryGetIndex(statId, out int statIndex))
                return DevResult.Error($"this data has no '{statId}' stat");

            var source = new StatSource(StatSourceKind.Buff, DevBuffIdBase + slot);
            List<(string Name, bool Active)> before = Activity(c.Character);
            var lines = new List<string>();
            if (bonus == 0)
            {
                bool removed = c.Character.RemoveStatSource(source);
                lines.Add(removed ? $"removed the dev {statId} bonus" : $"no dev {statId} bonus to remove");
            }
            else
            {
                c.Character.SetStatSource(source, new[] { StatGrant.Plain(statIndex, bonus) });
                lines.Add($"dev {statId} bonus {(bonus > 0 ? "+" : "")}{bonus}");
            }
            lines[0] += $" ({statId} now {StatText.Number(c.Character.Stats[statIndex])})";
            AddActivityChanges(before, Activity(c.Character), lines);
            return DevResult.Success(lines);
        }

        /// <summary>Each equipped item's base id (with its slot) and whether it gives its stats.</summary>
        private static List<(string Name, bool Active)> Activity(Character character)
        {
            var list = new List<(string, bool)>();
            foreach (SlotStatus s in character.Slots)
            {
                if (s.Item != null)
                    list.Add(($"{s.Item.Base.Id} ({s.Definition.Id})", s.IsActive));
            }
            return list;
        }

        private static void AddActivityChanges(List<(string Name, bool Active)> before, List<(string Name, bool Active)> after,
                                               List<string> lines)
        {
            var nowInactive = new List<string>();
            var nowActive = new List<string>();
            for (int i = 0; i < before.Count && i < after.Count; i++)
            {
                if (before[i].Name != after[i].Name || before[i].Active == after[i].Active)
                    continue;
                (after[i].Active ? nowActive : nowInactive).Add(after[i].Name);
            }
            if (nowInactive.Count > 0)
                lines.Add("now inactive: " + string.Join(", ", nowInactive));
            if (nowActive.Count > 0)
                lines.Add("now active again: " + string.Join(", ", nowActive));
        }

        // --- fill / clear ---

        private static DevResult Fill(IReadOnlyList<string> args, DevContext c)
        {
            if (args.Count > 1)
                return DevResult.Error("fill takes at most one base id, e.g. 'fill iron_ring'");

            ItemBaseDefinition itemBase;
            if (args.Count == 1)
            {
                if (!c.Data.ItemBases.TryGetIndex(args[0], out int index))
                    return DevResult.Error($"unknown base '{args[0]}'");
                itemBase = c.Data.ItemBases[index];
                if (itemBase.Size.Width != 1 || itemBase.Size.Height != 1)
                    return DevResult.Error($"fill needs a 1x1 base; {itemBase.Id} is {itemBase.Size.Width}x{itemBase.Size.Height}");
            }
            else
            {
                itemBase = FirstSmallBase(c.Data);
                if (itemBase == null)
                    return DevResult.Error("no 1x1 base in the data; name one, e.g. 'fill <base>'");
            }

            int itemLevel = Math.Max(c.Character.Level, itemBase.DropLevel);
            int placed = 0;
            while (true)
            {
                var item = new Item(itemBase, itemLevel, 0, c.Data.Mods, c.Data.ModCategories);
                if (!c.Character.Inventory.TryAutoPlace(item, out _, out _))
                    break;
                placed++;
            }
            return placed == 0
                ? DevResult.Error("the backpack has no empty cell")
                : DevResult.Success($"filled {placed} cell{(placed == 1 ? "" : "s")} with {itemBase.Id}");
        }

        /// <summary>The first 1x1 base that can drop, else the first 1x1 base; null when there is none.</summary>
        private static ItemBaseDefinition FirstSmallBase(GameData data)
        {
            ItemBaseDefinition any = null;
            foreach (ItemBaseDefinition b in data.ItemBases.All)
            {
                if (b.Size.Width != 1 || b.Size.Height != 1)
                    continue;
                if (b.DropWeight > 0)
                    return b;
                any ??= b;
            }
            return any;
        }

        private static DevResult Clear(IReadOnlyList<string> args, DevContext c)
        {
            if (args.Count > 0)
                return DevResult.Error("clear takes no arguments");

            var items = new List<Item>();
            foreach (GridPlacement<Item> p in c.Character.Inventory.Items)
                items.Add(p.Item);
            if (items.Count == 0)
                return DevResult.Success("the backpack is already empty");

            foreach (Item item in items)
            {
                c.Character.Inventory.Remove(item);
                c.World.Forget(item);
            }
            return DevResult.Success($"cleared {items.Count} item{(items.Count == 1 ? "" : "s")} from the backpack");
        }

        // --- bases ---

        /// <summary>
        /// One line per item base, "rusted_axe  one_hand_axe  2x3  axe,one_hand,weapon  level 1, str 10". Bases and tags come
        /// in registry order, which the loaders sort by id (a TagSet keeps no file order). The filter matches
        /// case-insensitively as part of the id, the class id or any tag.
        /// </summary>
        private static DevResult Bases(IReadOnlyList<string> args, DevContext c)
        {
            if (args.Count > 1)
                return DevResult.Error("bases takes at most one filter, e.g. 'bases axe'");
            string filter = args.Count == 1 ? args[0] : null;

            var lines = new List<string>();
            var tags = new List<string>();
            foreach (ItemBaseDefinition b in c.Data.ItemBases.All)
            {
                string classId = c.Data.ItemClasses[b.ClassIndex].Id;
                tags.Clear();
                for (int t = 0; t < c.Data.ItemTags.Count; t++)
                {
                    if (b.Tags.Contains(t))
                        tags.Add(c.Data.ItemTags[t]);
                }
                if (filter != null && !Matches(b.Id, filter) && !Matches(classId, filter) && !tags.Exists(t => Matches(t, filter)))
                    continue;
                lines.Add($"{b.Id}  {classId}  {b.Size.Width}x{b.Size.Height}  " +
                          $"{(tags.Count > 0 ? string.Join(",", tags) : "no tags")}  {Requirements(b.Requirements)}");
            }
            if (lines.Count == 0)
                return DevResult.Error(filter == null ? "the data has no item bases" : $"no base matches '{filter}'");
            return DevResult.Success(lines);
        }

        private static bool Matches(string text, string filter) => text.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>"level 1, str 10", only the parts above 0; "no requirements" for none.</summary>
        private static string Requirements(ItemRequirements r)
        {
            var parts = new List<string>(4);
            if (r.Level > 0) parts.Add($"level {r.Level}");
            if (r.Strength > 0) parts.Add($"str {r.Strength}");
            if (r.Dexterity > 0) parts.Add($"dex {r.Dexterity}");
            if (r.Intelligence > 0) parts.Add($"int {r.Intelligence}");
            return parts.Count > 0 ? string.Join(", ", parts) : "no requirements";
        }

        // --- help ---

        private static DevResult Help(IReadOnlyList<string> args)
        {
            if (args.Count > 1)
                return DevResult.Error("help takes at most one command name, e.g. 'help give'");
            if (args.Count == 1)
            {
                string name = args[0].ToLowerInvariant();
                foreach (DevCommandInfo info in Infos)
                {
                    if (info.Name == name)
                        return DevResult.Success($"{info.Syntax}: {info.Summary}");
                }
                return DevResult.Error($"unknown command '{args[0]}' (try 'help')");
            }

            var lines = new List<string>(Infos.Length);
            foreach (DevCommandInfo info in Infos)
                lines.Add($"{info.Syntax}: {info.Summary}");
            return DevResult.Success(lines);
        }
    }
}
