using System;
using System.Collections.Generic;
using Game.Combat;
using Game.Core.Characters;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Net;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// Client: the inventory panel. Every frame, panel open or not, it feeds the mirror's move results and state to the
    /// <see cref="InventoryCursor"/>, so a pending move always settles. With the panel open it draws the mirror, the held
    /// item and the placement highlight, shows the tooltip, and turns clicks into <see cref="InventoryMoveRpc"/>s.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Input: Player/Inventory (I) opens and closes the panel; closing it while holding an item puts the item back, while a
    /// move is pending lets it settle. Left click picks up and places; Ctrl+left click sends Auto at once (the item doesn't
    /// stay on the cursor). Right click, UI/Cancel (Esc) or a click outside the panel puts a held item back; Esc with
    /// nothing held closes the panel. UI/Cancel is enabled here if nothing else enabled it (that one action, not the UI
    /// map), and disabled again on destroy only if this system enabled it. While <see cref="TextInputGate.IsTyping"/> (the
    /// dev console is open) I and Esc are ignored, so typing an "i" doesn't toggle the panel.
    /// </para>
    /// <para>
    /// UiPointerGate: true while the panel is open and the pointer is over it (by panel.Pick, as UI Toolkit hits it), and
    /// whenever an item is held or pending, so no click meant for the inventory fires a skill. Unregistered in OnDestroy.
    /// No statics here.
    /// </para>
    /// <para>
    /// Requirements in the tooltip compare with the local player's OwnerAttributes (local by IsComponentEnabled on
    /// GhostOwnerIsLocal). Before they arrive (level 0) the tooltip shows every requirement as met.
    /// </para>
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.Presentation)]
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    public sealed partial class InventoryPanelSystem : SystemBase
    {
        public const string ToggleActionPath = "Player/Inventory";
        public const string CancelActionPath = "UI/Cancel";

        private readonly InventoryCursor _cursor = new InventoryCursor();
        private readonly List<InventoryPanelView.Click> _clicks = new List<InventoryPanelView.Click>();
        private readonly List<GridRect> _others = new List<GridRect>();
        private readonly HashSet<string> _blocked = new HashSet<string>();
        private readonly List<InventorySlotBlocks.Equipped> _equipped = new List<InventorySlotBlocks.Equipped>();
        private readonly List<TooltipLine> _fallbackLines = new List<TooltipLine>();

        // The hovered item's tooltip lines, rebuilt only when the hovered entry, its version, the attributes or the data
        // change (not every frame). The entry is compared by reference: a Reset makes new entries.
        private IReadOnlyList<TooltipLine> _tooltipLines;
        private InventoryMirror.Entry _tooltipEntry;
        private int _tooltipVersion;
        private CharacterAttributes? _tooltipAttributes;
        private GameData _tooltipData;

        private Func<Vector2, bool> _gate; // one delegate, so Unregister finds what Register added
        private InventoryPanelView _view;
        private VisualElement _viewRoot;
        private int _drawnVersion = -1;
        private uint _drawnHidden;
        private CharacterAttributes? _drawnAttributes;
        private InputAction _toggle, _cancel;
        private bool _enabledCancel, _reportedToggle, _reportedCancel;

        /// <summary>The cursor, for checks.</summary>
        public InventoryCursor Cursor => _cursor;

        protected override void OnCreate()
        {
            _gate = IsOverInventory;
            UiPointerGate.Register(_gate);
        }

        protected override void OnDestroy()
        {
            UiPointerGate.Unregister(_gate);
            if (_enabledCancel && _cancel != null)
                _cancel.Disable();
            _view?.HideHeld();
            _view = null;
        }

        protected override void OnUpdate()
        {
            InventoryMirror mirror = World.GetExistingSystemManaged<InventoryReceiveSystem>()?.Mirror;
            GameData data = GameDataSystem.Get(World);
            CombatHudView hud = CombatPresenter.Active != null ? CombatPresenter.Active.Hud : null;
            double now = SystemAPI.Time.ElapsedTime;

            // 1. The cursor settles every frame, panel open or not.
            FeedCursor(mirror, hud, now);

            // 2. The view follows the HUD tree (a reload makes a new one).
            VisualElement root = hud?.InventoryRoot;
            if (root != _viewRoot)
            {
                _viewRoot = root;
                _view = InventoryPanelView.TryCreate(root);
                _drawnVersion = -1;
            }
            if (_view == null || mirror == null || data == null)
                return;
            _view.Build(data);

            // 3. Input (keys are the text field's while typing).
            if (!TextInputGate.IsTyping)
                HandleKeys();
            if (_view.IsOpen)
            {
                _view.TakeClicks(_clicks);
                foreach (InventoryPanelView.Click click in _clicks)
                    HandleClick(click, mirror, now);
                _clicks.Clear();
            }
            else
            {
                _view.TakeClicks(_clicks); // a click that landed while closing
                _clicks.Clear();
            }
            CancelOnOutsideClick();

            // 4. Drawing.
            Draw(mirror, data);
        }

        // --- cursor ---

        private void FeedCursor(InventoryMirror mirror, CombatHudView hud, double now)
        {
            if (mirror == null)
                return;
            float seconds = CombatPresenter.Active != null && CombatPresenter.Active.Settings != null
                ? CombatPresenter.Active.Settings.HudMessageSeconds
                : 2f;
            while (mirror.TryTakeMoveResult(out InventoryMessage result))
            {
                InventoryMessage refused = _cursor.OnMoveResult(result);
                if (refused == null)
                    continue;
                string text = InventoryMessages.Text(refused.Outcome, refused.Unmet);
                if (text != null)
                    hud?.ShowMessage(text, seconds);
            }
            if (_cursor.Update(mirror, now) == CursorUpdate.TimedOut)
                Debug.LogWarning($"[Inventory] Client ({World.Name}): no answer from the server for a move within " +
                                 $"{InventoryCursor.PendingTimeoutSeconds:0} s; the cursor gave up.");
        }

        // --- input ---

        private void HandleKeys()
        {
            InputAction toggle = Find(ref _toggle, ToggleActionPath, ref _reportedToggle, out _);
            InputAction cancel = Find(ref _cancel, CancelActionPath, ref _reportedCancel, out bool enabledHere);
            if (enabledHere)
                _enabledCancel = true;

            if (toggle != null && toggle.WasPressedThisFrame())
            {
                if (_view.IsOpen)
                    Close();
                else
                    _view.SetOpen(true);
            }
            if (cancel != null && cancel.WasPressedThisFrame())
            {
                if (!_cursor.Cancel() && _view.IsOpen)
                    Close();
            }
        }

        /// <summary>Closes the panel: a held item goes back; a pending move keeps settling.</summary>
        private void Close()
        {
            _cursor.Cancel();
            _view.SetOpen(false);
        }

        private void CancelOnOutsideClick()
        {
            if (_cursor.State != CursorState.Holding)
                return;
            Mouse mouse = Mouse.current;
            if (mouse == null)
                return;
            bool pressed = mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame;
            if (pressed && !IsOverPanel(mouse.position.ReadValue()))
                _cursor.Cancel();
        }

        private void HandleClick(InventoryPanelView.Click click, InventoryMirror mirror, double now)
        {
            if (click.Button == 1)
            {
                _cursor.Cancel();
                return;
            }
            if (click.Button != 0 || _cursor.State == CursorState.Pending)
                return;

            switch (click.Target)
            {
                case InventoryPanelView.ClickTarget.Grid:
                    if (_cursor.State == CursorState.Empty)
                        PickOrSendAuto(_view.ItemAtCell(click.CellX, click.CellY), click.Ctrl, mirror, now);
                    else
                        PlaceInGrid(click.CellX, click.CellY, mirror, now);
                    break;

                case InventoryPanelView.ClickTarget.Slot:
                    string key = InventorySlotBlocks.Key(click.ContainerId, click.SlotId);
                    if (_cursor.State == CursorState.Empty)
                        PickOrSendAuto(_view.ItemInSlot(key), click.Ctrl, mirror, now);
                    else if (_cursor.From == CursorLocation.Slot(click.ContainerId, click.SlotId))
                        _cursor.Cancel(); // put back where it was
                    else
                        Send(_cursor.Send(MoveTargetKind.Slot, -1, -1, click.ContainerId, click.SlotId, now));
                    break;
            }
        }

        private void PickOrSendAuto(uint handle, bool ctrl, InventoryMirror mirror, double now)
        {
            if (handle == 0 || !mirror.TryGet(handle, out InventoryMirror.Entry entry)
                || !CursorLocation.TryOf(entry, out CursorLocation from))
                return;
            if (ctrl)
            {
                CursorRequest? request = _cursor.SendDirect(handle, from, MoveTargetKind.Auto, mirror.ResetCount, now);
                if (request.HasValue)
                    Send(request.Value);
            }
            else
            {
                _cursor.Pick(handle, from, mirror.ResetCount);
            }
        }

        private void PlaceInGrid(int cellX, int cellY, InventoryMirror mirror, double now)
        {
            if (!mirror.TryGet(_cursor.Handle, out InventoryMirror.Entry held))
                return;
            ItemSize size = InventoryPanelView.SizeOf(held, GameDataSystem.Get(World));
            InventoryLayoutMath.TargetCell(cellX, cellY, size.Width, size.Height, _view.GridWidth, _view.GridHeight,
                                           out int x, out int y);
            if (_cursor.From == CursorLocation.Grid(x, y))
            {
                _cursor.Cancel(); // dropped where it was
                return;
            }
            Send(_cursor.Send(MoveTargetKind.Grid, x, y, null, null, now));
        }

        private void Send(CursorRequest request)
        {
            var rpc = new InventoryMoveRpc
            {
                Sequence = request.Sequence,
                Handle = request.Handle,
                TargetKind = (byte)request.TargetKind,
                X = (short)request.X,
                Y = (short)request.Y,
            };
            if (request.ContainerId != null)
                rpc.ContainerId.CopyFromTruncated(request.ContainerId);
            if (request.SlotId != null)
                rpc.SlotId.CopyFromTruncated(request.SlotId);
            Entity e = EntityManager.CreateEntity();
            EntityManager.AddComponentData(e, rpc);
            EntityManager.AddComponent<SendRpcCommandRequest>(e); // to the server
            if (CombatDebugOptions.LogInventory)
                Debug.Log($"[Inventory] Client ({World.Name}): sent move {request}.");
        }

        // --- drawing ---

        private void Draw(InventoryMirror mirror, GameData data)
        {
            CharacterAttributes? attributes = LocalAttributes();
            uint hidden = _cursor.IsEmpty ? 0u : _cursor.Handle;
            bool attributesChanged = !Nullable.Equals(attributes, _drawnAttributes);
            if (mirror.Version != _drawnVersion || hidden != _drawnHidden)
            {
                RefreshBlocked(mirror, data);
                _view.Redraw(mirror, data, hidden, _blocked);
                _view.Tooltip.Invalidate();
                _drawnVersion = mirror.Version;
                _drawnHidden = hidden;
            }
            if (attributesChanged)
            {
                _view.Tooltip.Invalidate();
                _drawnAttributes = attributes;
            }

            Vector2 screen = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            IPanel panel = _view.Layer.panel;
            Vector2 panelPos = panel != null ? ToPanel(panel, screen) : Vector2.zero;
            Vector2 layerPos = _view.Layer.WorldToLocal(panelPos);

            // The held or pending item follows the pointer, open panel or not.
            if (!_cursor.IsEmpty && mirror.TryGet(_cursor.Handle, out InventoryMirror.Entry held) && panel != null)
                _view.ShowHeld(held, data, layerPos, _cursor.State == CursorState.Pending);
            else
                _view.HideHeld();

            if (!_view.IsOpen)
                return;

            // Green/red highlight under a held item over the grid.
            Vector2Int cell = panel != null ? _view.GridCellAt(panelPos) : new Vector2Int(-1, -1);
            if (_cursor.State == CursorState.Holding && cell.x >= 0 && mirror.TryGet(_cursor.Handle, out InventoryMirror.Entry h))
            {
                ItemSize size = InventoryPanelView.SizeOf(h, data);
                InventoryLayoutMath.TargetCell(cell.x, cell.y, size.Width, size.Height, _view.GridWidth, _view.GridHeight,
                                               out int x, out int y);
                var target = new GridRect(x, y, size.Width, size.Height);
                _view.OtherGridRects(_cursor.Handle, _others);
                _view.ShowHighlight(target, InventoryLayoutMath.Check(target, _others, _view.GridWidth, _view.GridHeight));
            }
            else
            {
                _view.HideHighlight();
            }

            // Tooltip for the hovered item (not while holding one).
            uint hovered = 0;
            if (_cursor.IsEmpty)
                hovered = _view.HoverSlot != null ? _view.ItemInSlot(_view.HoverSlot)
                    : _view.HoverCell.x >= 0 ? _view.ItemAtCell(_view.HoverCell.x, _view.HoverCell.y) : 0;
            if (hovered != 0 && mirror.TryGet(hovered, out InventoryMirror.Entry entry))
                _view.Tooltip.Show(entry, CachedTooltipLines(entry, data, attributes), RarityOf(entry), layerPos);
            else
                _view.Tooltip.Hide();
        }

        private IReadOnlyList<TooltipLine> CachedTooltipLines(InventoryMirror.Entry entry, GameData data, CharacterAttributes? attributes)
        {
            if (_tooltipLines == null || !ReferenceEquals(entry, _tooltipEntry) || entry.Version != _tooltipVersion
                || !Nullable.Equals(attributes, _tooltipAttributes) || !ReferenceEquals(data, _tooltipData))
            {
                _tooltipLines = TooltipLines(entry, data, attributes);
                _tooltipEntry = entry;
                _tooltipVersion = entry.Version;
                _tooltipAttributes = attributes;
                _tooltipData = data;
            }
            return _tooltipLines;
        }

        private IReadOnlyList<TooltipLine> TooltipLines(InventoryMirror.Entry entry, GameData data, CharacterAttributes? attributes)
        {
            ItemRarity rarity = RarityOf(entry);
            if (entry.Item != null)
            {
                try
                {
                    return ItemTooltip.Lines(entry.Item, rarity, data.Mods, attributes, entry.IsInactive);
                }
                catch (Exception e) // never let a tooltip break the panel
                {
                    Debug.LogWarning($"[Inventory] Client ({World.Name}): tooltip for #{entry.Handle} failed: {e.Message}");
                }
            }
            _fallbackLines.Clear();
            string baseId = entry.Snapshot != null ? entry.Snapshot.BaseId : "?";
            bool identified = entry.Snapshot == null || entry.Snapshot.IsIdentified;
            _fallbackLines.Add(new TooltipLine(TooltipLineKind.Title,
                identified ? $"{baseId} ({rarity})" : $"{baseId} ({rarity}, unidentified)"));
            _fallbackLines.Add(new TooltipLine(TooltipLineKind.Property, ItemTooltipView.UnreadableLine));
            return _fallbackLines;
        }

        private static ItemRarity RarityOf(InventoryMirror.Entry entry)
            => entry.Snapshot != null ? entry.Snapshot.Rarity : ItemRarity.Normal;

        private void RefreshBlocked(InventoryMirror mirror, GameData data)
        {
            _equipped.Clear();
            foreach (InventoryMirror.Entry e in mirror.Entries)
            {
                if (e.IsPlaced && e.LocationKind == ItemLocationKind.Slot && e.Snapshot != null)
                    _equipped.Add(new InventorySlotBlocks.Equipped(e.ContainerId, e.SlotId, e.Snapshot.BaseId));
            }
            InventorySlotBlocks.Find(data, _equipped, _blocked);
        }

        /// <summary>The local player's level and attributes; null before they arrive (no local player, or level 0).</summary>
        private CharacterAttributes? LocalAttributes()
        {
            foreach (var (attributes, entity) in SystemAPI.Query<RefRO<OwnerAttributes>>().WithAll<Player>().WithEntityAccess())
            {
                if (!LocalPlayer.Is(EntityManager, entity))
                    continue;
                OwnerAttributes a = attributes.ValueRO;
                return a.Level > 0 ? new CharacterAttributes(a.Level, a.Strength, a.Dexterity, a.Intelligence) : (CharacterAttributes?)null;
            }
            return null;
        }

        // --- pointer gate ---

        /// <summary>For UiPointerGate: over the open panel, or an item is held or pending.</summary>
        private bool IsOverInventory(Vector2 screenPosition) => !_cursor.IsEmpty || IsOverPanel(screenPosition);

        /// <summary>Whether a screen position (y up) is over the open panel, by the panel's own pick.</summary>
        private bool IsOverPanel(Vector2 screenPosition)
        {
            if (_view == null || !_view.IsOpen)
                return false;
            IPanel panel = _view.Panel.panel;
            if (panel == null)
                return false;
            VisualElement picked = panel.Pick(ToPanel(panel, screenPosition));
            for (VisualElement e = picked; e != null; e = e.parent)
            {
                if (e == _view.Panel)
                    return true;
            }
            return false;
        }

        private static Vector2 ToPanel(IPanel panel, Vector2 screenPosition)
            => RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenPosition.x, Screen.height - screenPosition.y));

        private static InputAction Find(ref InputAction cached, string path, ref bool reported, out bool enabledHere)
        {
            enabledHere = false;
            if (cached == null)
            {
                InputActionAsset actions = InputSystem.actions;
                cached = actions != null ? actions.FindAction(path) : null;
                if (cached == null)
                {
                    if (!reported)
                    {
                        Debug.LogError($"[Presentation] No '{path}' action in the project-wide input actions " +
                                       "(Project Settings > Input System Package); the inventory can't use it.");
                        reported = true;
                    }
                    return null;
                }
            }
            if (!cached.enabled)
            {
                cached.Enable();
                enabledHere = true;
            }
            return cached;
        }
    }
}
