namespace JewelryShop.Core
{
    /// <summary>What happened to the Payment Card, which may send it to the Card Pocket.</summary>
    public enum PaymentCardEvent
    {
        /// <summary>Let go away from the pocket: it stays where it fell.</summary>
        LetGo,
        /// <summary>Let go within the put-away distance of the pocket: put away by hand.</summary>
        LetGoAtPocket,
        /// <summary>An Order was approved at the Checkout.</summary>
        Approved,
        /// <summary>The Payment Card left the playable area.</summary>
        LeftPlayableArea,
    }

    /// <summary>Payment Card return rule (ADR-0033): when it goes back to the Card Pocket.
    /// </summary>
    public static class PaymentCardReturnRule
    {
        /// <summary>True when the Payment Card returns to the Card Pocket. Out of the playable
        /// area it stays lost while a Staff Link is connected, so the Staff can return it.
        /// </summary>
        public static bool ShouldReturn(PaymentCardEvent happened, bool isStaffLinkConnected)
        {
            switch (happened)
            {
                case PaymentCardEvent.LetGoAtPocket:
                case PaymentCardEvent.Approved:
                    return true;
                case PaymentCardEvent.LeftPlayableArea:
                    return !isStaffLinkConnected;
                default:
                    return false;
            }
        }
    }
}
