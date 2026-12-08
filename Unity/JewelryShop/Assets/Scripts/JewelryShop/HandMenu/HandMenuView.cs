using System.Collections.Generic;
using JewelryShop.Core;
using TMPro;
using UnityEngine;

namespace JewelryShop.HandMenus
{
    /// <summary>
    /// Draws a <see cref="HandMenu"/> as a world-space ring of translucent wedges with text labels
    /// (our own sci-fi look, no art yet). It holds no rules: it shows what the model says, floats a
    /// fixed offset above the Controller that opened it and turns to face the head every frame
    /// without tilting or rolling with the wrist. The highlighted wedge is drawn larger and lighter.
    /// </summary>
    public sealed class HandMenuView : MonoBehaviour
    {
        private static readonly Color s_normal = new Color(0.05f, 0.35f, 0.6f, 0.45f);
        private static readonly Color s_highlight = new Color(0.55f, 0.92f, 1f, 0.85f);
        private static readonly Color s_current = new Color(0.1f, 0.6f, 0.55f, 0.55f);
        private static readonly Color s_disabled = new Color(0.2f, 0.25f, 0.33f, 0.35f);
        private const float InnerRadius = 0.035f;
        private const float OuterRadius = 0.10f;
        private const float GapDegrees = 5f;
        private const float HighlightScale = 1.2f;
        private const int ArcSegments = 8;
        // 1 mm em per unit (TMP's 0.1 m per unit x the 0.01 text scale).
        private const float LabelFontSize = 12f;
        private const float CentreFontSize = 8f;
        private const float TextScale = 0.01f;

        [Tooltip("The right Hand Menu this view draws. Leave empty on the left one.")]
        [SerializeField] private RightHandMenuBehaviour _menu;
        [Tooltip("Any other Hand Menu to draw (the Left Hand Menu Behaviour); needs IHandMenuSource.")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("The Controller that opens the menu (Right Controller). Empty = in front of the head.")]
        [SerializeField] private Transform _anchor;
        [Tooltip("Where the menu floats relative to the anchor, in metres, in world axes.")]
        [SerializeField] private Vector3 _offset = new Vector3(0f, 0.12f, 0f);
        [Tooltip("Empty = Camera.main.")]
        [SerializeField] private Transform _head;
        [Tooltip("Used when the Controller is not wired: metres in front of the head.")]
        [SerializeField] private float _fallbackDistance = 0.5f;
        [Tooltip("Needs a transparent, vertex-colour friendly shader. Empty = Sprites/Default.")]
        [SerializeField] private Material _wedgeMaterial;
        [SerializeField] private TMP_FontAsset _font;

        private IHandMenuSource _menuSource;
        private readonly List<Wedge> _wedges = new List<Wedge>();
        private Transform _root;
        private TextMeshPro _centreText;
        private Material _baseMaterial;
        private int _builtVersion = -1;

        private sealed class Wedge
        {
            public Transform Transform;
            public Material Material;
            public TextMeshPro Label;
        }

        private void Awake()
        {
            // Unity's "null" for an empty slot is not a C# null: test with ==, not ??.
            if (_source != null && !(_source is IHandMenuSource))
                Debug.LogWarning("HandMenuView: Source is not a Hand Menu; it is ignored.", this);
            if (_source is IHandMenuSource source) _menuSource = source;
            else if (_menu != null) _menuSource = _menu;
            else _menuSource = GetComponentInParent<IHandMenuSource>();
            _baseMaterial = _wedgeMaterial != null ? _wedgeMaterial
                : new Material(Shader.Find("Sprites/Default"));
            _root = new GameObject("HandMenuRoot").transform;
            _root.SetParent(transform, false);
            _root.gameObject.SetActive(false);
        }

        private void Start()
        {
            if (_menuSource == null)
            {
                Debug.LogWarning("HandMenuView: no Hand Menu; nothing is drawn.", this);
                enabled = false;
                return;
            }
            if (_anchor == null)
                Debug.LogWarning("HandMenuView: Controller anchor not wired; the menu floats in "
                    + "front of the head.", this);
            _menuSource.Menu.Opened += OnOpened;
            _menuSource.Menu.Closed += OnClosed;
        }

        private void OnDestroy()
        {
            if (_menuSource != null && _menuSource.Menu != null)
            {
                _menuSource.Menu.Opened -= OnOpened;
                _menuSource.Menu.Closed -= OnClosed;
            }
            ClearWedges();
            if (_wedgeMaterial == null && _baseMaterial != null) Destroy(_baseMaterial);
        }

        private void OnOpened() => _root.gameObject.SetActive(true);

        private void OnClosed() => _root.gameObject.SetActive(false);

        private void LateUpdate()
        {
            var model = _menuSource.Menu;
            if (!model.IsOpen) return;
            Place();
            if (_builtVersion != model.LevelVersion) Rebuild(model);
            for (var i = 0; i < _wedges.Count; i++) Show(model, i);
            _centreText.text = CentreLabel(model);
        }

