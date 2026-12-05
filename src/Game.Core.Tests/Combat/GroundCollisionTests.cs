using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Combat;
using Game.Core.Movement;
using NUnit.Framework;

namespace Game.Core.Tests.Combat
{
    /// <summary>GroundCollision: sweeping a moving circle against a body, the melee range and arc test, closest targets.</summary>
    public class GroundCollisionTests
    {
        private static GroundVector V(float x, float z) => new GroundVector(x, z);

        // --- sweep ---

        [Test]
        public void Sweep_HeadOn_TouchesWhenTheEdgesMeet()
        {
            // From z=0 to z=10, radius 0.5, body radius 1 at z=6: touches when the centre reaches z=4.5.
            Assert.That(GroundCollision.SweepCircle(V(0, 0), V(0, 10), 0.5f, V(0, 6), 1f, out float t), Is.True);
            Assert.That(t, Is.EqualTo(0.45f).Within(1e-5f));
        }

        [Test]
        public void Sweep_PassingBy_Misses()
        {
            Assert.That(GroundCollision.SweepCircle(V(0, 0), V(0, 10), 0.5f, V(2, 5), 1f, out _), Is.False);
        }

        [Test]
        public void Sweep_Grazing_Touches()
        {
            // Just inside touching distance (1.49 of 1.5) as it passes: a glancing hit, a little before the closest point.
            Assert.That(GroundCollision.SweepCircle(V(0, 0), V(0, 10), 0.5f, V(1.49f, 5), 1f, out float t), Is.True);
            Assert.That(t, Is.InRange(0.45f, 0.5f));
        }

        [Test]
        public void Sweep_TouchingAtTheStart_HitsAtZero()
        {
            Assert.That(GroundCollision.SweepCircle(V(0, 0), V(0, 10), 0.5f, V(0, -1), 1f, out float t), Is.True);
            Assert.That(t, Is.EqualTo(0f));
        }

        [Test]
        public void Sweep_BodyBeyondTheStep_Misses()
        {
            Assert.That(GroundCollision.SweepCircle(V(0, 0), V(0, 1), 0.5f, V(0, 6), 1f, out _), Is.False);
        }

        [Test]
        public void Sweep_MovingAway_Misses()
        {
            Assert.That(GroundCollision.SweepCircle(V(0, 0), V(0, -10), 0.5f, V(0, 6), 1f, out _), Is.False);
        }

        [Test]
        public void Sweep_NotMoving_HitsOnlyWhenTouching()
        {
            Assert.That(GroundCollision.SweepCircle(V(0, 0), V(0, 0), 0.5f, V(0, 6), 1f, out _), Is.False);
            Assert.That(GroundCollision.SweepCircle(V(0, 0), V(0, 0), 0.5f, V(0, 1), 1f, out _), Is.True);
        }

        [Test]
        public void Sweep_FastStepThroughABody_StillHits()
        {
            // 100 units in one step through a body of radius 0.3: no tunnelling.
            Assert.That(GroundCollision.SweepCircle(V(0, 0), V(0, 100), 0.1f, V(0, 50), 0.3f, out float t), Is.True);
            Assert.That(t, Is.EqualTo(0.496f).Within(1e-4f));
        }

        [Test]
        public void Sweep_NotFinite_Misses()
        {
            Assert.That(GroundCollision.SweepCircle(V(float.NaN, 0), V(0, 10), 0.5f, V(0, 6), 1f, out _), Is.False);
            Assert.That(GroundCollision.SweepCircle(V(0, 0), V(0, 10), float.NaN, V(0, 6), 1f, out _), Is.False);
        }

        // --- melee ---

        private static bool Reach(GroundVector target, float radius, float range = 2f, float arc = 60f)
            => GroundCollision.InMeleeReach(V(0, 0), V(0, 1), range, arc, target, radius, out _);

        [Test]
        public void Melee_InFront_WithinRange_Counts()
        {
            Assert.That(Reach(V(0, 2), 0.5f), Is.True); // edge at 1.5
            Assert.That(Reach(V(0, 3), 0.5f), Is.False); // edge at 2.5
        }

        [Test]
        public void Melee_RangeIsMeasuredToTheEdge()
        {
            Assert.That(Reach(V(0, 3.9f), 2f), Is.True); // centre 3.9 away, edge 1.9
            Assert.That(GroundCollision.InMeleeReach(V(0, 0), V(0, 1), 2f, 60f, V(0, 3.9f), 2f, out float edge), Is.True);
            Assert.That(edge, Is.EqualTo(1.9f).Within(1e-5f));
        }

