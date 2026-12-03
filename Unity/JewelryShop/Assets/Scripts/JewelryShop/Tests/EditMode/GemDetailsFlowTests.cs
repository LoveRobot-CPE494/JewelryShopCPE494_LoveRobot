using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class GemDetailsFlowTests
    {
        private static GemDetails Ruby() =>
            new GemDetails(
                "Ruby", new GemKey(GemCut.Round, GemColor.Red), 1.2f, "VS1", "Myanmar", 45000);

        private static GemDetails Emerald() =>
            new GemDetails(
                "Emerald", new GemKey(GemCut.Emerald, GemColor.Green), 2f, "VVS2", "Colombia", 80000);

        private GemDetailsFlow _flow;
        private int _openedCount;
        private GemDetails _lastOpened;

        [SetUp]
        public void SetUp()
        {
            _flow = new GemDetailsFlow();
            _openedCount = 0;
            _flow.Opened += details => { _openedCount++; _lastOpened = details; };
        }

        [Test]
        public void Toggle_NothingHeld_StaysClosedAndRaisesNothing()
        {
            _flow.Toggle();
            Assert.IsFalse(_flow.IsOpen);
            Assert.AreEqual(0, _openedCount);
        }

        [Test]
        public void Toggle_GemHeld_OpensForThatEntryOnce()
        {
            _flow.Grabbed(Ruby());
            _flow.Toggle();
            Assert.IsTrue(_flow.IsOpen);
            Assert.AreEqual("Ruby", _flow.Shown.Name);
            Assert.AreEqual(1, _openedCount);
            Assert.AreEqual("Ruby", _lastOpened.Name);
        }

        [Test]
        public void Toggle_WhenOpen_Closes()
        {
            _flow.Grabbed(Ruby());
            _flow.Toggle();
            _flow.Toggle();
            Assert.IsFalse(_flow.IsOpen);
            Assert.AreEqual(1, _openedCount);
        }

        [Test]
        public void ZoneEntered_GemHeld_OpensForThatEntryOnce()
        {
            _flow.Grabbed(Ruby());
            _flow.ZoneEntered();
            _flow.ZoneEntered();
            Assert.IsTrue(_flow.IsOpen);
            Assert.AreEqual("Ruby", _flow.Shown.Name);
            Assert.AreEqual(1, _openedCount);
        }

        [Test]
        public void ZoneEntered_NothingHeld_StaysClosedAndRaisesNothing()
        {
            _flow.ZoneEntered();
            Assert.IsFalse(_flow.IsOpen);
            Assert.AreEqual(0, _openedCount);
        }

        [Test]
        public void ZoneLeft_WhenOpen_Closes()
        {
            _flow.Grabbed(Ruby());
            _flow.ZoneEntered();
            _flow.ZoneLeft();
            Assert.IsFalse(_flow.IsOpen);
        }

        [Test]
        public void ZoneEntered_AfterToggleClosed_OpensAgain()
        {
            _flow.Grabbed(Ruby());
            _flow.ZoneEntered();
            _flow.Toggle();
            _flow.ZoneEntered();
            Assert.IsTrue(_flow.IsOpen);
            Assert.AreEqual(2, _openedCount);
        }

        [Test]
        public void Toggle_OpenedByTheSimulator_StaysOpenUntilToggledAgain()
        {
            _flow.Grabbed(Ruby());
            _flow.Toggle();
            Assert.IsTrue(_flow.IsOpen);
            _flow.Toggle();
            Assert.IsFalse(_flow.IsOpen);
        }

        [Test]
        public void Released_WhenOpen_Closes()
        {
            _flow.Grabbed(Ruby());
            _flow.Toggle();
            _flow.Released();
            Assert.IsFalse(_flow.IsOpen);
        }

        [Test]
        public void Toggle_AfterRelease_DoesNotOpen()
        {
            _flow.Grabbed(Ruby());
            _flow.Released();
            _flow.Toggle();
            Assert.IsFalse(_flow.IsOpen);
        }

        [Test]
        public void Grabbed_SecondGem_StartsClosed()
        {
            _flow.Grabbed(Ruby());
            _flow.Toggle();
            _flow.Grabbed(Emerald());
            Assert.IsFalse(_flow.IsOpen);
        }

        [Test]
        public void Toggle_SecondGemHeld_ShowsThatEntryAndRaisesOpenedAgain()
        {
            _flow.Grabbed(Ruby());
            _flow.Toggle();
            _flow.Released();
            _flow.Grabbed(Emerald());
            _flow.Toggle();
            Assert.AreEqual("Emerald", _flow.Shown.Name);
            Assert.AreEqual(2, _openedCount);
            Assert.AreEqual("Emerald", _lastOpened.Name);
        }

        [Test]
        public void ShowsHint_NothingHeld_False()
        {
            Assert.IsFalse(_flow.ShowsHint);
        }

        [Test]
        public void ShowsHint_GrabBeforeFirstOpen_True()
        {
            _flow.Grabbed(Ruby());
            Assert.IsTrue(_flow.ShowsHint);
        }

        [Test]
        public void ShowsHint_PanelOpened_HidesAtOnce()
        {
            _flow.Grabbed(Ruby());
            _flow.Toggle();
            Assert.IsFalse(_flow.ShowsHint);
        }

        [Test]
        public void ShowsHint_Released_Hides()
        {
            _flow.Grabbed(Ruby());
            _flow.Released();
            Assert.IsFalse(_flow.ShowsHint);
        }

        [Test]
        public void ShowsHint_GrabAfterReleaseWithoutOpening_ShowsAgain()
        {
            _flow.Grabbed(Ruby());
            _flow.Released();
            _flow.Grabbed(Emerald());
            Assert.IsTrue(_flow.ShowsHint);
        }

        [Test]
        public void ShowsHint_AfterPanelOpenedOnce_NeverAgain()
        {
            _flow.Grabbed(Ruby());
            _flow.Toggle();
            _flow.Released();
            _flow.Grabbed(Emerald());
            Assert.IsFalse(_flow.ShowsHint);
        }

        [Test]
        public void Lines_Always_HoldNameThenFactsThenPrice()
        {
            Assert.AreEqual(new[]
            {
                "Ruby", "Cut: Round", "Color: Red", "Carat: 1.2", "Clarity: VS1",
                "Origin: Myanmar", "฿45,000",
            }, Ruby().Lines());
        }

        private static GemDetails Diamond() =>
            new GemDetails("Diamond", new GemKey(GemCut.Round, GemColor.Clear), 0.5f, "VS1",
                "Botswana", 52000, "", "F", "Excellent", "minor inclusions at 10x");

        private static GemDetails BlueSapphire() =>
            new GemDetails("Blue Sapphire", new GemKey(GemCut.Round, GemColor.Blue), 1.15f, "VVS",
                "Sri Lanka", 38500, "Royal blue", "", "", "minute inclusions at 10x");

        [Test]
        public void Lines_Diamond_ShowGradesAndClarityExplanationInOrder()
        {
            Assert.AreEqual(new[]
            {
                "Diamond", "Cut: Round", "Color: Clear", "Color Grade: F (colorless)",
                "Cut Grade: Excellent", "Carat: 0.5", "Clarity: VS1 (minor inclusions at 10x)",
                "Origin: Botswana", "฿52,000",
            }, Diamond().Lines());
        }

        [Test]
        public void Lines_ColoredGem_ShowColorQualityAndNoGrades()
        {
            var lines = BlueSapphire().Lines();
            Assert.AreEqual(new[]
            {
                "Blue Sapphire", "Cut: Round", "Color: Blue", "Color quality: Royal blue",
                "Carat: 1.15", "Clarity: VVS (minute inclusions at 10x)", "Origin: Sri Lanka",
                "฿38,500",
            }, lines);
            CollectionAssert.DoesNotContain(lines, "Cut Grade: Excellent");
            Assert.That(lines, Has.None.StartsWith("Color Grade"));
            Assert.That(lines, Has.None.StartsWith("Cut Grade"));
        }

        [TestCase("D", "colorless")]
        [TestCase("G", "near colorless")]
        [TestCase("K", "faint")]
        [TestCase("N", "very light")]
        [TestCase("Z", "light")]
        public void Lines_ColorGradeLetter_NamesItsGiaGroup(string letter, string group)
        {
            var details = new GemDetails("Diamond", new GemKey(GemCut.Round, GemColor.Clear), 1f,
                "VS1", "x", 1, "", letter);
            Assert.That(details.Lines(), Has.Member($"Color Grade: {letter} ({group})"));
        }
    }
}
