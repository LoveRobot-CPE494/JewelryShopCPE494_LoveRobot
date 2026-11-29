using System.Collections.Generic;
using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.StaffConsole
{
    /// <summary>Data-only look of the click-to-walk Target Marker (ADR-0018).</summary>
    [CreateAssetMenu(fileName = "StaffTargetMarkerConfig",
        menuName = "JewelryShop/Staff Console/Target Marker Config")]
    public sealed class StaffTargetMarkerConfig : ScriptableObject
    {
        /// <summary>The UI's key gold, #EFC783.</summary>
        public static readonly Color DefaultColor = new Color32(0xEF, 0xC7, 0x83, 0xFF);

        [SerializeField] private Color _color = DefaultColor;
        [SerializeField] private TargetMarkerSettings _settings = TargetMarkerSettings.Defaults;

        /// <summary>Colour of the arrow and the ring.</summary>
        public Color Color => _color;

        /// <summary>The shape, clamped; invalid values log a warning.</summary>
        public TargetMarkerSettings Settings
        {
            get
            {
                var warnings = new List<string>();
                var valid = _settings.Validated(warnings);
                foreach (var warning in warnings)
                    Debug.LogWarning($"{name}: {warning}", this);
                return valid;
            }
        }
    }
}
