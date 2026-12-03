using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class ColorGradeScaleTests
    {
        [Test]
        public void TryPosition_DIsZero_ZIsOne_FIsInBetween()
        {
            Assert.That(ColorGradeScale.TryPosition("D", out var d), Is.True);
            Assert.That(d, Is.EqualTo(0f));
            Assert.That(ColorGradeScale.TryPosition("Z", out var z), Is.True);
            Assert.That(z, Is.EqualTo(1f));
            Assert.That(ColorGradeScale.TryPosition("F", out var f), Is.True);
            Assert.That(f, Is.EqualTo(2f / 22f).Within(1e-6f));
        }

        [Test]
        public void TryPosition_LowerCase_ReadsAsUpper()
        {
            Assert.That(ColorGradeScale.TryPosition("m", out var m), Is.True);
            Assert.That(m, Is.EqualTo(9f / 22f).Within(1e-6f));
        }

        [Test]
        public void TryPosition_SurroundingSpaces_AreIgnored()
        {
            Assert.That(ColorGradeScale.TryPosition(" f ", out var f), Is.True);
            Assert.That(f, Is.EqualTo(2f / 22f).Within(1e-6f));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("A")]
        [TestCase("C")]
        [TestCase("1")]
        [TestCase(" ")]
        public void TryPosition_InvalidOrEmpty_IsFalse(string grade)
        {
            Assert.That(ColorGradeScale.TryPosition(grade, out _), Is.False);
        }

        [TestCase("D", "colorless")]
        [TestCase("F", "colorless")]
        [TestCase("G", "near colorless")]
        [TestCase("J", "near colorless")]
        [TestCase("K", "faint")]
        [TestCase("M", "faint")]
        [TestCase("N", "very light")]
        [TestCase("R", "very light")]
        [TestCase("S", "light")]
        [TestCase("Z", "light")]
        [TestCase("C", "ungrouped")]
        [TestCase("", "ungrouped")]
        [TestCase(null, "ungrouped")]
        public void Group_FollowsGiaNames(string grade, string group)
        {
            Assert.That(ColorGradeScale.Group(grade), Is.EqualTo(group));
        }
    }
}
