using System.Collections;
using JewelryShop.Core;
using UnityEngine;
#if JEWELRY_ARFOUNDATION
using UnityEngine.XR.ARFoundation;
#endif
using UnityEngine.XR.Management;

namespace JewelryShop.Teleop
{
    /// <summary>
    /// AR Mode passthrough (spec 019, #240). Lives in the Teleop scene only; the Storefront has
    /// none. The scene camera keeps its normal (plain) background; on Start this script makes it
    /// transparent and turns the AR Camera Manager on, then waits for the camera subsystem to run.
    /// Anything missing, or no running subsystem within the timeout, puts the plain background
    /// back. The reason is logged once.
    /// </summary>
    public sealed class PassthroughController : MonoBehaviour
    {
        [Tooltip("The XR Origin's camera, with its normal background. Unwired: plain background.")]
        [SerializeField] private Camera _xrCamera;

#if JEWELRY_ARFOUNDATION
        [Tooltip("The AR Camera Manager on the same camera. Keep it DISABLED in the scene; this "
            + "script turns it on only when passthrough is available.")]
        [SerializeField] private ARCameraManager _cameraManager;
#endif

        [Tooltip("The virtual floor: hidden while passthrough shows the real one, kept in the "
            + "plain fallback. Unwired: it stays visible and a warning says so.")]
        [SerializeField] private Renderer _virtualFloor;

        [Tooltip("Seconds to wait for the camera subsystem to run before falling back.")]
        [SerializeField] private float _startTimeoutSeconds = 3f;

        private IEnumerator Start()
        {
            var manager = XRGeneralSettings.Instance != null
                ? XRGeneralSettings.Instance.Manager : null;
            var isLoaderActive = manager != null && manager.activeLoader != null;

#if JEWELRY_ARFOUNDATION
            var hasManager = _cameraManager != null;
#else
            const bool hasManager = false;
#endif
            var decision = PassthroughDecision.Evaluate(
                _xrCamera != null, hasManager, isLoaderActive);
            if (!decision.IsPassthrough)
            {
                Log(decision);
                yield break;
            }

#if JEWELRY_ARFOUNDATION
            var plainFlags = _xrCamera.clearFlags;
            var plainColor = _xrCamera.backgroundColor;
            _xrCamera.clearFlags = CameraClearFlags.SolidColor;
            _xrCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cameraManager.enabled = true;

            var deadline = Time.realtimeSinceStartup + _startTimeoutSeconds;
            while (!IsSubsystemRunning() && !IsSessionUnsupported()
                && Time.realtimeSinceStartup < deadline)
                yield return null;

            decision = PassthroughDecision.Confirm(IsSubsystemRunning(), IsSessionUnsupported());
            if (!decision.IsPassthrough)
            {
                _cameraManager.enabled = false;
                _xrCamera.clearFlags = plainFlags;
                _xrCamera.backgroundColor = plainColor;
            }
            else if (_virtualFloor != null) _virtualFloor.enabled = false;
            else Debug.LogWarning("[Passthrough] virtual floor not wired; it stays visible.", this);
#endif
            Log(decision);
        }

#if JEWELRY_ARFOUNDATION
        private bool IsSubsystemRunning() =>
            _cameraManager.subsystem != null && _cameraManager.subsystem.running;

        private static bool IsSessionUnsupported() =>
            ARSession.state == ARSessionState.Unsupported;
#endif

        private static void Log(PassthroughDecision decision)
        {
            if (decision.IsPassthrough) Debug.Log("[Passthrough] " + decision.Reason);
            else Debug.LogWarning("[Passthrough] " + decision.Reason);
        }
    }
}
