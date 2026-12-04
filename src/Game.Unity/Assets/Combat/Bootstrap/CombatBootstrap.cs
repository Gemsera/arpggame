using Unity.NetCode;
using UnityEngine;
using UnityEngine.Scripting;

// Entities' source generators write "Unity.Entities..." without "global::". Inside any namespace under "Game", C# would
// resolve "Unity" to a "Game.Unity" namespace if one existed in any referenced assembly, and the generated code would
// fail. So no namespace in this project may start with Game.Unity: Unity-side code uses Game.Combat, Game.DataLoading
// and Game.Dev.
namespace Game.Combat
{
    /// <summary>
    /// Creates the netcode worlds. With Play Mode set to Client &amp; Server (Netcode's PlayMode Tools), that's a server
    /// world and a client world in one process, and the client connects to the server automatically on
    /// <see cref="Port"/>: host mode for now.
    /// </summary>
    /// <remarks>
    /// Respects <see cref="OverrideAutomaticNetcodeBootstrap"/> in the active scene: where it disables netcode (the
    /// CharacterSheetDev scene), this returns false and Entities creates its usual local world instead.
    /// </remarks>
    [Preserve]
    public sealed class CombatBootstrap : ClientServerBootstrap
    {
        /// <summary>The port the server listens on and the client connects to.</summary>
        public const ushort Port = 7979;

        public override bool Initialize(string defaultWorldName)
        {
            // A custom bootstrap must check this itself, or scene overrides have no effect.
            if (!DetermineIfBootstrappingEnabled())
                return false;

            // Netcode can't tick while the application is paused, which tabbing out would otherwise do.
            Application.runInBackground = true;
            AutoConnectPort = Port;
            return base.Initialize(defaultWorldName);
        }
    }
}
