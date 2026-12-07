using System.Linq;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class GradeScaleTests
    {
        private static readonly GradeScale[] All =
            { GradeScale.Cut, GradeScale.Color, GradeScale.Clarity, GradeScale.ColoredClarity };

        [Test]
        public void Steps_EveryScale_RunWorstToBest()
        {
            Assert.That(GradeScale.Cut.Steps,
                Is.EqualTo(new[] { "Poor", "Fair", "Good", "Very Good", "Excellent" }));
            Assert.That(GradeScale.Color.Steps,
                Is.EqualTo(new[] { "K", "J", "I", "H", "G", "F", "E", "D" }));
            Assert.That(GradeScale.Clarity.Steps, Is.EqualTo(new[]
                { "I3", "I2", "I1", "SI2", "SI1", "VS2", "VS1", "VVS2", "VVS1", "IF", "FL" }));
            Assert.That(GradeScale.ColoredClarity.Steps, Is.EqualTo(new[]
                { "Heavily included", "Moderately", "Slightly", "Eye-clean" }));
        }

        [Test]
        public void Labels_ColorStartsAtKOrLower_OthersAtTheirEnds()
        {
            Assert.That(GradeScale.Color.StartLabel, Is.EqualTo("K or lower"));
            Assert.That(GradeScale.Color.EndLabel, Is.EqualTo("D"));
            Assert.That(GradeScale.Clarity.StartLabel, Is.EqualTo("I3"));
            Assert.That(GradeScale.Clarity.EndLabel, Is.EqualTo("FL"));
            Assert.That(GradeScale.ColoredClarity.EndLabel, Is.EqualTo("Eye-clean"));
        }

        [Test]
        public void Sentence_EveryStepOfEveryScale_HasOneDistinctSentence()
        {
            foreach (var scale in All)
            {
                var sentences = Enumerable.Range(0, scale.Steps.Length)
                    .Select(scale.Sentence).ToArray();
                Assert.That(sentences, Has.None.Null.Or.Empty);
                Assert.That(sentences.Distinct().Count(), Is.EqualTo(sentences.Length));
            }
            Assert.That(GradeScale.ColorBelowKSentence, Is.Not.Empty);
        }

        // 8 mm text over about 108 mm holds about 27 characters a line: keep every sentence
        // to two lines so the panel fits (spec #336).
        [Test]
        public void Sentence_EveryStep_FitsTwoLines()
        {
            foreach (var scale in All)
                for (int i = 0; i < scale.Steps.Length; i++)
                    Assert.That(scale.Sentence(i).Length, Is.LessThanOrEqualTo(52),
                        scale.Steps[i]);
            Assert.That(GradeScale.ColorBelowKSentence.Length, Is.LessThanOrEqualTo(52));
        }

        [Test]
        public void Sentence_NamedExamples_MatchTheTicket()
        {
            Assert.That(GradeScale.Cut.Sentence(GradeScale.Cut.IndexOf("Excellent")),
                Is.EqualTo("Cut to the top standard, so it sparkles fully."));
            Assert.That(GradeScale.Color.Sentence(GradeScale.Color.IndexOf("F")),
                Is.EqualTo("Looks completely white."));
            Assert.That(GradeScale.Clarity.Sentence(GradeScale.Clarity.IndexOf("VS1")),
                Is.EqualTo("Clean to your eye; tiny marks only under a loupe."));
            Assert.That(GradeScale.ColoredClarity.Sentence(
                    GradeScale.ColoredClarity.IndexOf("Eye-clean")),
                Is.EqualTo("Nothing you can see without a loupe."));
        }

        [TestCase(" very good ", 3)]
        [TestCase("POOR", 0)]
        [TestCase("nope", -1)]
        [TestCase("", -1)]
        [TestCase(null, -1)]
        public void IndexOf_Cut_IgnoresCaseAndSpaces(string grade, int index)
        {
            Assert.That(GradeScale.Cut.IndexOf(grade), Is.EqualTo(index));
        }

        [TestCase("Slightly included", 2)]
        [TestCase("Slightly", 2)]
        [TestCase("heavily included", 0)]
        [TestCase("Moderately included", 1)]
        [TestCase("VVS", -1)]
        public void IndexOf_ColoredClarity_AcceptsTheCatalogWords(string grade, int index)
        {
            Assert.That(GradeScale.ColoredClarity.IndexOf(grade), Is.EqualTo(index));
        }

        [TestCase(50f, 20f, 0f, 100f, 40f)]   // centred over its dot
        [TestCase(5f, 20f, 0f, 100f, 0f)]     // near the left end: aligned left
        [TestCase(98f, 20f, 0f, 100f, 80f)]   // near the right end: aligned right
        [TestCase(50f, 150f, 0f, 100f, 0f)]   // wider than the row: starts at the left
        public void TagLeft_StaysInsideTheRow(float dotX, float width, float min, float max,
            float left)
        {
            Assert.That(GradeTagLayout.TagLeft(dotX, width, min, max), Is.EqualTo(left));
        }
    }
}
