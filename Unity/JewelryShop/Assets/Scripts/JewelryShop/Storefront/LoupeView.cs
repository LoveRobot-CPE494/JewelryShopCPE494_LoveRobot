using JewelryShop.Core;
using TMPro;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>The Loupe View (ADR-0029, ADR-0032): while the held Loupe is held up to the held
    /// Gem Model, an enlarged copy appears inside its lens above scene depth and world-space UI.
    /// Look only: the copy has no collider, Rigidbody, interactable or Order behaviour, and goes
    /// when the Loupe moves away.</summary>
    public class LoupeView : MonoBehaviour
    {
        [Tooltip("The Gem Details Behaviour, for the held Gem Model; unwired = no Loupe View.")]
        [SerializeField] private GemDetailsBehaviour _details;
        [Tooltip("The Loupe (its Pocket Item); unwired = no Loupe View.")]
        [SerializeField] private PocketItem _loupe;
        [Tooltip("Lens alignment, hysteresis and copy offset. The Loupe forward points out of "
            + "the front lens.")]
        [SerializeField]
        private LoupeOnGemSettings _loupeOnGem = LoupeOnGemSettings.Defaults;
        [Tooltip("Untick to turn the Loupe View off (e.g. the headset drops frames).")]
        [SerializeField] private bool _isOn = true;
        [Tooltip("Base fraction of the lens diameter used by the enlarged copy.")]
        [Range(0.1f, 0.9f)]
        [SerializeField] private float _imageSizeFraction = 0.6f;
        [Tooltip("Overlay material using the LoupeOverlay shader, so UI and the original Gem "
            + "cannot cover the lens image.")]
        [SerializeField] private Material _overlayMaterial;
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
        [Tooltip("Callout parts, one asset per Cut (Round, Emerald); a Cut with no asset or only "
            + "empty entries shows no part callouts (Inclusion callouts still show).")]
        [SerializeField] private CutCallouts[] _cutCallouts = { };
        [Tooltip("Most callouts shown at once: Cut parts first, then Inclusion kinds.")]
        [Range(0, 12)]
        [SerializeField] private int _maxCallouts = 6;
        [Tooltip("Callout label font size (TextMeshPro world text: 0.2 is about 2 cm tall).")]
        [Min(0.01f)]
        [SerializeField] private float _calloutLabelSize = 0.2f;

        private GameObject _copy;
        private Transform _source;
        private Transform _heldIgnoringLoupe;
        private readonly System.Collections.Generic.List<Material> _runtimeMaterials =
            new System.Collections.Generic.List<Material>();
        private bool _hasWarnedMaterial;
        private bool _hasWarnedLegend;
        private bool _hasWarnedDetails;
        private bool _hasWarnedHead;
        private bool _hasWarnedOverlay;
        private bool _hasWarnedCallouts;
        private bool _wasShown;
        private Transform _gemCopy;
        private readonly System.Collections.Generic.List<CalloutView> _callouts =
            new System.Collections.Generic.List<CalloutView>();
        private float _calloutRowSpacing;
        private Vector3 _copyPosition;

        private sealed class CalloutView
        {
            public Transform Label;
            public LineRenderer Line;
            public Vector3 GemLocalPoint;
            public bool OnRight;
        }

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
            var geometry = loupe.GetComponent<LoupeGeometry>();
            var lens = geometry != null ? geometry.LensCenter : null;
            if (lens == null)
            {
                WarnLens();
                _wasShown = false;
                Close();
                return;
            }
            if (_overlayMaterial == null && !_hasWarnedOverlay)
            {
                _hasWarnedOverlay = true;
                Debug.LogWarning("LoupeView: overlay material is unwired; no Loupe View.", this);
            }
            if (_overlayMaterial == null) { _wasShown = false; Close(); return; }

            var result = LoupeOnGem.Next(ToCore(lens.position), ToCore(loupe.forward),
                geometry.LensDiameterM * 0.5f, ToCore(held.position), _loupe.IsHeld, true,
                _wasShown, _loupeOnGem);
            _wasShown = result.IsShown;
            if (!_wasShown) { Close(); return; }
            _copyPosition = new Vector3(
                result.CopyPosition.X, result.CopyPosition.Y, result.CopyPosition.Z);
            var backdrop = FindChild(loupe, "Backdrop");
            if (backdrop != null) backdrop.gameObject.SetActive(true);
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

        private void WarnLens()
        {
            if (_hasWarnedDetails) return;
            _hasWarnedDetails = true;
            Debug.LogWarning("LoupeView: LoupeGeometry or its lens references are missing.", this);
        }

        private static Transform FindChild(Transform root, string childName)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == childName) return child;
            return null;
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
            var geometry = _loupe.GetComponent<LoupeGeometry>();
            float largest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            float targetSize = geometry.LensDiameterM * _imageSizeFraction;
            float scale = largest > 0f ? targetSize / largest : 1f;
            var gem = new GameObject("Gem").transform;
            gem.SetParent(_copy.transform, false);
            _gemCopy = gem;
            gem.localScale = Vector3.one * scale;
            gem.localPosition = -bounds.center * scale; // bounds center sits on the copy's root
            gem.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var copyRenderer = gem.gameObject.AddComponent<MeshRenderer>();
            var overlays = OverlayMaterials(renderer.sharedMaterials);
            copyRenderer.sharedMaterials = overlays;

            var entry = held.GetComponentInParent<GemModel>()?.Entry;
            var size = bounds.size;
            var gemSize = new InclusionVec3(size.x, size.y, size.z);
            var placed = entry != null
                ? InclusionLayout.Place(entry.Inclusions, entry.InclusionSeed, gemSize) : null;
            if (entry != null)
                AddInclusions(gem, bounds, placed,
                    overlays.Length > 0 ? overlays[0].GetColor("_BaseColor") : Color.white);
            AddCallouts(entry, bounds, placed, gemSize);
            ShowLegend(entry);
        }

        private void AddInclusions(
            Transform gem, Bounds bounds,
            System.Collections.Generic.IReadOnlyList<PlacedInclusion> placed, Color gemColor)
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

            if (placed.Count == 0) return;

            var runtimeMaterial = new Material(_overlayMaterial);
            var markColor = gemColor.grayscale > 0.5f ? Color.black : Color.white;
            runtimeMaterial.SetColor("_BaseColor", Color.Lerp(gemColor, markColor, _inclusionContrast));
            runtimeMaterial.renderQueue = _overlayMaterial.renderQueue + 1;
            _runtimeMaterials.Add(runtimeMaterial);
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
                go.AddComponent<MeshRenderer>().sharedMaterial = runtimeMaterial;
            }
        }

        // Labels and lines hang off the copy so Close destroys them with it.
        private void AddCallouts(GemCatalogEntry entry, Bounds bounds,
            System.Collections.Generic.IReadOnlyList<PlacedInclusion> placed, InclusionVec3 gemSize)
        {
            CutCallouts cutAsset = null;
            if (entry != null && _cutCallouts != null)
                foreach (var asset in _cutCallouts)
                    if (asset != null && asset.Cut == entry.Key.Cut) { cutAsset = asset; break; }
            if (entry != null && cutAsset == null && !_hasWarnedCallouts)
            {
                _hasWarnedCallouts = true;
                Debug.LogWarning("LoupeView: no Cut Callouts asset for the held Gem's Cut; "
                    + "only Inclusion callouts.", this);
            }
            var callouts = LoupeCallouts.Build(
                cutAsset != null ? cutAsset.Parts : null, placed, gemSize, _maxCallouts);
            if (callouts.Count == 0) return;

            var lineMaterial = new Material(_overlayMaterial);
            lineMaterial.SetColor("_BaseColor", Color.white);
            lineMaterial.renderQueue = _overlayMaterial.renderQueue + 2;
            _runtimeMaterials.Add(lineMaterial);
            var rowGap = _calloutLabelSize * 0.04f;
            _calloutRowSpacing = _calloutLabelSize * 0.18f;
            foreach (var callout in callouts)
            {
                var go = new GameObject("Callout");
                go.transform.SetParent(_copy.transform, false);
                var text = go.AddComponent<TextMeshPro>();
                text.fontSize = _calloutLabelSize;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                SetCalloutLabel(text, callout);
                var onRight = _callouts.Count % 2 == 0;
                text.alignment = onRight
                    ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight;
                text.rectTransform.pivot = new Vector2(onRight ? 0f : 1f, 0.5f);
                var preferredSize = text.GetPreferredValues();
                text.rectTransform.sizeDelta = preferredSize;
                _calloutRowSpacing = Mathf.Max(_calloutRowSpacing, preferredSize.y + rowGap);
                var line = go.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 2;
                line.widthMultiplier = 0.0008f;
                line.sharedMaterial = lineMaterial;
                _callouts.Add(new CalloutView
                {
                    Label = go.transform,
                    Line = line,
                    OnRight = onRight,
                    GemLocalPoint = bounds.center + new Vector3(
                        callout.Point.X, callout.Point.Y, callout.Point.Z),
                });
            }
        }

        // Keep labels in place while the Gem rotates under the leader lines.
        private void FollowCallouts(Transform head, float lensRadius)
        {
            var center = _copy.transform.position;
            var view = (center - head.position).normalized;
            var horizontalView = Vector3.ProjectOnPlane(view, Vector3.up);
            var labelRotation = horizontalView.sqrMagnitude > 1e-8f
                ? Quaternion.LookRotation(horizontalView) : Quaternion.Euler(0f, head.eulerAngles.y, 0f);
            var right = labelRotation * Vector3.right;
            var labelCenter = center - labelRotation * Vector3.forward * 0.01f;
            var columnOffset = lensRadius + 0.01f;
            var topRowOffset = (CalloutRowCount - 1) * 0.5f * _calloutRowSpacing;
            var labelScale = Vector3.one / _copy.transform.localScale.x;
            for (var i = 0; i < _callouts.Count; i++)
            {
                var callout = _callouts[i];
                var anchor = _gemCopy.TransformPoint(callout.GemLocalPoint);
                var rowOffset = topRowOffset - (i / 2) * _calloutRowSpacing;
                var labelPosition = labelCenter
                    + right * (callout.OnRight ? columnOffset : -columnOffset)
                    + Vector3.up * rowOffset;
                callout.Label.localScale = labelScale;
                callout.Label.position = labelPosition;
                callout.Label.rotation = Quaternion.LookRotation(
                    labelPosition - head.position, Vector3.up);
                callout.Line.SetPosition(0, anchor);
                callout.Line.SetPosition(1, labelPosition);
            }
        }

        private Material[] OverlayMaterials(Material[] sourceMaterials)
        {
            var overlays = new Material[sourceMaterials.Length];
            for (var i = 0; i < sourceMaterials.Length; i++)
            {
                var source = sourceMaterials[i];
                var overlay = new Material(_overlayMaterial);
                var color = Color.white;
                if (source != null && source.HasProperty("_BaseColor"))
                    color = source.GetColor("_BaseColor");
                else if (source != null && source.HasProperty("_Color"))
                    color = source.GetColor("_Color");
                color.a = 1f;
                overlay.SetColor("_BaseColor", color);
                overlay.SetFloat("_FacetShading", 1f);
                if (source != null)
                {
                    var texture = source.HasProperty("_BaseMap")
                        ? source.GetTexture("_BaseMap") : source.mainTexture;
                    if (texture != null)
                    {
                        overlay.SetTexture("_BaseMap", texture);
                        overlay.SetTextureScale("_BaseMap", source.mainTextureScale);
                        overlay.SetTextureOffset("_BaseMap", source.mainTextureOffset);
                    }
                }
                overlay.renderQueue = _overlayMaterial.renderQueue;
                overlays[i] = overlay;
                _runtimeMaterials.Add(overlay);
            }
            return overlays;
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

        private static void SetCalloutLabel(TMP_Text text, LoupeCallout callout)
        {
            var headingEnd = callout.Text.IndexOf('\n');
            var heading = callout.Text.Substring(0, headingEnd);
            var description = callout.Text.Substring(headingEnd);
            var headingColor = callout.IsCut ? "#9FE6FF" : "#FFD78A";
            // TMP appends highlight geometry after the glyphs. Draw it first as a background.
            text.geometrySortingOrder = VertexSortingOrder.Reverse;
            text.text = "<mark color=#161C24E6 padding=8,8,3,3>"
                + $"<color={headingColor}><b><u>{heading}</u></b></color>{description}</mark>";
        }

        private void Follow(Transform held, Transform head)
        {
            var visual = held.Find("Visual");
            _copy.transform.rotation = (visual != null ? visual : held).rotation;
            var geometry = _loupe.GetComponent<LoupeGeometry>();
            var lensPosition = geometry.LensCenter.position;
            var eyeToLens = lensPosition - head.position;
            var towardEye = -eyeToLens.normalized;
            // Center the copy in the opening even when the customer tilts the lens.
            var copyOffset = Vector3.Distance(lensPosition, _copyPosition);
            _copy.transform.position = lensPosition + towardEye * copyOffset;
            var gemDepth = Vector3.Dot(held.position - lensPosition, _loupe.transform.forward);
            var zoom = Mathf.Lerp(1.15f, 0.55f,
                Mathf.InverseLerp(0.04f, _loupeOnGem.ShowMaxBehindM, gemDepth));
            _copy.transform.localScale = Vector3.one * Mathf.Min(zoom, 0.75f / _imageSizeFraction);
            var lensRadius = geometry.LensDiameterM * 0.5f;
            FollowCallouts(head, lensRadius);
            if (_legend == null) return;
            var legendTransform = _legend.transform;
            var viewUp = Vector3.ProjectOnPlane(head.up, eyeToLens).normalized;
            var calloutHalfHeight = CalloutRowCount * _calloutRowSpacing * 0.5f;
            var legendOffset = Mathf.Max(lensRadius, calloutHalfHeight) + 0.02f;
            var legendDepth = Mathf.Min(0.10f, eyeToLens.magnitude * 0.5f);
            legendTransform.position = lensPosition + towardEye * legendDepth + viewUp * legendOffset;
            var toLegend = legendTransform.position - head.position;
            if (toLegend != Vector3.zero)
                legendTransform.rotation = Quaternion.LookRotation(toLegend, head.up);
        }

        private int CalloutRowCount => (_callouts.Count + 1) / 2;

        private void Close()
        {
            _source = null;
            _gemCopy = null;
            _callouts.Clear();
            if (_copy != null) Destroy(_copy);
            _copy = null;
            foreach (var material in _runtimeMaterials)
                if (material != null) Destroy(material);
            _runtimeMaterials.Clear();
            if (_loupe != null)
            {
                var backdrop = FindChild(_loupe.transform, "Backdrop");
                if (backdrop != null) backdrop.gameObject.SetActive(false);
            }
            if (_legend != null) _legend.gameObject.SetActive(false);
        }
    }
}
