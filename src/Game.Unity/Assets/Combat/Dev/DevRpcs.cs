using System.Text;
using Unity.Collections;
using Unity.NetCode;

namespace Game.Combat
{
    /// <summary>
    /// Client to server: one dev console line, e.g. "give iron_ring rare". The server runs it on the sender's own character
    /// only when dev commands are allowed there (Game.Unity.Dev's DevCommandServerSystem); otherwise
    /// <see cref="DevRpcSinkSystem"/> answers that they are off.
    /// </summary>
    /// <remarks>
    /// Why the dev RPCs live in Game.Combat, which every build compiles, and not in Game.Unity.Dev: Game.Unity.Dev is
    /// compiled only in the editor and in builds with the ARPG_DEV_TOOLS scripting symbol, while the handshake's RPC
    /// version hash covers every registered RPC type, so the RPC set must be the same in every build. With the RPCs in
    /// Game.Unity.Dev, a dev tools client couldn't join a release server (and the reverse). In a release build nothing sends them, and the sink answers any
    /// that arrive.
    /// </remarks>
    public struct DevCommandRpc : IRpcCommand
    {
        /// <summary>The line as typed; at most <see cref="DevRpcText.MaxBytes"/> UTF-8 bytes (the console refuses longer).</summary>
        public FixedString512Bytes Line;
    }

    /// <summary>Server to the sender only: one line of the answer to a <see cref="DevCommandRpc"/>.</summary>
    public struct DevReplyRpc : IRpcCommand
    {
        /// <summary>True for a command that worked; false for an error or refusal (the console shows it in red).</summary>
        public bool Ok;

        /// <summary>The line, cut to <see cref="DevRpcText.MaxBytes"/> UTF-8 bytes if longer.</summary>
        public FixedString512Bytes Text;
    }

    /// <summary>Text limits and fixed replies for the dev RPCs. Pure; tested in Game.Combat.Tests.</summary>
    public static class DevRpcText
    {
        /// <summary>What a FixedString512Bytes holds: 509 UTF-8 bytes.</summary>
        public const int MaxBytes = 509;

        /// <summary>True when the line fits a <see cref="DevCommandRpc"/> whole.</summary>
        public static bool Fits(string line) => line == null || Encoding.UTF8.GetByteCount(line) <= MaxBytes;

        /// <summary>A fixed string with the text, cut at a character boundary to fit.</summary>
        public static FixedString512Bytes ToFixed(string text)
        {
            var value = new FixedString512Bytes();
            if (!string.IsNullOrEmpty(text))
                value.CopyFromTruncated(text);
            return value;
        }

        /// <summary>
        /// The answer to a dev command the server won't run, with how to turn them on for the kind of server it is.
        /// </summary>
        /// <param name="inEditor">The server runs in the editor.</param>
        /// <param name="devToolsBuild">A build with the ARPG_DEV_TOOLS scripting symbol (Game.Unity.Dev is in it).</param>
        public static string Off(bool inEditor, bool devToolsBuild)
        {
            const string off = "dev commands are off on this server";
            if (inEditor)
                return off + " (turn on ARPG > Dev > Allow Dev Commands, then enter play mode again)";
            if (devToolsBuild)
                return off + " (start the server with -allow-dev-commands)";
            return off + " (release build)";
        }

        /// <summary><see cref="Off"/> for the running build.</summary>
        public static string OffForThisBuild()
        {
#if UNITY_EDITOR
            return Off(true, false);
#elif ARPG_DEV_TOOLS
            return Off(false, true);
#else
            return Off(false, false);
#endif
        }
    }
}
