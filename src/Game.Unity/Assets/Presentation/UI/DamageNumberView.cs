using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// The damage number labels in the HUD's "damage-numbers" layer. Each number is pinned to a world position; every
    /// frame <see cref="Update"/> ages it, lifts and fades it (<see cref="DamageNumberMath.Motion"/>), and moves its
    /// label to the matching panel position, hiding it while it is off screen or behind the camera. Labels are pooled
    /// with a cap (<see cref="PoolBook{T}"/>): at the cap the oldest number is reused.
    /// </summary>
    public sealed class DamageNumberView
    {
        private const string NumberClass = "hud-number";

        private sealed class Number
        {
            public Label Label;
            public Vector3 World;
            public float Age;
            public bool Live;
        }

        private readonly VisualElement _layer;
        private readonly List<Number> _live = new List<Number>();
        private PoolBook<Number> _book;

        public DamageNumberView(VisualElement layer)
        {
            _layer = layer;
        }

        /// <summary>Numbers currently alive (shown or off screen).</summary>
        public int LiveCount => _live.Count;

        /// <summary>Starts a number at a world position.</summary>
        public void Add(Vector3 world, string text, Color color, float fontSize, int cap)
        {
            if (_book == null || _book.Capacity != (cap > 0 ? cap : 1))
            {
                Clear();
                _book = new PoolBook<Number>(cap, CreateNumber);
            }

            Number n = _book.Take(out _); // at the cap this is the oldest live number, restarted
            n.World = world;
            n.Age = 0f;
            Label label = n.Label;
            label.text = text;
            label.style.color = color;
            label.style.fontSize = fontSize;
            label.style.opacity = 1f;
            label.style.display = DisplayStyle.None; // placed by the next Update
            if (!n.Live)
            {
                n.Live = true;
                _live.Add(n);
            }
        }

        /// <summary>Ages, moves and fades every number; removes those whose time is up.</summary>
        public void Update(float deltaTime, Camera camera, float lifetime, float rise, float screenMargin)
        {
            IPanel panel = _layer.panel;
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                Number n = _live[i];
                n.Age += deltaTime;
                if (DamageNumberMath.IsExpired(n.Age, lifetime))
                {
                    Retire(n, i);
                    continue;
                }
                if (panel == null || camera == null)
                {
                    n.Label.style.display = DisplayStyle.None;
                    continue;
                }

                DamageNumberMath.Motion(n.Age, lifetime, rise, out float risen, out float alpha);
                Vector3 at = n.World + Vector3.up * risen;
                Vector3 viewport = camera.WorldToViewportPoint(at);
                if (!DamageNumberMath.IsOnScreen(viewport.x, viewport.y, viewport.z, screenMargin))
                {
                    n.Label.style.display = DisplayStyle.None;
                    continue;
                }

                Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(panel, at, camera);
                IStyle style = n.Label.style;
                style.left = p.x;
                style.top = p.y;
                style.opacity = alpha;
                style.display = DisplayStyle.Flex;
            }
        }

        /// <summary>Removes every number (the toggle was turned off).</summary>
        public void Clear()
        {
            for (int i = _live.Count - 1; i >= 0; i--)
                Retire(_live[i], i);
        }

        private void Retire(Number n, int index)
        {
            n.Label.style.display = DisplayStyle.None;
            n.Live = false;
            _live.RemoveAt(index);
            _book?.Return(n);
        }

        private Number CreateNumber()
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(NumberClass);
            label.style.display = DisplayStyle.None;
            _layer.Add(label);
            return new Number { Label = label };
        }
    }
}
