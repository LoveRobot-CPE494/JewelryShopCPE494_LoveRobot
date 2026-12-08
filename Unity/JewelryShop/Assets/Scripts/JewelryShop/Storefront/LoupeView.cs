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
        [Tooltip("Copy size and Halo Ring gap (90% of the lens with the Gem 30 cm behind it, "
            + "150% at 4 cm), Depth Stage edges and hysteresis, the most labels at once, and "
            + "the Close-stage Facing Arc half-width in degrees (ADR-0043).")]
        [SerializeField]
        private LoupeLabelPlanSettings _labelPlan = LoupeLabelPlanSettings.Defaults;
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
        private LoupeDepthStage? _stage;
        private Transform _gemCopy;
        private readonly System.Collections.Generic.List<CalloutView> _callouts =
            new System.Collections.Generic.List<CalloutView>();
        private float _maxLabelHeight;
        private Vector3 _copyPosition;
        private Transform _marks;
        private TMP_Text _hint;
        private int _hiddenCount;

        private static readonly Color HintColor = new Color32(0xA9, 0xB6, 0xC8, 0xFF);
        private const float DiamondSizeM = 0.008f;

        private sealed class CalloutView
        {
            public Transform Label;
            public Transform Diamond;
            public LineRenderer Line;
            public Vector3 GemLocalPoint;
            public Vector2 Size;
            public LoupeCallout Callout;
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
            // Copy root scale 1 = the lens diameter; Follow grows it by the Loupe label plan.
            float scale = largest > 0f ? geometry.LensDiameterM / largest : 1f;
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
            // Every Callout is built; the label plan alone applies the cap and the Facing Arc.
            var callouts = LoupeCallouts.Build(
                cutAsset != null ? cutAsset.Parts : null, placed, gemSize, int.MaxValue);
            if (callouts.Count == 0) return;

            var lineMaterial = new Material(_overlayMaterial);
            lineMaterial.SetColor("_BaseColor", Color.white);
            lineMaterial.renderQueue = _overlayMaterial.renderQueue + 2;
            _runtimeMaterials.Add(lineMaterial);
            var diamondMaterial = new Material(lineMaterial);
            diamondMaterial.SetColor("_BaseColor", HintColor);
            _runtimeMaterials.Add(diamondMaterial);
            // Diamonds and the hint hang off their own root: not scaled with the copy.
            _marks = new GameObject("LoupeMarks").transform;
            var hintGo = new GameObject("LoupeHint");
            hintGo.transform.SetParent(_marks, false);
            _hint = hintGo.AddComponent<TextMeshPro>();
            _hint.fontSize = _calloutLabelSize;
            _hint.textWrappingMode = TextWrappingModes.NoWrap;
            _hint.alignment = TextAlignmentOptions.Midline;
            _hint.color = HintColor;
            _hint.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            hintGo.SetActive(false);
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            _maxLabelHeight = 0f;
            foreach (var callout in callouts)
            {
                var go = new GameObject("Callout");
                go.transform.SetParent(_copy.transform, false);
                var text = go.AddComponent<TextMeshPro>();
                text.fontSize = _calloutLabelSize;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                SetCalloutLabel(text, callout);
                text.alignment = TextAlignmentOptions.Midline;
                text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                var preferredSize = text.GetPreferredValues();
                text.rectTransform.sizeDelta = preferredSize;
                _maxLabelHeight = Mathf.Max(_maxLabelHeight, preferredSize.y);
                var line = go.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 2;
                line.widthMultiplier = 0.0008f;
                line.sharedMaterial = lineMaterial;
                var diamond = new GameObject("Hidden Callout").transform;
                diamond.SetParent(_marks, false);
                diamond.localScale = new Vector3(DiamondSizeM, DiamondSizeM, DiamondSizeM * 0.1f);
                diamond.gameObject.AddComponent<MeshFilter>().sharedMesh = cube;
                diamond.gameObject.AddComponent<MeshRenderer>().sharedMaterial = diamondMaterial;
                diamond.gameObject.SetActive(false);
                _callouts.Add(new CalloutView
                {
                    Label = go.transform,
                    Diamond = diamond,
                    Line = line,
                    Size = preferredSize,
                    Callout = callout,
                    GemLocalPoint = bounds.center + new Vector3(
                        callout.Point.X, callout.Point.Y, callout.Point.Z),
                });
            }
        }

        // Labels sit on the Halo Ring in the view plane, each at the angle of its point around
        // the copy center, and slide round as the Gem turns. The line ends on the real point.
        private void FollowCallouts(Transform head, float ringRadius, float gemDepth)
        {
            var center = _copy.transform.position;
            // Facing Arc: angle between a point and the eye, seen from the copy center.
            var toEye = head.position - center;
            var facing = new float[_callouts.Count];
            for (var i = 0; i < facing.Length; i++)
                facing[i] = Vector3.Angle(
                    _gemCopy.TransformPoint(_callouts[i].GemLocalPoint) - center, toEye);
            var plan = LoupeLabelPlan.Next(_stage, gemDepth, CalloutList(), _labelPlan, facing);
            _stage = plan.Stage;
            var view = (center - head.position).normalized;
            var up = Vector3.ProjectOnPlane(Vector3.up, view);
            if (up.sqrMagnitude < 1e-8f) up = Vector3.ProjectOnPlane(head.up, view);
            up.Normalize();
            var right = Vector3.Cross(up, view);
            var labelScale = Vector3.one / _copy.transform.localScale.x;
            foreach (var callout in _callouts)
            {
                callout.Label.gameObject.SetActive(false);
                callout.Diamond.gameObject.SetActive(false);
            }
            _hiddenCount = plan.HiddenIndices.Count;
            foreach (var index in plan.HiddenIndices)
            {
                var anchor = _gemCopy.TransformPoint(_callouts[index].GemLocalPoint);
                var angle = RingAngle(anchor - center, up, right);
                var diamond = _callouts[index].Diamond;
                diamond.position = center
                    + (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * ringRadius;
                diamond.rotation =
                    Quaternion.LookRotation(view, up) * Quaternion.Euler(0f, 0f, 45f);
                diamond.gameObject.SetActive(true);
            }
            foreach (var index in plan.LabelledIndices)
            {
                var callout = _callouts[index];
                callout.Label.gameObject.SetActive(true);
                var anchor = _gemCopy.TransformPoint(callout.GemLocalPoint);
                var angle = RingAngle(anchor - center, up, right);
                var direction = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                var ringPoint = center + direction * ringRadius;
                // Push the label out by its own half-extent along the ring direction so it
                // never covers the copy.
                var halfExtent = (Mathf.Abs(Mathf.Cos(angle)) * callout.Size.x
                    + Mathf.Abs(Mathf.Sin(angle)) * callout.Size.y) * 0.5f;
                var labelPosition = ringPoint + direction * halfExtent;
                callout.Label.localScale = labelScale;
                callout.Label.position = labelPosition;
                callout.Label.rotation = Quaternion.LookRotation(
                    labelPosition - head.position, Vector3.up);
                callout.Line.SetPosition(0, anchor);
                callout.Line.SetPosition(1, ringPoint);
            }
        }

        // The angle of a point around the copy center, in the view plane.
        private static float RingAngle(Vector3 offset, Vector3 up, Vector3 right) =>
            Mathf.Atan2(Vector3.Dot(offset, up), Vector3.Dot(offset, right));

        private System.Collections.Generic.IReadOnlyList<LoupeCallout> CalloutList()
        {
            var list = new System.Collections.Generic.List<LoupeCallout>(_callouts.Count);
            foreach (var callout in _callouts) list.Add(callout.Callout);
            return list;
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
            var lensDiameter = geometry.LensDiameterM;
            var copyDiameter = LoupeLabelPlan.CopyDiameterM(gemDepth, lensDiameter, _labelPlan);
            _copy.transform.localScale = Vector3.one * (copyDiameter / lensDiameter);
            var ringRadius = LoupeLabelPlan.RingRadiusM(copyDiameter, lensDiameter, _labelPlan);
            FollowCallouts(head, ringRadius, gemDepth);
            var viewUp = Vector3.ProjectOnPlane(head.up, eyeToLens).normalized;
            var legendOffset = ringRadius + _maxLabelHeight + 0.02f;
            var legendDepth = Mathf.Min(0.10f, eyeToLens.magnitude * 0.5f);
            var hintOffset = legendOffset;
            if (_legend != null)
            {
                var legendTransform = _legend.transform;
                legendTransform.position =
                    lensPosition + towardEye * legendDepth + viewUp * legendOffset;
                var toLegend = legendTransform.position - head.position;
                if (toLegend != Vector3.zero)
                    legendTransform.rotation = Quaternion.LookRotation(toLegend, head.up);
                hintOffset += _legend.renderedHeight * legendTransform.lossyScale.y + 0.01f;
            }
            FollowHint(head, lensPosition + towardEye * legendDepth + viewUp * hintOffset);
        }

        // "Turn the Gem: N more around the Gem" sits just above the legend while any Callout
        // is hidden.
        private void FollowHint(Transform head, Vector3 position)
        {
            if (_hint == null) return;
            var show = _hiddenCount > 0;
            _hint.gameObject.SetActive(show);
            if (!show) return;
            _hint.text = $"Turn the Gem: {_hiddenCount} more around the Gem";
            _hint.transform.position = position;
            var toHint = position - head.position;
            if (toHint != Vector3.zero)
                _hint.transform.rotation = Quaternion.LookRotation(toHint, head.up);
        }

        private void Close()
        {
            _source = null;
            _gemCopy = null;
            _callouts.Clear();
            _maxLabelHeight = 0f;
            _stage = null;
            _hiddenCount = 0;
            _hint = null;
            if (_marks != null) Destroy(_marks.gameObject);
            _marks = null;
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
