using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// Goes on the root of every death effect prefab, next to its root Particle System. When the root system stops
    /// (Stop Action = Callback), <see cref="OnParticleSystemStopped"/> hands the instance back to its pool.
    /// </summary>
    /// <remarks>
    /// Prefab rules: the root has a Particle System with Looping off, Stop Action Callback and Scaling Mode Hierarchy
    /// (so the overkill scale reaches it); child systems also use Scaling Mode Hierarchy and must finish no later than
    /// the root, because the instance is reused as soon as the root stops. Problems the prefab can show at runtime are
    /// fixed on the instance with a warning, once per instance.
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class PooledEffect : MonoBehaviour
    {
        private ParticleSystem _system;
        private EffectPool _pool;

        internal ParticleSystem System => _system != null ? _system : (_system = GetComponent<ParticleSystem>());

        internal void Init(EffectPool pool)
        {
            _pool = pool;
            ParticleSystem.MainModule main = System.main;
            if (main.stopAction != ParticleSystemStopAction.Callback)
            {
                Debug.LogWarning($"[Presentation] Death effect '{name}': the root Particle System's Stop Action should be " +
                                 "Callback, so the effect returns to its pool. Set for this instance; fix the prefab.");
                main.stopAction = ParticleSystemStopAction.Callback;
            }
            if (main.loop)
            {
                Debug.LogWarning($"[Presentation] Death effect '{name}': the root Particle System loops, so it would never " +
                                 "stop and return to its pool. Looping turned off for this instance; fix the prefab.");
                main.loop = false;
            }
        }

        /// <summary>Starts the effect from the beginning at a place, facing and size; works for a running instance too.</summary>
        internal void PlayAt(Vector3 position, Quaternion rotation, float scale)
        {
            Transform t = transform;
            t.localScale = Vector3.one;
            t.SetPositionAndRotation(position, rotation);
            t.localScale = new Vector3(scale, scale, scale);
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);

            ParticleSystem ps = System;
            ps.Clear(true);
            ps.Simulate(0f, true, true); // back to time 0, so a recycled instance replays its bursts
            ps.Play(true);
        }

        private void OnParticleSystemStopped()
        {
            if (_pool != null)
                _pool.Return(this);
        }
    }
}
