using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Combat
{
    /// <summary>
    /// Client: reads the Input System's project-wide actions and writes them as a <see cref="PlayerCommand"/> on the
    /// local player's ghost. Player/Move (WASD, arrows, a stick) becomes a camera-relative direction. Holding
    /// Player/Attack (left mouse button, a gamepad button) asks to use the skill, aimed at the ground point under the
    /// mouse; without a mouse, or when the mouse ray misses the ground, the aim is a little ahead of where the player
    /// faces. A mouse press that starts on clickable UI (a ground label, see <see cref="UiPointerGate"/>) doesn't use the
    /// skill until released (<see cref="SkillClickGate"/>). The only place raw input is read; netcode sends the intents
    /// to the server.
    /// </summary>
    /// <remarks>
    /// While <see cref="TextInputGate.IsTyping"/> (the dev console is open), the command is still written every tick, but
    /// neutral: no movement and no skill. Skipping the write instead would leave the last command in place, so a held W
    /// would keep the character walking while the player types.
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation)]
    [UpdateInGroup(typeof(GhostInputSystemGroup))]
    public sealed partial class PlayerInputSystem : SystemBase
    {
        public const string MoveActionPath = "Player/Move";
        public const string AttackActionPath = "Player/Attack";

        /// <summary>How far ahead of the player the fallback aim point is, in world units.</summary>
        public const float FallbackAimDistance = 5f;

        /// <summary>The ground plane's height, where mouse aiming meets the ground.</summary>
        public const float GroundHeight = 0f;

        private InputAction _move;
        private InputAction _attack;
        private bool _reportedMissingMove;
        private bool _reportedMissingAttack;
        private bool _pressStartedOnUi; // the current attack press began over a ground label (or other clickable UI)

        protected override void OnCreate()
        {
            RequireForUpdate<NetworkStreamInGame>();
            RequireForUpdate<Player>();
        }

        protected override void OnUpdate()
        {
            InputAction move = FindAction(ref _move, MoveActionPath, ref _reportedMissingMove, "the player can't move");
            InputAction attack = FindAction(ref _attack, AttackActionPath, ref _reportedMissingAttack, "the player can't use skills");

            float2 stick = move != null ? (float2)move.ReadValue<Vector2>() : float2.zero;
            bool held = attack != null && attack.IsPressed();
            bool pressed = attack != null && attack.WasPressedThisFrame();
            bool overUi = pressed && PressedWithMouse(attack) && Mouse.current != null
                          && UiPointerGate.IsOverClickable(Mouse.current.position.ReadValue());
            bool useSkill = SkillClickGate.UseSkill(held, pressed, overUi, ref _pressStartedOnUi);

            FollowCameraRig rig = FollowCameraRig.Active;
            float yaw = rig != null ? rig.Yaw : 0f;
            Camera camera = rig != null ? rig.GetComponent<Camera>() : null;
            if (camera == null)
                camera = Camera.main;

            PlayerCommand command;
            if (TextInputGate.IsTyping)
            {
                command = default; // neutral: no movement intent, no skill
            }
            else
            {
                command = MoveInputMath.FromStick(stick, yaw);
                command.UseSkill = useSkill;
            }

            foreach (var (playerCommand, transform) in SystemAPI.Query<RefRW<PlayerCommand>, RefRO<LocalTransform>>()
                         .WithAll<GhostOwnerIsLocal, Player>())
            {
                command.AimPoint = AimPoint(camera, transform.ValueRO);
                playerCommand.ValueRW = command;
            }
        }

        /// <summary>Only a mouse press can be a click on UI; a gamepad button attacks wherever the cursor rests.</summary>
        private static bool PressedWithMouse(InputAction attack) => attack.activeControl?.device is Mouse;

        private static float2 AimPoint(Camera camera, in LocalTransform player)
        {
            Mouse mouse = Mouse.current;
            if (camera != null && mouse != null)
            {
                Ray ray = camera.ScreenPointToRay(mouse.position.ReadValue());
                if (GroundPick.TryIntersect(ray.origin, ray.direction, GroundHeight, out float3 point))
                    return point.xz;
            }
            return player.Position.xz + FacingMath.Forward(player.Rotation) * FallbackAimDistance;
        }

        private static InputAction FindAction(ref InputAction cached, string path, ref bool reported, string consequence)
        {
            if (cached != null)
                return cached;

            InputActionAsset actions = InputSystem.actions;
            cached = actions != null ? actions.FindAction(path) : null;
            if (cached == null)
            {
                if (!reported)
                {
                    Debug.LogError($"[Combat] No '{path}' action in the project-wide input actions " +
                                   $"(Project Settings > Input System Package); {consequence}.");
                    reported = true;
                }
                return null;
            }

            if (!cached.enabled)
                cached.Enable();
            return cached;
        }
    }
}
