using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class StaffCallMessageCodecTests
    {
        [TestCase(StaffCallMessage.Call)]
        [TestCase(StaffCallMessage.Cancel)]
        [TestCase(StaffCallMessage.Answer)]
        [TestCase(StaffCallMessage.HangUp)]
        [TestCase(StaffCallMessage.Arrived)]
        [TestCase(StaffCallMessage.Resume)]
        [TestCase(StaffCallMessage.ReturnCard)]
        [TestCase(StaffCallMessage.ShowCertificate)]
        [TestCase(StaffCallMessage.CertificateNoGem)]
        public void Encode_ThenTryDecode_RoundTrips(StaffCallMessage message)
        {
            var wire = StaffCallMessageCodec.Encode(message);

            var ok = StaffCallMessageCodec.TryDecode(wire, out var back);

            Assert.That(ok, Is.True);
            Assert.That(back, Is.EqualTo(message));
        }

        [Test]
        public void ReturnCard_IsAppended_OlderValuesKeepTheirBytes()
        {
            Assert.That(StaffCallMessageCodec.Encode(StaffCallMessage.Resume), Is.EqualTo(5));
            Assert.That(StaffCallMessageCodec.Encode(StaffCallMessage.ReturnCard), Is.EqualTo(6));
        }

        [Test]
        public void Encode_CertificateMessages_AreAppendedAfterReturnCard()
        {
            var returnCard = StaffCallMessageCodec.Encode(StaffCallMessage.ReturnCard);
            var show = StaffCallMessageCodec.Encode(StaffCallMessage.ShowCertificate);
            var noGem = StaffCallMessageCodec.Encode(StaffCallMessage.CertificateNoGem);

            Assert.That(returnCard, Is.EqualTo(6));
            Assert.That(show, Is.EqualTo(7));
            Assert.That(noGem, Is.EqualTo(8));
        }

        [Test]
        public void TryDecode_UnknownByte_IsRejected()
        {
            Assert.That(StaffCallMessageCodec.TryDecode(200, out _), Is.False);
        }
    }
}
