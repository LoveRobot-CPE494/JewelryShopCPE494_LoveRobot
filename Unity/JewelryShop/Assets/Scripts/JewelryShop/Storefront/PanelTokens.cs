using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>The shared panel tokens (refined palette, spec #503). Tints sit only on tiles,
    /// never straight on a panel.</summary>
    public static class PanelTokens
    {
        /// <summary>bg-panel: the panel ground.</summary>
        public static readonly Color BgPanel = new Color32(0x2F, 0x53, 0x71, 0xFF);
        /// <summary>bg-tile: tiles on the panel; the only place a tint may sit.</summary>
        public static readonly Color BgTile = new Color32(0x11, 0x29, 0x3B, 0xFF);
        /// <summary>bg-tile-selected: the selected tile.</summary>
        public static readonly Color BgTileSelected = new Color32(0x22, 0x40, 0x58, 0xFF);
        /// <summary>border-subtle: decoration only, never behind text.</summary>
        public static readonly Color BorderSubtle = new Color32(0x3C, 0x65, 0x85, 0xFF);
        /// <summary>track: a grade bar's track.</summary>
        public static readonly Color Track = new Color32(0x50, 0x79, 0x9B, 0xFF);
        /// <summary>text-primary: main text.</summary>
        public static readonly Color TextPrimary = new Color32(0xF8, 0xFB, 0xFF, 0xFF);
        /// <summary>text-secondary: supporting text.</summary>
        public static readonly Color TextSecondary = new Color32(0xC5, 0xDB, 0xED, 0xFF);
        /// <summary>text-accent / accent-solid: accent text and the one primary action.</summary>
        public static readonly Color Accent = new Color32(0x8F, 0xD3, 0xFF, 0xFF);
        /// <summary>text-on-accent: text on an accent fill.</summary>
        public static readonly Color TextOnAccent = new Color32(0x09, 0x1C, 0x2B, 0xFF);
        /// <summary>warning-solid: a warning fill, e.g. a "Needs 2 Gems" tag.</summary>
        public static readonly Color WarningSolid = new Color32(0xFF, 0xB8, 0x48, 0xFF);
        /// <summary>text-on-warning: text on a warning fill.</summary>
        public static readonly Color TextOnWarning = new Color32(0x09, 0x1C, 0x2B, 0xFF);

        /// <summary>Panel type sizes in pixels, at <see cref="PxPerMm"/> pixels per mm.</summary>
        public const float TitlePx = 44f, BodyPx = 32f, SmallPx = 24f, PxPerMm = 3f;
    }
}
