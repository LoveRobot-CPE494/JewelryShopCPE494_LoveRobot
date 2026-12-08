using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using JewelryShop.Storefront;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Utils;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Tests
{
    // The Payment Card rides in the Card Pocket and flies back to it (ADR-0033).
    [TestFixture]
    public class CardPocketTests
    {
        private GameObject _root;
        private XRInteractionManager _manager;
        private XRDirectInteractor _hand;
        private Pocket _pocket;
        private PaymentCard _card;

        [SetUp]
        public void SetUp() => _root = new GameObject("CardPocketTestRoot");

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Start_NothingTouched_PaymentCardIsInCardPocket()
        {
            Build();
            yield return null;

            Assert.That(_card.IsHome, Is.True);
            Assert.That(_card.transform.position,
                Is.EqualTo(_pocket.Pose.position).Using(new Vector3EqualityComparer(0.001f)));
        }

        [UnityTest]
        public IEnumerator ReturnToPocket_PaymentCardTakenOut_FliesBackToPocket()
        {
            Build();
            yield return null;
            LogAssert.Expect(LogType.Warning, new Regex("Staff Link is unwired"));
            TakeOutAndLetGoAt(new Vector3(3f, 1f, 3f));
            Assert.That(_card.IsHome, Is.False);

            _card.ReturnToPocket();
            yield return new WaitForSeconds(0.4f);

            Assert.That(_card.IsHome, Is.True);
            Assert.That(_card.transform.position,
                Is.EqualTo(_pocket.Pose.position).Using(new Vector3EqualityComparer(0.001f)));
        }

        [UnityTest]
        public IEnumerator LetGo_AwayFromPocket_StaysWhereItFell()
        {
            Build();
            yield return null;
            LogAssert.Expect(LogType.Warning, new Regex("Staff Link is unwired"));

            TakeOutAndLetGoAt(new Vector3(3f, 5f, 3f)); // no floor: it must fall
            yield return new WaitForSeconds(0.4f);

            Assert.That(_card.IsHome, Is.False);
            Assert.That(_card.GetComponent<Rigidbody>().isKinematic, Is.False);
            Assert.That(_card.transform.position.y, Is.LessThan(4.5f), "it dropped");
            Assert.That(Vector3.Distance(_card.transform.position, _pocket.Pose.position),
                Is.GreaterThan(1f));
        }

        [UnityTest]
        public IEnumerator LetGo_AtPocket_FliesBackToPocket()
        {
            Build();
            yield return null;
            LogAssert.Expect(LogType.Warning, new Regex("Staff Link is unwired"));

            TakeOutAndLetGoAt(_pocket.Pose.position + new Vector3(0.05f, 0f, 0f));
            yield return new WaitForSeconds(0.4f);

            Assert.That(_card.IsHome, Is.True);
        }

        [UnityTest]
        public IEnumerator ReturnToPocket_StaffLinkUnset_WarnsOnceAndReturns()
        {
            Build();
            yield return null;
            LogAssert.Expect(LogType.Warning, new Regex("Pocket: no hands wired"));
            LogAssert.Expect(LogType.Warning, new Regex("Pocket: no outline wired"));
            LogAssert.Expect(LogType.Warning, new Regex("Staff Link is unwired"));
            TakeOutAndLetGoAt(new Vector3(3f, 1f, 3f)); // warns once here

            _card.ReturnToPocket(); // a second trigger must not warn again
            yield return new WaitForSeconds(0.4f);

            LogAssert.NoUnexpectedReceived();
            Assert.That(_card.IsHome, Is.True);
        }

        [UnityTest]
        public IEnumerator ReturnToPocket_PocketUnset_WarnsOnceAndReturnsToStartPose()
        {
            Build(isPocketWired: false, new Vector3(1f, 1f, 1f));
            var start = _card.transform.position;
            yield return null;
            LogAssert.Expect(LogType.Warning, new Regex("Pocket: no hands wired"));
            LogAssert.Expect(LogType.Warning, new Regex("Pocket: no outline wired"));
            LogAssert.Expect(LogType.Warning, new Regex("Card Pocket is unwired"));
            LogAssert.Expect(LogType.Warning, new Regex("Staff Link is unwired"));
            TakeOutAndLetGoAt(new Vector3(3f, 1f, 3f));
            Assert.That(_card.IsHome, Is.False);

            _card.ReturnToPocket();
            _card.ReturnToPocket(); // no second warning
            yield return new WaitForSeconds(0.4f);

            LogAssert.NoUnexpectedReceived();
            Assert.That(_card.IsHome, Is.True);
            Assert.That(_card.transform.position,
                Is.EqualTo(start).Using(new Vector3EqualityComparer(0.001f)));
        }

        [UnityTest]
        public IEnumerator FellOutOfPlayableArea_PocketUnset_ReturnsToStartPose()
        {
            Build(isPocketWired: false, new Vector3(1f, 1f, 1f));
            var start = _card.transform.position;
            Set(_card, "_playableArea", new Bounds(Vector3.zero, new Vector3(10f, 10f, 10f)));
            yield return null;
            LogAssert.Expect(LogType.Warning, new Regex("Card Pocket is unwired"));
            LogAssert.Expect(LogType.Warning, new Regex("Staff Link is unwired"));
            TakeOutAndLetGoAt(new Vector3(3f, 1f, 3f));
            // Through the floor; the body too, or its interpolation puts the transform back.
            _card.transform.position = _card.GetComponent<Rigidbody>().position =
                new Vector3(0f, -50f, 0f);
            yield return new WaitForSeconds(0.5f);

            Assert.That(_card.IsHome, Is.True);
            Assert.That(_card.transform.position,
                Is.EqualTo(start).Using(new Vector3EqualityComparer(0.001f)));
        }

        // The Storefront dev key (Editor and Development builds) returns the card via the
        // Staff-help rule, with no Staff Call.
        [UnityTest]
        public IEnumerator DevKey_PaymentCardDropped_ReturnsToCardPocket()
        {
            var settings = InputSystem.settings;
            var background = settings.backgroundBehavior;
            var editorInput = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                Build();
                var helpObject = new GameObject("staff help");
                helpObject.SetActive(false);
                helpObject.transform.SetParent(_root.transform);
                var help = helpObject.AddComponent<StaffHelpBehaviour>();
                Set(help, "_paymentCard", _card);
                LogAssert.Expect(LogType.Warning, new Regex("Staff Call not wired"));
                helpObject.SetActive(true);
                yield return null;
                LogAssert.Expect(LogType.Warning, new Regex("Staff Link is unwired"));
                TakeOutAndLetGoAt(new Vector3(3f, 1f, 3f));
                Assert.That(_card.IsHome, Is.False);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.U));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSeconds(0.4f);

                Assert.That(_card.IsHome, Is.True);
                Assert.That(_card.transform.position,
                    Is.EqualTo(_pocket.Pose.position).Using(new Vector3EqualityComparer(0.001f)));
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editorInput;
            }
        }

        private void TakeOutAndLetGoAt(Vector3 position)
        {
            var grab = _card.GetComponent<XRGrabInteractable>();
            _manager.SelectEnter((IXRSelectInteractor)_hand, (IXRSelectInteractable)grab);
            _hand.transform.position = position;
            _card.transform.position = position;
            _manager.SelectExit((IXRSelectInteractor)_hand, (IXRSelectInteractable)grab);
        }

        private void Build(bool isPocketWired = true, Vector3 cardStart = default)
        {
            _manager = new GameObject("manager", typeof(XRInteractionManager))
                .GetComponent<XRInteractionManager>();
            _manager.transform.SetParent(_root.transform);
            var handObject = new GameObject("hand");
            handObject.transform.SetParent(_root.transform);
            handObject.AddComponent<SphereCollider>().isTrigger = true;
            _hand = handObject.AddComponent<XRDirectInteractor>();
            var head = new GameObject("head").transform;
            head.SetParent(_root.transform);
            head.position = new Vector3(0f, 1.6f, 0f);

            var pocketObject = new GameObject("pocket");
            pocketObject.SetActive(false);
            pocketObject.transform.SetParent(_root.transform);
            _pocket = pocketObject.AddComponent<Pocket>();
            Set(_pocket, "_head", head);

            var cardObject = new GameObject("card");
            cardObject.SetActive(false);
            cardObject.transform.SetParent(_root.transform);
            cardObject.transform.position = cardStart;
            cardObject.AddComponent<BoxCollider>();
            _card = cardObject.AddComponent<PaymentCard>();
            if (isPocketWired) Set(_card, "_pocket", _pocket);
            Set(_card, "_flightDurationSeconds", 0.1f);
            pocketObject.SetActive(true);
            cardObject.SetActive(true);
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);
    }
}
