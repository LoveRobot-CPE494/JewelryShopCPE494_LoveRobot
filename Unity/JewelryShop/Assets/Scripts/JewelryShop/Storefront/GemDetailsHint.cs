using JewelryShop.ShortcutConfig;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

namespace JewelryShop.Storefront
{
    /// <summary>"Press A for details" above the held Gem Model (#100, ADR-0013). Shown on each
    /// grab until the Customer has opened the Gem Details Panel once (the rule lives in
    /// <see cref="JewelryShop.Core.GemDetailsFlow.ShowsHint"/>), fades after a few seconds,
    /// hides at once on release or open. Sits above the Gem, off the panel's left side.</summary>
    public class GemDetailsHint : MonoBehaviour
    {
        [SerializeField] private GemDetailsBehaviour _details;
        [Tooltip("World-space TextMeshPro label (NotoSansThai SDF); its text is set "
            + "from the Gem Details binding, and its GameObject is toggled.")]
        [SerializeField] private TMP_Text _label;
        [SerializeField] private float _hintSeconds = 3f;
        [SerializeField] private float _fadeSeconds = 0.5f;
        [Tooltip("Metres above the Gem.")]
        [SerializeField] private float _heightM = 0.15f;
        [Tooltip("Customer head; empty = Camera.main.")]
        [SerializeField] private Transform _head;

        private bool _wanted;
        private float _elapsed;

        private XRInteractionSimulator _simulator;

        /// <summary>"Press A for details": the key name comes from the binding of the active scheme.</summary>
        public static string HintText(InputAction gemDetails, bool isSimulator) =>
            $"Press {gemDetails.EnglishKeyName(isSimulator ? "Keyboard&Mouse" : "XR")} for details";

        private bool IsWired => _details != null && _label != null;

        private void OnEnable()
        {
            if (!IsWired)
            {
                Debug.LogWarning("GemDetailsHint: details behaviour or label is unwired; no hint.", this);
                return;
            }
            _label.gameObject.SetActive(false);
            _simulator = FindAnyObjectByType<XRInteractionSimulator>();
        }

        private void OnDisable()
        {
            if (!IsWired) return;
            _wanted = false;
            _label.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!IsWired) return;
            var gem = _details.HeldGem;
            bool wanted = _details.Flow.ShowsHint && gem != null;
            if (wanted && !_wanted) _elapsed = 0f; // each grab restarts the timer
            _wanted = wanted;
            _elapsed += Time.deltaTime;

            float alpha = 1f - Mathf.Clamp01((_elapsed - _hintSeconds) / Mathf.Max(_fadeSeconds, 0.0001f));
            bool visible = wanted && alpha > 0f;
            if (_label.gameObject.activeSelf != visible)
            {
                if (visible)
                    _label.text = HintText(_details.DetailsAction,
                        GemModelKeyRotator.IsSimulatorActive(Application.isEditor, _simulator));
                _label.gameObject.SetActive(visible);
            }
            if (!visible) return;

            _label.alpha = alpha;
            var t = _label.transform;
            t.position = gem.position + Vector3.up * _heightM;
            var head = _head != null ? _head : (Camera.main != null ? Camera.main.transform : null);
            var away = head != null ? t.position - head.position : Vector3.zero;
            if (away != Vector3.zero) t.rotation = Quaternion.LookRotation(away);
        }
    }
}
