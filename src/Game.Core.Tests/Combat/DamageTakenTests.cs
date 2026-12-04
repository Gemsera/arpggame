using System;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Loot;
using Game.Core.Monsters;
using Game.Core.Skills;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Combat
{
    /// <summary>The damage-taken path: plates (if any), then life, for plain structs and for combatants.</summary>
    public class DamageTakenTests
    {
        private const double Tol = 1e-9;
        private static readonly PlateRules Half = new PlateRules(50, 1000, 2);

        private static DamageAmounts Physical(double amount) => DamageAmounts.Of(DamageType.Physical, amount);

        [Test]
        public void WithPlates_ThePlateTakesItsShare_LifeTheRest()
        {
            LifeState life = LifeMath.Create(200);
            PlateState plates = PlateMath.Create(3);

            DamageTakenResult r = DamageTaken.Apply(ref life, ref plates, Half, true, Physical(100), Ailment.None);

            Assert.That(r.Plates.Broke, Is.True);
            Assert.That(r.Plates.Absorbed.Physical, Is.EqualTo(50.0).Within(Tol));
            Assert.That(r.Life.Taken, Is.EqualTo(50.0).Within(Tol));
            Assert.That(life.Current, Is.EqualTo(150.0).Within(Tol));
            Assert.That(plates.Intact, Is.EqualTo(2));
        }

        [Test]
        public void WithoutPlates_LifeTakesEverything_AndThePlatesArentTouched()
        {
            LifeState life = LifeMath.Create(200);
            PlateState plates = PlateMath.Create(3);

            DamageTakenResult r = DamageTaken.Apply(ref life, ref plates, Half, false, Physical(100), Ailment.None);

            Assert.That(r.Plates.Broke, Is.False);
            Assert.That(r.Plates.Remaining.Physical, Is.EqualTo(100.0));
            Assert.That(r.Life.Taken, Is.EqualTo(100.0));
            Assert.That(plates.Intact, Is.EqualTo(3));
        }

        [Test]
        public void AKill_ThroughPlates_CountsOnlyWhatReachedLife()
        {
            LifeState life = LifeMath.Create(10);
            PlateState plates = PlateMath.Create(1);

            DamageTakenResult r = DamageTaken.Apply(ref life, ref plates, Half, true, new DamageAmounts(30, 70, 0, 0, 0), Ailment.None);

            Assert.That(r.Life.Died, Is.True);
            Assert.That(r.Life.Taken, Is.EqualTo(10.0));
            Assert.That(r.Life.Death.Overkill, Is.EqualTo(40.0).Within(Tol)); // 100 - 50 absorbed - 10 life
            Assert.That(r.Life.Death.MainDamageType, Is.EqualTo(DamageType.Fire));
        }

        [Test]
        public void ADeadTarget_TakesNothing_AndKeepsItsPlates()
        {
            LifeState life = LifeMath.Create(1);
            PlateState plates = PlateMath.Create(3);
            DamageTaken.Apply(ref life, ref plates, new PlateRules(0, 0, 2), true, Physical(10), Ailment.None);
            int intact = plates.Intact;

            DamageTakenResult r = DamageTaken.Apply(ref life, ref plates, Half, true, Physical(10), Ailment.None);

            Assert.That(r.Life.WasAlreadyDead, Is.True);
            Assert.That(r.Life.Died, Is.False);
            Assert.That(r.Plates.Broke, Is.False);
            Assert.That(plates.Intact, Is.EqualTo(intact));
        }

        [Test]
        public void AMissOrFullyResistedHit_ChangesNothing()
        {
            LifeState life = LifeMath.Create(50);
            PlateState plates = PlateMath.Create(3);

            DamageTakenResult r = DamageTaken.Apply(ref life, ref plates, Half, true, DamageAmounts.Zero, Ailment.None);

            Assert.That(r.Plates.Broke, Is.False);
            Assert.That(r.Life.Taken, Is.EqualTo(0.0));
            Assert.That(plates.Intact, Is.EqualTo(3));
            Assert.That(life.Current, Is.EqualTo(50.0));
        }

        // --- combatants ---

        private sealed class Target : ICombatant
        {
            public Target(double life, int plates) { Life = new LifePool(life); Plates = plates > 0 ? new PlatePool(plates, Half) : null; }
            public CompiledStats Stats => null!;
            public LifePool Life { get; }
            public PlatePool Plates { get; }
        }

        [Test]
        public void Combatant_WithPlates_GoesThroughThem()
        {
            var t = new Target(200, 3);

            DamageTakenResult r = DamageTaken.Apply(t, Physical(100));

            Assert.That(r.Life.Taken, Is.EqualTo(50.0).Within(Tol));
            Assert.That(t.Plates.Intact, Is.EqualTo(2));
            Assert.That(t.Life.Current, Is.EqualTo(150.0).Within(Tol));
        }

        [Test]
        public void Combatant_WithoutPlates_LifeTakesEverything()
        {
            var t = new Target(200, 0);

            DamageTakenResult r = DamageTaken.Apply(t, Physical(100));

            Assert.That(r.Life.Taken, Is.EqualTo(100.0));
            Assert.That(t.Life.Current, Is.EqualTo(100.0));
        }

        [Test]
        public void Combatant_BadInput_Throws_AndChangesNothing()
        {
            var t = new Target(200, 3);

            Assert.Throws<ArgumentNullException>(() => DamageTaken.Apply(null!, Physical(1)));
            Assert.Throws<ArgumentException>(() => DamageTaken.Apply(t, Physical(double.NaN)));
            Assert.Throws<ArgumentException>(() => DamageTaken.Apply(t, Physical(-1)));
            Assert.That(t.Plates.Intact, Is.EqualTo(3));
            Assert.That(t.Life.Current, Is.EqualTo(200.0));
        }

        [Test]
        public void Monster_IsACombatant_WithoutPlates()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());
            ICombatant zombie = new Monster(data, "zombie", 1, MonsterRarity.Normal);
            double max = zombie.Life.Maximum;

            DamageTakenResult r = DamageTaken.Apply(zombie, Physical(10));

            Assert.That(zombie.Plates, Is.Null);
            Assert.That(zombie.Stats, Is.Not.Null);
            Assert.That(r.Life.Taken, Is.EqualTo(10.0));
            Assert.That(zombie.Life.Current, Is.EqualTo(max - 10));
        }
    }
}
