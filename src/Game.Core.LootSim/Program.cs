using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Loot;

namespace Game.Core.LootSim
{
    /// <summary>
    /// Simulates monster kills against the real data folder and prints what drops.
    /// Usage: dotnet run --project src/Game.Core.LootSim -- [options]
    /// </summary>
    public static class Program
    {
        private const string Usage =
@"Simulates monster kills and prints what drops.

Options:
  --kills N        kills per monster rarity (default 100000)
  --level N        monster / item level (default 70)
  --monster NAME   normal, magic, rare, unique or all (default all)
  --quantity N     increased item quantity in % (default 0)
  --rarity N       increased item rarity in % (default 0)
  --seed N         first seed (default 0)
  --top N          how many bases and mods to list (default 10)
  --data PATH      data folder (default: found by walking up from here)
  --help           show this text";

        public static int Main(string[] args)
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

            Options options;
            try
            {
                options = Options.Parse(args);
            }
            catch (ArgumentException e)
            {
                Console.Error.WriteLine(e.Message);
                Console.Error.WriteLine();
                Console.Error.WriteLine(Usage);
                return 1;
            }
            if (options.Help)
            {
                Console.WriteLine(Usage);
                return 0;
            }

            string dataRoot = options.DataRoot ?? FindDataRoot();
            if (dataRoot == null)
            {
                Console.Error.WriteLine("Couldn't find a data folder (data/stats) here or above; pass --data PATH.");
                return 1;
            }

            GameData data;
            try
            {
                data = GameDataLoader.LoadFromDisk(dataRoot);
            }
            catch (DataLoadException e)
            {
                Console.Error.WriteLine(e.Message);
                return 2;
            }

            Console.WriteLine($"Loot simulation: {options.Kills:N0} kills per rarity, item level {options.Level}, " +
                              $"quantity +{options.Quantity}%, rarity +{options.Rarity}%, first seed {options.Seed}");
            Console.WriteLine($"Data: {Path.GetFullPath(dataRoot)}");

            foreach (MonsterRarity rarity in options.Monsters)
            {
                var timer = Stopwatch.StartNew();
                LootReport report = LootSimulator.Run(data, rarity, options.Level, options.Kills,
                                                      options.Seed, options.Quantity, options.Rarity);
                Print(report, options.Top, timer.Elapsed);
            }
            return 0;
        }

        private static void Print(LootReport r, int top, TimeSpan elapsed)
        {
            Console.WriteLine();
            Console.WriteLine($"=== {r.MonsterRarity.ToString().ToLowerInvariant()} monsters ===");

            double perKill = r.Kills == 0 ? 0 : r.Items / (double)r.Kills;
            Console.WriteLine($"Items:        {r.Items:N0} ({perKill:0.000} per kill)");
            if (r.Items == 0)
            {
                Console.WriteLine($"({elapsed.TotalSeconds:0.00} s)");
                return;
            }

            Console.WriteLine("Rarity:       " + string.Join("  ", new[] { ItemRarity.Normal, ItemRarity.Magic, ItemRarity.Rare }
                .Select(x => $"{x.ToString().ToLowerInvariant()} {Share(r.ByRarity[(int)x], r.Items)}")));
            Console.WriteLine($"Unidentified: {Share(r.Unidentified, r.Items)}");
            Console.WriteLine("Mod count:    " + string.Join("  ", r.ModCounts.Select(kv => $"{kv.Key}: {Share(kv.Value, r.Items)}")));
            Console.WriteLine("Mod cap:      " + string.Join("  ", r.ModCaps.Select(kv => $"{kv.Key}: {Share(kv.Value, r.Items)}")));
            PrintTop("Bases (share of items):", r.Bases, r.Items, top);
            PrintTop("Mods (share of items carrying it):", r.Mods, r.Items, top);
            Console.WriteLine($"({elapsed.TotalSeconds:0.00} s)");
        }

        private static void PrintTop(string title, IReadOnlyDictionary<string, int> counts, int items, int top)
        {
            Console.WriteLine(title);
            if (counts.Count == 0)
            {
                Console.WriteLine("  (none)");
                return;
            }
            foreach (KeyValuePair<string, int> kv in counts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Take(top))
                Console.WriteLine($"  {kv.Key,-36} {Share(kv.Value, items),7}");
        }

        private static string Share(int count, int total) => $"{100.0 * count / total:0.0}%";

        private static string FindDataRoot()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "data");
                if (Directory.Exists(Path.Combine(candidate, "stats")))
                    return candidate;
                dir = dir.Parent;
            }
            return null;
        }

        private sealed class Options
        {
            public int Kills = 100000;
            public int Level = 70;
            public int Quantity;
            public int Rarity;
            public ulong Seed;
            public int Top = 10;
            public string DataRoot;
            public bool Help;
            public MonsterRarity[] Monsters = { MonsterRarity.Normal, MonsterRarity.Magic, MonsterRarity.Rare, MonsterRarity.Unique };

            public static Options Parse(string[] args)
            {
                var o = new Options();
                for (int i = 0; i < args.Length; i++)
                {
                    string name = args[i];
                    if (name == "--help" || name == "-h")
                    {
                        o.Help = true;
                        continue;
                    }
                    if (i + 1 >= args.Length)
                        throw new ArgumentException($"Missing value for {name}.");
                    string value = args[++i];

                    switch (name)
                    {
                        case "--kills": o.Kills = Int(name, value, 0); break;
                        case "--level": o.Level = Int(name, value, 1); break;
                        case "--quantity": o.Quantity = Int(name, value, int.MinValue); break;
                        case "--rarity": o.Rarity = Int(name, value, int.MinValue); break;
                        case "--top": o.Top = Int(name, value, 1); break;
                        case "--data": o.DataRoot = value; break;
                        case "--seed":
                            if (!ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out o.Seed))
                                throw new ArgumentException($"--seed must be a whole number, 0 or higher (got '{value}').");
                            break;
                        case "--monster":
                            o.Monsters = value == "all" ? o.Monsters : new[] { Monster(value) };
                            break;
                        default:
                            throw new ArgumentException($"Unknown option '{name}'.");
                    }
                }
                return o;
            }

            private static int Int(string name, string value, int min)
            {
                if (!int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n) || n < min)
                    throw new ArgumentException($"{name} must be a whole number{(min > int.MinValue ? $", {min} or higher" : "")} (got '{value}').");
                return n;
            }

            private static MonsterRarity Monster(string value)
            {
                switch (value)
                {
                    case "normal": return MonsterRarity.Normal;
                    case "magic": return MonsterRarity.Magic;
                    case "rare": return MonsterRarity.Rare;
                    case "unique": return MonsterRarity.Unique;
                    default: throw new ArgumentException($"--monster must be normal, magic, rare, unique or all (got '{value}').");
                }
            }
        }
    }
}