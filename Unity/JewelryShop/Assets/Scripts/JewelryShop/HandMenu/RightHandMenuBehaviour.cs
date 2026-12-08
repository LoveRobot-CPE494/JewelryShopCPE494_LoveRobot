using System;
using JewelryShop.Core;
using JewelryShop.Networking;
using JewelryShop.ShortcutConfig;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace JewelryShop.HandMenus
{
    /// <summary>The Hand Menu tuning as the Inspector shows it (defaults from ADR-0026).</summary>
    [Serializable]
    public sealed class HandMenuTuningSettings
    {
        [Tooltip("Tilt past this (0..1 of the stick's throw) starts the dwell on a slot.")]
        [Range(0.3f, 0.95f)] public float SelectThreshold = 0.7f;
        [Tooltip("Seconds the stick must stay on a slot before it highlights.")]
        [Range(0f, 0.6f)] public float DwellSeconds = 0.15f;
        [Tooltip("Tilt below this counts as the stick back at centre (release).")]
        [Range(0.05f, 0.5f)] public float CentreThreshold = 0.25f;

        public HandMenuTuning ToTuning() =>
            new HandMenuTuning(SelectThreshold, DwellSeconds, CentreThreshold);
    }

    /// <summary>
    /// The right Hand Menu's input and mode switch (ADR-0026). One lives in the Storefront and one
    /// in the Teleop scene, each set to its own mode; the switch is a plain single-scene load, so
    /// each scene starts clean. Reads the stick click and stick from the Shortcut Config, feeds
    /// the <see cref="HandMenu"/> model and loads the other scene. The view only draws the model.
    /// </summary>
    // Before MG400Teleop (default 0): a stick click in the same frame as Grip opens the menu,
    // and so ends Engage, before Teleop follows the pump; a blow never goes out on an end.
    [DefaultExecutionOrder(-10)]
    public sealed class RightHandMenuBehaviour : MonoBehaviour, IModeSwitchHost, IHandMenuSource
    {
        [Tooltip("The mode this scene is: Game in the Storefront, Ar in the Teleop scene.")]
        [SerializeField] private AppMode _mode = AppMode.Game;
        [Tooltip("Live: change it in Play Mode to tune in the headset.")]
        [SerializeField] private HandMenuTuningSettings _tuning = new HandMenuTuningSettings();
        [Header("Scenes (must be in Build Settings)")]
        [SerializeField] private string _storefrontScene = "Storefront";
        [SerializeField] private string _teleopScene = "Teleop";
        [Tooltip("Empty = the Staff Link found in the scene (none in the Teleop scene).")]
        [SerializeField] private StaffLinkBehaviour _staffLink;

        private Shortcuts _shortcuts;
        private InputAction _toggle;
        private InputAction _stick;
        private ModeSwitcher _switcher;

        /// <summary>The menu model: subscribe to its Opened and Closed (Teleop, 019-03).</summary>
        public HandMenu Menu { get; private set; }

        /// <summary>
        /// Raised with the other mode when its slot is selected, before the switch acts on it, so
        /// Teleop ends Engage before the scene goes (ADR-0026).
        /// </summary>
        public event Action<AppMode> SwitchRequested;

        /// <summary>The Home slot was selected (AR Mode only).</summary>
        public event Action HomeSelected;

        /// <summary>The mode this scene is.</summary>
        public AppMode Mode => _mode;

        private void Awake()
        {
            _switcher = new ModeSwitcher(_mode, this);
            _switcher.ShutdownTimedOut += OnShutdownTimedOut;
            _switcher.LoadFailed += OnLoadFailed;
            Menu = new HandMenu(
                RightHandMenu.Build(_mode, RequestSwitch, () => HomeSelected?.Invoke()),
                _tuning.ToTuning());
            _shortcuts = new Shortcuts();
#if !UNITY_EDITOR
            // The keyboard bindings are for testing in the Editor only.
            _shortcuts.bindingMask = InputBinding.MaskByGroup(_shortcuts.XRScheme.bindingGroup);
#endif
            PickActions();
            if (_staffLink == null) _staffLink = FindFirstObjectByType<StaffLinkBehaviour>();
            if (_mode == AppMode.Game && _staffLink == null)
                Debug.LogWarning("RightHandMenuBehaviour: no Staff Link in the scene; AR Mode "
                    + "will load without shutting one down.", this);
        }

        // This scene's map: the Storefront has its own stick action. The Teleop map has none: the
        // menu reads StickNudge, the same physical right stick. Opening the menu ends Engage and
        // Engage waits for it to close, so the Z nudge never moves the arm while it is open.
        private void PickActions()
        {
            if (_mode == AppMode.Game)
            {
                _toggle = _shortcuts.Storefront.HandMenuToggle;
                _stick = _shortcuts.Storefront.HandMenuStick;
            }
            else
            {
                _toggle = _shortcuts.Teleop.HandMenuToggle;
                _stick = _shortcuts.Teleop.StickNudge;
            }
        }

        private void RequestSwitch(AppMode target)
        {
            if (target != _mode) SwitchRequested?.Invoke(target);
            _switcher.Request(target);
        }

        private void OnShutdownTimedOut() => Debug.LogWarning("RightHandMenuBehaviour: the Staff "
            + "Link did not shut down in time; the Teleop scene loads beside a link that may "
            + "still be up.", this);

        private void OnLoadFailed(Exception error) => Debug.LogError(
            $"RightHandMenuBehaviour: could not switch mode ({error.Message}). Is the scene in "
            + "Build Settings?", this);

        private void OnEnable()
        {
            _toggle.Enable();
            _stick.Enable();
        }

        private void OnDisable()
        {
            _toggle.Disable();
            _stick.Disable();
            Menu.Close();
        }

        private void OnDestroy() => _shortcuts?.Dispose();

        private void Update()
        {
            Menu.Tuning = _tuning.ToTuning();
            if (_toggle.WasPressedThisFrame()) Menu.Toggle();
            var stick = _stick.ReadValue<Vector2>();
            Menu.Tick(stick.x, stick.y, Time.unscaledDeltaTime);
            _switcher.Tick(Time.unscaledDeltaTime);
        }

        void IModeSwitchHost.BeginLinkShutdown()
        {
            if (_staffLink != null) _staffLink.ShutDown();
        }

        bool IModeSwitchHost.IsLinkShutDown => _staffLink == null || _staffLink.IsShutDown;

        void IModeSwitchHost.LoadScene(AppMode mode)
        {
            var scene = mode == AppMode.Ar ? _teleopScene : _storefrontScene;
            if (!Application.CanStreamedLevelBeLoaded(scene))
                throw new InvalidOperationException($"scene '{scene}' is not in Build Settings");
            SceneManager.LoadScene(scene);
        }
    }
}
