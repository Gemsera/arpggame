using Game.Core.Skills;

namespace Game.Core.Characters
{
    /// <summary>
    /// A skill a character has, at a level. Given directly for now (<see cref="Character.SetSkill"/>); later
    /// it comes from a gem in a gem cluster. The skill compiler doesn't care which.
    /// </summary>
    public readonly struct CharacterSkill
    {
        public SkillDefinition Skill { get; }

        /// <summary>1 to the skill's max level.</summary>
        public int Level { get; }

        public CharacterSkill(SkillDefinition skill, int level)
        {
            Skill = skill;
            Level = level;
        }

        public override string ToString() => $"{Skill?.Id} {Level}";
    }
}
