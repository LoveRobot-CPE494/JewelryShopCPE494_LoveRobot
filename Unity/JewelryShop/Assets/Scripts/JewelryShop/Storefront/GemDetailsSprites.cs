using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>Small generated sprites (dot, ring, pointer, rounded glass and its rim):
    /// no texture assets to wire.
    /// </summary>
    internal static class GemDetailsSprites
    {
        private static Sprite s_dot, s_ring, s_pointer, s_rounded, s_rim;

        public static Sprite Dot => s_dot != null ? s_dot : s_dot = Make(64, Disc);

        public static Sprite Ring => s_ring != null ? s_ring : s_ring = Make(64, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            return Mathf.Clamp01((1f - r) * 32f) * Mathf.Clamp01((r - 0.6f) * 32f);
        });

        // Points down: wide at the top (y = 1), a point at the bottom.
        public static Sprite Pointer => s_pointer != null ? s_pointer : s_pointer = Make(32,
            (x, y) => Mathf.Clamp01(((y + 1f) / 2f - Mathf.Abs(x) + 0.02f) * 16f));

        /// <summary>Border, in sprite pixels, of the sliced <see cref="Rounded"/> and
        /// <see cref="Rim"/>: the corner radius.</summary>
        public const int CornerPx = 32;

        /// <summary>A sliced rounded rectangle: the glass ground's shape.</summary>
        public static Sprite Rounded => s_rounded != null ? s_rounded
            : s_rounded = Make(64, Disc, border: CornerPx);

        // A filled circle with a soft one-pixel edge.
        private static float Disc(float x, float y) =>
            Mathf.Clamp01((1f - Mathf.Sqrt(x * x + y * y)) * 32f);

        /// <summary>The outline of <see cref="Rounded"/>, about 2 sprite pixels wide.</summary>
        public static Sprite Rim => s_rim != null ? s_rim : s_rim = Make(64, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            return Mathf.Clamp01((1f - r) * 32f) * Mathf.Clamp01((r - 0.94f) * 32f);
        }, border: CornerPx);

        // alpha(x, y) runs over -1..1 on both axes; the colour is white. A border makes the
        // sprite sliced: the corners keep their size while the middle stretches.
        private static Sprite Make(int size, System.Func<float, float, float> alpha,
            int border = 0)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var pixels = new Color[size * size];
            for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                    pixels[py * size + px] = new Color(1f, 1f, 1f, alpha(
                        (px + 0.5f) / size * 2f - 1f, (py + 0.5f) / size * 2f - 1f));
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                size, 0, SpriteMeshType.FullRect, Vector4.one * border);
        }
    }
}
