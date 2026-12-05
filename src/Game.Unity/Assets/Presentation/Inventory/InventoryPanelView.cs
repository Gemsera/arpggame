using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// The inventory panel built from Inventory.uxml: one labelled box per equipment slot (containers in display order),
    /// the backpack grid with item boxes, the held item and the green/red placement highlight. Draws what it is given
    /// (the mirror, the held handle, the blocked slots) and collects pointer events as <see cref="Click"/>s for
    /// <see cref="InventoryPanelSystem"/> to handle on its next update; it never sends anything itself.
    /// </summary>
    /// <remarks>
    /// The panel uses PickingMode.Position, so clicks on it reach UI Toolkit (and UiPointerGate, which picks the same
    /// way, keeps them from firing skills). Item boxes ignore the pointer: the grid works out the cell under the pointer
    /// itself, so hover and clicks go to the grid, never to a box drawn on top.
    /// </remarks>
    public sealed class InventoryPanelView
    {
        /// <summary>Cell size in pixels.</summary>
        public const float CellSize = 40f;

        public enum ClickTarget : byte
        {
            Grid,
            Slot,

            /// <summary>The panel itself, outside the grid and the slots.</summary>
            Panel,
        }

        /// <summary>One pointer press inside the panel.</summary>
        public readonly struct Click
        {
            public ClickTarget Target { get; }
            public int Button { get; }
            public bool Ctrl { get; }

            /// <summary>Grid only: the cell under the pointer.</summary>
            public int CellX { get; }
            public int CellY { get; }

            /// <summary>Slot only.</summary>
            public string ContainerId { get; }
            public string SlotId { get; }

            public Click(ClickTarget target, int button, bool ctrl, int cellX = -1, int cellY = -1,
                         string containerId = null, string slotId = null)
            {
                Target = target;
                Button = button;
                Ctrl = ctrl;
                CellX = cellX;
                CellY = cellY;
                ContainerId = containerId;
                SlotId = slotId;
            }
        }

        private sealed class SlotView
        {
            public string ContainerId;
            public string SlotId;
            public VisualElement Box;
            public Label ItemLabel;
        }

        private readonly VisualElement _layer;
        private readonly VisualElement _panel;
        private readonly VisualElement _slots;
        private readonly VisualElement _grid;
        private readonly VisualElement _held;
        private readonly List<Click> _clicks = new List<Click>();
        private readonly Dictionary<string, SlotView> _slotViews = new Dictionary<string, SlotView>();
        private readonly List<VisualElement> _itemBoxes = new List<VisualElement>();
        private readonly List<(GridRect Rect, uint Handle)> _gridItems = new List<(GridRect, uint)>();
        private readonly Dictionary<string, uint> _slotItems = new Dictionary<string, uint>();
        private VisualElement _highlight;
        private VisualElement _heldBox;
        private uint _heldBoxFor;
        private bool _open;
        private GameData _builtFor;

        public int GridWidth { get; private set; }
        public int GridHeight { get; private set; }

        public ItemTooltipView Tooltip { get; }

        /// <summary>The panel element (for UiPointerGate's pick).</summary>
        public VisualElement Panel => _panel;

        /// <summary>The layer every panel element lives in (full screen; for converting pointer positions).</summary>
        public VisualElement Layer => _layer;

        public bool IsOpen => _open;

        /// <summary>The grid cell under the pointer, or (-1, -1).</summary>
        public Vector2Int HoverCell { get; private set; } = new Vector2Int(-1, -1);

        /// <summary>The slot under the pointer ("container/slot"), or null.</summary>
        public string HoverSlot { get; private set; }

        private InventoryPanelView(VisualElement layer, VisualElement panel, VisualElement slots, VisualElement grid,
                                   VisualElement held, VisualElement tooltip)
        {
            _layer = layer;
            _panel = panel;
            _slots = slots;
            _grid = grid;
            _held = held;
            Tooltip = new ItemTooltipView(tooltip);

            _panel.pickingMode = PickingMode.Position;
            _grid.pickingMode = PickingMode.Position;
            _panel.style.display = DisplayStyle.None;

            _panel.RegisterCallback<PointerDownEvent>(e => _clicks.Add(new Click(ClickTarget.Panel, e.button, e.ctrlKey)));
            _grid.RegisterCallback<PointerDownEvent>(OnGridDown);
            _grid.RegisterCallback<PointerMoveEvent>(e => HoverCell = CellOf(e.localPosition));
            _grid.RegisterCallback<PointerLeaveEvent>(e => HoverCell = new Vector2Int(-1, -1));
        }

        /// <summary>The view, or null (with an error) when the document is missing one of the named elements.</summary>
        public static InventoryPanelView TryCreate(VisualElement root)
        {
            if (root == null)
                return null;
            var layer = root.Q<VisualElement>("inventory-layer");
            var panel = root.Q<VisualElement>("inventory-panel");
            var slots = root.Q<VisualElement>("inventory-slots");
            var grid = root.Q<VisualElement>("inventory-grid");
            var held = root.Q<VisualElement>("inventory-held");
            var tooltip = root.Q<VisualElement>("inventory-tooltip");
            if (layer == null || panel == null || slots == null || grid == null || held == null || tooltip == null)
            {
                Debug.LogError("[Presentation] The inventory document is missing elements (inventory-layer, inventory-panel, " +
                               "inventory-slots, inventory-grid, inventory-held, inventory-tooltip). Is CombatHud.uxml's " +
                               "Inventory instance using the current Inventory.uxml?");
                return null;
            }
            return new InventoryPanelView(layer, panel, slots, grid, held, tooltip);
        }

        /// <summary>Takes the clicks collected since the last call.</summary>
        public void TakeClicks(List<Click> into)
        {
            into.AddRange(_clicks);
            _clicks.Clear();
        }

        public void SetOpen(bool open)
        {
            if (open == _open)
                return;
            _open = open;
            _panel.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (!open)
            {
                HoverCell = new Vector2Int(-1, -1);
                HoverSlot = null;
                Tooltip.Hide();
                HideHighlight();
            }
        }

        /// <summary>Builds the grid cells and the slot boxes for this data (again only when the data changes).</summary>
        public void Build(GameData data)
        {
            if (ReferenceEquals(data, _builtFor) || data == null)
                return;
            _builtFor = data;

            GridWidth = data.Inventory.IsEmpty ? 0 : data.Inventory.GridWidth;
            GridHeight = data.Inventory.IsEmpty ? 0 : data.Inventory.GridHeight;
            _grid.Clear();
            _itemBoxes.Clear();
            _highlight = null;
            _grid.style.width = GridWidth * CellSize;
            _grid.style.height = GridHeight * CellSize;
            for (int y = 0; y < GridHeight; y++)
            {
                for (int x = 0; x < GridWidth; x++)
                {
                    var cell = new VisualElement { pickingMode = PickingMode.Ignore };
                    cell.AddToClassList("inv-cell");
                    Place(cell, new GridRect(x, y, 1, 1));
                    _grid.Add(cell);
                }
            }

            _slots.Clear();
            _slotViews.Clear();
            foreach (ContainerDefinition container in data.Containers.InDisplayOrder)
            {
                foreach (SlotDefinition slot in container.Slots)
                {
                    string containerId = container.Id, slotId = slot.Id;
                    var box = new VisualElement { pickingMode = PickingMode.Position };
                    box.AddToClassList("inv-slot");
                    var name = new Label(slotId) { pickingMode = PickingMode.Ignore };
                    name.AddToClassList("inv-slot__name");
                    var item = new Label { pickingMode = PickingMode.Ignore };
                    item.AddToClassList("inv-slot__item");
                    box.Add(name);
                    box.Add(item);
                    string key = InventorySlotBlocks.Key(containerId, slotId);
                    box.RegisterCallback<PointerDownEvent>(e =>
                    {
                        _clicks.Add(new Click(ClickTarget.Slot, e.button, e.ctrlKey, containerId: containerId, slotId: slotId));
                        e.StopPropagation();
                    });
                    box.RegisterCallback<PointerEnterEvent>(e => HoverSlot = key);
                    box.RegisterCallback<PointerLeaveEvent>(e =>
                    {
                        if (HoverSlot == key)
                            HoverSlot = null;
                    });
                    _slots.Add(box);
                    _slotViews[key] = new SlotView { ContainerId = containerId, SlotId = slotId, Box = box, ItemLabel = item };
                }
            }
        }

        /// <summary>
        /// Draws every item from the mirror. <paramref name="hiddenHandle"/> (the held or pending item) is drawn faint at
        /// its old place, so it doesn't show twice. <paramref name="blocked"/> holds "container/slot" keys.
        /// </summary>
        public void Redraw(InventoryMirror mirror, GameData data, uint hiddenHandle, HashSet<string> blocked)
        {
            foreach (VisualElement box in _itemBoxes)
                box.RemoveFromHierarchy();
            _itemBoxes.Clear();
            _gridItems.Clear();
            _slotItems.Clear();
            foreach (SlotView view in _slotViews.Values)
            {
                view.ItemLabel.text = "";
                view.ItemLabel.ClearClassList();
                view.ItemLabel.AddToClassList("inv-slot__item");
            }

            if (mirror != null)
            {
                foreach (InventoryMirror.Entry entry in mirror.Entries)
                {
                    if (!entry.IsPlaced)
                        continue;
                    bool hidden = entry.Handle == hiddenHandle;
                    if (entry.LocationKind == ItemLocationKind.Grid)
                    {
                        ItemSize size = SizeOf(entry, data);
                        var rect = new GridRect(entry.X, entry.Y, size.Width, size.Height);
                        _gridItems.Add((rect, entry.Handle));
                        VisualElement box = ItemBox(entry, hidden);
                        Place(box, rect);
                        _grid.Add(box);
                        _itemBoxes.Add(box);
                    }
                    else
                    {
                        string key = InventorySlotBlocks.Key(entry.ContainerId, entry.SlotId);
                        _slotItems[key] = entry.Handle;
                        if (_slotViews.TryGetValue(key, out SlotView view))
                        {
                            view.ItemLabel.text = BaseIdOf(entry);
                            view.ItemLabel.AddToClassList("inv-item");
                            view.ItemLabel.AddToClassList(RarityClass(entry));
                            view.ItemLabel.style.position = Position.Relative;
                            if (entry.IsInactive)
                                view.ItemLabel.AddToClassList("inv-item--inactive");
                            if (hidden)
                                view.ItemLabel.AddToClassList("inv-item--hidden");
                        }
                    }
                }
            }

            foreach (KeyValuePair<string, SlotView> pair in _slotViews)
                pair.Value.Box.EnableInClassList("inv-slot--blocked", blocked != null && blocked.Contains(pair.Key));
            if (_highlight != null)
                _highlight.BringToFront();
        }

        /// <summary>The backpack item covering a cell; 0 if none.</summary>
        public uint ItemAtCell(int x, int y)
        {
            foreach ((GridRect rect, uint handle) in _gridItems)
            {
                if (rect.Contains(x, y))
                    return handle;
            }
            return 0;
        }

        /// <summary>The item in a slot ("container/slot"); 0 if none.</summary>
        public uint ItemInSlot(string key) => key != null && _slotItems.TryGetValue(key, out uint h) ? h : 0;

        /// <summary>Every backpack item's rectangle except one item's (the held one), for the highlight.</summary>
        public void OtherGridRects(uint except, List<GridRect> into)
        {
            into.Clear();
            foreach ((GridRect rect, uint handle) in _gridItems)
            {
                if (handle != except)
                    into.Add(rect);
            }
        }

        /// <summary>The grid cell under a panel-space point, or (-1, -1).</summary>
        public Vector2Int GridCellAt(Vector2 panelPosition) => CellOf(_grid.WorldToLocal(panelPosition));

        /// <summary>Draws the held item centred on a layer-space point; faded while <paramref name="pending"/>.</summary>
        public void ShowHeld(InventoryMirror.Entry entry, GameData data, Vector2 at, bool pending)
        {
            if (_heldBox == null || _heldBoxFor != entry.Handle)
            {
                _heldBox?.RemoveFromHierarchy();
                _heldBox = ItemBox(entry, false);
                _heldBoxFor = entry.Handle;
                _held.Add(_heldBox);
            }
            ItemSize size = SizeOf(entry, data);
            _heldBox.style.width = size.Width * CellSize;
            _heldBox.style.height = size.Height * CellSize;
            _heldBox.style.left = at.x - size.Width * CellSize * 0.5f;
            _heldBox.style.top = at.y - size.Height * CellSize * 0.5f;
            _heldBox.EnableInClassList("inv-item--pending", pending);
        }

        public void HideHeld()
        {
            _heldBox?.RemoveFromHierarchy();
            _heldBox = null;
            _heldBoxFor = 0;
        }

        public void ShowHighlight(GridRect rect, PlacementCheck check)
        {
            if (_highlight == null)
            {
                _highlight = new VisualElement { pickingMode = PickingMode.Ignore };
                _highlight.AddToClassList("inv-highlight");
                _grid.Add(_highlight);
            }
            Place(_highlight, rect);
            _highlight.EnableInClassList("inv-highlight--free", check == PlacementCheck.Free);
            _highlight.EnableInClassList("inv-highlight--blocked", check != PlacementCheck.Free);
            _highlight.style.display = DisplayStyle.Flex;
            _highlight.BringToFront();
        }

        public void HideHighlight()
        {
            if (_highlight != null)
                _highlight.style.display = DisplayStyle.None;
        }

        /// <summary>An item's size from its base in the client's data; 1 × 1 when the base is unknown.</summary>
        public static ItemSize SizeOf(InventoryMirror.Entry entry, GameData data)
        {
            if (entry?.Snapshot != null && data != null && data.ItemBases.TryGetIndex(entry.Snapshot.BaseId, out int index))
                return data.ItemBases[index].Size;
            return new ItemSize(1, 1);
        }

        private void OnGridDown(PointerDownEvent e)
        {
            Vector2Int cell = CellOf(e.localPosition);
            if (cell.x >= 0)
                _clicks.Add(new Click(ClickTarget.Grid, e.button, e.ctrlKey, cell.x, cell.y));
            e.StopPropagation();
        }

        private Vector2Int CellOf(Vector2 local)
        {
            return InventoryLayoutMath.CellAt(local.x, local.y, CellSize, GridWidth, GridHeight, out int x, out int y)
                ? new Vector2Int(x, y)
                : new Vector2Int(-1, -1);
        }

        private static VisualElement ItemBox(InventoryMirror.Entry entry, bool hidden)
        {
            var box = new Label(BaseIdOf(entry)) { pickingMode = PickingMode.Ignore };
            box.AddToClassList("inv-item");
            box.AddToClassList(RarityClass(entry));
            if (entry.IsInactive)
                box.AddToClassList("inv-item--inactive");
            if (hidden)
                box.AddToClassList("inv-item--hidden");
            return box;
        }

        private static void Place(VisualElement element, GridRect rect)
        {
            element.style.left = rect.X * CellSize;
            element.style.top = rect.Y * CellSize;
            element.style.width = rect.Width * CellSize;
            element.style.height = rect.Height * CellSize;
        }

        private static string BaseIdOf(InventoryMirror.Entry entry) => entry.Snapshot != null ? entry.Snapshot.BaseId : "?";

        private static string RarityClass(InventoryMirror.Entry entry)
        {
            switch (entry.Snapshot != null ? entry.Snapshot.Rarity : ItemRarity.Normal)
            {
                case ItemRarity.Magic: return "inv-item--magic";
                case ItemRarity.Rare: return "inv-item--rare";
                default: return "inv-item--normal";
            }
        }
    }
}
