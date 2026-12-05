using System.Collections.Generic;
using Game.Core.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// The item tooltip: one label per <see cref="TooltipLine"/>, styled by its kind (title in the rarity's colour, unmet
    /// requirements red, modified properties and mods blue...). Placed beside the pointer and flipped to stay inside the
    /// layer. A view only: the lines come from Game.Core's ItemTooltip.
    /// </summary>
    public sealed class ItemTooltipView
    {
        private const float Offset = 18f;
        private const string LineClass = "tip-line";

        /// <summary>The line shown for an item the client couldn't build from its snapshot.</summary>
        public const string UnreadableLine = "couldn't read this item";

        private readonly VisualElement _root;
        private readonly List<Label> _labels = new List<Label>();
        private object _shownFor;
        private bool _visible;

        public ItemTooltipView(VisualElement root)
        {
            _root = root;
            _root.pickingMode = PickingMode.Ignore;
            _root.style.display = DisplayStyle.None;
        }

        /// <summary>Shows the lines near a point in the layer's coordinates. <paramref name="key"/> avoids rebuilding for the same item.</summary>
        public void Show(object key, IReadOnlyList<TooltipLine> lines, ItemRarity rarity, Vector2 at)
        {
            if (!ReferenceEquals(key, _shownFor))
            {
                Build(lines, rarity);
                _shownFor = key;
            }
            if (!_visible)
            {
                _root.style.display = DisplayStyle.Flex;
                _visible = true;
            }
            Place(at);
        }

        public void Hide()
        {
            if (!_visible)
                return;
            _root.style.display = DisplayStyle.None;
            _visible = false;
            _shownFor = null;
        }

        /// <summary>Forces the next Show to rebuild (the item or the character's attributes changed).</summary>
        public void Invalidate() => _shownFor = null;

        private void Build(IReadOnlyList<TooltipLine> lines, ItemRarity rarity)
        {
            while (_labels.Count < lines.Count)
            {
                var label = new Label { pickingMode = PickingMode.Ignore };
                label.AddToClassList(LineClass);
                _root.Add(label);
                _labels.Add(label);
            }
            for (int i = 0; i < _labels.Count; i++)
            {
                Label label = _labels[i];
                if (i >= lines.Count)
                {
                    label.style.display = DisplayStyle.None;
                    continue;
                }
                label.style.display = DisplayStyle.Flex;
                label.text = lines[i].Text;
                label.ClearClassList();
                label.AddToClassList(LineClass);
                label.AddToClassList(ClassOf(lines[i]));
                label.style.color = lines[i].Kind == TooltipLineKind.Title
                    ? new StyleColor(GroundLabelStyle.For(null, rarity).Color)
                    : new StyleColor(StyleKeyword.Null);
            }
        }

        private void Place(Vector2 at)
        {
            VisualElement layer = _root.parent;
            float layerWidth = layer != null ? layer.resolvedStyle.width : float.NaN;
            float layerHeight = layer != null ? layer.resolvedStyle.height : float.NaN;
            float width = _root.resolvedStyle.width;
            float height = _root.resolvedStyle.height;

            float left = at.x + Offset;
            float top = at.y + Offset;
            if (layerWidth > 0f && width > 0f && left + width > layerWidth)
                left = Mathf.Max(0f, at.x - Offset - width);
            if (layerHeight > 0f && height > 0f && top + height > layerHeight)
                top = Mathf.Max(0f, layerHeight - height);
            _root.style.left = left;
            _root.style.top = top;
        }

        private static string ClassOf(TooltipLine line)
        {
            if (line.Text == UnreadableLine)
                return "tip-line--error";
            switch (line.Kind)
            {
                case TooltipLineKind.Title: return "tip-line--title";
                case TooltipLineKind.Inactive: return "tip-line--inactive";
                case TooltipLineKind.ItemLevel: return "tip-line--level";
                case TooltipLineKind.RequirementMet: return "tip-line--met";
                case TooltipLineKind.RequirementUnmet: return "tip-line--unmet";
                case TooltipLineKind.Property: return "tip-line--property";
                case TooltipLineKind.ModifiedProperty: return "tip-line--modified";
                case TooltipLineKind.Implicit: return "tip-line--implicit";
                case TooltipLineKind.Mod: return "tip-line--mod";
                case TooltipLineKind.Unidentified: return "tip-line--unidentified";
                default: return "tip-line--property";
            }
        }
    }
}
