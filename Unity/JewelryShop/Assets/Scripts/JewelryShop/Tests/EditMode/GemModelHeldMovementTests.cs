using System.Reflection;
using System.Text.RegularExpressions;
using JewelryShop.Storefront;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JewelryShop.Tests
{
    // A held Gem Model is moved by physics so walls stop it (#375).
    [TestFixture]
    public class GemModelHeldMovementTests
    {
        private const string VariantPath = "Assets/Prefabs/GemModels/GemModel_Blue_Round.prefab";
        private GameObject _gem;

        [TearDown]
        public void TearDown()
        {
            if (_gem != null) Object.DestroyImmediate(_gem);
        }

        // EditMode does not run Awake; call it as the player loop would.
        private static void RunAwake(GemModel model) =>
            typeof(GemModel).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(model, null);

        private static float Serialized(GemModel model, string field) =>
            (float)typeof(GemModel).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(model);

        private XRGrabInteractable Build(string visualName)
        {
            _gem = new GameObject("gem");
            _gem.AddComponent<Rigidbody>();
            _gem.AddComponent<BoxCollider>();
            var grab = _gem.AddComponent<XRGrabInteractable>();
            var model = _gem.AddComponent<GemModel>();
            if (visualName != null)
                new GameObject(visualName).transform.SetParent(_gem.transform, false);
            RunAwake(model);
            return grab;
        }

        [Test]
        public void Awake_GrabComponentPresent_GrabUsesVelocityTrackingWithoutSmoothing()
        {
            var grab = Build("Visual");
            var model = _gem.GetComponent<GemModel>();

            Assert.That(grab.movementType,
                Is.EqualTo(XRBaseInteractable.MovementType.VelocityTracking));
            Assert.That(grab.limitLinearVelocity, Is.True);
            Assert.That(grab.maxLinearVelocityDelta,
                Is.EqualTo(Serialized(model, "_maxLinearVelocityChangeMetersPerSecond")));
            Assert.That(grab.limitAngularVelocity, Is.True);
            Assert.That(grab.maxAngularVelocityDelta,
                Is.EqualTo(Serialized(model, "_maxAngularVelocityChangeRadiansPerSecond")));
            Assert.That(grab.smoothPosition, Is.False);
            Assert.That(grab.smoothRotation, Is.False);
        }

        // #376: a ray grab pulls it to the Controller, so a shake cannot drift it along the ray.
        [Test]
        public void Awake_GrabComponentPresent_RayGrabPullsToTheController() =>
            Assert.That(Build("Visual").farAttachMode, Is.EqualTo(InteractableFarAttachMode.Near));

        [Test]
        public void Awake_RigidbodyPresent_BodyInterpolates()
        {
            Build("Visual");

            Assert.That(_gem.GetComponent<Rigidbody>().interpolation,
                Is.EqualTo(RigidbodyInterpolation.Interpolate));
        }

        [TestCase("Visual")]
        [TestCase("Greybox")]
        public void Awake_VisualChildPresent_ItIsThePredictedVisuals(string childName)
        {
            var grab = Build(childName);

            Assert.That(grab.predictedVisualsTransform, Is.SameAs(_gem.transform.Find(childName)));
        }

        [Test]
        public void Awake_NoVisualChild_WarnsAndLeavesPredictedVisualsUnset()
        {
            LogAssert.Expect(LogType.Warning, new Regex("no Visual child"));

            var grab = Build(null);

            Assert.That(grab.predictedVisualsTransform, Is.Null);
        }

        [Test]
        public void Awake_ShippedColourVariantPrefab_PredictedVisualsIsItsVisibleChild()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VariantPath);
            Assert.That(prefab, Is.Not.Null, VariantPath);
            _gem = (GameObject)PrefabUtility.InstantiatePrefab(prefab);

            RunAwake(_gem.GetComponent<GemModel>());

            var visuals = _gem.GetComponent<XRGrabInteractable>().predictedVisualsTransform;
            Assert.That(visuals, Is.Not.Null, "predicted visuals unset on a shipped variant");
            Assert.That(visuals.GetComponent<MeshRenderer>(), Is.Not.Null);
            Assert.That(visuals.GetComponent<Collider>(), Is.Null);
        }
    }
}
