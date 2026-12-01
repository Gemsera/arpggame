using System;
using System.Collections.Generic;

namespace Game.Core.Data
{
    /// <summary>
    /// Thrown when game data fails validation. Carries every error found,
    /// not just the first, so data authors can fix a file in one go.
    /// </summary>
    public sealed class DataLoadException : Exception
    {
        public IReadOnlyList<string> Errors { get; }

        public DataLoadException(string domain, IReadOnlyList<string> errors)
            : base(BuildMessage(domain, errors))
        {
            Errors = errors;
        }

        private static string BuildMessage(string domain, IReadOnlyList<string> errors)
        {
            return $"{domain} data has {errors.Count} error(s):{Environment.NewLine}  "
                 + string.Join(Environment.NewLine + "  ", errors);
        }
    }
}