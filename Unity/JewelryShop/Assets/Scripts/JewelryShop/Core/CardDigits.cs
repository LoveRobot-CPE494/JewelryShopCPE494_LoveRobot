namespace JewelryShop.Core
{
    /// <summary>The last four digits of the Payment Card: one constant, so the Receipt's footer and
    /// the number printed on the card (ticket 044-04) always match.</summary>
    public static class CardDigits
    {
        public const string LastFour = "0494";
    }
}
