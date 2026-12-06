using NUnit.Framework;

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

        [Test]
        public void TheBuildSymbol_IsTheOneTheAsmdefNeeds()
        {
            Assert.That(DevCommandPolicy.BuildSymbol, Is.EqualTo("ARPG_DEV_TOOLS"));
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
