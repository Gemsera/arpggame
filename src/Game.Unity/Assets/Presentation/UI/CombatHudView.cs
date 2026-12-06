using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// The player HUD built from CombatHud.uxml: life as a bar with "current / max", the plate pips, the death panel with
    /// the respawn countdown, the damage numbers layer (<see cref="Numbers"/>) and the inventory panel's root
    /// (<see cref="InventoryRoot"/>, drawn by InventoryPanelSystem) and the dev console's root (<see cref="DevConsoleRoot"/>,
    /// used by Game.Unity.Dev's console in the editor and ARPG_DEV_TOOLS builds). Only changes the UI when a shown value
    /// changes.
    /// </summary>
    public sealed class CombatHudView
    {
        private const string PipClass = "hud-plate";
        private const string PipFullClass = "hud-plate--full";

        private readonly VisualElement _root;
        private readonly VisualElement _lifeFill;
        private readonly Label _lifeText;
        private readonly VisualElement _plates;
        private readonly VisualElement _deathPanel;
        private readonly Label _respawnText;
        private readonly List<VisualElement> _pips = new List<VisualElement>();

        private bool _visible = true;
        private float _fill = -1f;
        private string _life;
        private int _shownPlates = -1;
        private bool _dead = true;
        private string _respawn;

        private CombatHudView(VisualElement root, VisualElement lifeFill, Label lifeText, VisualElement plates,
                              VisualElement deathPanel, Label respawnText)
        {
            _root = root;
            _lifeFill = lifeFill;
            _lifeText = lifeText;
            _plates = plates;
            _deathPanel = deathPanel;
            _respawnText = respawnText;
        }

        /// <summary>The view, or null (with an error) when the document is missing one of the named elements.</summary>
        public static CombatHudView TryCreate(VisualElement documentRoot)
        {
            var root = documentRoot.Q<VisualElement>("hud");
            var lifeFill = documentRoot.Q<VisualElement>("life-fill");
            var lifeText = documentRoot.Q<Label>("life-text");
            var plates = documentRoot.Q<VisualElement>("plates");
            var deathPanel = documentRoot.Q<VisualElement>("death-panel");
            var respawnText = documentRoot.Q<Label>("respawn-text");
            if (root == null || lifeFill == null || lifeText == null || plates == null || deathPanel == null || respawnText == null)
            {
                Debug.LogError("[Presentation] The HUD document is missing elements (hud, life-fill, life-text, plates, " +
                               "death-panel, respawn-text). Is the Panel Renderer's Source Asset CombatHud.uxml?");
                return null;
            }
            var view = new CombatHudView(root, lifeFill, lifeText, plates, deathPanel, respawnText);
            view._message = documentRoot.Q<Label>("hud-message");
            if (view._message == null)
                Debug.LogWarning("[Presentation] The HUD document has no 'hud-message' label, so short messages (Picked " +
                                 "up..., Too far) don't show. Is the Panel Renderer's Source Asset the current CombatHud.uxml?");
            else
                view._message.style.display = DisplayStyle.None;
            view.GroundLabelLayer = documentRoot.Q<VisualElement>("ground-labels");
            if (view.GroundLabelLayer == null)
                Debug.LogWarning("[Presentation] The HUD document has no 'ground-labels' layer, so ground items have no " +
                                 "labels. Is the Panel Renderer's Source Asset the current CombatHud.uxml?");
            var numbers = documentRoot.Q<VisualElement>("damage-numbers");
            if (numbers != null)
                view.Numbers = new DamageNumberView(numbers);
            else
                Debug.LogWarning("[Presentation] The HUD document has no 'damage-numbers' layer, so there are no damage " +
                                 "numbers. Is the Panel Renderer's Source Asset the current CombatHud.uxml?");
            view.InventoryRoot = documentRoot.Q<VisualElement>("inventory");
            if (view.InventoryRoot == null)
                Debug.LogWarning("[Presentation] The HUD document has no 'inventory' instance, so there is no inventory " +
                                 "panel. Is the Panel Renderer's Source Asset the current CombatHud.uxml?");
            else
                FillAndIgnorePointer(view.InventoryRoot);
            // No warning when missing: release builds have no console, and the console itself reports a missing root.
            view.DevConsoleRoot = documentRoot.Q<VisualElement>("dev-console");
            if (view.DevConsoleRoot != null)
                FillAndIgnorePointer(view.DevConsoleRoot);
            return view;
        }

        /// <summary>
        /// The inventory panel's instance (Inventory.uxml); null when the document has none. Fills the screen and ignores
        /// the pointer itself; only the panel inside it takes clicks.
        /// </summary>
        public VisualElement InventoryRoot { get; private set; }

        /// <summary>
        /// The dev console's instance (DevConsole.uxml); null when the document has none. Fills the screen and ignores the
        /// pointer itself, like <see cref="InventoryRoot"/>; hidden (by its USS) until the console opens it.
        /// </summary>
        public VisualElement DevConsoleRoot { get; private set; }

        private static void FillAndIgnorePointer(VisualElement element)
        {
            element.pickingMode = PickingMode.Ignore;
            element.style.position = Position.Absolute;
            element.style.left = 0f;
            element.style.top = 0f;
            element.style.right = 0f;
            element.style.bottom = 0f;
        }

        /// <summary>The ground item label layer; null when the document has none.</summary>
        public VisualElement GroundLabelLayer { get; private set; }

        /// <summary>The damage numbers layer; null when the document has none.</summary>
        public DamageNumberView Numbers { get; private set; }

        private Label _message;
        private float _messageHideTime = -1f;

        /// <summary>Shows a short message (replacing any current one) for <paramref name="seconds"/>.</summary>
        public void ShowMessage(string text, float seconds)
        {
            if (_message == null)
                return;
            _message.text = text;
            _message.style.display = DisplayStyle.Flex;
            _messageHideTime = Time.unscaledTime + seconds;
        }

        /// <summary>Hides the message once its time is up; call every frame.</summary>
        public void TickMessage()
        {
            if (_message == null || _messageHideTime < 0f || Time.unscaledTime < _messageHideTime)
                return;
            _message.style.display = DisplayStyle.None;
            _messageHideTime = -1f;
        }

        /// <summary>Hides the whole HUD (no local player yet).</summary>
        public void Hide() => SetVisible(false);

        /// <summary>Shows the local player's life, plates and, when dead, the respawn countdown.</summary>
        public void Show(float lifeFraction, string lifeText, int plates, int maxPlates, bool isDead, string respawnText)
        {
            SetVisible(true);

            float fill = Mathf.Clamp01(lifeFraction);
            if (!Mathf.Approximately(fill, _fill))
            {
                _fill = fill;
                _lifeFill.style.width = Length.Percent(fill * 100f);
            }
            if (lifeText != _life)
            {
                _life = lifeText;
                _lifeText.text = lifeText;
            }

            SetPlates(plates, maxPlates);

            if (isDead != _dead)
            {
                _dead = isDead;
                _deathPanel.style.display = isDead ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (isDead && respawnText != _respawn)
            {
                _respawn = respawnText;
                _respawnText.text = respawnText;
            }
        }

        private void SetVisible(bool visible)
        {
            if (visible == _visible)
                return;
            _visible = visible;
            _root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void SetPlates(int plates, int maxPlates)
        {
            maxPlates = Mathf.Max(maxPlates, 0);
            if (_pips.Count != maxPlates)
            {
                while (_pips.Count < maxPlates)
                {
                    var pip = new VisualElement();
                    pip.AddToClassList(PipClass);
                    _plates.Add(pip);
                    _pips.Add(pip);
                }
                while (_pips.Count > maxPlates)
                {
                    _pips[_pips.Count - 1].RemoveFromHierarchy();
                    _pips.RemoveAt(_pips.Count - 1);
                }
                _shownPlates = -1;
                _plates.style.display = maxPlates > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (plates == _shownPlates)
                return;
            _shownPlates = plates;
            for (int i = 0; i < _pips.Count; i++)
                _pips[i].EnableInClassList(PipFullClass, i < plates);
        }
    }
}
