namespace JewelryShop.Core
{
    /// <summary>Which background track plays next: random, never the same twice in a row.</summary>
    public static class MusicShuffle
    {
        /// <summary>
        /// Index of the next track, or -1 with no tracks. <paramref name="last"/> is the one that
        /// just played (-1 for none); <paramref name="random"/> is any number of 0 or more.
        /// </summary>
        public static int Next(int count, int last, int random)
        {
            if (count <= 0) return -1;
            if (count == 1 || last < 0 || last >= count) return random % count;
            // Picks among the others, then steps over the one that just played.
            var next = random % (count - 1);
            return next < last ? next : next + 1;
        }
    }
}
