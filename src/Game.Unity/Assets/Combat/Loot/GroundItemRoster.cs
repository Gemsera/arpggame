using System;
using System.Collections.Generic;
using Game.Core.Items;
using Unity.Entities;

namespace Game.Combat
{
    /// <summary>
    /// Server: the Game.Core item behind each ground item ghost, keyed by the full Entity (index and version), so a
    /// reused entity index never finds an old item. <see cref="GroundItemSystem"/> owns it; entries are added when a
    /// ghost spawns and removed in the same place the ghost is destroyed (<see cref="GroundItemSystem.Despawn"/>).
    /// </summary>
    public sealed class GroundItemRoster
    {
        private readonly Dictionary<Entity, Item> _items = new Dictionary<Entity, Item>();

        public int Count => _items.Count;

        /// <summary>Records the item behind a ground item ghost. Throws if the entity already has one.</summary>
        public void Add(Entity entity, Item item)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));
            if (entity == Entity.Null)
                throw new ArgumentException("A ground item needs an entity.", nameof(entity));
            _items.Add(entity, item);
        }

        public bool TryGet(Entity entity, out Item item) => _items.TryGetValue(entity, out item);

        public bool Contains(Entity entity) => _items.ContainsKey(entity);

        /// <summary>Forgets a ground item. False if it wasn't known.</summary>
        public bool Remove(Entity entity) => _items.Remove(entity);

        /// <summary>Forgets everything (the server world is going away).</summary>
        public void Clear() => _items.Clear();
    }
}
