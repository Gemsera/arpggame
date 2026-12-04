using Unity.Entities;

namespace Game.Combat
{
    /// <summary>
    /// A singleton tag a world gets when its game data failed to load. Combat systems that need data use
    /// <c>RequireForUpdate</c> on data-dependent singletons, or check for this, and skip cleanly instead of throwing.
    /// </summary>
    public struct GameDataMissing : IComponentData
    {
    }
}
