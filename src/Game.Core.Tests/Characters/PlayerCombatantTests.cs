using System;
using Game.Core.Characters;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Skills;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Characters
{
    /// <summary>PlayerCombatant: life and plates from the character's stats, kept in step as the stats change.</summary>
    public class PlayerCombatantTests
    {
        private const double Tol = 1e-9;
        private static readonly StatSource Buff = new StatSource(StatSourceKind.Buff, 1);

        private GameData _data;

        [SetUp]
        public void SetUp() => _data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

        private Character Witch() => new Character(_data, "witch", 1);

        private StatGrant[] Grant(string stat, float value) => new[] { StatGrant.Plain(_data.Stats.GetIndex(stat), value) };

        private static DamageAmounts Physical(double amount) => DamageAmounts.Of(DamageType.Physical, amount);

        [Test]
        public void New_IsFull_WithTheStatsLifeAndPlates()
        {
            Character witch = Witch();
            var p = new PlayerCombatant(witch);

            Assert.That(p.Character, Is.SameAs(witch));
            Assert.That(p.Life.Maximum, Is.EqualTo(witch.Stats.Get("maximum_life")));
            Assert.That(p.Life.Current, Is.EqualTo(p.Life.Maximum));
            Assert.That(p.Plates.Maximum, Is.EqualTo((int)witch.Stats.Get("plate_count")));
            Assert.That(p.Plates.Intact, Is.EqualTo(p.Plates.Maximum));
            Assert.That(p.Plates.Rules.AbsorbPercent, Is.EqualTo(witch.Stats.Get("plate_absorb_percent")));
            Assert.That(p.Plates.Rules.Strength, Is.EqualTo(witch.Stats.Get("plate_strength")));
            Assert.That(p.Plates.Rules.RegrowSeconds, Is.EqualTo(witch.Stats.Get("plate_regrow_seconds")));
            Assert.That(p.IsDead, Is.False);
        }

        [Test]
        public void New_NullCharacter_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _ = new PlayerCombatant(null!));
        }

        [Test]
        public void AHit_BreaksAPlate_AndLifeTakesTheRest()
        {
            var p = new PlayerCombatant(Witch());
            double strength = p.Plates.Rules.Strength;
            double life = p.Life.Current;

            DamageTakenResult r = DamageTaken.Apply(p, Physical(10));

            double absorbed = Math.Min(10 * p.Plates.Rules.AbsorbPercent / 100, strength);
            Assert.That(r.Plates.Broke, Is.True);
            Assert.That(r.Plates.Absorbed.Total, Is.EqualTo(absorbed).Within(Tol));
            Assert.That(p.Plates.Intact, Is.EqualTo(p.Plates.Maximum - 1));
            Assert.That(p.Life.Current, Is.EqualTo(life - (10 - absorbed)).Within(Tol));
        }

        [Test]
        public void Tick_RegrowsPlates()
        {
            var p = new PlayerCombatant(Witch());
            DamageTaken.Apply(p, Physical(1));

            int regrown = p.Tick(p.Plates.Rules.RegrowSeconds);

            Assert.That(regrown, Is.EqualTo(1));
            Assert.That(p.Plates.Intact, Is.EqualTo(p.Plates.Maximum));
            Assert.Throws<ArgumentOutOfRangeException>(() => p.Tick(-1));
        }

        [Test]
        public void MoreMaximumLife_KeepsTheShareOfLife()
        {
            Character witch = Witch();
            var p = new PlayerCombatant(witch);
            double max = p.Life.Maximum;
            p.Life.TakeDamage(Physical(max / 4));            // straight to life: 75% left

            witch.SetStatSource(Buff, Grant("maximum_life", (float)max));

            Assert.That(p.Life.Maximum, Is.EqualTo(max * 2).Within(Tol));
            Assert.That(p.Life.Current, Is.EqualTo(max * 1.5).Within(Tol));

            witch.RemoveStatSource(Buff);

            Assert.That(p.Life.Maximum, Is.EqualTo(max).Within(Tol));
            Assert.That(p.Life.Current, Is.EqualTo(max * 0.75).Within(Tol));
        }

        [Test]
        public void MorePlates_KeepTheShareIntact_AndNewRulesApply()
        {
            Character witch = Witch();
            var p = new PlayerCombatant(witch);
            int count = p.Plates.Maximum;
            DamageTaken.Apply(p, Physical(1));               // one of three broken

            witch.SetStatSource(Buff, new[]
            {
                StatGrant.Plain(_data.Stats.GetIndex("plate_count"), count),
                StatGrant.Plain(_data.Stats.GetIndex("plate_strength"), 500),
            });

            Assert.That(p.Plates.Maximum, Is.EqualTo(count * 2));
            Assert.That(p.Plates.Intact, Is.EqualTo((count - 1) * 2));
            Assert.That(p.Plates.Rules.Strength, Is.EqualTo(witch.Stats.Get("plate_strength")));
        }

        [Test]
        public void AVersionBumpWithoutStatChanges_LeavesLifeAlone()
        {
            Character witch = Witch();
            var p = new PlayerCombatant(witch);
            p.Life.TakeDamage(Physical(7.25));
            double current = p.Life.Current;

            witch.SetSkill("fireball", 1);                   // bumps Version, no stat change

            Assert.That(p.Life.Current, Is.EqualTo(current));
        }

        [Test]
        public void ACurseBelowZeroLife_GivesNoLife_InsteadOfThrowing()
        {
            Character witch = Witch();
            var p = new PlayerCombatant(witch);

            witch.SetStatSource(Buff, Grant("maximum_life", -100000));

            Assert.That(p.Life.Maximum, Is.EqualTo(0.0));
            Assert.That(p.IsDead, Is.False);
        }

        [Test]
        public void Defences_ComeFromTheStats()
        {
            Character witch = Witch();
            var p = new PlayerCombatant(witch);

            DefenderDefences d = p.Defences;

            Assert.That(d.Armour, Is.EqualTo(witch.Stats.Get("armour")));
            Assert.That(d.Evasion, Is.EqualTo(witch.Stats.Get("evasion_rating")));
            Assert.That(d.MaxFireResistance, Is.EqualTo(witch.Stats.Get("max_fire_resistance")));
        }

        [Test]
        public void Death_IsReportedOnce()
        {
            var p = new PlayerCombatant(Witch());

            DamageTakenResult kill = DamageTaken.Apply(p, Physical(1e6));
            DamageTakenResult again = DamageTaken.Apply(p, Physical(1));

            Assert.That(kill.Life.Died, Is.True);
            Assert.That(again.Life.WasAlreadyDead, Is.True);
            Assert.That(p.IsDead, Is.True);
        }
    }
}
