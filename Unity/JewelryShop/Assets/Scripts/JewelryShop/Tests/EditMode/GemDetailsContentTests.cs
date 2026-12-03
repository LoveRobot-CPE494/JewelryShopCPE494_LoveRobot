using System.Linq;
using JewelryShop.Core;
using JewelryShop.Storefront;
using NUnit.Framework;
using UnityEditor;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class GemDetailsContentTests
    {
        private static GemDetails Diamond(string colorGrade = "F", string cutGrade = "Excellent",
            string clarity = "VS1") =>
            new GemDetails("Round Diamond", new GemKey(GemCut.Round, GemColor.Clear), 0.5f,
                clarity, 52000, "", colorGrade, cutGrade, "minor inclusions at 10x");

        private static GemDetails BlueSapphire(string cutGrade = "") =>
            new GemDetails("Blue Sapphire", new GemKey(GemCut.Emerald, GemColor.Blue), 1.15f,
                "VVS", 38500, "Royal blue", "", cutGrade, "minute inclusions at 10x");

        [Test]
        public void Build_Diamond_HeadlineSummaryAndPrice()
        {
            var content = GemDetailsContent.Build(Diamond());
            Assert.That(content.Headline, Is.EqualTo("0.5 ct Round Diamond"));
            Assert.That(content.Summary, Is.EqualTo("F · VS1 · Excellent cut"));
            Assert.That(content.Price, Is.EqualTo("฿52,000"));
        }

        [Test]
        public void Build_Diamond_CutTileHasBarAtExcellentEnd()
        {
            var tile = GemDetailsContent.Build(Diamond()).Cut;
            Assert.That(tile.Label, Is.EqualTo("Cut"));
            Assert.That(tile.Text, Is.EqualTo("Round cut · Excellent"));
            Assert.That(tile.Bar.Value.Position, Is.EqualTo(1f));
            Assert.That(tile.Bar.Value.StartLabel, Is.EqualTo("Poor"));
            Assert.That(tile.Bar.Value.EndLabel, Is.EqualTo("Excellent"));
        }

        [Test]
        public void Build_Diamond_ColorTileBarFollowsColorGradeScale()
        {
            var tile = GemDetailsContent.Build(Diamond()).Color;
            Assert.That(tile.Text, Is.EqualTo("F · Colorless"));
            Assert.That(tile.Bar.Value.Position, Is.EqualTo(2f / 22f).Within(1e-6f));
            Assert.That(tile.Bar.Value.StartLabel, Is.EqualTo("D"));
            Assert.That(tile.Bar.Value.EndLabel, Is.EqualTo("Z"));
        }

        [Test]
        public void Build_Diamond_ClarityTileHasBarAndExplanation()
        {
            var tile = GemDetailsContent.Build(Diamond()).Clarity;
            Assert.That(tile.Text, Is.EqualTo("VS1"));
            Assert.That(tile.SubLine, Is.EqualTo("minor inclusions at 10x"));
            Assert.That(tile.Bar.Value.Position, Is.EqualTo(4f / 10f).Within(1e-6f));
            Assert.That(tile.Bar.Value.StartLabel, Is.EqualTo("FL"));
            Assert.That(tile.Bar.Value.EndLabel, Is.EqualTo("I3"));
        }

        [Test]
        public void Build_AnyGem_CaratTileHasNoBar()
        {
            var tile = GemDetailsContent.Build(Diamond()).Carat;
            Assert.That(tile.Text, Is.EqualTo("0.5 ct"));
            Assert.That(tile.HasBar, Is.False);
        }

        [Test]
        public void Build_Carat_TwoDecimalsInvariant()
        {
            var details = new GemDetails(
                "X", new GemKey(GemCut.Round, GemColor.Red), 1.02f, "VS1", 1);
            Assert.That(GemDetailsContent.Build(details).Carat.Text, Is.EqualTo("1.02 ct"));
        }

        [Test]
        public void Build_ColoredGem_ColorInWordsNoColorOrCutBar()
        {
            var content = GemDetailsContent.Build(BlueSapphire());
            Assert.That(content.Cut.Text, Is.EqualTo("Emerald cut"));
            Assert.That(content.Cut.HasBar, Is.False);
            Assert.That(content.Color.Text, Is.EqualTo("Royal blue"));
            Assert.That(content.Color.HasBar, Is.False);
            Assert.That(content.Summary, Is.EqualTo("Royal blue · VVS"));
        }

        [Test]
        public void Build_ColoredGemInexactClarity_ShowsTextWithoutBar()
        {
            var tile = GemDetailsContent.Build(BlueSapphire()).Clarity;
            Assert.That(tile.Text, Is.EqualTo("VVS"));
            Assert.That(tile.HasBar, Is.False);
        }

        [Test]
        public void Build_ColoredGemWithCutGrade_GainsCutBarAndSummaryPart()
        {
            var content = GemDetailsContent.Build(BlueSapphire("Excellent"));
            Assert.That(content.Summary, Is.EqualTo("Royal blue · VVS · Excellent cut"));
            Assert.That(content.Cut.Text, Is.EqualTo("Emerald cut · Excellent"));
            Assert.That(content.Cut.Bar.Value.Position, Is.EqualTo(1f));
        }

        [Test]
        public void Build_EmptyGrades_NoBarsNoError()
        {
            var details = new GemDetails(
                "Gem", new GemKey(GemCut.Round, GemColor.Red), 2f, null, 1);
            var content = GemDetailsContent.Build(details);
            Assert.That(content.Cut.HasBar || content.Color.HasBar || content.Clarity.HasBar,
                Is.False);
            Assert.That(content.Summary, Is.EqualTo(""));
            Assert.That(content.Color.Text, Is.EqualTo("Red"));
        }

        [TestCase("Excellent", 1f)]
        [TestCase(" very good ", 0.75f)]
        [TestCase("POOR", 0f)]
        public void Build_CutGrade_IgnoresCaseAndSpaces(string grade, float position)
        {
            var tile = GemDetailsContent.Build(Diamond(cutGrade: grade)).Cut;
            Assert.That(tile.Bar.Value.Position, Is.EqualTo(position).Within(1e-6f));
        }

        [TestCase("FL", 0f)]
        [TestCase("vs1 ", 0.4f)]
        [TestCase("I3", 1f)]
        public void Build_ClarityGrade_ExactGradesGiveBar(string grade, float position)
        {
            var tile = GemDetailsContent.Build(Diamond(clarity: grade)).Clarity;
            Assert.That(tile.Bar.Value.Position, Is.EqualTo(position).Within(1e-6f));
        }

        [TestCase("VS")]
        [TestCase("Eye-clean")]
        [TestCase("")]
        public void Build_ClarityGrade_InexactGivesTextWithoutBar(string grade)
        {
            var tile = GemDetailsContent.Build(Diamond(clarity: grade)).Clarity;
            Assert.That(tile.HasBar, Is.False);
            Assert.That(tile.Text, Is.EqualTo(grade));
        }

        [TestCase("D", 0f, "D · Colorless")]
        [TestCase("z", 1f, "Z · Light")]
        [TestCase(" g ", 3f / 22f, "G · Near colorless")]
        public void Build_ColorGrade_BarFollowsColorGradeScale(
            string grade, float position, string text)
        {
            var tile = GemDetailsContent.Build(Diamond(colorGrade: grade)).Color;
            Assert.That(tile.Bar.Value.Position, Is.EqualTo(position).Within(1e-6f));
            Assert.That(tile.Text, Is.EqualTo(text));
        }

        [Test]
        public void Build_UnknownColorGrade_ShowsGradeWithoutBar()
        {
            var tile = GemDetailsContent.Build(Diamond(colorGrade: "A")).Color;
            Assert.That(tile.HasBar, Is.False);
            Assert.That(tile.Text, Is.EqualTo("A"));
        }

        [Test]
        public void ToPlainText_Diamond_HeadlineSummaryPriceThenOneLinePerTile()
        {
            Assert.That(GemDetailsContent.Build(Diamond()).ToPlainText().Split('\n'),
                Is.EqualTo(new[]
                {
                    "0.5 ct Round Diamond", "F · VS1 · Excellent cut", "฿52,000",
                    "Cut: Round cut · Excellent", "Color: F · Colorless",
                    "Clarity: VS1 (minor inclusions at 10x)", "Carat: 0.5 ct",
                }));
        }

        [Test]
        public void Build_EveryCatalogEntry_FourTilesWithTextAndDiamondOnlyBars()
        {
            var entries = AssetDatabase.FindAssets(
                    "t:GemCatalogEntry", new[] { "Assets/Data/GemCatalog" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GemCatalogEntry>).ToArray();
            Assert.That(entries.Length, Is.EqualTo(9));
            foreach (var entry in entries)
            {
                var content = GemDetailsContent.Build(new GemDetails(
                    entry.GemName, entry.Key, entry.Carat, entry.Clarity, entry.PriceBaht,
                    entry.ColorQuality, entry.ColorGrade, entry.CutGrade,
                    entry.ClarityExplanation));
                var tiles = new[] { content.Cut, content.Color, content.Clarity, content.Carat };
                Assert.That(tiles.Select(t => t.Text), Has.None.Empty, entry.name);
                Assert.That(content.Headline, Is.Not.Empty, entry.name);
                bool isDiamond = entry.ColorGrade.Length > 0;
                Assert.That(content.Color.HasBar, Is.EqualTo(isDiamond), entry.name);
                Assert.That(content.Cut.HasBar, Is.EqualTo(isDiamond), entry.name);
            }
        }
    }
}
