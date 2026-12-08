using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class SettingsScreenTests
    {
        [Test]
        public void StaffLine_FollowsConnection()
        {
            Assert.That(SettingsScreenText.StaffLine(true, AddressState.Discovered),
                Is.EqualTo("Staff Link: connected"));
            Assert.That(SettingsScreenText.StaffLine(false, AddressState.Manual),
                Is.EqualTo("Staff Link: not connected"));
        }

        [Test]
        public void StaffLine_HostNotFound_SaysSoAndTypedAddressStays()
        {
            var line = SettingsScreenText.StaffLine(false, AddressState.HostNotFound);
            Assert.That(line, Does.Contain("Host not found"));
            Assert.That(line, Does.Contain("typed address"));
        }

        [Test]
        public void RobotLine_NeverSaysConnected()
        {
            var alive = SettingsScreenText.RobotLine(true, AddressState.Discovered);
            var dead = SettingsScreenText.RobotLine(false, AddressState.Manual);
            Assert.That(alive, Is.EqualTo("Robot Status received: yes"));
            Assert.That(dead, Is.EqualTo("Robot Status received: no"));
            Assert.That(alive + dead, Does.Not.Contain("connected"));
        }

        [Test]
        public void RobotLine_RobotNotFound_SaysSo()
        {
            Assert.That(SettingsScreenText.RobotLine(false, AddressState.HostNotFound),
                Does.Contain("Robot not found"));
        }

        [Test]
        public void FirewallHint_NamesEveryPort_OnlyWhenALinkIsDown()
        {
            var hint = SettingsScreenText.FirewallHint(false, true, 7777, 9000, 9001, 7778);
            Assert.That(hint, Does.Contain("UDP 7777"));
            Assert.That(hint, Does.Contain("9000"));
            Assert.That(hint, Does.Contain("9001"));
            Assert.That(hint, Does.Contain("7778"));
            Assert.That(SettingsScreenText.FirewallHint(true, true, 7777, 9000, 9001, 7778),
                Is.Empty);
        }

        [Test]
        public void EntryMessage_SavedOrRejected()
        {
            Assert.That(SettingsScreenText.EntryMessage(AddressField.Host, true),
                Is.EqualTo("Host Address saved"));
            Assert.That(SettingsScreenText.EntryMessage(AddressField.Robot, true),
                Is.EqualTo("Robot Address saved"));
            Assert.That(SettingsScreenText.EntryMessage(AddressField.Robot, false),
                Is.EqualTo("Not a valid IPv4 address (like 192.168.1.10)"));
        }

        [Test]
        public void Keypad_TypesDigitsAndDots_BackspaceAndClear()
        {
            var pad = new IpKeypad();
            pad.Select(AddressField.Host, "");
            foreach (var c in "10.0") pad.Press(c);
            Assert.That(pad.Text, Is.EqualTo("10.0"));
            pad.Backspace();
            Assert.That(pad.Text, Is.EqualTo("10."));
            pad.Clear();
            Assert.That(pad.Text, Is.EqualTo(""));
            pad.Backspace(); // on empty: no throw
            Assert.That(pad.Text, Is.EqualTo(""));
        }

        [Test]
        public void Keypad_RefusesOtherCharsAndMoreThan15()
        {
            var pad = new IpKeypad();
            pad.Select(AddressField.Robot, "");
            Assert.That(pad.Press('x'), Is.False);
            Assert.That(pad.Press('-'), Is.False);
            for (var i = 0; i < 20; i++) pad.Press('1');
            Assert.That(pad.Text.Length, Is.EqualTo(IpKeypad.MaxLength));
            Assert.That(pad.Press('1'), Is.False);
        }

        [Test]
        public void Keypad_Select_LoadsCurrentValueAndRemembersField()
        {
            var pad = new IpKeypad();
            pad.Select(AddressField.Robot, "192.168.1.11");
            Assert.That(pad.Field, Is.EqualTo(AddressField.Robot));
            Assert.That(pad.Text, Is.EqualTo("192.168.1.11"));
        }

        [Test]
        public void Keypad_TryCommit_OnlyValidIPv4()
        {
            var pad = new IpKeypad();
            pad.Select(AddressField.Host, "");
            foreach (var c in "999.1.1.1") pad.Press(c);
            Assert.That(pad.TryCommit(out _), Is.False);
            pad.Clear();
            foreach (var c in "10.0.0.5") pad.Press(c);
            Assert.That(pad.TryCommit(out var address), Is.True);
            Assert.That(address, Is.EqualTo("10.0.0.5"));
        }

        [Test]
        public void OwnAddressLine_AddressOrNone_ShowsAddressOrFallback()
        {
            Assert.That(SettingsScreenText.OwnAddressLine("192.168.1.42"),
                Is.EqualTo("This headset: 192.168.1.42"));
            Assert.That(SettingsScreenText.OwnAddressLine(null),
                Is.EqualTo("This headset: no LAN address"));
        }
    }
}
