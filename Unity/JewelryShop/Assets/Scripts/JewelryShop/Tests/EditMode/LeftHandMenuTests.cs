using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using JewelryShop.Core;
using NUnit.Framework;
using UnityEngine;

namespace JewelryShop.Tests
{
    /// <summary>
    /// The left Hand Menu, the Robot Panel (ADR-0026, #238): slots, enabling, rebuild, choices.
    /// </summary>
    [TestFixture]
    public sealed class LeftHandMenuTests
    {
        private const string Enabled =
            "\"mode\":\"enabled\",\"stop_latched\":false,\"running_preset\":null";

        private RobotPanel _panel;
        private TeleopChoices _choices;
        private List<byte[]> _sent;
        private LeftHandMenu _menu;
        private double _now;

        [SetUp]
        public void SetUp()
        {
            _panel = new RobotPanel();
            _choices = new TeleopChoices();
            _sent = new List<byte[]>();
            _menu = new LeftHandMenu(_panel, _choices, _sent.Add);
            _now = 0;
        }

        private static string Status(string modeAndLatch, string presets = null) =>
            "{\"type\":\"status\",\"error_id\":0,\"x\":300.0,\"y\":0.0,\"z\":50.0,\"r\":0.0," +
            "\"suction\":false,\"last_command\":\"\",\"result\":\"\",\"reason\":\"\"," +
            "\"presets\":"
                + (presets ?? "[{\"id\":1,\"name\":\"Square\",\"valid\":true,\"reason\":\"\"}]")
            + "," + modeAndLatch + "}";

        private void Apply(string modeAndLatch, string presets = null)
        {
            var packet = Encoding.UTF8.GetBytes(Status(modeAndLatch, presets));
            Assert.That(_panel.Apply(packet, _now), Is.True);
            _menu.Refresh(_now);
        }

        private HandMenuSlot Top(string label) => _menu.Root.Single(s => s.Label == label);

        private IReadOnlyList<HandMenuSlot> Sub(string label) => Top(label).Submenu;

        // ---- the exact contract bytes ----

