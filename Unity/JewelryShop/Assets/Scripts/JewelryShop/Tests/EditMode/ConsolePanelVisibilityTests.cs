using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class ConsolePanelVisibilityTests
    {
        private ConsolePanelVisibility _panels;

        [SetUp] public void SetUp() => _panels = new ConsolePanelVisibility();

        private void AssertShown(bool order, bool header, bool operatorPanel, bool call)
        {
            Assert.That(_panels.IsOrderPanelVisible, Is.EqualTo(order), "Order Panel");
            Assert.That(_panels.IsHeaderVisible, Is.EqualTo(header), "Header");
            Assert.That(_panels.IsOperatorPanelVisible, Is.EqualTo(operatorPanel),
                "Operator Panel");
            Assert.That(_panels.IsCallPanelVisible, Is.EqualTo(call), "Call Panel");
        }

        [Test]
        public void Start_EverythingShown_CaptionShownHintHidden()
        {
            AssertShown(true, true, true, true);
            Assert.That(_panels.IsPreviewCaptionVisible, Is.True);
            Assert.That(_panels.IsTabHintVisible, Is.False);
        }

        [Test]
        public void Z_HidesThenShowsOnlyTheOrderPanel()
        {
            _panels.ToggleOrderPanel();
            AssertShown(false, true, true, true);
            _panels.ToggleOrderPanel();
            AssertShown(true, true, true, true);
        }

        [Test]
        public void X_HidesThenShowsOnlyTheHeader()
        {
            _panels.ToggleHeader();
            AssertShown(true, false, true, true);
            _panels.ToggleHeader();
            AssertShown(true, true, true, true);
        }

        [Test]
        public void C_HidesThenShowsOnlyTheOperatorPanel()
        {
            _panels.ToggleOperatorPanel();
            AssertShown(true, true, false, true);
            _panels.ToggleOperatorPanel();
            AssertShown(true, true, true, true);
        }

        [Test]
        public void ZXC_NeverChangeTheCallPanel()
        {
            _panels.ToggleOrderPanel();
            _panels.ToggleHeader();
            _panels.ToggleOperatorPanel();
            Assert.That(_panels.IsCallPanelVisible, Is.True);
        }

        [Test]
        public void Tab_FromAllShown_HidesEverythingCallPanelIncluded()
        {
            _panels.ToggleAll();
            AssertShown(false, false, false, false);
        }

        [Test]
        public void Tab_Mixed_HidesTheRest()
        {
            _panels.ToggleOrderPanel();
            _panels.ToggleAll();
            AssertShown(false, false, false, false);
        }

        [Test]
        public void Tab_OnlyTheCallPanelChosen_StillHidesIt()
        {
            _panels.ToggleOrderPanel();
            _panels.ToggleHeader();
            _panels.ToggleOperatorPanel();
            _panels.ToggleAll();
            AssertShown(false, false, false, false);
        }

        [Test]
        public void Tab_FromAllHidden_ShowsEverything()
        {
            _panels.ToggleAll();
            _panels.ToggleAll();
            AssertShown(true, true, true, true);
        }

        [Test]
        public void Z_AfterTab_ShowsOnlyTheOrderPanel()
        {
            _panels.ToggleAll();
            _panels.ToggleOrderPanel();
            AssertShown(true, false, false, false);
        }

        [Test]
        public void Tab_DecidesFromTheChosenState_NotFromWhatShowsOnItsOwn()
        {
            _panels.ToggleAll();
            _panels.SetIncoming(true);
            Assert.That(_panels.IsCallPanelVisible, Is.True);
            _panels.ToggleAll();
            _panels.SetIncoming(false);
            AssertShown(true, true, true, true);
        }

        [Test]
        public void Link_NeverUp_HiddenHeaderStaysHidden()
        {
            _panels.ToggleHeader();
            _panels.SetLinkConnected(false);
            Assert.That(_panels.IsHeaderVisible, Is.False);
        }

        [Test]
        public void Link_UpThenLost_HeaderShowsOnItsOwn()
        {
            _panels.ToggleHeader();
            _panels.SetLinkConnected(true);
            Assert.That(_panels.IsHeaderVisible, Is.False);
            _panels.SetLinkConnected(false);
            Assert.That(_panels.IsHeaderVisible, Is.True);
        }

        [Test]
        public void Link_Regained_HeaderReturnsToTheChoice()
        {
            _panels.ToggleHeader();
            _panels.SetLinkConnected(true);
            _panels.SetLinkConnected(false);
            _panels.SetLinkConnected(true);
            Assert.That(_panels.IsHeaderVisible, Is.False);
        }

        [Test]
        public void Link_Lost_OnlyTheHeaderShows()
        {
            _panels.ToggleAll();
            _panels.SetLinkConnected(true);
            _panels.SetLinkConnected(false);
            AssertShown(false, true, false, false);
        }

        [Test]
        public void Incoming_HiddenCallPanelShowsAloneThenHidesAgain()
        {
            _panels.ToggleAll();
            _panels.SetIncoming(true);
            AssertShown(false, false, false, true);
            _panels.SetIncoming(false);
            AssertShown(false, false, false, false);
        }

        [Test]
        public void Link_Lost_XHidesTheHeader()
        {
            _panels.ToggleHeader();
            _panels.SetLinkConnected(true);
            _panels.SetLinkConnected(false);
            _panels.ToggleHeader();
            Assert.That(_panels.IsHeaderVisible, Is.False);
            _panels.SetLinkConnected(false);
            Assert.That(_panels.IsHeaderVisible, Is.False, "still lost: stays hidden");
        }

        [Test]
        public void Link_Lost_ChosenHeader_XHidesIt()
        {
            _panels.SetLinkConnected(true);
            _panels.SetLinkConnected(false);
            _panels.ToggleHeader();
            Assert.That(_panels.IsHeaderVisible, Is.False);
            _panels.ToggleHeader();
            Assert.That(_panels.IsHeaderVisible, Is.True);
        }

        [Test]
        public void Link_LostAgainAfterX_HeaderShowsAgain()
        {
            _panels.ToggleHeader();
            _panels.SetLinkConnected(true);
            _panels.SetLinkConnected(false);
            _panels.ToggleHeader();
            _panels.SetLinkConnected(true);
            _panels.SetLinkConnected(false);
            Assert.That(_panels.IsHeaderVisible, Is.True);
        }

        [Test]
        public void CallPanelKeysPressedWhileIncoming_TakeEffectWhenTheCallEnds()
        {
            _panels.SetIncoming(true);
            _panels.ToggleAll();
            Assert.That(_panels.IsCallPanelVisible, Is.True);
            _panels.SetIncoming(false);
            AssertShown(false, false, false, false);
        }

        [Test]
        public void Caption_HiddenAndHintShown_OnlyWhenAllThreeConsolePanelsAreChosenHidden()
        {
            _panels.ToggleOrderPanel();
            _panels.ToggleHeader();
            Assert.That(_panels.IsTabHintVisible, Is.False);
            Assert.That(_panels.IsPreviewCaptionVisible, Is.True);
            _panels.ToggleOperatorPanel();
            Assert.That(_panels.IsTabHintVisible, Is.True);
            Assert.That(_panels.IsPreviewCaptionVisible, Is.False);
        }

        [Test]
        public void Caption_ByTab_HiddenAndHintShown()
        {
            _panels.ToggleAll();
            Assert.That(_panels.IsTabHintVisible, Is.True);
            Assert.That(_panels.IsPreviewCaptionVisible, Is.False);
        }

        [Test]
        public void Caption_PanelsShowingOnTheirOwn_DoNotChangeIt()
        {
            _panels.ToggleAll();
            _panels.SetLinkConnected(true);
            _panels.SetLinkConnected(false);
            _panels.SetIncoming(true);
            Assert.That(_panels.IsTabHintVisible, Is.True);
            Assert.That(_panels.IsPreviewCaptionVisible, Is.False);
        }

        [Test]
        public void Texts_UseTheKeyNamesTheyAreGiven()
        {
            Assert.That(ConsolePanelVisibility.TabHintText("TAB"), Does.Contain("TAB"));
            var list = ConsolePanelVisibility.KeyListText("Q", "W", "E", "R");
            Assert.That(list, Does.Contain("Q  Order Panel"));
            Assert.That(list, Does.Contain("W  Header"));
            Assert.That(list, Does.Contain("E  Operator Panel"));
            Assert.That(list, Does.Contain("R  All panels"));
        }
    }
}
