using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    /// <summary>Only what the Hand Menu switched off is switched back on.</summary>
    [TestFixture]
    public sealed class DisableLatchTests
    {
        [Test]
        public void ShouldDisable_WhenEnabled_IsTrueAndRestoreFollows()
        {
            var latch = new DisableLatch();
            Assert.That(latch.ShouldDisable(true), Is.True);
            Assert.That(latch.ShouldRestore(), Is.True);
        }

        [Test]
        public void ShouldDisable_WhenAlreadyOff_IsFalseAndNothingIsRestored()
        {
            var latch = new DisableLatch();
            Assert.That(latch.ShouldDisable(false), Is.False);
            Assert.That(latch.ShouldRestore(), Is.False);
        }

        [Test]
        public void ShouldRestore_Twice_IsTrueOnlyOnce()
        {
            var latch = new DisableLatch();
            latch.ShouldDisable(true);
            latch.ShouldRestore();
            Assert.That(latch.ShouldRestore(), Is.False);
        }

        [Test]
        public void ShouldDisable_WhileAlreadyDisabledByUs_IsFalse()
        {
            var latch = new DisableLatch();
            latch.ShouldDisable(true);
            Assert.That(latch.ShouldDisable(false), Is.False);
            Assert.That(latch.ShouldRestore(), Is.True);
        }

        [Test]
        public void ShouldRestore_WithoutADisable_IsFalse()
        {
            Assert.That(new DisableLatch().ShouldRestore(), Is.False);
        }
    }
}
