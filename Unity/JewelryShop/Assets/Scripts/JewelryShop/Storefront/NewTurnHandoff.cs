using System;
using System.Collections;
using System.Collections.Generic;
using JewelryShop.ShortcutConfig;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace JewelryShop.Storefront
{
    /// <summary>Staff hold left Y for 2 s to hand the headset to the next Customer (#386). The view
    /// fades to near-black and input is blocked; once the head is still and level, the eye height
    /// becomes 1.6 m (Device mode, ADR-0015), the Customer is warped to the start point and the
    /// view fades back. Storefront only; works without the network. Nothing recalibrates outside
    /// this flow. A tracking-origin change mid-flow restarts the countdown.</summary>
    public class NewTurnHandoff : MonoBehaviour
    {
        private const string PromptText =
            "Sit or stand the way you'll shop, look straight ahead, hold still";

        [Tooltip("Does the warp to the CustomerSpawnPoint once the height is set.")]
        [SerializeField] private WarpToStartBehaviour _warp;
        [Tooltip("The rig: its Camera and Camera Floor Offset are read and written.")]
        [SerializeField] private XROrigin _origin;
        [Tooltip("Fade overlay on the camera; alpha 0 = clear. Blocks UI raycasts while shown.")]
        [SerializeField] private CanvasGroup _fade;
        [SerializeField] private TMP_Text _prompt;
        [SerializeField] private TMP_Text _countdown;
        [Tooltip("Switched off while the flow runs, then back on: move, teleport and interactor "
            + "components. The warp component is blocked automatically.")]
        [SerializeField] private Behaviour[] _blockedWhileActive;

        [SerializeField] private HandoffSettings _settings = new HandoffSettings();
        [SerializeField] private float _fadeSeconds = 0.4f;
        [SerializeField, Range(0f, 1f)] private float _nearBlackAlpha = 0.97f;

        private readonly List<Behaviour> _disabledByFlow = new List<Behaviour>();
        private readonly List<XRInputSubsystem> _inputSubsystems = new List<XRInputSubsystem>();
        private Shortcuts _shortcuts;
        private Coroutine _routine;
        private bool _isSubscribed;
        private bool _isOriginChanged;

        /// <summary>True from the left Y hold until the view is clear and input is back.</summary>
        public bool IsRunning => _routine != null;

        /// <summary>Says whether the head is tracked and worn; false resets the stillness window.
        /// Tests replace it, so a real headset on the desk cannot change their result.</summary>
        public Func<bool> HeadTrackedCheck { get; set; } = IsHeadTrackedOnXr;

        /// <summary>The action this listens to (tests read whether it is on).</summary>
        public InputAction NewTurnAction => _shortcuts?.Storefront.NewTurn;

        private bool IsWired => _warp != null && _origin != null && _origin.Camera != null
            && _origin.CameraFloorOffsetObject != null && _fade != null
            && _prompt != null && _countdown != null;

        private void Awake() => _shortcuts = new Shortcuts();

        private void OnDestroy() => _shortcuts?.Dispose();

        private void OnEnable()
        {
            if (!IsWired)
            {
                Debug.LogWarning("NewTurnHandoff: warp, XR Origin (camera, floor offset) or the "
                    + "fade/prompt/countdown view is unwired; holding left Y does nothing.", this);
                return;
            }
            if (_blockedWhileActive == null || _blockedWhileActive.Length == 0)
                Debug.LogWarning("NewTurnHandoff: no input components to block; the Customer "
                    + "can still move during the handoff.", this);
            _shortcuts.Storefront.NewTurn.performed += OnNewTurn;
            _shortcuts.Storefront.NewTurn.Enable();
            _isSubscribed = true;
            SetFade(0f);
        }

        private void OnDisable()
        {
            if (!_isSubscribed) return;
            _shortcuts.Storefront.NewTurn.performed -= OnNewTurn;
            _shortcuts.Storefront.NewTurn.Disable();
            _isSubscribed = false;
            if (_routine != null) StopCoroutine(_routine);
            _routine = null;
            Unsubscribe();
            RestoreInput();
            _prompt.gameObject.SetActive(false);
            _countdown.gameObject.SetActive(false);
            SetFade(0f);
        }

        private void OnNewTurn(InputAction.CallbackContext context)
        {
            if (_routine == null) _routine = StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            _isOriginChanged = false;
            BlockInput();
            Subscribe();
            _prompt.gameObject.SetActive(true);
            _countdown.gameObject.SetActive(true);
            yield return Fade(_nearBlackAlpha);

            var measurement = new HandoffMeasurement(_settings);
            measurement.Restart(Time.unscaledTime);
            var camera = _origin.Camera.transform;
            while (true)
            {
                var nowSeconds = Time.unscaledTime;
                if (_isOriginChanged)
                {
                    _isOriginChanged = false;
                    measurement.Restart(nowSeconds);
                }
                var phase = measurement.Tick(nowSeconds, camera.localPosition, camera.localRotation,
                    HeadTrackedCheck());
                if (phase == HandoffMeasurement.Phase.Done) break;
                ShowStatus(measurement, nowSeconds, phase);
                yield return null;
            }

            ApplyFloorOffset(_origin, measurement.FloorOffsetYMeters);
            Unsubscribe();
            EnableTeleportProviders(); // the request needs an enabled provider
            if (!_warp.Warp())
                Debug.LogWarning("NewTurnHandoff: the warp was refused; the Customer stays "
                    + "where they are.", this);
            yield return null; // let the queued teleport run before the view returns
            _prompt.gameObject.SetActive(false);
            _countdown.gameObject.SetActive(false);
            yield return Fade(0f);
            RestoreInput(); // only once the view is clear again
            _routine = null;
        }

        private void ShowStatus(HandoffMeasurement measurement, float nowSeconds,
            HandoffMeasurement.Phase phase)
        {
            _prompt.text = measurement.CurrentHint switch
            {
                HandoffMeasurement.Hint.HoldStill => "Hold still",
                HandoffMeasurement.Hint.LookAhead => "Look straight ahead",
                _ => PromptText,
            };
            _countdown.text = phase == HandoffMeasurement.Phase.Countdown
                ? Mathf.CeilToInt(measurement.CountdownRemainingSeconds(nowSeconds)).ToString()
                : string.Empty;
        }

        /// <summary>Replaces (never adds to) the camera floor offset, so a second run in the same
        /// pose gives the same eye height. Device mode: the camera's local Y is the head
        /// Y.</summary>
        public static void ApplyFloorOffset(XROrigin rig, float offsetYMeters)
        {
            rig.CameraYOffset = offsetYMeters;
            var floor = rig.CameraFloorOffsetObject.transform;
            var local = floor.localPosition;
            local.y = offsetYMeters;
            floor.localPosition = local;
        }

        private IEnumerator Fade(float target)
        {
            var from = _fade.alpha;
            for (var t = 0f; t < _fadeSeconds; t += Time.unscaledDeltaTime)
            {
                SetFade(Mathf.Lerp(from, target, t / _fadeSeconds));
                yield return null;
            }
            SetFade(target);
        }

        private void SetFade(float alpha)
        {
            _fade.alpha = alpha;
            _fade.blocksRaycasts = alpha > 0f;
        }

        private void BlockInput()
        {
            _disabledByFlow.Clear();
            if (_blockedWhileActive != null)
                foreach (var behaviour in _blockedWhileActive)
                    Block(behaviour);
            Block(_warp);
        }

        private void Block(Behaviour behaviour)
        {
            if (behaviour == null || !behaviour.enabled) return;
            behaviour.enabled = false;
            _disabledByFlow.Add(behaviour);
        }

        private void EnableTeleportProviders()
        {
            for (var i = _disabledByFlow.Count - 1; i >= 0; i--)
            {
                if (!(_disabledByFlow[i] is TeleportationProvider)) continue;
                _disabledByFlow[i].enabled = true;
                _disabledByFlow.RemoveAt(i);
            }
        }

        private void RestoreInput()
        {
            foreach (var behaviour in _disabledByFlow)
                if (behaviour != null) behaviour.enabled = true;
            _disabledByFlow.Clear();
        }

        // A Quest Reset View can fire this twice; each one just restarts the countdown.
        private void Subscribe()
        {
            SubsystemManager.GetSubsystems(_inputSubsystems);
            foreach (var subsystem in _inputSubsystems)
                subsystem.trackingOriginUpdated += OnTrackingOriginUpdated;
        }

        private void Unsubscribe()
        {
            foreach (var subsystem in _inputSubsystems)
                subsystem.trackingOriginUpdated -= OnTrackingOriginUpdated;
            _inputSubsystems.Clear();
        }

        /// <summary>A tracking-origin change (Quest Reset View) restarts the countdown.</summary>
        public void OnTrackingOriginUpdated(XRInputSubsystem subsystem) =>
            _isOriginChanged = true;

        private static bool IsHeadTrackedOnXr()
        {
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!head.isValid) return true; // the Simulator has no XR device; nothing to check
            const InputTrackingState required =
                InputTrackingState.Position | InputTrackingState.Rotation;
            if (head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out var isTracked)
                && !isTracked) return false;
            if (head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trackingState,
                    out var state) && (state & required) != required) return false;
            return !(head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.userPresence,
                out var isWorn) && !isWorn);
        }
    }
}
