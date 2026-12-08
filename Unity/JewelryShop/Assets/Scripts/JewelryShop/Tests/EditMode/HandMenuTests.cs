using System.Collections.Generic;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    /// <summary>The Hand Menu rules (ADR-0026): tilt, dwell, release, Back.</summary>
    [TestFixture]
    public sealed class HandMenuTests
    {
        private const float Dwell = 0.15f;
        private int _leftPicks;
        private int _topPicks;
        private int _rightPicks;
        private HandMenu _menu;

        // Four positions: Back at the bottom, then clockwise: left, top, right.
        [SetUp]
        public void SetUp()
        {
            _leftPicks = _topPicks = _rightPicks = 0;
            _menu = new HandMenu(new List<HandMenuSlot>
            {
                new HandMenuSlot("Left", () => _leftPicks++),
                new HandMenuSlot("Top", () => _topPicks++),
                new HandMenuSlot("Right", () => _rightPicks++),
            }, HandMenuTuning.Default);
            _menu.Open();
        }

        // Holds the stick for the dwell and a little more.
        private void Hold(float x, float y) { _menu.Tick(x, y, Dwell); _menu.Tick(x, y, 0.01f); }

        private void Release() => _menu.Tick(0f, 0f, 0.016f);

        [Test]
        public void Layout_BackIsAtTheBottomAndTheRestSpreadEvenly()
        {
            Assert.That(_menu.SlotCount, Is.EqualTo(4));
            Assert.That(_menu.SlotAt(0).IsBack, Is.True);
            Assert.That(_menu.AngleOf(0), Is.EqualTo(180f).Within(0.01f));
            Assert.That(_menu.AngleOf(1), Is.EqualTo(270f).Within(0.01f)); // left
            Assert.That(_menu.AngleOf(2), Is.EqualTo(0f).Within(0.01f));   // top
            Assert.That(_menu.AngleOf(3), Is.EqualTo(90f).Within(0.01f));  // right
        }

        [Test]
        public void Tick_BelowThreshold_HighlightsNothing()
        {
            Hold(0f, 0.69f);
            Assert.That(_menu.Highlighted, Is.EqualTo(-1));
        }

        [Test]
        public void Tick_PastThresholdBeforeDwell_HighlightsNothing()
        {
            _menu.Tick(0f, 1f, Dwell - 0.05f);
            Assert.That(_menu.Highlighted, Is.EqualTo(-1));
        }

        [Test]
        public void Tick_PastThresholdForTheDwell_HighlightsThatSlot()
        {
            Hold(0f, 1f);
            Assert.That(_menu.Highlighted, Is.EqualTo(2));
            Hold(-1f, 0f);
            Assert.That(_menu.Highlighted, Is.EqualTo(1));
            Hold(1f, 0f);
            Assert.That(_menu.Highlighted, Is.EqualTo(3));
            Hold(0f, -1f);
            Assert.That(_menu.Highlighted, Is.EqualTo(0));
        }

        [Test]
        public void Tick_DwellIsSpreadOverSeveralFrames()
        {
            for (var i = 0; i < 9; i++) _menu.Tick(0f, 1f, 0.016f);
            Assert.That(_menu.Highlighted, Is.EqualTo(-1));
            _menu.Tick(0f, 1f, 0.016f);
            Assert.That(_menu.Highlighted, Is.EqualTo(2));
        }

        [Test]
        public void Release_OfAHighlightedSlot_SelectsIt()
        {
            Hold(0f, 1f);
            Release();
            Assert.That(_topPicks, Is.EqualTo(1));
            Assert.That(_leftPicks + _rightPicks, Is.EqualTo(0));
        }

        [Test]
        public void Release_AfterAFlickThroughASlot_SelectsNothing()
        {
            _menu.Tick(0f, 1f, 0.05f);
            Release();
            Assert.That(_topPicks, Is.EqualTo(0));
            Assert.That(_menu.IsOpen, Is.True);
        }

        [Test]
        public void Release_AfterMovingFromAHighlightIntoAnotherBeforeItsDwell_SelectsNothing()
        {
            Hold(0f, 1f);                     // Top highlighted
            _menu.Tick(1f, 0f, 0.05f);        // into Right, short of its dwell
            Release();
            Assert.That(_topPicks + _rightPicks, Is.EqualTo(0));
        }

        [Test]
        public void Release_ThroughTheBandBetweenCentreAndThreshold_StillSelectsTheHighlight()
        {
            Hold(0f, 1f);
            _menu.Tick(0f, 0.5f, 0.016f);
            Assert.That(_menu.Highlighted, Is.EqualTo(2));
            Release();
            Assert.That(_topPicks, Is.EqualTo(1));
        }

        [Test]
        public void Tick_StopsInTheBand_DoesNotSelect()
        {
            Hold(0f, 1f);
            _menu.Tick(0f, 0.4f, 0.016f);
            Assert.That(_topPicks, Is.EqualTo(0));
        }

        [Test]
        public void Tick_AfterASelection_HighlightIsCleared()
        {
            Hold(0f, 1f);
            Release();
            Assert.That(_menu.Highlighted, Is.EqualTo(-1));
        }

        [Test]
        public void Tuning_IsReadOnEveryTick()
        {
            _menu.Tuning = new HandMenuTuning(0.9f, 0.5f, 0.1f);
            Hold(0f, 0.8f);
            Assert.That(_menu.Highlighted, Is.EqualTo(-1));
            _menu.Tick(0f, 1f, 0.5f);
            Assert.That(_menu.Highlighted, Is.EqualTo(2));
        }

        [Test]
        public void Back_AtTheTopLevel_ClosesTheMenu()
        {
            Hold(0f, -1f);
            Release();
            Assert.That(_menu.IsOpen, Is.False);
        }

        [Test]
        public void Back_InASubmenu_PopsOneLevel()
        {
            var picked = 0;
            var menu = new HandMenu(new List<HandMenuSlot>
            {
                new HandMenuSlot("More", new List<HandMenuSlot>
                {
                    new HandMenuSlot("Deep", () => picked++),
                }),
            }, HandMenuTuning.Default);
            menu.Open();
            menu.Tick(0f, 1f, Dwell); menu.Tick(0f, 1f, 0.01f);   // "More" is the only slot, at the top
            menu.Tick(0f, 0f, 0.016f);
            Assert.That(menu.Depth, Is.EqualTo(1));
            Assert.That(menu.SlotAt(1).Label, Is.EqualTo("Deep"));

            menu.Tick(0f, -1f, Dwell); menu.Tick(0f, -1f, 0.01f);   // Back
            menu.Tick(0f, 0f, 0.016f);
            Assert.That(menu.Depth, Is.EqualTo(0));
            Assert.That(menu.IsOpen, Is.True);
            Assert.That(picked, Is.EqualTo(0));
        }

        [Test]
        public void Reopen_StartsAtTheTopLevel()
        {
            var menu = new HandMenu(new List<HandMenuSlot>
            {
                new HandMenuSlot("More", new List<HandMenuSlot> { new HandMenuSlot("Deep", () => { }) }),
            }, HandMenuTuning.Default);
            menu.Open();
            menu.Tick(0f, 1f, Dwell); menu.Tick(0f, 1f, 0.01f);
            menu.Tick(0f, 0f, 0.016f);
            Assert.That(menu.Depth, Is.EqualTo(1));
            menu.Close();
            menu.Open();
            Assert.That(menu.Depth, Is.EqualTo(0));
            Assert.That(menu.SlotAt(1).Label, Is.EqualTo("More"));
        }

        [Test]
        public void DisabledSlot_HighlightsButDoesNotSelect()
        {
            var picked = 0;
            var menu = new HandMenu(new List<HandMenuSlot>
            {
                new HandMenuSlot("Off", () => picked++, isEnabled: false, reason: "not yet"),
            }, HandMenuTuning.Default);
            menu.Open();
            menu.Tick(0f, 1f, Dwell); menu.Tick(0f, 1f, 0.01f);
            Assert.That(menu.Highlighted, Is.EqualTo(1));
            menu.Tick(0f, 0f, 0.016f);
            Assert.That(picked, Is.EqualTo(0));
            Assert.That(menu.IsOpen, Is.True);
        }

        [Test]
        public void Select_ALeafSlot_ClosesTheMenu()
        {
            Hold(-1f, 0f);
            Release();
            Assert.That(_menu.IsOpen, Is.False);
        }

        [Test]
        public void Select_ASlotMarkedCurrent_DoesNothing()
        {
            var picked = 0;
            var menu = new HandMenu(new List<HandMenuSlot>
            {
                new HandMenuSlot("Here", () => picked++, isCurrent: true),
            }, HandMenuTuning.Default);
            menu.Open();
            menu.Tick(0f, 1f, Dwell); menu.Tick(0f, 1f, 0.01f);
            menu.Tick(0f, 0f, 0.016f);
            Assert.That(picked, Is.EqualTo(0));
            Assert.That(menu.IsOpen, Is.True);
        }

        [Test]
        public void OpenAndClose_RaiseEventsOnceEach()
        {
            var menu = new HandMenu(new List<HandMenuSlot>(), HandMenuTuning.Default);
            int opened = 0, closed = 0;
            menu.Opened += () => opened++;
            menu.Closed += () => closed++;
            menu.Open(); menu.Open();
            menu.Close(); menu.Close();
            Assert.That(opened, Is.EqualTo(1));
            Assert.That(closed, Is.EqualTo(1));
        }

        [Test]
        public void Toggle_OpensThenCloses()
        {
            var menu = new HandMenu(new List<HandMenuSlot>(), HandMenuTuning.Default);
            menu.Toggle();
            Assert.That(menu.IsOpen, Is.True);
            menu.Toggle();
            Assert.That(menu.IsOpen, Is.False);
        }

        [Test]
        public void Tick_WhileClosed_DoesNothing()
        {
            _menu.Close();
            Hold(0f, 1f);
            Release();
            Assert.That(_topPicks, Is.EqualTo(0));
            Assert.That(_menu.Highlighted, Is.EqualTo(-1));
        }

        [Test]
        public void Close_ClearsTheHighlight()
        {
            Hold(0f, 1f);
            _menu.Close();
            _menu.Open();
            Assert.That(_menu.Highlighted, Is.EqualTo(-1));
        }

        [Test]
        public void Slot_IsData_LabelIconEnabledReason()
        {
            var slot = new HandMenuSlot("Home", () => { }, isEnabled: false, reason: "later", icon: "home");
            Assert.That(slot.Label, Is.EqualTo("Home"));
            Assert.That(slot.Icon, Is.EqualTo("home"));
            Assert.That(slot.IsEnabled, Is.False);
            Assert.That(slot.Reason, Is.EqualTo("later"));
            Assert.That(slot.Submenu, Is.Null);
        }

        // ---- Refresh: slots changed under the open menu (live Robot Status) ----

        private (HandMenu menu, List<HandMenuSlot> slots) LiveMenu()
        {
            var slots = new List<HandMenuSlot>
            {
                new HandMenuSlot("Left", () => _leftPicks++),
                new HandMenuSlot("Top", () => _topPicks++),
                new HandMenuSlot("Right", () => _rightPicks++),
            };
            var menu = new HandMenu(slots, HandMenuTuning.Default);
            menu.Open();
            return (menu, slots);
        }

        [Test]
        public void Refresh_SlotUnderTheStickUnchanged_KeepsTheHighlight()
        {
            var (menu, slots) = LiveMenu();
            menu.Tick(0f, 1f, Dwell);
            menu.Tick(0f, 1f, 0.01f);
            slots[0] = new HandMenuSlot("Left (step 2 of 3)", () => { });
            var version = menu.LevelVersion;

            menu.Refresh();
            menu.Tick(0f, 0f, 0.016f);

            Assert.That(menu.LevelVersion, Is.Not.EqualTo(version));
            Assert.That(_topPicks, Is.EqualTo(1));
        }

        [Test]
        public void Refresh_SlotUnderTheStickChanged_ClearsTheHighlight()
        {
            var (menu, slots) = LiveMenu();
            menu.Tick(0f, 1f, Dwell);
            menu.Tick(0f, 1f, 0.01f);
            slots[1] = new HandMenuSlot("Other", () => _rightPicks++);

            menu.Refresh();
            menu.Tick(0f, 0f, 0.016f);

            Assert.That(menu.Highlighted, Is.EqualTo(-1));
            Assert.That(_topPicks + _rightPicks, Is.EqualTo(0));
        }

        [Test]
        public void Refresh_SlotCountChanged_ClearsTheHighlight()
        {
            var (menu, slots) = LiveMenu();
            menu.Tick(0f, 1f, Dwell);
            menu.Tick(0f, 1f, 0.01f);
            slots.Add(new HandMenuSlot("Extra", () => { }));

            menu.Refresh();

            Assert.That(menu.Highlighted, Is.EqualTo(-1));
        }

        [Test]
        public void Refresh_MidDwell_KeepsTheDwellRunning()
        {
            var (menu, _) = LiveMenu();
            menu.Tick(0f, 1f, Dwell - 0.05f);

            menu.Refresh();
            menu.Tick(0f, 1f, 0.06f);

            Assert.That(menu.Highlighted, Is.EqualTo(2));
        }
    }
}
