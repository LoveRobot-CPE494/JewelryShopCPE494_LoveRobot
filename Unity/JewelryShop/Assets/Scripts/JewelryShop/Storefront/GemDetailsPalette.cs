using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>The Complementary palette of the Gem Details Panel (spec #336).</summary>
    public static class GemDetailsPalette
    {
        /// <summary>Panel ground (navy), before its 88 % opacity.</summary>
        public static readonly Color Ground = new Color32(0x0E, 0x1B, 0x2B, 0xFF);
        /// <summary>Main text.</summary>
        public static readonly Color Text = new Color32(0xF1, 0xF4, 0xF8, 0xFF);
        /// <summary>Grades and scale ends.</summary>
        public static readonly Color Secondary = new Color32(0xA9, 0xB8, 0xC9, 0xFF);
        /// <summary>Labels, lit dots, Price box border (amber).</summary>
        public static readonly Color Amber = new Color32(0xF2, 0xB3, 0x5E, 0xFF);
        /// <summary>Unlit dot ring and row dividers.</summary>
        public static readonly Color Faint = new Color(
            0xA9 / 255f, 0xB8 / 255f, 0xC9 / 255f, 0.4f);
        /// <summary>Grade Tag fill.</summary>
        public static readonly Color TagFill = new Color32(0xFF, 0xEF, 0xD9, 0xFF);
        /// <summary>Grade Tag text.</summary>
        public static readonly Color TagText = Ground;
        /// <summary>Glass opacity of the ground: a fake frost, no real-time blur.</summary>
        public const float GroundAlpha = 0.88f;
    }
}
