using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public sealed class KeyHelpTests
    {
        [Test]
        public void Rows_KnownAction_UsesItsReadableLabel()
        {
            var rows = KeyHelp.Rows(new[] { ("ReturnCard", new[] { "G" }) });

            Assert.That(rows[0].Label, Is.EqualTo("Return the Customer's card"));
            Assert.That(rows[0].Keys, Is.EqualTo("G"));
        }

        [Test]
        public void Rows_UnknownAction_FallsBackToTheActionName()
        {
            var rows = KeyHelp.Rows(new[] { ("BrandNewThing", new[] { "Q" }) });

            Assert.That(rows[0].Label, Is.EqualTo("BrandNewThing"));
        }

        [Test]
        public void Rows_SeveralActions_KeepTheirOrderAndIncludeTheToggle()
        {
            var rows = KeyHelp.Rows(new[]
            {
                ("Run", new[] { "LEFT SHIFT", "RIGHT SHIFT" }),
                ("KeyHelpToggle", new[] { "H" }),
                ("Move", new[] { "WASD" }),
            });

            Assert.That(rows.Count, Is.EqualTo(3));
            Assert.That(rows[0].Keys, Is.EqualTo("LEFT SHIFT / RIGHT SHIFT"));
            Assert.That(rows[1].Keys, Is.EqualTo("H"));
            Assert.That(rows[1].Label, Is.EqualTo("Show or hide this key list"));
            Assert.That(rows[2].Keys, Is.EqualTo("WASD"));
        }

        [Test]
        public void Rows_ActionWithNoKey_ShowsADash()
        {
            var rows = KeyHelp.Rows(new[] { ("Jump", new string[0]) });

            Assert.That(rows[0].Keys, Is.EqualTo("-"));
        }

        [Test]
        public void Text_TwoRows_PutsOneRowPerLine()
        {
            var rows = KeyHelp.Rows(new[]
            {
                ("Jump", new[] { "SPACE" }),
                ("NewAction", new[] { "Q" }),
            });

            Assert.That(KeyHelp.Text(rows),
                Is.EqualTo("<b>SPACE</b>   Jump\n<b>Q</b>   NewAction"));
        }

        [Test]
        public void HintText_ToggleKey_NamesIt()
        {
            Assert.That(KeyHelp.HintText("H"), Is.EqualTo("H: Keys"));
        }
    }
}