        // Follows the Controller's position only; the rotation is the head's, level with the world.
        private void Place()
        {
            var head = Head();
            if (head == null) return;
            var position = _anchor != null
                ? _anchor.position + _offset
                : head.position + head.forward * _fallbackDistance;
            var away = position - head.position;
            _root.position = position;
            if (away.sqrMagnitude > 1e-6f) _root.rotation = Quaternion.LookRotation(away, Vector3.up);
        }

        private Transform Head()
        {
            if (_head == null && Camera.main != null) _head = Camera.main.transform;
            return _head;
        }

        private void Show(HandMenu model, int position)
        {
            var slot = model.SlotAt(position);
            var wedge = _wedges[position];
            var isHighlighted = model.Highlighted == position;
            var colour = isHighlighted ? s_highlight
                : !slot.IsEnabled ? s_disabled
                : slot.IsCurrent ? s_current : s_normal;
            if (isHighlighted && !slot.IsEnabled) colour = Color.Lerp(s_disabled, s_highlight, 0.5f);
            wedge.Material.color = colour;
            wedge.Transform.localScale = Vector3.one * (isHighlighted ? HighlightScale : 1f);
            var z = isHighlighted ? -0.004f : 0f;
            var local = wedge.Transform.localPosition;
            wedge.Transform.localPosition = new Vector3(local.x, local.y, z);
            wedge.Label.color = isHighlighted ? new Color(0.02f, 0.1f, 0.18f) : Color.white;
        }

        private static string CentreLabel(HandMenu model)
        {
            if (model.Highlighted < 0) return string.Empty;
            var slot = model.SlotAt(model.Highlighted);
            if (!slot.IsEnabled && !string.IsNullOrEmpty(slot.Reason)) return slot.Label + "\n" + slot.Reason;
            return slot.IsCurrent ? slot.Label + "\n(current)" : slot.Label;
        }

        private void Rebuild(HandMenu model)
        {
            ClearWedges();
            var count = model.SlotCount;
            var span = Mathf.Max(10f, 360f / count - GapDegrees);
            for (var i = 0; i < count; i++) _wedges.Add(BuildWedge(model.SlotAt(i), model.AngleOf(i), span));
            if (_centreText == null) _centreText = BuildText("Centre", CentreFontSize);
            _builtVersion = model.LevelVersion;
        }

        private Wedge BuildWedge(HandMenuSlot slot, float angleDegrees, float spanDegrees)
        {
            var direction = Direction(angleDegrees);
            var centre = direction * ((InnerRadius + OuterRadius) * 0.5f);
            var go = new GameObject("Wedge " + slot.Label);
            go.transform.SetParent(_root, false);
            go.transform.localPosition = centre;
            go.AddComponent<MeshFilter>().sharedMesh = BuildMesh(angleDegrees, spanDegrees, centre);
            var material = new Material(_baseMaterial);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            var label = BuildText("Label", LabelFontSize);
            label.transform.SetParent(go.transform, false);
            label.transform.localPosition = new Vector3(0f, 0f, -0.001f);
            label.text = slot.Label;
            return new Wedge { Transform = go.transform, Material = material, Label = label };
        }

        private TextMeshPro BuildText(string name, float fontSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.transform.localPosition = new Vector3(0f, 0f, -0.006f);
            go.transform.localScale = Vector3.one * TextScale;
            var text = go.AddComponent<TextMeshPro>();
            if (_font != null) text.font = _font;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.rectTransform.sizeDelta = new Vector2(6f, 6f);
            text.color = Color.white;
            return text;
        }

        // Degrees clockwise from up -> a point on the menu plane (x right, y up).
        private static Vector3 Direction(float degrees)
        {
            var radians = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(radians), Mathf.Cos(radians), 0f);
        }

        // A ring sector around the given angle, vertices relative to the wedge's centre point.
        private static Mesh BuildMesh(float angleDegrees, float spanDegrees, Vector3 centre)
        {
            var vertices = new Vector3[(ArcSegments + 1) * 2];
            var triangles = new int[ArcSegments * 6];
            for (var i = 0; i <= ArcSegments; i++)
            {
                var degrees = angleDegrees - spanDegrees * 0.5f + spanDegrees * i / ArcSegments;
                var direction = Direction(degrees);
                vertices[i * 2] = direction * OuterRadius - centre;
                vertices[i * 2 + 1] = direction * InnerRadius - centre;
            }
            for (var i = 0; i < ArcSegments; i++)
            {
                var v = i * 2;
                var t = i * 6;
                triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            var mesh = new Mesh { name = "HandMenuWedge", vertices = vertices, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void ClearWedges()
        {
            foreach (var wedge in _wedges)
            {
                if (wedge.Transform == null) continue;
                var mesh = wedge.Transform.GetComponent<MeshFilter>().sharedMesh;
                if (mesh != null) Destroy(mesh);
                if (wedge.Material != null) Destroy(wedge.Material);
                Destroy(wedge.Transform.gameObject);
            }
            _wedges.Clear();
        }
    }
}
