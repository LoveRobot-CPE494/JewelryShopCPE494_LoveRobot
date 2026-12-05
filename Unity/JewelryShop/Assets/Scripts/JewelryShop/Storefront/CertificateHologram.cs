using System;
using TMPro;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>
    /// The Certificate hologram (ADR-0033): look-only world-space text (no collider, nothing to
    /// grab) that follows an anchor, turns to face the Customer through <see cref="PanelFacer"/>
    /// and hides itself after its time.
    /// </summary>
    public sealed class CertificateHologram : MonoBehaviour
    {
        private const float FontSizeMeters = 0.03f;
        private const float WidthMeters = 0.4f;
        private const float HeightMeters = 0.3f;
        private static readonly Color s_hologramColor = new Color(0.5f, 1f, 1f, 0.9f);

        private Func<Vector3> _anchor;
        private float _secondsLeft;

        /// <summary>Whether the Certificate is showing.</summary>
        public bool IsShown => gameObject.activeSelf;

        /// <summary>Makes a hidden hologram; <paramref name="scale"/> sizes it (1 = default).
        /// </summary>
        public static CertificateHologram Create(float scale)
        {
            var go = new GameObject("Certificate Hologram");
            go.SetActive(false);
            go.transform.localScale = Vector3.one * scale;
            var text = go.AddComponent<TextMeshPro>();
            text.fontSize = FontSizeMeters;
            text.alignment = TextAlignmentOptions.Center;
            text.color = s_hologramColor;
            text.rectTransform.sizeDelta = new Vector2(WidthMeters, HeightMeters);
            go.AddComponent<PanelFacer>();
            return go.AddComponent<CertificateHologram>();
        }

        /// <summary>Show this text at the anchor for <paramref name="seconds"/>; replaces any
        /// Certificate already showing.</summary>
        public void Show(string text, float seconds, Func<Vector3> anchor)
        {
            GetComponent<TMP_Text>().text = text;
            _anchor = anchor;
            _secondsLeft = seconds;
            transform.position = anchor();
            gameObject.SetActive(true); // PanelFacer snaps to the Customer on enable
        }

        /// <summary>Hide the Certificate.</summary>
        public void Hide() => gameObject.SetActive(false);

        private void Update()
        {
            _secondsLeft -= Time.deltaTime;
            if (_secondsLeft <= 0f) Hide();
        }

        private void LateUpdate() => transform.position = _anchor();
    }
}
