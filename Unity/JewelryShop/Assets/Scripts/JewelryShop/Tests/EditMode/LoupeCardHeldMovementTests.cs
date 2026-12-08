using System.Linq;
using System.Reflection;
using JewelryShop.Storefront;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JewelryShop.Tests
{
    // The Loupe and the Payment Card are held like a Gem Model (#379).
    [TestFixture]
    public class LoupeCardHeldMovementTests
    {
        private const string LoupePath = "Assets/Prefabs/Loupe.prefab";
        private GameObject _item;

        [TearDown]
        public void TearDown()
        {
            if (_item != null) Object.DestroyImmediate(_item);
        }

        // EditMode does not run Awake; call it as the player loop would.
        private static void RunAwake(MonoBehaviour behaviour) =>
            behaviour.GetType().GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(behaviour, null);

        private XRGrabInteractable BuildLoupe()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LoupePath);
            Assert.That(prefab, Is.Not.Null, LoupePath);
            // A plain copy, as in Play: a linked Editor instance refuses the reparenting.
            _item = Object.Instantiate(prefab);
            RunAwake(_item.GetComponent<PocketItem>());
            return _item.GetComponent<XRGrabInteractable>();
        }

        private XRGrabInteractable BuildCard()
        {
            _item = new GameObject("card");
            _item.AddComponent<BoxCollider>();
            var grab = _item.AddComponent<XRGrabInteractable>();
            RunAwake(_item.AddComponent<PaymentCard>());
            return grab;
        }

        private static bool IsHandheld(MonoBehaviour behaviour) =>
            behaviour is PocketItem || behaviour is PaymentCard;

        private static void AssertHeldLikeAGemModel(XRGrabInteractable grab)
        {
            Assert.That(grab.movementType,
                Is.EqualTo(XRBaseInteractable.MovementType.VelocityTracking));
            Assert.That(grab.limitLinearVelocity, Is.True);
            Assert.That(grab.limitAngularVelocity, Is.True);
            Assert.That(grab.smoothPosition, Is.False);
            Assert.That(grab.smoothRotation, Is.False);
            Assert.That(grab.farAttachMode, Is.EqualTo(InteractableFarAttachMode.Near));
            // Drawn at the Controller each frame, not trailing the physics step.
            Assert.That(grab.predictedVisualsTransform, Is.Not.Null);
            Assert.That(grab.predictedVisualsTransform.parent, Is.EqualTo(grab.transform));
            // Carried it is off (code writes the transform); held it smooths the physics.
            var body = grab.GetComponent<Rigidbody>();
            Assert.That(body.interpolation, Is.EqualTo(RigidbodyInterpolation.None));
            var item = grab.GetComponents<MonoBehaviour>().Single(IsHandheld);
            item.GetType().GetMethod("OnGrabbed", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(item, new object[] { null });
            Assert.That(body.interpolation, Is.EqualTo(RigidbodyInterpolation.Interpolate));
            Assert.That(grab.GetComponent<HeldObjectLeashBehaviour>(), Is.Not.Null);
        }

        [Test]
        public void Awake_Loupe_IsHeldLikeAGemModelAndDoesNotThrow()
        {
            var grab = BuildLoupe();

            AssertHeldLikeAGemModel(grab);
            Assert.That(grab.throwOnDetach, Is.False);
            // The lens and handle move with the predicted visuals; the grip stays the attach.
            var visual = grab.predictedVisualsTransform;
            Assert.That(visual.GetComponentsInChildren<Renderer>(), Is.Not.Empty);
            Assert.That(grab.attachTransform.parent, Is.EqualTo(grab.transform));
        }

        [Test]
        public void Awake_PaymentCardWithRootMesh_DrawsTheMeshFromTheVisualChild()
        {
            _item = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var grab = _item.AddComponent<XRGrabInteractable>();
            RunAwake(_item.AddComponent<PaymentCard>());

            Assert.That(_item.GetComponent<MeshRenderer>().enabled, Is.False);
            Assert.That(grab.predictedVisualsTransform.GetComponent<MeshRenderer>().enabled,
                Is.True);
            Assert.That(_item.GetComponent<Collider>(), Is.Not.Null, "the collider stays");
        }

        [Test]
        public void Awake_PaymentCard_IsHeldLikeAGemModelWithContinuousCollision()
        {
            var grab = BuildCard();

            AssertHeldLikeAGemModel(grab);
            Assert.That(grab.throwOnDetach, Is.False);
            Assert.That(grab.GetComponent<Rigidbody>().collisionDetectionMode,
                Is.EqualTo(CollisionDetectionMode.ContinuousDynamic));
        }
    }
}
