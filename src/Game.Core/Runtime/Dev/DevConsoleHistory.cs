using System;
using System.Collections.Generic;

namespace Game.Core.Dev
{
    /// <summary>
    /// The console's line history for the up and down keys: newest last, at most <see cref="Capacity"/> lines, a line equal
    /// to the newest one not stored twice. Walking up from the end keeps the unsent draft, which walking back down returns.
    /// </summary>
    public sealed class DevConsoleHistory
    {
        public const int Capacity = 50;

        private readonly List<string> _lines = new List<string>();
        private int _cursor; // == _lines.Count when not walking
        private string _draft = "";

        public int Count => _lines.Count;

        /// <summary>Stores a sent line (blank lines are ignored) and stops walking.</summary>
        public void Add(string line)
        {
            if (!string.IsNullOrWhiteSpace(line) && (_lines.Count == 0 || _lines[_lines.Count - 1] != line))
            {
                _lines.Add(line);
                if (_lines.Count > Capacity)
                    _lines.RemoveAt(0);
            }
            _cursor = _lines.Count;
            _draft = "";
        }

        /// <summary>The next older line (up key); the oldest stays put. <paramref name="current"/> is kept as the draft when leaving the end.</summary>
        public string Older(string current)
        {
            if (_lines.Count == 0)
                return current ?? "";
            if (_cursor == _lines.Count)
                _draft = current ?? "";
            _cursor = Math.Max(0, _cursor - 1);
            return _lines[_cursor];
        }

        /// <summary>The next newer line (down key); past the newest, the draft.</summary>
        public string Newer()
        {
            if (_cursor >= _lines.Count)
                return _draft;
            _cursor++;
            return _cursor == _lines.Count ? _draft : _lines[_cursor];
        }
    }
}
