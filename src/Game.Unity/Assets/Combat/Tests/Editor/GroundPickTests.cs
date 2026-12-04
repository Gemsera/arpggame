using NUnit.Framework;
using Unity.Mathematics;

namespace Game.Combat.Tests
{
    /// <summary>GroundPick: where a ray meets the ground plane.</summary>
    public class GroundPickTests
    {
        private const float Tolerance = 1e-4f;

        [Test]
        public void RayDownAt45Degrees_HitsAheadOfTheOrigin()
        {
            bool hit = GroundPick.TryIntersect(new float3(0f, 10f, -10f), math.normalize(new float3(0f, -1f, 1f)), 0f, out float3 point);

            Assert.That(hit, Is.True);
            Assert.That(point.x, Is.EqualTo(0f).Within(Tolerance));
            Assert.That(point.y, Is.EqualTo(0f));
            Assert.That(point.z, Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void PlaneHeight_IsRespected()
        {
            GroundPick.TryIntersect(new float3(2f, 5f, 3f), new float3(0f, -1f, 0f), 1f, out float3 point);

            Assert.That(point, Is.EqualTo(new float3(2f, 1f, 3f)));
        }

        [Test]
        public void ParallelRay_Misses()
        {
            Assert.That(GroundPick.TryIntersect(new float3(0f, 5f, 0f), new float3(1f, 0f, 0f), 0f, out _), Is.False);
        }

        [Test]
        public void RayPointingAway_Misses()
        {
            Assert.That(GroundPick.TryIntersect(new float3(0f, 5f, 0f), new float3(0f, 1f, 0f), 0f, out _), Is.False);
        }

        [Test]
        public void NotFiniteRay_Misses()
        {
            Assert.That(GroundPick.TryIntersect(new float3(float.NaN, 5f, 0f), new float3(0f, -1f, 0f), 0f, out _), Is.False);
            Assert.That(GroundPick.TryIntersect(new float3(0f, 5f, 0f), new float3(0f, float.NaN, 0f), 0f, out _), Is.False);
        }
    }
}
