using System.Collections.Generic;
using Game.Combat;
using Game.Core.Data;
using Game.Core.Items;
using Unity.Entities;
using Unity.NetCode;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// Client: a label above every ground item (<see cref="GroundItem"/>), in the HUD's "ground-labels" layer. Text and
    /// colour come from <see cref="GroundLabelStyle.For"/>; labels that would cover each other are stacked by
    /// <see cref="LabelStacking"/> in a fixed order (spawn tick, then ghost id), so they don't swap places while the camera
    /// moves. Labels off screen or behind the camera are hidden.
    /// </summary>
    /// <remarks>
    /// Labels are kept per ground item, keyed by the full Entity (index and version); each frame the ones whose ghost is
    /// gone are removed (the system keeps running with no ground items, so the last label also goes). Labels use PickingMode.Position so U7c can make them clickable; the layer itself ignores the
    /// pointer. Runs only in worlds with presentation.
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.Presentation)]
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    public sealed partial class GroundLabelSystem : SystemBase
    {
        private const string LabelClass = "ground-label";

        private sealed class Entry
        {
            public Label Label;
            public ulong Order;
            public bool Seen;
        }

        private readonly Dictionary<Entity, Entry> _entries = new Dictionary<Entity, Entry>();
        private readonly List<Entity> _gone = new List<Entity>();
        private readonly List<LabelBox> _boxes = new List<LabelBox>();
        private readonly List<Entry> _shown = new List<Entry>();
        private readonly List<float> _bottoms = new List<float>();
        private VisualElement _layer;

        protected override void OnDestroy()
        {
            ClearLabels();
        }

        protected override void OnUpdate()
        {
            CombatPresenter presenter = CombatPresenter.Active;
            CombatPresentationSettings settings = presenter != null ? presenter.Settings : null;
            VisualElement layer = presenter != null ? presenter.Hud?.GroundLabelLayer : null;
            if (layer != _layer)
            {
                ClearLabels(); // a reloaded HUD tree took the old labels with it
                _layer = layer;
            }
            GameData data = GameDataSystem.Get(World);
            Camera camera = Camera.main;
            IPanel panel = layer?.panel;
            if (settings == null || layer == null || data == null || camera == null || panel == null)
                return;

            foreach (Entry entry in _entries.Values)
                entry.Seen = false;
            _boxes.Clear();
            _shown.Clear();

            foreach (var (item, transform, ghost, entity) in SystemAPI
                         .Query<RefRO<GroundItem>, RefRO<LocalToWorld>, RefRO<GhostInstance>>().WithEntityAccess())
            {
                if (!_entries.TryGetValue(entity, out Entry entry))
                {
                    entry = Create(item.ValueRO, ghost.ValueRO, data, settings, layer);
                    _entries.Add(entity, entry);
                }
                entry.Seen = true;

                Vector3 world = (Vector3)transform.ValueRO.Position + Vector3.up * settings.GroundLabelHeight;
                Vector3 viewport = camera.WorldToViewportPoint(world);
                if (!DamageNumberMath.IsOnScreen(viewport.x, viewport.y, viewport.z, settings.GroundLabelScreenMargin))
                {
                    entry.Label.style.display = DisplayStyle.None;
                    continue;
                }

                Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, camera);
                Size(entry.Label, settings.GroundLabelFontSize, out float width, out float height);
                _boxes.Add(new LabelBox(entry.Order, p.x, p.y, width, height));
                _shown.Add(entry);
            }

            RemoveGone();

            LabelStacking.Stack(_boxes, settings.GroundLabelGap, _bottoms);
            for (int i = 0; i < _shown.Count; i++)
            {
                LabelBox box = _boxes[i];
                IStyle style = _shown[i].Label.style;
                style.left = box.X - box.Width * 0.5f;
                style.top = _bottoms[i] - box.Height;
                style.display = DisplayStyle.Flex;
            }
        }

        private static Entry Create(in GroundItem item, in GhostInstance ghost, GameData data,
                                    CombatPresentationSettings settings, VisualElement layer)
        {
            string baseId = item.BaseIndex < data.ItemBases.Count ? data.ItemBases[item.BaseIndex].Id : null;
            GroundLabel look = GroundLabelStyle.For(baseId, (ItemRarity)item.Rarity);
            var label = new Label(look.Text) { pickingMode = PickingMode.Position };
            label.AddToClassList(LabelClass);
            label.style.color = look.Color;
            label.style.fontSize = settings.GroundLabelFontSize;
            label.style.display = DisplayStyle.None;
            layer.Add(label);
            return new Entry { Label = label, Order = OrderOf(ghost) };
        }

        /// <summary>Spawn tick first, then ghost id: unique for live ghosts (ghost ids alone are reused).</summary>
        private static ulong OrderOf(in GhostInstance ghost)
            => ((ulong)ghost.spawnTick.SerializedData << 32) | (uint)ghost.ghostId;

        /// <summary>The label's laid-out size, or an estimate before its first layout.</summary>
        private static void Size(Label label, float fontSize, out float width, out float height)
        {
            width = label.resolvedStyle.width;
            height = label.resolvedStyle.height;
            if (!(width > 0f) || !(height > 0f))
            {
                width = (label.text?.Length ?? 1) * fontSize * 0.6f + 12f;
                height = fontSize * 1.4f + 2f;
            }
        }

        private void RemoveGone()
        {
            _gone.Clear();
            foreach (KeyValuePair<Entity, Entry> pair in _entries)
            {
                if (!pair.Value.Seen)
                    _gone.Add(pair.Key);
            }
            foreach (Entity entity in _gone)
            {
                _entries[entity].Label.RemoveFromHierarchy();
                _entries.Remove(entity);
            }
        }

        private void ClearLabels()
        {
            foreach (Entry entry in _entries.Values)
                entry.Label.RemoveFromHierarchy();
            _entries.Clear();
        }
    }
}
