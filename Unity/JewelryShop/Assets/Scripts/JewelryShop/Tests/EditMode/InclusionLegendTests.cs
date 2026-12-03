using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class InclusionLegendTests
    {
        [Test]
        public void Line_NullOrEmpty_SaysNoInclusions()
        {
            Assert.That(InclusionLegend.Line(null), Is.EqualTo("No inclusions"));
            Assert.That(InclusionLegend.Line(new InclusionCount[0]), Is.EqualTo("No inclusions"));
        }

        [Test]
        public void Line_CountsOfZeroOrLess_AreLeftOut()
        {
            var counts = new[]
            {
                new InclusionCount(InclusionKind.Cloud, 0),
                new InclusionCount(InclusionKind.Needle, -2),
            };
            Assert.That(InclusionLegend.Line(counts), Is.EqualTo("No inclusions"));
        }

        [Test]
        public void Line_ManyPlural_OneSingular_KeepsCatalogOrder()
        {
            var counts = new[]
            {
                new InclusionCount(InclusionKind.Pinpoint, 6),
                new InclusionCount(InclusionKind.Needle, 1),
            };
            Assert.That(InclusionLegend.Line(counts), Is.EqualTo("Inclusions: pinpoints, needle"));
        }

        [Test]
        public void Line_Silk_HasNoPlural()
        {
            var counts = new[] { new InclusionCount(InclusionKind.Silk, 5) };
            Assert.That(InclusionLegend.Line(counts), Is.EqualTo("Inclusions: silk"));
        }

        [Test]
        public void Line_FeatherAndCloud_Pluralize()
        {
            var counts = new[]
            {
                new InclusionCount(InclusionKind.Feather, 2),
                new InclusionCount(InclusionKind.Cloud, 3),
            };
            Assert.That(InclusionLegend.Line(counts), Is.EqualTo("Inclusions: feathers, clouds"));
        }
    }
}
