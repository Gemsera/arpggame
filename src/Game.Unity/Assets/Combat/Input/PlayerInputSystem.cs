using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Combat
{
    /// <summary>
    /// Client: reads the Input System's Player/Move action (the project-wide actions: WASD, arrows, a gamepad stick)
    /// and writes it as a camera-relative <see cref="PlayerMoveInput"/> on the local player's ghost. The only place
    /// raw input is read for movement; netcode sends the intent to the server.
    /// </summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation)]
    [UpdateInGroup(typeof(GhostInputSystemGroup))]
    public sealed partial class PlayerInputSystem : SystemBase
    {
        public const string MoveActionPath = "Player/Move";

        private InputAction _move;
        private bool _reportedMissing;

        protected override void OnCreate()
        {
            RequireForUpdate<NetworkStreamInGame>();
            RequireForUpdate<Player>();
        }

        protected override void OnUpdate()
        {
            InputAction move = FindMoveAction();
            float2 stick = move != null ? (float2)move.ReadValue<Vector2>() : float2.zero;

            FollowCameraRig rig = FollowCameraRig.Active;
            float yaw = rig != null ? rig.Yaw : 0f;
            PlayerMoveInput input = MoveInputMath.FromStick(stick, yaw);

            foreach (RefRW<PlayerMoveInput> playerInput in SystemAPI.Query<RefRW<PlayerMoveInput>>().WithAll<GhostOwnerIsLocal, Player>())
                playerInput.ValueRW = input;
        }

        private InputAction FindMoveAction()
        {
            if (_move != null)
                return _move;

            InputActionAsset actions = InputSystem.actions;
            _move = actions != null ? actions.FindAction(MoveActionPath) : null;
            if (_move == null)
            {
                if (!_reportedMissing)
                {
                    Debug.LogError($"[Combat] No '{MoveActionPath}' action in the project-wide input actions " +
                                   "(Project Settings > Input System Package); the player can't move.");
                    _reportedMissing = true;
                }
                return null;
            }

            if (!_move.enabled)
                _move.Enable();
            return _move;
        }
    }
}
