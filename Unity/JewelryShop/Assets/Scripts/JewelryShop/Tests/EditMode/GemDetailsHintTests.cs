using JewelryShop.ShortcutConfig;
using JewelryShop.Storefront;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class GemDetailsHintTests
    {
        private Shortcuts _shortcuts;

        [SetUp] public void SetUp() => _shortcuts = new Shortcuts();
        // Dispose() calls Destroy, which edit mode forbids.
        [TearDown] public void TearDown() =>
            UnityEngine.Object.DestroyImmediate(_shortcuts.asset);

        [Test]
        public void HintText_InHeadset_NamesTheQuestLetter() =>
            Assert.That(GemDetailsHint.HintText(_shortcuts.Storefront.GemDetails, false),
                Is.EqualTo("Press A for details"));

        [Test]
        public void HintText_InSimulator_NamesTheKey() =>
            Assert.That(GemDetailsHint.HintText(_shortcuts.Storefront.GemDetails, true),
                Is.EqualTo("Press F for details"));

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
