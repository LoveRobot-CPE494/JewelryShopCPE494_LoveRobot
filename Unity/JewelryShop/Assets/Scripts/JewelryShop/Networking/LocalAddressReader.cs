using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using JewelryShop.Core;

namespace JewelryShop.Networking
{
    /// <summary>Reads this device's IPv4 addresses from the OS (ADR-0023).</summary>
    public static class LocalAddressReader
    {
        /// <summary>The address LocalAddressPicker picks from the OS cards, or null.</summary>
        public static string Pick() => LocalAddressPicker.Pick(ReadCandidates());

        private static IEnumerable<AddressCandidate> ReadCandidates()
        {
            foreach (var card in NetworkInterface.GetAllNetworkInterfaces())
            {
                var properties = card.GetIPProperties();
                var hasGateway = false;
                foreach (var gateway in properties.GatewayAddresses)
                    if (gateway.Address.AddressFamily == AddressFamily.InterNetwork
                        && !gateway.Address.Equals(IPAddress.Any)) hasGateway = true;
                var isUp = card.OperationalStatus == OperationalStatus.Up;
                foreach (var unicast in properties.UnicastAddresses)
                    if (unicast.Address.AddressFamily == AddressFamily.InterNetwork)
                        yield return new AddressCandidate(
                            unicast.Address.ToString(), isUp, hasGateway);
            }
        }
    }
}
