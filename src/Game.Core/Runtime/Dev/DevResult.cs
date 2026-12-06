using System;
using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Items;

namespace Game.Core.Dev
{
    /// <summary>
    /// What a dev command needs from the world outside Game.Core. The server implements it; tests fake it.
    /// </summary>
    public interface IDevWorld
    {
        /// <summary>Puts the item on the ground at the player's feet. False, with the reason, if it can't.</summary>
        bool TryDropAtFeet(Item item, out string error);

        /// <summary>The item left the game for good (a dev command deleted it): release whatever is still held for it.</summary>
        void Forget(Item item);
    }

    /// <summary>Everything a dev command runs against: the sender's own character, the data, a random stream, the world.</summary>
    public sealed class DevContext
    {
        public Character Character { get; }
        public GameData Data { get; }

        /// <summary>The server's dev stream: dev rolls never shift loot or combat rolls.</summary>
        public GameRandom Random { get; }

        public IDevWorld World { get; }

        public DevContext(Character character, GameData data, GameRandom random, IDevWorld world)
        {
            Character = character ?? throw new ArgumentNullException(nameof(character));
            Data = data ?? throw new ArgumentNullException(nameof(data));
            Random = random ?? throw new ArgumentNullException(nameof(random));
            World = world ?? throw new ArgumentNullException(nameof(world));
        }
    }

    /// <summary>A dev command's answer: whether it worked, and the lines to show in the console.</summary>
    public sealed class DevResult
    {
        private readonly string[] _lines;

        public bool Ok { get; }

        /// <summary>One or more lines; errors have exactly one.</summary>
        public IReadOnlyList<string> Lines => _lines;

        private DevResult(bool ok, string[] lines)
        {
            Ok = ok;
            _lines = lines;
        }

        public static DevResult Success(params string[] lines)
        {
            if (lines == null || lines.Length == 0)
                throw new ArgumentException("A result has at least one line.", nameof(lines));
            return new DevResult(true, (string[])lines.Clone());
        }

        public static DevResult Success(IReadOnlyList<string> lines)
        {
            if (lines == null || lines.Count == 0)
                throw new ArgumentException("A result has at least one line.", nameof(lines));
            var copy = new string[lines.Count];
            for (int i = 0; i < copy.Length; i++)
                copy[i] = lines[i];
            return new DevResult(true, copy);
        }

        public static DevResult Error(string message)
            => new DevResult(false, new[] { message ?? throw new ArgumentNullException(nameof(message)) });

        public override string ToString() => (Ok ? "ok: " : "error: ") + string.Join(" / ", _lines);
    }
}
