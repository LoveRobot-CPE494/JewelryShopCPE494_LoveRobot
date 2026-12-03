using System.Collections;
using System.Reflection;
using JewelryShop.Core;
using JewelryShop.Storefront;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Tests
{
    // The Color Grade strip follows the Gem Details Panel through a real XRI selection.
    [TestFixture]
    public class ColorGradeStripTests
    {
        private GameObject _root;
        private XRInteractionManager _manager;
        private XRDirectInteractor _interactor;
        private GemModel _gem;
        private GemDetailsBehaviour _details;
        private ColorGradeStrip _stripComponent;
        private GameObject _strip;
        private Transform _marker;

        [SetUp]
        public void SetUp() => _root = new GameObject("ColorGradeStripTestRoot");

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // Not DestroyImmediate: TextMeshPro unregisters from its update loop only on a frame.
            Object.Destroy(_root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Diamond_ShowsOnOpen_HidesOnClose()
        {
            Build("F");
            yield return null;
            Hold();
            yield return null;
            Assert.That(_strip.activeSelf, Is.False, "closed panel, no strip");

            _details.Flow.APressed();
            yield return null;
            Assert.That(_strip.activeSelf, Is.True);

            _details.Flow.APressed();
            yield return null;
            Assert.That(_strip.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator Marker_DAtLeftEnd_ZAtRightEnd_FollowsLetter()
        {
            Build("D");
            yield return null;
            Hold();
            _details.Flow.APressed();
            yield return null;
            Assert.That(_marker.localPosition.x, Is.EqualTo(-0.10f).Within(1e-5f));

            Set(_gem.Entry, "_colorGrade", "Z");
            _details.Flow.APressed();
            Release();
            Hold();
            _details.Flow.APressed();
            yield return null;
            Assert.That(_marker.localPosition.x, Is.EqualTo(0.10f).Within(1e-5f));

            Set(_gem.Entry, "_colorGrade", "F");
            Release();
            Hold();
            _details.Flow.APressed();
            yield return null;
            Assert.That(_marker.localPosition.x,
                Is.EqualTo((2f / 22f - 0.5f) * 0.20f).Within(1e-5f));
        }

        [UnityTest]
        public IEnumerator GemWithoutColorGrade_NoStrip()
        {
            Build("");
            yield return null;
            Hold();
            _details.Flow.APressed();
            yield return null;

            Assert.That(_details.Flow.IsOpen, Is.True);
            Assert.That(_strip.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator InvalidGrade_NoStrip()
        {
            Build("A");
            yield return null;
            Hold();
            _details.Flow.APressed();
            yield return null;

            Assert.That(_strip.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator Unwired_OneWarning_PanelStillOpens()
        {
            Build("F");
            Set(_stripComponent, "_strip", null);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("unwired"));
            _stripComponent.enabled = false;
            _stripComponent.enabled = true;
            yield return null;
            Hold();
            _details.Flow.APressed();
            yield return null;

            Assert.That(_details.Flow.IsOpen, Is.True);
        }

        [UnityTest]
        public IEnumerator Disable_HidesStripAndFreesGradient()
        {
            Build("F");
            yield return null;
            Hold();
            _details.Flow.APressed();
            yield return null;
            Assert.That(_strip.activeSelf, Is.True);
            var renderer = _strip.GetComponent<MeshRenderer>();
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            Assert.That(block.GetTexture("_BaseMap"), Is.Not.Null, "gradient applied");

            _stripComponent.enabled = false;
            yield return null;

            Assert.That(_strip.activeSelf, Is.False);
            renderer.GetPropertyBlock(block);
            Assert.That(block.isEmpty, Is.True);
        }

        private void Hold() =>
            _manager.SelectEnter((IXRSelectInteractor)_interactor,
                (IXRSelectInteractable)_gem.GetComponent<XRGrabInteractable>());

        private void Release() =>
            _manager.SelectExit((IXRSelectInteractor)_interactor,
                (IXRSelectInteractable)_gem.GetComponent<XRGrabInteractable>());

        private void Build(string colorGrade)
        {
            _manager = new GameObject("manager", typeof(XRInteractionManager))
                .GetComponent<XRInteractionManager>();
            _manager.transform.SetParent(_root.transform);

            var interactorGo = new GameObject("interactor");
            interactorGo.transform.SetParent(_root.transform);
            interactorGo.AddComponent<SphereCollider>().isTrigger = true;
            _interactor = interactorGo.AddComponent<XRDirectInteractor>();

            var entry = ScriptableObject.CreateInstance<GemCatalogEntry>();
            Set(entry, "_gemName", "Diamond");
            Set(entry, "_colorGrade", colorGrade);
            var gemGo = new GameObject("gem");
            gemGo.SetActive(false);
            gemGo.transform.SetParent(_root.transform);
            gemGo.AddComponent<BoxCollider>();
            gemGo.AddComponent<Rigidbody>();
            gemGo.AddComponent<XRGrabInteractable>();
            _gem = gemGo.AddComponent<GemModel>();
            Set(_gem, "_entry", entry);
            gemGo.SetActive(true);

            var panel = new GameObject("panel", typeof(TextMeshProUGUI));
            panel.transform.SetParent(_root.transform);
            var detailsGo = new GameObject("details");
            detailsGo.SetActive(false);
            detailsGo.transform.SetParent(_root.transform);
            _details = detailsGo.AddComponent<GemDetailsBehaviour>();
            Set(_details, "_interactor", _interactor);
            Set(_details, "_panel", panel);
            Set(_details, "_text", panel.GetComponent<TextMeshProUGUI>());
            detailsGo.SetActive(true);

            _strip = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _strip.name = "strip";
            Object.Destroy(_strip.GetComponent<Collider>());
            _strip.transform.SetParent(_root.transform);
            _marker = new GameObject("marker").transform;
            _marker.SetParent(_strip.transform, false);
            var stripGo = new GameObject("stripComponent");
            stripGo.SetActive(false);
            stripGo.transform.SetParent(_root.transform);
            _stripComponent = stripGo.AddComponent<ColorGradeStrip>();
            Set(_stripComponent, "_details", _details);
            Set(_stripComponent, "_strip", _strip);
            Set(_stripComponent, "_marker", _marker);
            Set(_stripComponent, "_stripRenderer", _strip.GetComponent<MeshRenderer>());
            stripGo.SetActive(true);
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);
    }
}
