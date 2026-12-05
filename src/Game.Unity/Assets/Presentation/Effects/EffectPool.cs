using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// The instances of one effect prefab: up to a fixed number, reused. A finished instance comes back through
    /// <see cref="PooledEffect"/> and waits inactive under the pool's GameObject; when every instance is playing, the
    /// oldest is restarted for the new effect, so the hierarchy never grows past the pool size.
    /// </summary>
    public sealed class EffectPool
    {
        private readonly PooledEffect _prefab;
        private readonly Transform _parent;
        private readonly PoolBook<PooledEffect> _book;

        public EffectPool(PooledEffect prefab, int size, Transform parent)
        {
            _prefab = prefab;
            _parent = parent;
            _book = new PoolBook<PooledEffect>(size, Create);
        }

        public int Count => _book.Count;

        /// <summary>Plays one instance at a place, facing and size.</summary>
        public void Play(Vector3 position, Quaternion rotation, float scale)
        {
            PooledEffect effect = _book.Take(out _);
            if (effect == null)
                return;
            effect.PlayAt(position, rotation, scale);
        }

        /// <summary>Called by an instance whose root system stopped.</summary>
        internal void Return(PooledEffect effect)
        {
            if (!_book.Return(effect))
                return; // not in use (already returned)
            effect.gameObject.SetActive(false);
        }

        /// <summary>Destroys every instance (the pools' GameObjects go with their root).</summary>
        public void DestroyAll()
        {
            foreach (PooledEffect effect in _book.All())
            {
                if (effect != null)
                    Object.Destroy(effect.gameObject);
            }
        }

        private PooledEffect Create()
        {
            PooledEffect effect = Object.Instantiate(_prefab, _parent);
            effect.name = _prefab.name;
            effect.gameObject.SetActive(false);
            effect.Init(this);
            return effect;
        }
    }
}
