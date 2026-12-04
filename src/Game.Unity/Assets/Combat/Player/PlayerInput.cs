using Game.Core.Movement;
using Unity.Mathematics;
using Unity.NetCode;

namespace Game.Combat
{
    /// <summary>
    /// The player's input for a tick, sent from the owning client to the server as netcode input: a movement intent and
    /// a skill intent. Never raw keys: <see cref="PlayerInputSystem"/> turns keys, a stick and the mouse into these.
    /// Prediction and the server read the movement through <see cref="GroundConvert.ToIntent"/> and move with
    /// <see cref="GroundMotion.Step"/>; the skill part starts uses in <see cref="SkillUseSystem"/>. The client isn't
    /// trusted: the step cleans up the movement, and a skill starts only when the server's timing allows it.
    /// </summary>
    /// <remarks>
    /// Inside Game.Combat this name means this struct; the Input System's PlayerInput MonoBehaviour isn't used.
    /// </remarks>
    public struct PlayerInput : IInputComponentData
    {
        public MoveIntentKind Kind;

        /// <summary>World-space ground direction (x, z), length 0 to 1, for Direction; a world point (x, z) for Target.</summary>
        public float2 Value;

        /// <summary>The skill button is held: start a use whenever none is in progress.</summary>
        public bool UseSkill;

        /// <summary>The ground point (x, z) aimed at; a use locks it when it starts.</summary>
        public float2 AimPoint;
    }
}
