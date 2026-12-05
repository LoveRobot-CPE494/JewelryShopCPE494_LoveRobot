using System;
using System.Linq;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class CertificateContentTests
    {
        private static readonly DateTime s_date = new DateTime(2026, 12, 6);

        private static GemDetails Diamond() =>
            new GemDetails("Round Diamond", new GemKey(GemCut.Round, GemColor.Clear), 0.5f,
                "VS1", 52000, "", "F", "Excellent", "minor inclusions at 10x");

        private static GemDetails BlueSapphire() =>
            new GemDetails("Blue Sapphire", new GemKey(GemCut.Emerald, GemColor.Blue), 1.15f,
                "VVS", 38500, "Royal blue", "", "", "minute inclusions at 10x");

        [Test]
        public void Build_Diamond_HasColorGradeAndCutGradeLines()
        {
            var lines = CertificateContent.Build(Diamond(), s_date).Lines;

            Assert.That(lines, Does.Contain("Gem: Round Diamond"));
            Assert.That(lines, Does.Contain("Carat: 0.5 ct"));
            Assert.That(lines, Does.Contain("Color: F · Colorless"));
            Assert.That(lines, Does.Contain("Clarity: VS1"));
            Assert.That(lines, Does.Contain("Cut Grade: Excellent"));
        }

        [Test]
        public void Build_ColoredGem_HasColorInWordsAndNoCutGrade()
        {
            var lines = CertificateContent.Build(BlueSapphire(), s_date).Lines;

            Assert.That(lines, Does.Contain("Color: Royal blue"));
            Assert.That(lines.Any(l => l.StartsWith("Cut Grade")), Is.False);
        }

        [Test]
        public void ToPlainText_HasInstituteSignatureAndDate()
        {
            var text = CertificateContent.Build(Diamond(), s_date).ToPlainText();

            Assert.That(text, Does.Contain("LoveRobot Gemological Institute of Vibes"));
            Assert.That(text, Does.Contain("Certified by the Gem Gods"));
            Assert.That(text, Does.Contain("6 December 2026"));
        }

        [TestCase("GIA")]
        [TestCase("IGI")]
        [TestCase("AGS")]
        [TestCase("HRD")]
        public void ToPlainText_NamesNoRealLab(string lab)
        {
            Assert.That(CertificateContent.Build(Diamond(), s_date).ToPlainText(),
                Does.Not.Contain(lab));
            Assert.That(CertificateContent.Build(BlueSapphire(), s_date).ToPlainText(),
                Does.Not.Contain(lab));
        }
    }
}
