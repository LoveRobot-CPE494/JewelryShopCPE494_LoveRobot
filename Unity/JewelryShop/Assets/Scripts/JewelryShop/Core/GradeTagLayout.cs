namespace JewelryShop.Core
{
    /// <summary>Where the Grade Tag sits along a row: centred over its dot, pushed in so it
    /// never leaves the row (aligned left near the left end, right near the right end).</summary>
    public static class GradeTagLayout
    {
        /// <summary>The tag's left edge, within [<paramref name="minX"/>, <paramref name="maxX"/>];
        /// a tag wider than the room starts at <paramref name="minX"/>.</summary>
        public static float TagLeft(float dotX, float tagWidth, float minX, float maxX)
        {
            float left = dotX - tagWidth / 2f;
            if (left > maxX - tagWidth) left = maxX - tagWidth;
            return left < minX ? minX : left;
        }
    }
}
