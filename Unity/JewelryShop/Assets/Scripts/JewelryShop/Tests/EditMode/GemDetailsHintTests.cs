using JewelryShop.ShortcutConfig;
using JewelryShop.Storefront;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class GemDetailsHintTests
    {
        [Test]
        public void HintText_Always_TellsTheCustomerToBringTheGemUpToTheirEyes() =>
            Assert.That(GemDetailsHint.HintText, Is.EqualTo("Bring the Gem up to your eyes"));

        [TestCase("<XRController>{RightHand}/primaryButton", "A")]
        [TestCase("<XRController>{RightHand}/secondaryButton", "B")]
        [TestCase("<XRController>{LeftHand}/primaryButton", "X")]
        [TestCase("<XRController>{LeftHand}/secondaryButton", "Y")]
        public void EnglishKeyName_QuestFaceButton_IsThePrintedLetter(string path, string letter)
        {
            var action = new UnityEngine.InputSystem.InputAction(binding: path);
            Assert.That(action.EnglishKeyName(), Is.EqualTo(letter));
        }
    }
}
