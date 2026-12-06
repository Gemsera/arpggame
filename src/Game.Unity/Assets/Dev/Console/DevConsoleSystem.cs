using System;
using System.Collections.Generic;
using Game.Combat;
using Game.Core.Dev;
using Game.Presentation;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Game.Dev
{
    /// <summary>
    /// Client: the dev console. Dev/Console (backquote) opens and closes it, and so does Esc while it's open. Enter sends
    /// the line to the server as a <see cref="DevCommandRpc"/> (echoed in the log); up and down walk the line history.
    /// Every <see cref="DevReplyRpc"/> is shown, green for ok and red for errors, and destroyed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// While it's open, <see cref="TextInputGate"/> says the player is typing: PlayerInputSystem writes a neutral command
    /// (the character stops and stays still) and the inventory ignores I and Esc. <see cref="UiPointerGate"/> says the
    /// pointer is over clickable UI when it's over the open console, so a click on it never fires a skill. Both gates are
    /// unregistered in OnDestroy. Runs after InventoryPanelSystem, so the Esc that closes the console is the console's
    /// alone that frame.
    /// </para>
    /// <para>
    /// Lines over <see cref="DevRpcText.MaxBytes"/> UTF-8 bytes are refused here. Lines typed (a UI event) are queued and
    /// sent in the next OnUpdate; without a connection in game, they aren't sent. Presentation worlds only (not thin clients); the view follows the HUD's tree like the inventory panel.
    /// </para>
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.Presentation)]
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    [UpdateAfter(typeof(InventoryPanelSystem))]
    public sealed partial class DevConsoleSystem : SystemBase
    {
        public const string ToggleActionPath = "Dev/Console";

        private readonly DevConsoleHistory _history = new DevConsoleHistory();
        private readonly List<string> _outgoing = new List<string>(); // lines from UI events, sent in OnUpdate
        private Func<bool> _typingGate;
        private Func<Vector2, bool> _pointerGate;
        private DevConsoleView _view;
        private VisualElement _viewRoot;
        private bool _reportedMissingRoot;
        private bool _greeted;
        private InputAction _toggle;
        private bool _reportedToggle;
        private EntityQuery _replies;
        private EntityQuery _inGame;

        protected override void OnCreate()
        {
            _replies = GetEntityQuery(ComponentType.ReadOnly<DevReplyRpc>(), ComponentType.ReadOnly<ReceiveRpcCommandRequest>());
            _inGame = GetEntityQuery(ComponentType.ReadOnly<NetworkId>(), ComponentType.ReadOnly<NetworkStreamInGame>());
            _typingGate = () => _view != null && _view.IsOpen;
            _pointerGate = IsOverConsole;
            TextInputGate.Register(_typingGate);
            UiPointerGate.Register(_pointerGate);
        }

        protected override void OnDestroy()
        {
            TextInputGate.Unregister(_typingGate);
            UiPointerGate.Unregister(_pointerGate);
            Detach();
        }

        protected override void OnUpdate()
        {
            // 1. The view follows the HUD tree (a reload makes a new one).
            CombatHudView hud = CombatPresenter.Active != null ? CombatPresenter.Active.Hud : null;
            VisualElement root = hud?.DevConsoleRoot;
            if (root != _viewRoot)
            {
                Detach();
                _viewRoot = root;
                _view = DevConsoleView.TryCreate(root);
                if (_view != null)
                {
                    _view.Submitted += Submit;
                    _view.HistoryUp += Older;
                    _view.HistoryDown += Newer;
                }
            }
            if (hud != null && root == null && !_reportedMissingRoot)
            {
                Debug.LogWarning("[Dev] The HUD document has no 'dev-console' instance, so there is no dev console. Is the " +
                                 "Panel Renderer's Source Asset the current CombatHud.uxml?");
                _reportedMissingRoot = true;
            }

            // 2. Lines typed since the last update, then replies (shown if there is a view, destroyed either way).
            SendOutgoing();
            ShowReplies();
            if (_view == null)
                return;

            // 3. Keys: the toggle action, and Esc while open.
            InputAction toggle = FindToggle();
            bool togglePressed = toggle != null && toggle.WasPressedThisFrame();
            bool escPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            if (togglePressed)
                SetOpen(!_view.IsOpen);
            else if (escPressed && _view.IsOpen)
                SetOpen(false);

            // The field keeps the keyboard while open (after a click elsewhere, the next key goes back to it).
            if (_view.IsOpen && _view.NothingFocused)
                _view.FocusInput();
        }

        private void SetOpen(bool open)
        {
            _view.SetOpen(open);
            if (open && !_greeted)
            {
                _greeted = true;
                _view.Append("dev console: type 'help' for the commands; ` or Esc closes it", DevLineKind.Info);
            }
        }

        private void Detach()
        {
            if (_view == null)
                return;
            _view.Submitted -= Submit;
            _view.HistoryUp -= Older;
            _view.HistoryDown -= Newer;
            _view.SetOpen(false);
            _view = null;
        }

        // --- sending ---

        private void Submit(string text)
        {
            string line = (text ?? "").Trim();
            _view.Text = "";
            if (line.Length == 0)
                return;
            _history.Add(line);
            _view.Append("> " + line, DevLineKind.Sent);

            if (!DevRpcText.Fits(line))
            {
                _view.Append($"that line is too long (at most {DevRpcText.MaxBytes} bytes)", DevLineKind.Error);
                return;
            }
            _outgoing.Add(line); // UI events arrive outside this system's update; the RPC is made there
        }

        private void SendOutgoing()
        {
            if (_outgoing.Count == 0)
                return;
            bool connected = !_inGame.IsEmpty;
            foreach (string line in _outgoing)
            {
                if (!connected)
                {
                    _view?.Append("not connected to a server", DevLineKind.Error);
                    continue;
                }
                Entity request = EntityManager.CreateEntity();
                EntityManager.AddComponentData(request, new DevCommandRpc { Line = DevRpcText.ToFixed(line) });
                EntityManager.AddComponent<SendRpcCommandRequest>(request); // to the server
            }
            _outgoing.Clear();
        }

        private void Older() => _view.Text = _history.Older(_view.Text);

        private void Newer() => _view.Text = _history.Newer();

        // --- receiving ---

        private void ShowReplies()
        {
            if (_replies.IsEmpty)
                return;
            using (NativeArray<DevReplyRpc> replies = _replies.ToComponentDataArray<DevReplyRpc>(Allocator.Temp))
            {
                if (_view != null)
                {
                    foreach (DevReplyRpc reply in replies)
                        _view.Append(reply.Text.ToString(), reply.Ok ? DevLineKind.Ok : DevLineKind.Error);
                }
            }
            EntityManager.DestroyEntity(_replies);
        }

        // --- gates and input ---

        /// <summary>For UiPointerGate: whether a screen position (y up) is over the open console, by the panel's own pick.</summary>
        private bool IsOverConsole(Vector2 screenPosition)
        {
            if (_view == null || !_view.IsOpen)
                return false;
            IPanel panel = _view.Panel.panel;
            if (panel == null)
                return false;
            Vector2 panelPosition = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenPosition.x, Screen.height - screenPosition.y));
            for (VisualElement e = panel.Pick(panelPosition); e != null; e = e.parent)
            {
                if (e == _view.Panel)
                    return true;
            }
            return false;
        }

        private InputAction FindToggle()
        {
            if (_toggle == null)
            {
                InputActionAsset actions = InputSystem.actions;
                _toggle = actions != null ? actions.FindAction(ToggleActionPath) : null;
                if (_toggle == null)
                {
                    if (!_reportedToggle)
                    {
                        Debug.LogError($"[Dev] No '{ToggleActionPath}' action in the project-wide input actions (Project " +
                                       "Settings > Input System Package); the dev console can't open.");
                        _reportedToggle = true;
                    }
                    return null;
                }
            }
            if (!_toggle.enabled)
                _toggle.Enable();
            return _toggle;
        }
    }
}
