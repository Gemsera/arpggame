using System;

namespace Game.Core.Characters
{
    /// <summary>
    /// Picks the class a new player character gets until class choice exists: a configured class id, or the first
    /// class in data order when none is configured. An unknown id is an error that falls back to the first class,
    /// so the game stays playable.
    /// </summary>
    public static class DefaultCharacterClass
    {
        /// <param name="classes">The loaded classes.</param>
        /// <param name="requestedId">The configured class id; null, empty or whitespace means "the first class".</param>
        /// <param name="error">
        /// Null when <paramref name="requestedId"/> was found or not given; otherwise a message naming the problem
        /// (an unknown id, or no classes at all).
        /// </param>
        /// <returns>The class index to use, or -1 when there are no classes.</returns>
        public static int Resolve(CharacterClassRegistry classes, string requestedId, out string error)
        {
            if (classes == null)
                throw new ArgumentNullException(nameof(classes));

            if (classes.Count == 0)
            {
                error = "There are no character classes in data/character_classes, so no character can be made.";
                return -1;
            }

            if (string.IsNullOrWhiteSpace(requestedId))
            {
                error = null;
                return 0;
            }

            if (classes.TryGetIndex(requestedId, out int index))
            {
                error = null;
                return index;
            }

            error = $"Unknown default character class '{requestedId}'; using '{classes[0].Id}', the first class.";
            return 0;
        }
    }
}
