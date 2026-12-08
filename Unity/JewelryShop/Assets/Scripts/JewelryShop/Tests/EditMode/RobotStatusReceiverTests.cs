using System.Net;
using System.Net.Sockets;
using System.Text;
using JewelryShop.Networking;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace JewelryShop.Tests
{
    /// <summary>
    /// The Robot Status socket (UDP 9001, #238): receives without blocking, fails soft.
    /// </summary>
    [TestFixture]
    public sealed class RobotStatusReceiverTests
    {
        private static ushort FreePort()
        {
            using (var probe = new UdpClient(0))
                return (ushort)((IPEndPoint)probe.Client.LocalEndPoint).Port;
        }

        [Test]
        public void Poll_DeliversWhatArrived_AndNothingBlocksWhenEmpty()
        {
            var port = FreePort();
            using (var receiver = new RobotStatusReceiver(port))
            {
                Assert.That(receiver.Start(), Is.True);
                var got = new System.Collections.Generic.List<string>();
                receiver.Poll(b => got.Add(Encoding.UTF8.GetString(b)));
                Assert.That(got, Is.Empty);

                using (var sender = new UdpClient())
                    sender.Send(new byte[] { 0x7b, 0x7d }, 2, "127.0.0.1", port);
                for (var i = 0; i < 100 && got.Count == 0; i++)
                {
                    receiver.Poll(b => got.Add(Encoding.UTF8.GetString(b)));
                    System.Threading.Thread.Sleep(10);
                }

                Assert.That(got, Is.EqualTo(new[] { "{}" }));
            }
        }

        [Test]
        public void Start_PortInUse_WarnsAndStaysDown()
        {
            using (var taken = new UdpClient(0))
            {
                var port = (ushort)((IPEndPoint)taken.Client.LocalEndPoint).Port;
                using (var receiver = new RobotStatusReceiver(port))
                {
                    LogAssert.Expect(UnityEngine.LogType.Warning,
                        new System.Text.RegularExpressions.Regex("RobotStatusReceiver"));

                    Assert.That(receiver.Start(), Is.False);
                    Assert.That(receiver.IsActive, Is.False);
                    Assert.DoesNotThrow(() => receiver.Poll(b => { }));
                }
            }
        }
    }
}
