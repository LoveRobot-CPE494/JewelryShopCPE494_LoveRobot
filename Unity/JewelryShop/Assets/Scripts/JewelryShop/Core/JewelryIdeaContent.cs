namespace JewelryShop.Core
{
    /// <summary>The five jewelry pieces of the Jewelry Ideas Panel (spec #503).</summary>
    public enum JewelryPiece { Ring, Pendant, Earrings, Bracelet, Brooch }

    /// <summary>Metals an idea can be made in.</summary>
    public enum JewelryMetal { Platinum, WhiteGold, YellowGold, RoseGold }

    /// <summary>How the Gem is held in the piece.</summary>
    public enum JewelrySetting { FourProngs, SixProngs, Bezel }

    /// <summary>Everything the Jewelry Ideas Panel shows for the held Gem (spec #503). Pure text
    /// and numbers; the Storefront view draws them.</summary>
    public readonly struct JewelryIdeaContent
    {
        /// <summary>Builds the idea. Defaults: Ring, Yellow gold, 4 prongs.</summary>
        public static JewelryIdeaContent Build(GemDetails details,
            JewelryPiece piece = JewelryPiece.Ring,
            JewelryMetal metal = JewelryMetal.YellowGold,
            JewelrySetting setting = JewelrySetting.FourProngs)
        {
            string title, words;
            float fit;
            switch (piece)
            {
                case JewelryPiece.Pendant:
                    title = "Halo pendant"; fit = 0.9f; words = "Ideal"; break;
                case JewelryPiece.Earrings:
                    title = "Stud earrings"; fit = 0.4f; words = "Needs a pair"; break;
                case JewelryPiece.Bracelet:
                    title = "Bezel bracelet"; fit = 0.75f; words = "Good"; break;
                case JewelryPiece.Brooch:
                    title = "Floral brooch"; fit = 0.6f; words = "Good"; break;
                default:
                    title = "Solitaire ring"; fit = 1f; words = "Ideal"; break;
            }
            string name = piece.ToString(); // the enum names are the display names
            return new JewelryIdeaContent(title,
                GemDetailsContent.FormatCarat(details.Carat) + " ct " + details.Name,
                fit, words, piece == JewelryPiece.Earrings,
                name + " · " + MetalName(metal) + " · " + SettingName(setting),
                TintFor(details.Key.Color));
        }

        private JewelryIdeaContent(string title, string gemChip, float fit, string words,
            bool badge, string summary, string tint)
        {
            Title = title; GemChip = gemChip; FitPosition = fit; FitWords = words;
            HasBadge = badge; Summary = summary; TintHex = tint;
        }

        /// <summary>The idea's title, e.g. "Solitaire ring".</summary>
        public string Title { get; }

        /// <summary>Carat and name, e.g. "1.15 ct Blue Sapphire".</summary>
        public string GemChip { get; }

        /// <summary>How well the Gem fits the piece, 0 to 1.</summary>
        public float FitPosition { get; }

        /// <summary>The fit in words, e.g. "Ideal".</summary>
        public string FitWords { get; }

        /// <summary>Whether the piece shows a badge.</summary>
        public bool HasBadge { get; }

        /// <summary>The badge text; empty without a badge.</summary>
        public string BadgeText => HasBadge ? "Needs 2 Gems" : "";

        /// <summary>"Piece · Metal · Setting".</summary>
        public string Summary { get; }

        /// <summary>The Gem's Color tint as #RRGGBB.</summary>
        public string TintHex { get; }

        private static string MetalName(JewelryMetal m)
        {
            switch (m)
            {
                case JewelryMetal.Platinum: return "Platinum";
                case JewelryMetal.WhiteGold: return "White gold";
                case JewelryMetal.RoseGold: return "Rose gold";
                default: return "Yellow gold";
            }
        }

        private static string SettingName(JewelrySetting s)
        {
            switch (s)
            {
                case JewelrySetting.SixProngs: return "6 prongs";
                case JewelrySetting.Bezel: return "Bezel";
                default: return "4 prongs";
            }
        }

        private static string TintFor(GemColor c)
        {
            switch (c)
            {
                case GemColor.Red: return "#FF6367";
                case GemColor.Blue: return "#6A9CFB";
                case GemColor.Clear: return "#D2EDF4";
                case GemColor.Pink: return "#F38ABE";
                case GemColor.Purple: return "#BB8AEF";
                case GemColor.Green: return "#3ACF89";
                case GemColor.Yellow: return "#F0D947";
                default: return "#FF9550";
            }
        }
    }
}
