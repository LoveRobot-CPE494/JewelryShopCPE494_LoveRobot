using JewelryShop.Core;
using TMPro;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>The Loupe View (ADR-0029): while the Gem Details Panel is open, an enlarged copy
    /// of the held Gem Model floats beside the panel, turns with the Gem Model and shows its
    /// Inclusions. Look only: the copy has no collider, Rigidbody, interactable or Order
    /// behaviour, and goes with the panel.</summary>
    [DefaultExecutionOrder(1)] // after GemDetailsBehaviour has placed the panel
    public class LoupeView : MonoBehaviour
    {
        [Tooltip("The Gem Details Panel; unwired = no Loupe View (the panel is unaffected).")]
        [SerializeField] private GemDetailsBehaviour _details;
        [Tooltip("Untick to turn the Loupe View off (e.g. the headset drops frames).")]
        [SerializeField] private bool _isOn = true;
        [Tooltip("Metres: the copy's largest horizontal size.")]
        [SerializeField] private float _widthM = 0.20f;
        [Tooltip("Metres to the Customer's left of the panel's center; the panel is 0.24 wide.")]
        [SerializeField] private float _sideOffsetM = 0.27f;
        [Tooltip("0-1: how far Inclusions stand out from the Gem color (dark on a light Gem, "
            + "light on a dark one).")]
        [Range(0f, 1f)]
        [SerializeField] private float _inclusionContrast = 0.7f;
        [Tooltip("Opaque, unlit material for Inclusions (a serialized asset, because "
            + "Shader.Find can be stripped on Quest). Unwired = no Inclusions.")]
        [SerializeField] private Material _inclusionMaterial;
        [Tooltip("Optional: the legend line under the copy.")]
        [SerializeField] private TMP_Text _legend;
        [Tooltip("Customer head; empty = Camera.main.")]
        [SerializeField] private Transform _head;

        private GameObject _copy;
        private Transform _source;
        private Material _runtimeMaterial;
        private bool _hasWarnedMaterial;
        private bool _hasWarnedLegend;
        private bool _hasWarnedDetails;

        /// <summary>The copy's root while shown; null when closed.</summary>
        public Transform Copy => _copy != null ? _copy.transform : null;

        private void OnEnable()
        {
            if (_details == null && !_hasWarnedDetails)
            {
                _hasWarnedDetails = true;
                Debug.LogWarning("LoupeView: Gem Details Panel is unwired; no Loupe View.", this);
            }
        }

        private void OnDisable() => Close();

        private void LateUpdate()
        {
            var isOpen = _isOn && _details != null && _details.Panel != null
                && _details.Flow.IsOpen;
            var held = isOpen ? _details.HeldGem : null;
            if (held == null) { Close(); return; }
            if (held != _source) Open(held);
            if (_copy == null) return;
            Follow(held);
        }

        private void Open(Transform held)
        {
            Close();
            _source = held; // set before any early return so a bad Gem warns once
            var filter = held.Find("Visual") != null
                ? held.Find("Visual").GetComponent<MeshFilter>()
                : held.GetComponentInChildren<MeshFilter>();
            var renderer = filter != null ? filter.GetComponent<MeshRenderer>() : null;
            if (filter == null || filter.sharedMesh == null || renderer == null)
            {
                Debug.LogWarning("LoupeView: held Gem Model has no Visual mesh.", held);
                return;
            }

            _copy = new GameObject("LoupeCopy");
            var bounds = filter.sharedMesh.bounds;
            float horizontal = Mathf.Max(bounds.size.x, bounds.size.z);
            float scale = horizontal > 0f ? _widthM / horizontal : 1f;
            var gem = new GameObject("Gem").transform;
            gem.SetParent(_copy.transform, false);
            gem.localScale = Vector3.one * scale;
            gem.localPosition = -bounds.center * scale; // bounds center sits on the copy's root
            gem.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var copyRenderer = gem.gameObject.AddComponent<MeshRenderer>();
            copyRenderer.sharedMaterials = renderer.sharedMaterials;

            var entry = held.GetComponentInParent<GemModel>()?.Entry;
            if (entry != null) AddInclusions(gem, bounds, entry, renderer.sharedMaterial);
            ShowLegend(entry);
        }

        private void AddInclusions(
            Transform gem, Bounds bounds, GemCatalogEntry entry, Material gemMaterial)
        {
            if (_inclusionMaterial == null)
            {
                if (!_hasWarnedMaterial)
                {
                    _hasWarnedMaterial = true;
                    Debug.LogWarning(
                        "LoupeView: Inclusion material is unwired; no Inclusions.", this);
                }
                return;
            }

            var size = bounds.size;
            var placed = InclusionLayout.Place(
                entry.Inclusions, entry.InclusionSeed, new InclusionVec3(size.x, size.y, size.z));
            if (placed.Count == 0) return;

            _runtimeMaterial = new Material(_inclusionMaterial)
            {
                color = InclusionColor(gemMaterial),
            };
            // shortcut: a box for every kind; upgrade if the review wants round pinpoints
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            foreach (var item in placed)
            {
                var go = new GameObject("Inclusion " + item.Kind);
                var t = go.transform;
                t.SetParent(gem, false);
                t.localPosition = bounds.center
                    + new Vector3(item.Position.X, item.Position.Y, item.Position.Z);
                t.localRotation = new Quaternion(
                    item.Rotation.X, item.Rotation.Y, item.Rotation.Z, item.Rotation.W);
                t.localScale = new Vector3(item.Size.X, item.Size.Y, item.Size.Z);
                go.AddComponent<MeshFilter>().sharedMesh = cube;
                go.AddComponent<MeshRenderer>().sharedMaterial = _runtimeMaterial;
            }
        }

        private Color InclusionColor(Material gemMaterial)
        {
            var gemColor = gemMaterial != null && gemMaterial.HasProperty("_BaseColor")
                ? gemMaterial.color : Color.white;
            var target = gemColor.grayscale > 0.5f ? Color.black : Color.white;
            var color = Color.Lerp(gemColor, target, _inclusionContrast);
            color.a = 1f;
            return color;
        }

        private void ShowLegend(GemCatalogEntry entry)
        {
            if (_legend == null)
            {
                if (!_hasWarnedLegend)
                {
                    _hasWarnedLegend = true;
                    Debug.LogWarning("LoupeView: legend text is unwired; no legend line.", this);
                }
                return;
            }
            _legend.text = InclusionLegend.Line(entry?.Inclusions);
            _legend.gameObject.SetActive(true);
        }

        private void Follow(Transform held)
        {
            var visual = held.Find("Visual");
            _copy.transform.rotation = (visual != null ? visual : held).rotation;
            var head = _head != null ? _head : (Camera.main != null ? Camera.main.transform : null);
            var left = head != null
                ? -Vector3.ProjectOnPlane(head.right, Vector3.up).normalized
                : Vector3.left;
            _copy.transform.position = _details.Panel.position + left * _sideOffsetM;
            if (_legend == null) return;
            var legendTransform = _legend.transform;
            legendTransform.position =
                _copy.transform.position + Vector3.down * (_widthM * 0.5f + 0.03f);
            var toLegend = head != null ? legendTransform.position - head.position : Vector3.zero;
            if (toLegend != Vector3.zero)
                legendTransform.rotation = Quaternion.LookRotation(toLegend);
        }

        private void Close()
        {
            _source = null;
            if (_copy != null) Destroy(_copy);
            _copy = null;
            if (_runtimeMaterial != null) Destroy(_runtimeMaterial);
            _runtimeMaterial = null;
            if (_legend != null) _legend.gameObject.SetActive(false);
        }
    }
}
