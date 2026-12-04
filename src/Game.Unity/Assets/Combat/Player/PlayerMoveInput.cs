using Game.Core.Movement;
using Unity.Mathematics;
using Unity.NetCode;

namespace Game.Combat
{
    /// <summary>
    /// The player's movement intent for a tick, sent from the owning client to the server as netcode input.
    /// Never raw keys: <see cref="PlayerInputSystem"/> turns keys or a stick into a world-space direction, and later
    /// click-to-move fills in a target point. Prediction and the server read it through
    /// <see cref="GroundConvert.ToIntent"/> and move with <see cref="GroundMotion.Step"/>, which cleans it up
    /// (the client isn't trusted).
    /// </summary>
    public struct PlayerMoveInput : IInputComponentData
    {
        public MoveIntentKind Kind;

        /// <summary>World-space ground direction (x, z), length 0 to 1, for Direction; a world point (x, z) for Target.</summary>
        public float2 Value;
    }
}
