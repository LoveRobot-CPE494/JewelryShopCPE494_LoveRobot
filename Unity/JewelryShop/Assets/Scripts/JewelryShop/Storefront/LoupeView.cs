using JewelryShop.Core;
using TMPro;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>The Loupe View (ADR-0029, ADR-0032): while the held Loupe is held up to the held
    /// Gem Model, an enlarged copy floats just behind the Loupe, turns with the Gem Model and
    /// shows its Inclusions. Look only: the copy has no collider, Rigidbody, interactable or
    /// Order behaviour, and goes when the Loupe moves away.</summary>
    public class LoupeView : MonoBehaviour
    {
        [Tooltip("The Gem Details Behaviour, for the held Gem Model; unwired = no Loupe View.")]
        [SerializeField] private GemDetailsBehaviour _details;
        [Tooltip("The Loupe (its Pocket Item); unwired = no Loupe View.")]
        [SerializeField] private PocketItem _loupe;
        [Tooltip("Show/hide distances, copy distance and the optional facing check. The "
            + "Loupe prefab's forward (blue axis) must point out of the Loupe's front.")]
        [SerializeField]
        private LoupeOnGemSettings _loupeOnGem = LoupeOnGemSettings.Defaults;
        [Tooltip("Untick to turn the Loupe View off (e.g. the headset drops frames).")]
        [SerializeField] private bool _isOn = true;
        [Tooltip("Metres: the copy's largest horizontal size.")]
        [SerializeField] private float _widthM = 0.20f;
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
        private Transform _heldIgnoringLoupe;
        private Material _runtimeMaterial;
        private bool _hasWarnedMaterial;
        private bool _hasWarnedLegend;
        private bool _hasWarnedDetails;
        private bool _hasWarnedHead;
        private bool _wasShown;
        private Vector3 _copyPosition;

        /// <summary>The copy's root while shown; null when closed.</summary>
        public Transform Copy => _copy != null ? _copy.transform : null;

        private void OnEnable()
        {
            if ((_details == null || _loupe == null) && !_hasWarnedDetails)
            {
                _hasWarnedDetails = true;
                Debug.LogWarning(
                    "LoupeView: Gem Details or Loupe is unwired; no Loupe View.", this);
            }
        }

        private void OnDisable() => Close();

        private void LateUpdate()
        {
            var held = _isOn && _details != null && _loupe != null ? _details.HeldGem : null;
            var head = _head != null ? _head : (Camera.main != null ? Camera.main.transform : null);
            if (held != null && head == null && !_hasWarnedHead)
            {
                _hasWarnedHead = true;
                Debug.LogWarning("LoupeView: no head (wire it or tag a Main Camera).", this);
            }
            if (held == null || head == null) { _wasShown = false; Close(); return; }

            if (held != _heldIgnoringLoupe) IgnoreCollisions(held);
            var loupe = _loupe.transform;
            var result = LoupeOnGem.Next(ToCore(loupe.position), ToCore(loupe.forward),
                ToCore(held.position), ToCore(head.position), _loupe.IsHeld, true, _wasShown,
                _loupeOnGem);
            _wasShown = result.IsShown;
            if (!_wasShown) { Close(); return; }
            _copyPosition = new Vector3(
                result.CopyPosition.X, result.CopyPosition.Y, result.CopyPosition.Z);
            if (held != _source) Open(held);
            if (_copy == null) return;
            Follow(held, head);
        }

        // The held Gem Model is physics-driven (#375): a Loupe held up to it must not shove it.
        // Persists for the colliders' lifetime; Loupe and Gem Model never need to touch.
        private void IgnoreCollisions(Transform held)
        {
            _heldIgnoringLoupe = held;
            foreach (var gemCollider in held.GetComponentsInChildren<Collider>())
                foreach (var loupeCollider in _loupe.GetComponentsInChildren<Collider>())
                    Physics.IgnoreCollision(gemCollider, loupeCollider);
        }

        private static InclusionVec3 ToCore(Vector3 v) => new InclusionVec3(v.x, v.y, v.z);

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

        private void Follow(Transform held, Transform head)
        {
            var visual = held.Find("Visual");
            _copy.transform.rotation = (visual != null ? visual : held).rotation;
            _copy.transform.position = _copyPosition;
            if (_legend == null) return;
            var legendTransform = _legend.transform;
            legendTransform.position =
                _copy.transform.position + Vector3.down * (_widthM * 0.5f + 0.03f);
            var toLegend = legendTransform.position - head.position;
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
