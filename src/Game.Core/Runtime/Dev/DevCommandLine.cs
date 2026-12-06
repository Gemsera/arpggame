using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core.Items;

namespace Game.Core.Dev
{
    /// <summary>A console line split into a command and its arguments, by whitespace. The command is lower-cased.</summary>
    public sealed class DevCommandLine
    {
        private readonly string[] _args;

        public string Command { get; }
        public IReadOnlyList<string> Args => _args;

        private DevCommandLine(string command, string[] args)
        {
            Command = command;
            _args = args;
        }

        /// <summary>Splits a line. False, with a reason, for an empty line.</summary>
        public static bool TryParse(string line, out DevCommandLine parsed, out string error)
        {
            parsed = null;
            string[] tokens = (line ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                error = "type a command (try 'help')";
                return false;
            }
            var args = new string[tokens.Length - 1];
            Array.Copy(tokens, 1, args, 0, args.Length);
            parsed = new DevCommandLine(tokens[0].ToLowerInvariant(), args);
            error = null;
            return true;
        }

        /// <summary>Reads a whole number in [min, max]. False with "'what' needs a number from min to max; got 'x'".</summary>
        public static bool TryNumber(string token, string what, int min, int max, out int value, out string error)
        {
            if (token != null && int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                && value >= min && value <= max)
            {
                error = null;
                return true;
            }
            value = 0;
            error = token == null
                ? $"'{what}' needs a number from {min} to {max}"
                : $"'{what}' needs a number from {min} to {max}; got '{token}'";
            return false;
        }
    }

    /// <summary>The item options of give and drop: [normal|magic|rare] [unid] [ilvl N], in any order, each at most once.</summary>
    public readonly struct DevItemOptions
    {
        public const int MaxItemLevel = 100;

        public ItemRarity Rarity { get; }
        public bool Unidentified { get; }

        /// <summary>The item level asked for; 0 when not given (the command picks a default).</summary>
        public int ItemLevel { get; }

        private DevItemOptions(ItemRarity rarity, bool unidentified, int itemLevel)
        {
            Rarity = rarity;
            Unidentified = unidentified;
            ItemLevel = itemLevel;
        }

        /// <summary>Reads the options from <paramref name="args"/> starting at <paramref name="start"/>.</summary>
        public static bool TryParse(IReadOnlyList<string> args, int start, out DevItemOptions options, out string error)
        {
            options = default;
            ItemRarity rarity = ItemRarity.Normal;
            string rarityToken = null;
            bool unid = false;
            int itemLevel = 0;

            for (int i = start; i < args.Count; i++)
            {
                string token = args[i].ToLowerInvariant();
                switch (token)
                {
                    case "normal":
                    case "magic":
                    case "rare":
                        if (rarityToken != null)
                        {
                            error = $"rarity given twice: '{rarityToken}' and '{token}'";
                            return false;
                        }
                        rarityToken = token;
                        rarity = token == "normal" ? ItemRarity.Normal : token == "magic" ? ItemRarity.Magic : ItemRarity.Rare;
                        break;
                    case "unid":
                        if (unid)
                        {
                            error = "'unid' given twice";
                            return false;
                        }
                        unid = true;
                        break;
                    case "ilvl":
                        if (itemLevel != 0)
                        {
                            error = "'ilvl' given twice";
                            return false;
                        }
                        string number = i + 1 < args.Count ? args[i + 1] : null;
                        if (!DevCommandLine.TryNumber(number, "ilvl", 1, MaxItemLevel, out itemLevel, out error))
                            return false;
                        i++;
                        break;
                    default:
                        error = $"unknown option '{args[i]}' (expected normal, magic, rare, unid or ilvl N)";
                        return false;
                }
            }
            options = new DevItemOptions(rarity, unid, itemLevel);
            error = null;
            return true;
        }
    }
}
