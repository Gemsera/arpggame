using System.Collections.Generic;
using Game.Core.Data;

namespace Game.Core.Stats
{
    /// <summary>
    /// Loads a tag registry from tag files shaped like
    /// <c>{ "tags": ["attack", "spell", "projectile"] }</c>.
    /// Reports every error from every file in one <see cref="DataLoadException"/>.
    /// Each tag family (skill tags, item tags, mod tags) loads into its own registry.
    /// </summary>
    public static class TagDataLoader
    {
        /// <summary>Loads skill/stat tags; errors read "Tag data has ...".</summary>
        public static TagRegistry Load(IEnumerable<DataFile> files) => Load(files, "Tag");

        /// <summary>Loads one tag family; <paramref name="domain"/> names it in errors (e.g. "Item tag").</summary>
        public static TagRegistry Load(IEnumerable<DataFile> files, string domain)
        {

            string[] ids = IdListLoader.Load(files, "tags", "tag", domain, TagSet.Capacity);
            return new TagRegistry(ids);
        }
    }
}