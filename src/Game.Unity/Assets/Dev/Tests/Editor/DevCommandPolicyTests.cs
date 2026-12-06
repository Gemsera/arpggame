using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Game.Dev.Tests
{
    /// <summary>DevCommandPolicy.Decide: editor setting, the flag in dev tools builds, other builds.</summary>
    public class DevCommandPolicyTests
    {
        [Test]
        public void Editor_FollowsTheSetting_AndIgnoresTheFlag()
        {
            Assert.That(DevCommandPolicy.Decide(true, true, false, null).Allowed, Is.True);
            DevCommandAccess off = DevCommandPolicy.Decide(true, false, false, new[] { DevCommandPolicy.AllowFlag });
            Assert.That(off.Allowed, Is.False);
            Assert.That(off.Reason, Does.Contain("Allow Dev Commands"));
        }

        [Test]
        public void DevToolsBuild_NeedsTheFlag()
        {
            Assert.That(DevCommandPolicy.Decide(false, true, true, new[] { "Game.exe", "-batchmode" }).Allowed, Is.False);
            Assert.That(DevCommandPolicy.Decide(false, true, true, null).Allowed, Is.False);
            Assert.That(DevCommandPolicy.Decide(false, false, true, new[] { "Game.exe", "-allow-dev-commands" }).Allowed, Is.True);
            Assert.That(DevCommandPolicy.Decide(false, false, true, new[] { "-ALLOW-DEV-COMMANDS" }).Allowed, Is.True);
            Assert.That(DevCommandPolicy.Decide(false, false, true, new[] { "-allow-dev-commands=no" }).Allowed, Is.False, "exact flag only");
        }

        /// <summary>The part of an asmdef this test reads.</summary>
        [Serializable]
        private sealed class AsmdefConstraints
        {
            public string name;
            public string[] defineConstraints;
        }

        [Test]
        public void TheBuildSymbol_IsInTheDevAsmdefsDefineConstraints()
        {
            // Application.dataPath is src/Game.Unity/Assets in the editor.
            string path = Path.Combine(Application.dataPath, "Dev", "Game.Unity.Dev.asmdef");
            Assert.That(File.Exists(path), Is.True, $"no asmdef at {path}");

            var asmdef = JsonUtility.FromJson<AsmdefConstraints>(File.ReadAllText(path));
            Assert.That(asmdef.name, Is.EqualTo("Game.Unity.Dev"));
            Assert.That(asmdef.defineConstraints, Is.Not.Null.And.Not.Empty, "Game.Unity.Dev must have define constraints");

            // Each constraint is an expression such as "UNITY_EDITOR || ARPG_DEV_TOOLS"; compare whole symbols, not substrings.
            string[] symbols = asmdef.defineConstraints
                .SelectMany(c => c.Split(new[] { ' ', '|', '&', '!', '(', ')' }, StringSplitOptions.RemoveEmptyEntries))
                .ToArray();
            Assert.That(symbols, Has.Member(DevCommandPolicy.BuildSymbol),
                $"Game.Unity.Dev.asmdef's defineConstraints ({string.Join("; ", asmdef.defineConstraints)}) " +
                $"must use DevCommandPolicy.BuildSymbol ({DevCommandPolicy.BuildSymbol})");
            Assert.That(symbols, Has.Member("UNITY_EDITOR"), "the editor must always compile the dev tools");
        }

        [Test]
        public void ReleaseBuild_IsAlwaysOff()
        {
            DevCommandAccess release = DevCommandPolicy.Decide(false, true, false, new[] { DevCommandPolicy.AllowFlag });
            Assert.That(release.Allowed, Is.False);
            Assert.That(release.Reason, Is.EqualTo("release build"));
        }

        [Test]
        public void InTheEditor_ThisProcessFollowsTheEditorSetting()
        {
            bool before = DevCommandPolicy.EditorSetting;
            try
            {
                DevCommandPolicy.EditorSetting = false;
                Assert.That(DevCommandPolicy.ForThisProcess().Allowed, Is.False);
                DevCommandPolicy.EditorSetting = true;
                Assert.That(DevCommandPolicy.ForThisProcess().Allowed, Is.True);
            }
            finally
            {
                DevCommandPolicy.EditorSetting = before;
            }
        }
    }
}