        [Test]
        public void Melee_Behind_DoesntCount_UnlessTheArcIsFull()
        {
            Assert.That(Reach(V(0, -1), 0.3f), Is.False);
            Assert.That(Reach(V(0, -1), 0.3f, arc: 360f), Is.True);
        }

        [Test]
        public void Melee_LargeBody_CentreOutsideTheArc_EdgeInside_Counts()
        {
            // Half-arc 30 degrees; target 45 degrees off at distance 2. Radius 1 widens by asin(0.5) = 30 degrees: 60 >= 45.
            GroundVector at45 = V(2f * MathF.Sin(MathF.PI / 4f), 2f * MathF.Cos(MathF.PI / 4f));

            Assert.That(Reach(at45, 1f, range: 3f), Is.True);
            Assert.That(Reach(at45, 0.2f, range: 3f), Is.False); // asin(0.1) = 5.7 degrees: 35.7 < 45
        }

        [Test]
        public void Melee_Overlapping_WidensBy90Degrees()
        {
            // Half-arc 15; the target overlaps the attacker (distance 0.5, radius 1): the half-arc becomes 105 degrees.
            GroundVector at100 = V(0.5f * MathF.Sin(100f * MathF.PI / 180f), 0.5f * MathF.Cos(100f * MathF.PI / 180f));
            GroundVector at120 = V(0.5f * MathF.Sin(120f * MathF.PI / 180f), 0.5f * MathF.Cos(120f * MathF.PI / 180f));

            Assert.That(Reach(at100, 1f, arc: 30f), Is.True);
            Assert.That(Reach(at120, 1f, arc: 30f), Is.False);
        }

        [Test]
        public void Melee_TargetRightOnTheAttacker_Counts()
        {
            Assert.That(Reach(V(0, 0), 0.5f, arc: 10f), Is.True);
        }

        [Test]
        public void Melee_ZeroFacing_CountsAsPlusZ()
        {
            Assert.That(GroundCollision.InMeleeReach(V(0, 0), V(0, 0), 2f, 60f, V(0, 1.5f), 0.2f, out _), Is.True);
            Assert.That(GroundCollision.InMeleeReach(V(0, 0), V(0, 0), 2f, 60f, V(1.5f, 0), 0.2f, out _), Is.False);
        }

        [Test]
        public void Melee_BadInput_DoesntCount()
        {
            Assert.That(GroundCollision.InMeleeReach(V(0, 0), V(0, 1), 0f, 60f, V(0, 1), 0.5f, out _), Is.False);
            Assert.That(GroundCollision.InMeleeReach(V(0, 0), V(0, 1), 2f, 0f, V(0, 1), 0.5f, out _), Is.False);
            Assert.That(GroundCollision.InMeleeReach(V(0, 0), V(0, 1), 2f, 60f, V(float.NaN, 1), 0.5f, out _), Is.False);
        }

        // --- closest targets ---

        [Test]
        public void SelectClosest_KeepsTheClosest_TiesToTheLowerKey()
        {
            var candidates = new List<TargetCandidate>
            {
                new TargetCandidate(key: 5, index: 0, distance: 1.0f),
                new TargetCandidate(key: 2, index: 1, distance: 0.5f),
                new TargetCandidate(key: 9, index: 2, distance: 1.0f),
                new TargetCandidate(key: 1, index: 3, distance: 3.0f),
            };

            GroundCollision.SelectClosest(candidates, 3);

            Assert.That(candidates.Select(c => c.Key), Is.EqualTo(new[] { 2, 5, 9 }));
        }

        [Test]
        public void SelectClosest_One_OrNone()
        {
            var candidates = new List<TargetCandidate> { new TargetCandidate(1, 0, 2f), new TargetCandidate(2, 1, 1f) };
            GroundCollision.SelectClosest(candidates, 1);
            Assert.That(candidates.Single().Key, Is.EqualTo(2));

            GroundCollision.SelectClosest(candidates, 0);
            Assert.That(candidates, Is.Empty);
            Assert.Throws<ArgumentNullException>(() => GroundCollision.SelectClosest(null!, 1));
        }
    }
}
