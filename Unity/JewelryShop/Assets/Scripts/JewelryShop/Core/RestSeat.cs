namespace JewelryShop.Core
{
    /// <summary>What the Sit key does. Far from the Rest Seat it does Nothing: she only sits there.</summary>
    public enum RestSeatPress { Nothing, RunToRestSeat, StandUp }

    /// <summary>Rules for Cheryll sitting on the Rest Seat.</summary>
    public static class RestSeat
    {
        /// <summary>The Sit key: stand up when Seated, else run to the seat when near.</summary>
        public static RestSeatPress OnSitKey(bool isSeated, float distanceMeters,
            float rangeMeters)
        {
            if (isSeated) return RestSeatPress.StandUp;
            return distanceMeters <= rangeMeters ? RestSeatPress.RunToRestSeat :
                RestSeatPress.Nothing;
        }

        /// <summary>Wave and Point play only when Cheryll is standing.</summary>
        public static bool RequiresStanding(string stateName)
        {
            var gesture = GestureName(stateName);
            return gesture == "Wave" || gesture == "Point";
        }

        /// <summary>The Animator state for this gesture in the seated pose.</summary>
        public static string SeatedGestureState(string stateName) =>
            "Base Layer.Seated " + GestureName(stateName);

        private static string GestureName(string stateName) =>
            stateName == null ? string.Empty : stateName.Substring(stateName.LastIndexOf('.') + 1);
    }
}
