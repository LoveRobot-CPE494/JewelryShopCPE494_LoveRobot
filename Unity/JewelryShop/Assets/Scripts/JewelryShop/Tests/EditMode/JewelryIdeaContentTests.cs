using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class JewelryIdeaContentTests
    {
        private static GemDetails Gem(string name = "Blue Sapphire", float carat = 1.15f,
            GemColor color = GemColor.Blue) =>
            new GemDetails(name, new GemKey(GemCut.Round, color), carat, "VS1", 1000);

        [TestCase(JewelryPiece.Ring, "Solitaire ring", 1.0f, "Ideal", false)]
        [TestCase(JewelryPiece.Pendant, "Halo pendant", 0.9f, "Ideal", false)]
        [TestCase(JewelryPiece.Earrings, "Stud earrings", 0.4f, "Needs a pair", true)]
        [TestCase(JewelryPiece.Bracelet, "Bezel bracelet", 0.75f, "Good", false)]
        [TestCase(JewelryPiece.Brooch, "Floral brooch", 0.6f, "Good", false)]
        public void Build_Piece_TitleFitAndBadge(JewelryPiece piece, string title, float fit,
            string words, bool badge)
        {
            var c = JewelryIdeaContent.Build(Gem(), piece);
            Assert.That(c.Title, Is.EqualTo(title));
            Assert.That(c.FitPosition, Is.EqualTo(fit));
            Assert.That(c.FitWords, Is.EqualTo(words));
            Assert.That(c.HasBadge, Is.EqualTo(badge));
        }

        [Test]
        public void Build_Earrings_BadgeTextNeedsTwoGems() =>
            Assert.That(JewelryIdeaContent.Build(Gem(), JewelryPiece.Earrings).BadgeText,
                Is.EqualTo("Needs 2 Gems"));

        [Test]
        public void Build_Defaults_RingYellowGoldFourProngs()
        {
            var c = JewelryIdeaContent.Build(Gem());
            Assert.That(c.Title, Is.EqualTo("Solitaire ring"));
            Assert.That(c.Summary, Is.EqualTo("Ring · Yellow gold · 4 prongs"));
        }

        [TestCase(JewelryPiece.Pendant, JewelryMetal.Platinum, JewelrySetting.SixProngs,
            "Pendant · Platinum · 6 prongs")]
        [TestCase(JewelryPiece.Earrings, JewelryMetal.WhiteGold, JewelrySetting.Bezel,
            "Earrings · White gold · Bezel")]
        [TestCase(JewelryPiece.Bracelet, JewelryMetal.RoseGold, JewelrySetting.FourProngs,
            "Bracelet · Rose gold · 4 prongs")]
        [TestCase(JewelryPiece.Brooch, JewelryMetal.YellowGold, JewelrySetting.Bezel,
            "Brooch · Yellow gold · Bezel")]
        public void Build_Summary_PieceMetalSetting(JewelryPiece p, JewelryMetal m,
            JewelrySetting s, string summary) =>
            Assert.That(JewelryIdeaContent.Build(Gem(), p, m, s).Summary, Is.EqualTo(summary));

        [Test]
        public void Build_GemChip_CaratAndName() =>
            Assert.That(JewelryIdeaContent.Build(Gem()).GemChip,
                Is.EqualTo("1.15 ct Blue Sapphire"));

        [TestCase(GemColor.Red, "#FF6367")]
        [TestCase(GemColor.Blue, "#6A9CFB")]
        [TestCase(GemColor.Clear, "#D2EDF4")]
        [TestCase(GemColor.Pink, "#F38ABE")]
        [TestCase(GemColor.Purple, "#BB8AEF")]
        [TestCase(GemColor.Green, "#3ACF89")]
        [TestCase(GemColor.Yellow, "#F0D947")]
        [TestCase(GemColor.Orange, "#FF9550")]
        public void Build_Tint_ByColor(GemColor color, string hex) =>
            Assert.That(JewelryIdeaContent.Build(Gem(color: color)).TintHex, Is.EqualTo(hex));

        [Test]
        public void Build_SameColorDifferentNames_SameTint() =>
            Assert.That(JewelryIdeaContent.Build(Gem("Blue Sapphire")).TintHex,
                Is.EqualTo(JewelryIdeaContent.Build(Gem("Tanzanite")).TintHex));
    }
}
