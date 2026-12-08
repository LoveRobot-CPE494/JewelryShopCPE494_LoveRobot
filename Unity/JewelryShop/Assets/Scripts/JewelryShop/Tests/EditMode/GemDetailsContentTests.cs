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
                clarity, 52000, "", colorGrade, cutGrade, "minor inclusions at 10x",
                "Diamond (carbon)", "10", "Untreated", "Botswana");

        private static GemDetails Emerald() =>
            new GemDetails("Emerald", new GemKey(GemCut.Emerald, GemColor.Green), 1.3f,
                "Slightly included", 49000, "Vivid green", "", "", "",
                "Beryl", "7.5\u20138", "Oiled (minor)", "Colombia");

        [Test]
        public void Build_Diamond_HeadlineInfoAndPrice()
        {
            var content = GemDetailsContent.Build(Diamond());
            Assert.That(content.Headline, Is.EqualTo("0.5 ct Round Diamond"));
            Assert.That(content.Info, Is.EqualTo(
                "Diamond (carbon) · Mohs 10 · Untreated · from Botswana"));
            Assert.That(content.Price, Is.EqualTo("\u0e3f52,000"));
        }

        [Test]
        public void Build_Emerald_InfoLineMatchesTheTicket()
        {
            Assert.That(GemDetailsContent.Build(Emerald()).Info, Is.EqualTo(
                "Beryl \u00b7 Mohs 7.5\u20138 \u00b7 Oiled (minor) \u00b7 from Colombia"));
        }

        [Test]
        public void Build_NoSpeciesData_InfoLeavesPartsOut()
        {
            var details = new GemDetails(
                "X", new GemKey(GemCut.Round, GemColor.Red), 1f, "VS1", 1, species: "Corundum");
            Assert.That(GemDetailsContent.Build(details).Info, Is.EqualTo("Corundum"));
        }

        [Test]
        public void Build_Diamond_CutRowHasScaleAtExcellent()
        {
            var row = GemDetailsContent.Build(Diamond()).Cut;
            Assert.That(row.Label, Is.EqualTo("Cut"));
            Assert.That(row.Grade, Is.EqualTo("Round cut \u00b7 Excellent"));
            Assert.That(row.Sentence,
                Is.EqualTo("Cut to the top standard, so it sparkles fully."));
            Assert.That(row.Scale, Is.SameAs(GradeScale.Cut));
            Assert.That(row.Step, Is.EqualTo(4));
            Assert.That(row.Tag, Is.EqualTo("Excellent"));
        }

        [Test]
        public void Build_Diamond_ColorRowSitsOnItsLetter()
        {
            var row = GemDetailsContent.Build(Diamond()).Color;
            Assert.That(row.Grade, Is.EqualTo("F \u00b7 Colorless"));
            Assert.That(row.Sentence, Is.EqualTo("Looks completely white."));
            Assert.That(row.Scale, Is.SameAs(GradeScale.Color));
            Assert.That(row.Step, Is.EqualTo(5));
            Assert.That(row.Tag, Is.EqualTo("F"));
        }

        [TestCase("D", 7)]
        [TestCase(" k ", 0)]
        public void Build_ColorGradeDToK_StepFollowsTheScale(string grade, int step)
        {
            Assert.That(GemDetailsContent.Build(Diamond(colorGrade: grade)).Color.Step,
                Is.EqualTo(step));
        }

        [TestCase("L")]
        [TestCase("z")]
        public void Build_ColorGradeLToZ_SitsOnLeftmostDotAsKOrLower(string grade)
        {
            var row = GemDetailsContent.Build(Diamond(colorGrade: grade)).Color;
            Assert.That(row.Step, Is.EqualTo(0));
            Assert.That(row.Tag, Is.EqualTo("K or lower"));
            Assert.That(row.Sentence, Is.EqualTo(GradeScale.ColorBelowKSentence));
            Assert.That(row.Scale.StartLabel, Is.EqualTo("K or lower"));
        }

        [Test]
        public void Build_Diamond_ClarityRowRunsWorstToBest()
        {
            var row = GemDetailsContent.Build(Diamond()).Clarity;
            Assert.That(row.Grade, Is.EqualTo("VS1"));
            Assert.That(row.Sentence,
                Is.EqualTo("Clean to your eye; tiny marks only under a loupe."));
            Assert.That(row.Scale, Is.SameAs(GradeScale.Clarity));
            Assert.That(row.Step, Is.EqualTo(6));
            Assert.That(row.Tag, Is.EqualTo("VS1"));
        }

        [Test]
        public void Build_Emerald_ClarityUsesTheColoredScale()
        {
            var row = GemDetailsContent.Build(Emerald()).Clarity;
            Assert.That(row.Scale, Is.SameAs(GradeScale.ColoredClarity));
            Assert.That(row.Step, Is.EqualTo(2));
            Assert.That(row.Tag, Is.EqualTo("Slightly"));
            Assert.That(row.Grade, Is.EqualTo("Slightly included"));
        }

        [Test]
        public void Build_ColoredGem_CutAndColorRowsHaveNoScale()
        {
            var content = GemDetailsContent.Build(Emerald());
            Assert.That(content.Cut.HasScale, Is.False);
            Assert.That(content.Cut.Grade, Is.EqualTo("Emerald cut"));
            Assert.That(content.Cut.Sentence,
                Is.EqualTo("Long, stepped facets that show off the color."));
            Assert.That(content.Color.HasScale, Is.False);
            Assert.That(content.Color.Grade, Is.EqualTo("Vivid green"));
            Assert.That(content.Color.Sentence, Is.EqualTo("Looks vivid green in the light."));
        }

        [TestCase(0.5f, "Half a carat: 0.1 gram.")]
        [TestCase(1f, "1 carat: 0.2 gram.")]
        [TestCase(1.3f, "1.3 carats: 0.26 gram.")]
        [TestCase(2.4f, "2.4 carats: 0.48 gram.")]
        [TestCase(5f, "5 carats: 1 gram.")]
        [TestCase(6f, "6 carats: 1.2 grams.")]
        public void Build_Carat_SentenceIsComputedFromTheNumber(float carat, string sentence)
        {
            var details = new GemDetails(
                "X", new GemKey(GemCut.Round, GemColor.Red), carat, "VS1", 1);
            var row = GemDetailsContent.Build(details).Carat;
            Assert.That(row.Sentence, Is.EqualTo(sentence));
            Assert.That(row.HasScale, Is.False);
        }

        [Test]
        public void Build_Carat_GradeIsTwoDecimalsInvariant()
        {
            var details = new GemDetails(
                "X", new GemKey(GemCut.Round, GemColor.Red), 1.02f, "VS1", 1);
            Assert.That(GemDetailsContent.Build(details).Carat.Grade, Is.EqualTo("1.02 ct"));
        }

        [TestCase("VS")]
        [TestCase("")]
        public void Build_ClarityOnNoScale_ShowsTextWithoutScale(string grade)
        {
            var row = GemDetailsContent.Build(Diamond(clarity: grade)).Clarity;
            Assert.That(row.HasScale, Is.False);
            Assert.That(row.Grade, Is.EqualTo(grade));
        }

        [Test]
        public void Build_UnknownColorGrade_ShowsGradeWithoutScale()
        {
            var row = GemDetailsContent.Build(Diamond(colorGrade: "A")).Color;
            Assert.That(row.HasScale, Is.False);
            Assert.That(row.Grade, Is.EqualTo("A"));
        }

        [Test]
        public void Build_EmptyGrades_NoScalesNoError()
        {
            var details = new GemDetails(
                "Gem", new GemKey(GemCut.Round, GemColor.Red), 2f, null, 1);
            var content = GemDetailsContent.Build(details);
            Assert.That(content.Cut.HasScale || content.Color.HasScale
                || content.Clarity.HasScale, Is.False);
            Assert.That(content.Info, Is.EqualTo(""));
            Assert.That(content.Color.Grade, Is.EqualTo("Red"));
        }

        [Test]
        public void ToPlainText_Diamond_HeadlineInfoPriceThenOneLinePerRow()
        {
            var lines = GemDetailsContent.Build(Diamond()).ToPlainText().Split('\n');
            Assert.That(lines.Length, Is.EqualTo(7));
            Assert.That(lines[0], Is.EqualTo("0.5 ct Round Diamond"));
            Assert.That(lines[4],
                Is.EqualTo("Color: F \u00b7 Colorless (Looks completely white.)"));
        }

        [Test]
        public void Build_EveryCatalogEntry_FourRowsAndScalesWhereExpected()
        {
            var entries = AssetDatabase.FindAssets(
                    "t:GemCatalogEntry", new[] { "Assets/Data/GemCatalog" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GemCatalogEntry>).ToArray();
            Assert.That(entries.Length, Is.EqualTo(11));
            foreach (var entry in entries)
            {
                var content = GemDetailsContent.Build(new GemDetails(
                    entry.GemName, entry.Key, entry.Carat, entry.Clarity, entry.PriceBaht,
                    entry.ColorQuality, entry.ColorGrade, entry.CutGrade,
                    entry.ClarityExplanation, entry.Species, entry.Mohs, entry.Treatment,
                    entry.Origin));
                var rows = new[] { content.Cut, content.Color, content.Clarity, content.Carat };
                Assert.That(rows.Select(r => r.Grade), Has.None.Empty, entry.name);
                Assert.That(content.Headline, Is.Not.Empty, entry.name);
                Assert.That(content.Info, Does.Contain("Mohs"), entry.name);
                Assert.That(content.Clarity.HasScale, Is.True, entry.name);
                bool isDiamond = entry.ColorGrade.Length > 0;
                Assert.That(content.Color.HasScale, Is.EqualTo(isDiamond), entry.name);
                Assert.That(content.Cut.HasScale, Is.EqualTo(isDiamond), entry.name);
                Assert.That(content.Carat.HasScale, Is.False, entry.name);
            }
        }
    }
}
