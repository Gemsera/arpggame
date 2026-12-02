namespace Game.Core.Items
{
    /// <summary>
    /// What a character needs to use an item: level and attributes, each 0 or higher (0 = none).
    /// Checked by <see cref="RequirementResolver"/>: an equipped item whose requirements
    /// aren't met stays equipped but gives nothing.
    /// </summary>
    public readonly struct ItemRequirements
    {
        public static readonly ItemRequirements None = default;

        public int Level { get; }
        public int Strength { get; }
        public int Dexterity { get; }
        public int Intelligence { get; }

        internal ItemRequirements(int level, int strength, int dexterity, int intelligence)
        {
            Level = level;
            Strength = strength;
            Dexterity = dexterity;
            Intelligence = intelligence;
        }

        public override string ToString()
            => $"level {Level}, str {Strength}, dex {Dexterity}, int {Intelligence}";
    }
}
