using TMPro;
using UnityEngine;

namespace JewelryShop.StaffConsole
{
    /// <summary>
    /// Staff Console (ADR-0033): a replica of the Customer's dropped Payment Card, turned like
    /// the real one, with a label above it that faces the camera. A plain local object with no
    /// colliders, so the Quest never sees it and clicks pass through.
    /// </summary>
    public sealed class StaffCardView : MonoBehaviour
    {
        // shortcut: the Storefront card cube's size copied by hand; re-copy if that card changes.
        private static readonly Vector3 CardSizeMeters = new(0.086f, 0.008f, 0.054f);
        private const float LabelLiftMeters = 0.3f; // above the card, under the marker's arrow
        private const float LabelFontSizeWorldUnits = 0.6f;

        private Transform _card;
        private Transform _label;

        /// <summary>The camera the label turns to; null falls back to the MainCamera tag.</summary>
        public Transform FacingCamera { get; set; }

        /// <summary>The replica card, for tests.</summary>
        public Transform Card => _card;

        /// <summary>The label, for tests.</summary>
        public TextMeshPro Label { get; private set; }

        /// <summary>Makes a hidden view at the scene root. A null material leaves the default
        /// grey box.</summary>
        public static StaffCardView Create(Material cardMaterial, string labelText)
        {
            var root = new GameObject("Staff Card View");
            var view = root.AddComponent<StaffCardView>();

            // A primitive brings the pipeline's default material; only its collider is unwanted.
            var card = GameObject.CreatePrimitive(PrimitiveType.Cube);
            card.name = "Payment Card Replica";
            DestroyImmediate(card.GetComponent<Collider>());
            if (cardMaterial != null)
                card.GetComponent<MeshRenderer>().sharedMaterial = cardMaterial;
            card.transform.SetParent(root.transform, false);
            card.transform.localScale = CardSizeMeters;
            view._card = card.transform;

            var label = new GameObject("Label").AddComponent<TextMeshPro>();
            label.transform.SetParent(root.transform, false);
            label.text = labelText;
            label.fontSize = LabelFontSizeWorldUnits;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.color = Color.white;
            view._label = label.transform;
            view.Label = label;

            root.SetActive(false);
            return view;
        }

        /// <summary>Shows the replica at the card's pose, with the label above it.</summary>
        public void Show(Vector3 position, Quaternion rotation)
        {
            _card.SetPositionAndRotation(position, rotation);
            _label.position = position + Vector3.up * LabelLiftMeters;
            gameObject.SetActive(true);
        }

        /// <summary>Hides the replica and the label.</summary>
        public void Hide()
        {
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            // Billboard: turned like the camera, the text reads straight on.
            var staffCamera = FacingCamera != null ? FacingCamera
                : Camera.main != null ? Camera.main.transform : null;
            if (staffCamera != null) _label.rotation = staffCamera.rotation;
        }
    }
}
