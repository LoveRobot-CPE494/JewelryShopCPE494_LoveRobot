using System.Collections.Generic;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class LoupeCalloutsTests
    {
        private static readonly InclusionVec3 Size = new InclusionVec3(2f, 4f, 6f);

        private static CutPart Part(string name, string line = "plain") =>
            new CutPart(name, line, new InclusionVec3(0.5f, -0.25f, 0f));

        private static PlacedInclusion Placed(InclusionKind kind, float x) =>
            new PlacedInclusion(kind, new InclusionVec3(x, 0f, 0f),
                new InclusionQuat(0f, 0f, 0f, 1f), new InclusionVec3(1f, 1f, 1f));

        [Test]
        public void Build_NoData_GivesNoCallouts()
        {
            Assert.That(LoupeCallouts.Build(null, null, Size, 6), Is.Empty);
            Assert.That(LoupeCallouts.Build(new CutPart[0], new PlacedInclusion[0], Size, 6),
                Is.Empty);
        }

        [Test]
        public void Build_PartsThenInclusionKinds_InOrder()
        {
            var list = LoupeCallouts.Build(new[] { Part("Table"), Part("Crown") },
                new[] { Placed(InclusionKind.Needle, 1f) }, Size, 6);
            Assert.That(list.Count, Is.EqualTo(3));
            Assert.That(list[0].Text, Is.EqualTo("Table\nplain"));
            Assert.That(list[1].Text, Is.EqualTo("Crown\nplain"));
            Assert.That(list[2].Text, Does.StartWith("Needle\n"));
        }

        [Test]
        public void Build_PartPoint_IsFractionTimesSize()
        {
            var point = LoupeCallouts.Build(new[] { Part("Table") }, null, Size, 6)[0].Point;
            Assert.That(point.X, Is.EqualTo(1f));
            Assert.That(point.Y, Is.EqualTo(-1f));
            Assert.That(point.Z, Is.EqualTo(0f));
        }

        [Test]
        public void Build_Cap_CutsOffTheTail()
        {
            var parts = new[] { Part("A"), Part("B"), Part("C") };
            var placed = new[] { Placed(InclusionKind.Needle, 0f) };
            Assert.That(LoupeCallouts.Build(parts, placed, Size, 2).Count, Is.EqualTo(2));
            Assert.That(LoupeCallouts.Build(parts, placed, Size, 0), Is.Empty);
        }

        [Test]
        public void Build_EmptyNameOrLine_IsSkippedAndDoesNotUseUpTheCap()
        {
            var parts = new[] { Part(""), Part("Table", ""), Part("  "), Part("Crown") };
            var list = LoupeCallouts.Build(parts, null, Size, 1);
            Assert.That(list.Count, Is.EqualTo(1));
            Assert.That(list[0].Text, Does.StartWith("Crown"));
        }

        [Test]
        public void Build_InclusionCallout_PointsAtAPlacedInclusionOfThatKind()
        {
            var placed = new[]
            {
                Placed(InclusionKind.Pinpoint, 1f), Placed(InclusionKind.Needle, 2f),
                Placed(InclusionKind.Pinpoint, 3f),
            };
            var list = LoupeCallouts.Build(null, placed, Size, 6);
            Assert.That(list.Count, Is.EqualTo(2), "one callout per kind");
            Assert.That(list[0].Point.X, Is.EqualTo(1f));
            Assert.That(list[0].Text, Does.StartWith("Pinpoint\n"));
            Assert.That(list[1].Point.X, Is.EqualTo(2f));
        }

        [Test]
        public void Build_InclusionDescriptionsWrapBetweenWords()
        {
            foreach (InclusionKind kind in System.Enum.GetValues(typeof(InclusionKind)))
            {
                var callout = LoupeCallouts.Build(null, new[] { Placed(kind, 0f) }, Size, 6)[0];
                Assert.That(callout.Text, Does.Contain("\n"));
            }

            var silk = LoupeCallouts.Build(null, new[] { Placed(InclusionKind.Silk, 0f) }, Size, 6)[0];
            Assert.That(silk.Text, Is.EqualTo("Silk\nfine fibers\nthat give the\nstone a soft\nsheen"));
        }
    }
}