        private static object Example(string name)
        {
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..",
                "Dobot", "contract", "teleop_examples.json"));
            Assert.That(JsonLite.TryParse(File.ReadAllText(path), out var root), Is.True);
            foreach (Dictionary<string, object> e in
                (List<object>)((Dictionary<string, object>)root)["commands"])
                if ((string)e["name"] == name) return e["message"];
            Assert.Fail("no contract example " + name);
            return null;
        }

        private static string Canon(object o)
        {
            if (o is Dictionary<string, object> d)
                return "{" + string.Join(",", d.OrderBy(k => k.Key, System.StringComparer.Ordinal)
                    .Select(k => k.Key + "=" + Canon(k.Value))) + "}";
            return o == null ? "null" : o.GetType().Name + ":" + o;
        }

        private void AssertSent(string example)
        {
            Assert.That(_sent, Has.Count.EqualTo(1));
            var text = Encoding.UTF8.GetString(_sent[0]);
            Assert.That(JsonLite.TryParse(text, out var actual), Is.True);
            Assert.That(Canon(actual), Is.EqualTo(Canon(Example(example))));
        }

        [TestCase("Enable", "enable")]
        [TestCase("Disable", "disable")]
        [TestCase("Clear Error", "clear_error")]
        [TestCase("Resume", "resume")]
        public void TopSlot_SendsExactlyTheContractMessage(string label, string example)
        {
            Apply(Enabled);
            Top(label).Action();

            AssertSent(example);
        }

        [Test]
        public void PresetSlot_SendsTheContractPresetMessage()
        {
            Apply(Enabled);
            Sub("Preset >")[0].Action();

            AssertSent("preset_1");
        }

        [Test]
        public void SpeedSlot_SendsTheContractSpeedMessage_AndRemembersTheChoice()
        {
            Apply(Enabled);
            Sub("Speed >").Single(s => s.Label == "30 %").Action();

            AssertSent("speed");
            Assert.That(_choices.SpeedPercent, Is.EqualTo(30));
        }

        [Test]
        public void ScaleSlot_SendsNothing_AndRemembersTheChoice()
        {
            Apply(Enabled);
            Sub("Scale >").Single(s => s.Label == "0.25x").Action();

            Assert.That(_sent, Is.Empty);
            Assert.That(_choices.Scale, Is.EqualTo(0.25f));
        }

        [Test]
        public void Layout_TopLevelAndChoices()
        {
            Apply(Enabled);

            Assert.That(_menu.Root.Select(s => s.Label), Is.EqualTo(new[]
                {
                    "Enable", "Disable", "Clear Error", "Resume", "Preset >", "Speed >", "Scale >",
                }));
            Assert.That(Sub("Speed >").Select(s => s.Label),
                Is.EqualTo(new[] { "10 %", "30 %", "50 %" }));
            Assert.That(Sub("Scale >").Select(s => s.Label),
                Is.EqualTo(new[] { "0.025x", "0.05x", "0.1x", "0.25x", "0.5x", "1x" }));
        }

        // ---- slots that would be refused are disabled ----

        [Test]
        public void NoStatusYet_MotionIsDisabledWithTheLinkReason()
        {
            _menu.Refresh(_now);

            var preset = Sub("Preset >")[0];
            Assert.That(preset.IsEnabled, Is.False);
            Assert.That(Top("Enable").IsEnabled, Is.True);
        }

        [Test]
        public void RobotDisabled_OnlyEnableIsOn()
        {
            Apply("\"mode\":\"disabled\",\"stop_latched\":false,\"running_preset\":null");

            Assert.That(Top("Enable").IsEnabled, Is.True);
            foreach (var label in new[] { "Disable", "Clear Error", "Resume" })
            {
                Assert.That(Top(label).IsEnabled, Is.False, label);
                Assert.That(Top(label).Reason, Is.Not.Empty, label);
            }
            Assert.That(Sub("Preset >")[0].IsEnabled, Is.False);
            Assert.That(Sub("Preset >")[0].Reason, Does.Contain("Enable"));
        }

        [Test]
        public void StopLatched_PresetIsOffWithReason_ResumeStaysOn()
        {
            Apply("\"mode\":\"enabled\",\"stop_latched\":true,\"running_preset\":null");

            Assert.That(Sub("Preset >")[0].IsEnabled, Is.False);
            Assert.That(Sub("Preset >")[0].Reason, Does.Contain("Resume"));
            Assert.That(Top("Resume").IsEnabled, Is.True);
        }

        [Test]
        public void ScaleSlots_AreAlwaysOn()
        {
            _menu.Refresh(_now);

            Assert.That(Sub("Scale >").All(s => s.IsEnabled), Is.True);
        }

        // ---- Presets ----

        [Test]
        public void InvalidPreset_IsGreyedOutWithItsReason()
        {
            Apply(Enabled, "[{\"id\":1,\"name\":\"Square\",\"valid\":true,\"reason\":\"\"}," +
                "{\"id\":2,\"name\":\"Far\",\"valid\":false,\"reason\":\"x out of reach\"}]");

            var far = Sub("Preset >")[1];
            Assert.That(far.Label, Is.EqualTo("Far"));
            Assert.That(far.IsEnabled, Is.False);
            Assert.That(far.Reason, Is.EqualTo("x out of reach"));
            Assert.That(Sub("Preset >")[0].IsEnabled, Is.True);
        }

        [Test]
        public void RunningPreset_ShowsStepNOfM_AndOthersWait()
        {
            Apply("\"mode\":\"enabled\",\"stop_latched\":false," +
                "\"running_preset\":{\"id\":1,\"step\":2,\"of\":5}",
                "[{\"id\":1,\"name\":\"Square\",\"valid\":true,\"reason\":\"\"}," +
                "{\"id\":2,\"name\":\"Other\",\"valid\":true,\"reason\":\"\"}]");

            var presets = Sub("Preset >");
            Assert.That(presets[0].Label, Is.EqualTo("Square (step 2 of 5)"));
            Assert.That(presets[1].IsEnabled, Is.False);
            Assert.That(presets[1].Reason, Is.EqualTo("Preset running"));
        }

        [Test]
        public void Refresh_RebuildsPresetsWhenTheListChanges_AndNotOtherwise()
        {
            Apply(Enabled);
            var submenu = Sub("Preset >");
            Assert.That(submenu, Has.Count.EqualTo(1));

            Assert.That(_menu.Refresh(_now), Is.False);

            Apply(Enabled, "[{\"id\":1,\"name\":\"Square\",\"valid\":true,\"reason\":\"\"}," +
                "{\"id\":3,\"name\":\"Wave\",\"valid\":true,\"reason\":\"\"}]");
            Assert.That(Sub("Preset >").Select(s => s.Label),
                Is.EqualTo(new[] { "Square", "Wave" }));
            Assert.That(ReferenceEquals(Sub("Preset >"), submenu), Is.True,
                "the menu's list is live");
        }

        [Test]
        public void Refresh_ReturnsTrueWhenTheLinkTimesOut()
        {
            Apply(Enabled);
            _now = RobotPanel.LinkTimeoutSeconds + 0.5;

            Assert.That(_menu.Refresh(_now), Is.True);
            Assert.That(Sub("Preset >")[0].IsEnabled, Is.False);
        }

        [Test]
        public void NoPresets_ShowsADisabledPlaceholder()
        {
            Apply(Enabled, "[]");

            Assert.That(Sub("Preset >").Single().IsEnabled, Is.False);
        }

        // ---- the menu model sees live changes ----

        [Test]
        public void HandMenu_Refresh_BumpsLevelVersion()
        {
            Apply(Enabled);
            var model = new HandMenu(_menu.Root, HandMenuTuning.Default);
            model.Open();
            var version = model.LevelVersion;

            model.Refresh();

            Assert.That(model.LevelVersion, Is.Not.EqualTo(version));
            Assert.That(model.Highlighted, Is.EqualTo(-1));
        }

        // ---- the choices ----

        [Test]
        public void Choices_StartAtOneTimesAndNoSpeed()
        {
            Assert.That(_choices.Scale, Is.EqualTo(1f));
            Assert.That(_choices.SpeedPercent, Is.Null);
        }

        [Test]
        public void Choices_RejectWhatIsNotOnOffer()
        {
            Assert.That(_choices.TrySetScale(2f), Is.False);
            Assert.That(_choices.TrySetScale(0.75f), Is.False);
            Assert.That(_choices.TrySetSpeed(100), Is.False);
            Assert.That(_choices.Scale, Is.EqualTo(1f));
            Assert.That(_choices.SpeedPercent, Is.Null);
        }

        [Test]
        public void Choices_PersistUntilChanged_AndMarkTheCurrentSlot()
        {
            Apply(Enabled);
            Sub("Scale >").Single(s => s.Label == "0.5x").Action();
            Sub("Speed >").Single(s => s.Label == "10 %").Action();
            Apply(Enabled, "[]");   // a new status changes nothing about the choices

            Assert.That(_choices.Scale, Is.EqualTo(0.5f));
            Assert.That(Sub("Scale >").Single(s => s.IsCurrent).Label, Is.EqualTo("0.5x"));
            Assert.That(Sub("Speed >").Single(s => s.IsCurrent).Label, Is.EqualTo("10 %"));
        }
    }
}
