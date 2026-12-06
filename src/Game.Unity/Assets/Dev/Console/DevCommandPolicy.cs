using System;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
#endif

namespace Game.Dev
{
    /// <summary>Whether a server runs dev commands, and why: shown in the server's log when its world starts.</summary>
    public readonly struct DevCommandAccess
    {
        public bool Allowed { get; }
        public string Reason { get; }

        public DevCommandAccess(bool allowed, string reason)
        {
            Allowed = allowed;
            Reason = reason;
        }
    }

    /// <summary>
    /// The server-side switch for dev commands, on top of Game.Unity.Dev only being compiled in the editor and in builds
    /// with the <see cref="BuildSymbol"/> scripting symbol (its asmdef's define constraint):
    /// <list type="bullet">
    /// <item>Editor: the ARPG > Dev > Allow Dev Commands menu item, a per-user EditorPrefs setting for this project. A
    /// missing setting means ON, so play mode as host works with no setup.</item>
    /// <item>Dev tools build (<see cref="BuildSymbol"/>): off unless the server was started with <see cref="AllowFlag"/>.</item>
    /// <item>Any other build: Game.Unity.Dev isn't compiled; DevRpcSinkSystem answers that they are off.</item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// <para>
    /// Not DEVELOPMENT_BUILD: Unity 6.6 deprecates it (warning UAC0009). The Development Build option no longer decides
    /// what managed code contains, and a shipped game can be given a development player binary without rebuilding its
    /// scripts. Only a build made with the dev build profile, which sets <see cref="BuildSymbol"/>, has these tools.
    /// </para>
    /// </remarks>
    /// <remarks>
    /// DevCommandServerSystem reads this when the server world is created (its OnCreate), into the system, never into a
    /// static: with domain reload off, statics survive between play sessions, and toggling the menu item then entering
    /// play mode again must take effect.
    /// </remarks>
    public static class DevCommandPolicy
    {
        public const string AllowFlag = "-allow-dev-commands";

        /// <summary>The scripting symbol that compiles Game.Unity.Dev into a build (set it in the dev build profile only).</summary>
        public const string BuildSymbol = "ARPG_DEV_TOOLS";
        public const string MenuPath = "ARPG/Dev/Allow Dev Commands";

        /// <summary>The decision, from the facts. Pure, for tests.</summary>
        /// <param name="inEditor">Running in the editor (play mode).</param>
        /// <param name="editorSetting">The editor setting (true when it was never set).</param>
        /// <param name="devToolsBuild">A build with <see cref="BuildSymbol"/> (not the editor).</param>
        /// <param name="commandLine">The process's command-line arguments; null counts as none.</param>
        public static DevCommandAccess Decide(bool inEditor, bool editorSetting, bool devToolsBuild,
                                              IReadOnlyList<string> commandLine)
        {
            if (inEditor)
            {
                return editorSetting
                    ? new DevCommandAccess(true, "editor setting " + MenuDisplay + " is on")
                    : new DevCommandAccess(false, "editor setting " + MenuDisplay + " is off");
            }
            if (devToolsBuild)
            {
                return HasFlag(commandLine)
                    ? new DevCommandAccess(true, "started with " + AllowFlag)
                    : new DevCommandAccess(false, "dev tools build started without " + AllowFlag);
            }
            return new DevCommandAccess(false, "release build");
        }

        /// <summary>The decision for this process, read now.</summary>
        public static DevCommandAccess ForThisProcess()
        {
#if UNITY_EDITOR
            return Decide(true, EditorSetting, false, null);
#elif ARPG_DEV_TOOLS
            return Decide(false, false, true, Environment.GetCommandLineArgs());
#else
            return Decide(false, false, false, null);
#endif
        }

        private const string MenuDisplay = "ARPG > Dev > Allow Dev Commands";

        private static bool HasFlag(IReadOnlyList<string> commandLine)
        {
            if (commandLine == null)
                return false;
            for (int i = 0; i < commandLine.Count; i++)
            {
                if (string.Equals(commandLine[i], AllowFlag, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

#if UNITY_EDITOR
        // Per user and per machine (never committed), keyed by this project's folder like DevDataPath.
        private static string Key => "Game.Dev.AllowDevCommands:" + Application.dataPath;

        /// <summary>The editor setting; true when it was never set.</summary>
        public static bool EditorSetting
        {
            get => EditorPrefs.GetBool(Key, true);
            set => EditorPrefs.SetBool(Key, value);
        }

        [MenuItem(MenuPath, priority = 40)]
        private static void ToggleEditorSetting()
        {
            EditorSetting = !EditorSetting;
            Debug.Log($"[Dev] Allow Dev Commands is now {(EditorSetting ? "on" : "off")}; it takes effect the next time " +
                      "play mode starts (the server reads it when its world is created).");
        }

        [MenuItem(MenuPath, validate = true)]
        private static bool ValidateToggleEditorSetting()
        {
            Menu.SetChecked(MenuPath, EditorSetting);
            return true;
        }
#endif
    }
}
