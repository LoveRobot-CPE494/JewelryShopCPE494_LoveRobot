namespace JewelryShop.Core
{
    /// <summary>
    /// Staff Console (ADR-0033): when the dropped Payment Card is shown (replica, ring and
    /// label), and what its label says.
    /// </summary>
    public static class StaffCardHint
    {
        /// <summary>True only while Serving, with a Customer pose, and the Payment Card out of
        /// the Card Pocket.</summary>
        public static bool IsShown(bool isServing, bool isPoseAvailable, bool isCardOut) =>
            isServing && isPoseAvailable && isCardOut;

        /// <summary>The label above the card, naming the Return Card key; a blank key reads G,
        /// the Shortcut Config default.</summary>
        public static string Label(string returnKey)
        {
            var key = string.IsNullOrWhiteSpace(returnKey) ? "G" : returnKey;
            return $"Card dropped - press {key} to return";
        }
    }
}
