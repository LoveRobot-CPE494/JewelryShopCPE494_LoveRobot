using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>Small generated sprites (dot, ring, pointer, noise): no texture assets to wire.
    /// </summary>
    internal static class GemDetailsSprites
    {
        private static Sprite s_dot, s_ring, s_pointer, s_noise;

        public static Sprite Dot => s_dot != null ? s_dot : s_dot = Make(64, (x, y) =>
            Mathf.Clamp01((1f - Mathf.Sqrt(x * x + y * y)) * 32f));

        public static Sprite Ring => s_ring != null ? s_ring : s_ring = Make(64, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            return Mathf.Clamp01((1f - r) * 32f) * Mathf.Clamp01((r - 0.6f) * 32f);
        });

        // Points down: wide at the top (y = 1), a point at the bottom.
        public static Sprite Pointer => s_pointer != null ? s_pointer : s_pointer = Make(32,
            (x, y) => Mathf.Clamp01(((y + 1f) / 2f - Mathf.Abs(x) + 0.02f) * 16f));

        public static Sprite Noise
        {
            get
            {
                if (s_noise != null) return s_noise;
                var random = new System.Random(7);
                return s_noise = Make(64, (x, y) => (float)random.NextDouble(), repeat: true);
            }
        }

        // alpha(x, y) runs over -1..1 on both axes; the colour is white.
        private static Sprite Make(int size, System.Func<float, float, float> alpha,
            bool repeat = false)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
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
                size);
        }
    }
}
