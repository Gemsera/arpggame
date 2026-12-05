using NUnit.Framework;
using UnityEngine;

namespace Game.Combat.Tests
{
    /// <summary>SkillClickGate and UiPointerGate: a click on UI never also attacks.</summary>
    public class SkillClickGateTests
    {
        [Test]
        public void APressAwayFromUi_Attacks_WhileHeld()
        {
            bool startedOnUi = false;

            Assert.That(SkillClickGate.UseSkill(true, true, false, ref startedOnUi), Is.True);
            Assert.That(SkillClickGate.UseSkill(true, false, false, ref startedOnUi), Is.True);
            Assert.That(SkillClickGate.UseSkill(false, false, false, ref startedOnUi), Is.False);
        }

        [Test]
        public void APressOnUi_DoesntAttack_UntilReleased()
        {
            bool startedOnUi = false;

            Assert.That(SkillClickGate.UseSkill(true, true, true, ref startedOnUi), Is.False);  // click on a label
            Assert.That(SkillClickGate.UseSkill(true, false, false, ref startedOnUi), Is.False); // dragged off it, still held
            Assert.That(SkillClickGate.UseSkill(false, false, false, ref startedOnUi), Is.False); // released
            Assert.That(startedOnUi, Is.False);
            Assert.That(SkillClickGate.UseSkill(true, true, false, ref startedOnUi), Is.True);  // next press, away from UI
        }

        [Test]
        public void AHeldAttack_KeepsGoing_OverUi()
        {
            bool startedOnUi = false;
            SkillClickGate.UseSkill(true, true, false, ref startedOnUi);

            Assert.That(SkillClickGate.UseSkill(true, false, true, ref startedOnUi), Is.True); // passes over a label
        }

        [Test]
        public void UiPointerGate_AsksEveryRegisteredCheck()
        {
            System.Func<Vector2, bool> overLeftHalf = p => p.x < 100f;
            UiPointerGate.Register(overLeftHalf);
            try
            {
                Assert.That(UiPointerGate.IsOverClickable(new Vector2(50f, 10f)), Is.True);
                Assert.That(UiPointerGate.IsOverClickable(new Vector2(150f, 10f)), Is.False);
            }
            finally
            {
                UiPointerGate.Unregister(overLeftHalf);
            }
            Assert.That(UiPointerGate.IsOverClickable(new Vector2(50f, 10f)), Is.False);
        }
    }
}
