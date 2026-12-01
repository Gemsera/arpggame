using System;

namespace Game.Core.Data
{
    /// <summary>One data file's text and the path used for it in error messages.</summary>
    public readonly struct DataFile
    {
        /// <summary>Path relative to the data root, with '/' separators (e.g. "stats/core.json").</summary>
        public string Path { get; }
        public string Text { get; }

        public DataFile(string path, string text)
        {
            Path = path ?? throw new ArgumentNullException(nameof(path));
            Text = text ?? throw new ArgumentNullException(nameof(text));
        }

        public override string ToString() => Path;
    }
}