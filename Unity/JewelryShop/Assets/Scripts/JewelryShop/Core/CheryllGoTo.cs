namespace JewelryShop.Core
{
    /// <summary>What Cheryll does to reach a target.</summary>
    public enum CheryllMove { Stay, Run, Warp }

    /// <summary>The rule for how Cheryll gets where a Staff Call sends her.</summary>
    public static class CheryllGoTo
    {
        /// <summary>
        /// Answer from inside the Storefront: Stay. Otherwise Run when a NavMesh route exists,
        /// else Warp. Hang Up never stays.
        /// </summary>
        public static CheryllMove Decide(bool isInStorefront, bool isRouteFound, bool isAnswer)
        {
            if (isAnswer && isInStorefront) return CheryllMove.Stay;
            return isRouteFound ? CheryllMove.Run : CheryllMove.Warp;
        }
    }
}
