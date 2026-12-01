namespace Game.Core.Data
{
    /// <summary>Rules shared by every data id (stats, tags, later items and skills).</summary>
    public static class DataIds
    {
        /// <summary>True for non-empty ids of lowercase letters, digits and '_'.</summary>
        public static bool IsValid(string id)
        {
            if (string.IsNullOrEmpty(id))
                return false;
            foreach (char c in id)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_';
                if (!ok)
                    return false;
            }
            return true;
        }
    }
}