namespace JewelryShop.Core
{
    /// <summary>What the Sit key does. Far from the Rest Seat it does Nothing: she only sits there.</summary>
    public enum RestSeatPress { Nothing, RunToRestSeat, StandUp }

    /// <summary>What the operator or the call flow asks Cheryll to do (stand-up rule).</summary>
    public enum StaffAction
    {
        Move, Jump, Bow, Answer, StaffCallRings, LookAt, Expression, Gesture,
    }

    /// <summary>Rules for Cheryll sitting on the Rest Seat.</summary>
    public static class RestSeat
    {
        private const string BowStateSuffix = "Bow";

        /// <summary>The Sit key: stand up when Seated, else run to the seat when near.</summary>
        public static RestSeatPress OnSitKey(bool isSeated, float distanceMeters,
            float rangeMeters)
        {
            if (isSeated) return RestSeatPress.StandUp;
            return distanceMeters <= rangeMeters ? RestSeatPress.RunToRestSeat :
                RestSeatPress.Nothing;
        }

        /// <summary>Move, Jump, Bow and Answer stand her up; the rest keep her Seated.</summary>
        public static bool StandsUp(StaffAction action)
        {
            return action == StaffAction.Move || action == StaffAction.Jump ||
                action == StaffAction.Bow || action == StaffAction.Answer;
        }

        /// <summary>Bow is the one gesture that stands her up; others are a Gesture.</summary>
        public static StaffAction ActionOfGesture(string stateName)
        {
            return stateName != null && stateName.EndsWith(BowStateSuffix) ?
                StaffAction.Bow : StaffAction.Gesture;
        }
    }
}
