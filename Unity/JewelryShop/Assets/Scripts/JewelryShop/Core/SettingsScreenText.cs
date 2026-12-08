namespace JewelryShop.Core
{
    /// <summary>
    /// What the headset Settings screen shows for each state (ADR-0023, ADR-0024). Text only:
    /// the scene object forwards state in and prints what comes out. The check and cross marks
    /// are words because neither TMP font has those glyphs.
    /// </summary>
    public static class SettingsScreenText
    {
        /// <summary>Staff Link line from the Facade's real state; adds the not-found note.</summary>
        public static string StaffLine(bool connected, AddressState hostState) =>
            "Staff Link: " + (connected ? "connected" : "not connected")
            + (hostState == AddressState.HostNotFound
                ? " - Host not found, typed address used" : "");

        /// <summary>
        /// Robot line: whether a Robot Status arrived in time. UDP gives no connection, so
        /// the word "connected" is never used.
        /// </summary>
        public static string RobotLine(bool statusReceived, AddressState robotState) =>
            "Robot Status received: " + (statusReceived ? "yes" : "no")
            + (robotState == AddressState.HostNotFound
                ? " - Robot not found, typed address used" : "");

        /// <summary>The firewall advice naming every port; empty while both links are up.</summary>
        public static string FirewallHint(bool staffConnected, bool robotStatusReceived,
            int staffLinkPort, int teleopPort, int robotStatusPort, int discoveryPort)
        {
            if (staffConnected && robotStatusReceived) return "";
            return $"Check the PC firewalls: allow UDP {staffLinkPort} (Staff Link), "
                + $"{teleopPort} (Teleop), {robotStatusPort} (Robot Status) "
                + $"and {discoveryPort} (discovery).";
        }

        /// <summary>This headset's own IP line; a fallback when there is no LAN address.</summary>
        public static string OwnAddressLine(string address) =>
            "This headset: " + (string.IsNullOrEmpty(address) ? "no LAN address" : address);

        /// <summary>The message after Reset to Default IP.</summary>
        public const string ResetMessage = "Both addresses reset to default";

        /// <summary>The message after the Customer commits a typed address.</summary>
        public static string EntryMessage(AddressField field, bool saved) =>
            saved ? field + " Address saved" : "Not a valid IPv4 address (like 192.168.1.10)";
    }
}
