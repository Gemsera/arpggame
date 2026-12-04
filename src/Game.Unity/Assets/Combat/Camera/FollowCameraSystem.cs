using Unity.Entities;
using Unity.NetCode;
using Unity.Transforms;

namespace Game.Combat
{
    /// <summary>
    /// Client presentation: places the <see cref="FollowCameraRig"/> camera on the local player's ghost every frame,
    /// after transforms are up to date. Does nothing without a rig or before the player exists.
    /// </summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation)]
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    public sealed partial class FollowCameraSystem : SystemBase
    {
        protected override void OnCreate()
        {
            RequireForUpdate<Player>();
        }

        protected override void OnUpdate()
        {
            FollowCameraRig rig = FollowCameraRig.Active;
            if (rig == null)
                return;

            foreach (RefRO<LocalToWorld> localToWorld in SystemAPI.Query<RefRO<LocalToWorld>>().WithAll<GhostOwnerIsLocal, Player>())
            {
                rig.Follow(localToWorld.ValueRO.Position);
                break; // one local player
            }
        }
    }
}
