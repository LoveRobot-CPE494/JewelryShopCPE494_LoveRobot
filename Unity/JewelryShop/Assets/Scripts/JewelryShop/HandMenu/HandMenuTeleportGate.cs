using JewelryShop.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace JewelryShop.HandMenus
{
    /// <summary>
    /// Game Mode: while the right Hand Menu is open the right stick picks slots, so it must not
    /// teleport (ADR-0026). The Storefront teleports through the right Controller's XRI
    /// <see cref="ControllerInputActionManager"/>; switching that component off drops its teleport
    /// callbacks, and switching it back on restores them. It is found by itself (the one on the
    /// "Right Controller" object), so nothing needs wiring. It acts only in Game Mode, and
    /// switches the component back on only if the menu switched it off.
    /// </summary>
    public sealed class HandMenuTeleportGate : MonoBehaviour
    {
        [Tooltip("Empty = the one on the 'Right Controller' object, found in the scene.")]
        [SerializeField] private ControllerInputActionManager _rightController;
        [SerializeField] private RightHandMenuBehaviour _menu;

        private readonly DisableLatch _latch = new DisableLatch();
        private bool _isSubscribed;

        private void Start()
        {
            if (_menu == null) _menu = GetComponent<RightHandMenuBehaviour>();
            if (_menu == null)
            {
                Debug.LogWarning("HandMenuTeleportGate: no RightHandMenuBehaviour; teleport is "
                    + "not suppressed.", this);
                enabled = false;
                return;
            }
            if (_menu.Mode != AppMode.Game)
            {
                enabled = false;
                return;
            }
            if (_rightController == null) _rightController = FindRightController();
            if (_rightController == null)
            {
                Debug.LogWarning("HandMenuTeleportGate: no Right Controller input manager "
                    + "found; teleport is not suppressed while the menu is open.", this);
                enabled = false;
                return;
            }
            Subscribe();
        }

        // Start runs after the first OnEnable, so a re-enable after that resubscribes here.
        private void OnEnable() => Subscribe();

        private void OnDisable()
        {
            Unsubscribe();
            Restore();
        }

        private void Subscribe()
        {
            if (_isSubscribed || _menu == null || _menu.Menu == null || _rightController == null)
                return;
            _menu.Menu.Opened += OnOpened;
            _menu.Menu.Closed += Restore;
            _isSubscribed = true;
            if (_menu.Menu.IsOpen) OnOpened();
        }

        private void Unsubscribe()
        {
            if (!_isSubscribed) return;
            _menu.Menu.Opened -= OnOpened;
            _menu.Menu.Closed -= Restore;
            _isSubscribed = false;
        }

        private void OnOpened()
        {
            if (_rightController != null && _latch.ShouldDisable(_rightController.enabled))
            {
                _rightController.enabled = false;
                CancelAim(_rightController.gameObject);
            }
        }

        /// <summary>Drops a teleport aim in progress without teleporting.</summary>
        public static void CancelAim(GameObject controller)
        {
            // The manager only loses its callbacks when disabled, so an aim it already started
            // would still teleport on release. Deactivating cancels the selection (no teleport).
            // The only XRRayInteractor on our rig is the teleport one (far grab is near-far).
            var isAiming = false;
            foreach (var ray in controller.GetComponentsInChildren<XRRayInteractor>())
            {
                ray.gameObject.SetActive(false);
                isAiming = true;
            }
            if (!isAiming) return;
            // The manager hid the near-far interactor when the aim started.
            foreach (var nearFar in controller.GetComponentsInChildren<NearFarInteractor>(true))
                nearFar.gameObject.SetActive(true);
        }

        private void Restore()
        {
            if (_latch.ShouldRestore() && _rightController != null)
                _rightController.enabled = true;
        }

        private static ControllerInputActionManager FindRightController()
        {
            foreach (var manager in FindObjectsByType<ControllerInputActionManager>(
                FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (manager.gameObject.name.IndexOf(
                    "Right", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return manager;
            return null;
        }
    }
}
