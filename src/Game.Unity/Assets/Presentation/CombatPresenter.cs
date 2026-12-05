using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// The scene's link between the ECS presentation systems and Unity objects: the presentation settings, the health
    /// bar material, the death effect library and the HUD's Panel Renderer. Put one on a GameObject in the combat scene
    /// (outside any subscene). The presentation systems do nothing while there is none.
    /// </summary>
    /// <remarks>
    /// The HUD's elements come from the Panel Renderer's UI reload callback, which hands over the root element after the
    /// visual tree loads and again whenever it reloads (Source Asset or Panel Settings changed, live reload). Each reload
    /// with a new version rebuilds the <see cref="CombatHudView"/>, so the view never holds elements from an old tree.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class CombatPresenter : MonoBehaviour
    {
        [Tooltip("Bar size, offset and colours (Assets > Create > ARPG > Combat Presentation Settings).")]
        [SerializeField] private CombatPresentationSettings settings;

        [Tooltip("A material using the ARPG/HealthBar shader, with Enable GPU Instancing on.")]
        [SerializeField] private Material healthBarMaterial;

        [Tooltip("Maps the effect ids in data/death_effects to particle prefabs (Assets > Create > ARPG > Death Effect " +
                 "Library). Optional: without it deaths play no effects.")]
        [SerializeField] private DeathEffectLibrary deathEffects;

        [Tooltip("The player HUD's Panel Renderer (Source Asset CombatHud.uxml). Optional: without it there is no HUD, " +
                 "but bars still draw.")]
        [SerializeField] private PanelRenderer hudRenderer;

        private CombatHudView _hud;
        private int _hudVersion = -1;
        private PanelRenderer _registeredRenderer;

        /// <summary>The enabled presenter, if any.</summary>
        public static CombatPresenter Active { get; private set; }

        public CombatPresentationSettings Settings => settings;
        public Material HealthBarMaterial => healthBarMaterial;
        public DeathEffectLibrary DeathEffects => deathEffects;

        /// <summary>The HUD, or null without a Panel Renderer (or before its visual tree has loaded).</summary>
        public CombatHudView Hud => _hud;

        // Registered in Awake, as in the Panel Renderer documentation's example, so the first load isn't missed.
        private void Awake()
        {
            if (hudRenderer == null)
                return;
            _registeredRenderer = hudRenderer;
            _registeredRenderer.RegisterUIReloadCallback(OnHudReload);
        }

        private void OnDestroy()
        {
            if (_registeredRenderer != null)
                _registeredRenderer.UnregisterUIReloadCallback(OnHudReload);
            _registeredRenderer = null;
            _hud = null;
        }

        private void OnEnable() => Active = this;

        private void OnDisable()
        {
            if (Active == this)
                Active = null;
        }

        private void OnHudReload(PanelRenderer panelRenderer, VisualElement root, int version)
        {
            if (version == _hudVersion)
                return; // same tree as before
            _hudVersion = version;
            _hud = root != null ? CombatHudView.TryCreate(root) : null;
        }

        // With domain reload off, statics survive between play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlayMode() => Active = null;
    }
}
