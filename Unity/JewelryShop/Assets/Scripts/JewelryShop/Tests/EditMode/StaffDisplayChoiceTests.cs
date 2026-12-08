using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public sealed class StaffDisplayChoiceTests
    {
        [TestCase(StaffDisplayMode.Windowed, "Windowed")]
        [TestCase(StaffDisplayMode.BorderlessFullscreen, "Borderless Fullscreen")]
        public void Label_Mode_ReadsPlain(StaffDisplayMode mode, string expected)
        {
            Assert.That(StaffDisplayChoice.Label(mode), Is.EqualTo(expected));
        }

        [TestCase(StaffDisplayMode.Windowed)]
        [TestCase(StaffDisplayMode.BorderlessFullscreen)]
        public void Save_ThenTryParse_RoundTrips(StaffDisplayMode mode)
        {
            Assert.That(StaffDisplayChoice.TryParse(StaffDisplayChoice.Save(mode), out var back),
                Is.True);
            Assert.That(back, Is.EqualTo(mode));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("Exclusive")]
        public void TryParse_NothingSavedOrUnknown_IsFalse(string saved)
        {
            Assert.That(StaffDisplayChoice.TryParse(saved, out _), Is.False);
        }

        [TestCase(true, StaffDisplayMode.Windowed)]
        [TestCase(false, StaffDisplayMode.BorderlessFullscreen)]
        public void FromIsWindowed_ScreenState_PicksTheMode(bool isWindowed,
            StaffDisplayMode expected)
        {
            Assert.That(StaffDisplayChoice.FromIsWindowed(isWindowed), Is.EqualTo(expected));
        }

        [TestCase(1920, 1080, 1536, 864)]
        [TestCase(2560, 1440, 2048, 1152)]
        [TestCase(1366, 768, 1092, 614)]
        public void WindowedSize_Display_TakesFourFifthsEvenNumbers(int width, int height,
            int expectedWidth, int expectedHeight)
        {
            var (w, h) = StaffDisplayChoice.WindowedSize(width, height);
            Assert.That(w, Is.EqualTo(expectedWidth));
            Assert.That(h, Is.EqualTo(expectedHeight));
        }

        [Test]
        public void WindowedSize_TinyDisplay_KeepsAUsableMinimum()
        {
            var (w, h) = StaffDisplayChoice.WindowedSize(640, 480);
            Assert.That(w, Is.GreaterThanOrEqualTo(800));
            Assert.That(h, Is.GreaterThanOrEqualTo(600));
        }
    }
}
