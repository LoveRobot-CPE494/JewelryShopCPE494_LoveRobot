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
    // The Loupe View follows the Gem Details Panel through a real XRI selection (ADR-0029).
    [TestFixture]
    public class LoupeViewTests
    {
        private GameObject _root;
        private XRInteractionManager _manager;
        private XRDirectInteractor _interactor;
        private GemModel _gem;
        private GemDetailsBehaviour _details;
        private LoupeView _loupe;
        private TextMeshProUGUI _legend;

        [SetUp]
        public void SetUp() => _root = new GameObject("LoupeViewTestRoot");

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // Not DestroyImmediate: TextMeshPro unregisters from its update loop only on a frame.
            Object.Destroy(_root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Open_ShowsEnlargedCopyWithLegend_ClosesWithPanel()
        {
            Build();
            yield return null;

            Hold();
            yield return null;
            Assert.That(_loupe.Copy, Is.Null, "closed panel, no copy");

            _details.Flow.APressed();
            yield return null;
            Assert.That(_loupe.Copy, Is.Not.Null);
            var size = _loupe.Copy.GetComponentInChildren<MeshRenderer>().bounds.size;
            Assert.That(Mathf.Max(size.x, size.z), Is.EqualTo(0.20f).Within(0.001f));
            Assert.That(_legend.text, Is.EqualTo("Inclusions: pinpoints, needle"));
            Assert.That(_legend.gameObject.activeSelf, Is.True);

            _details.Flow.APressed();
            yield return null;
            yield return null;
            Assert.That(_loupe.Copy, Is.Null);
            Assert.That(_legend.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator LetGo_ClosesCopy()
        {
            Build();
            yield return null;
            Hold();
            _details.Flow.APressed();
            yield return null;
            Assert.That(_loupe.Copy, Is.Not.Null);

            _manager.SelectExit((IXRSelectInteractor)_interactor,
                (IXRSelectInteractable)_gem.GetComponent<XRGrabInteractable>());
            yield return null;
            yield return null;

            Assert.That(_loupe.Copy, Is.Null);
        }

        [UnityTest]
        public IEnumerator Copy_FollowsGemModelRotation()
        {
            Build();
            yield return null;
            Hold();
            _details.Flow.APressed();
            yield return null;

            var turned = Quaternion.Euler(10f, 70f, 25f);
            _gem.transform.Find("Visual").rotation = turned;
            yield return null;

            Assert.That(Quaternion.Angle(_loupe.Copy.rotation, turned), Is.LessThan(0.1f));
        }

        [UnityTest]
        public IEnumerator Copy_HasNoColliderRigidbodyOrInteractable()
        {
            Build();
            yield return null;
            Hold();
            _details.Flow.APressed();
            yield return null;

            var copy = _loupe.Copy.gameObject;
            Assert.That(copy.GetComponentsInChildren<Collider>(), Is.Empty);
            Assert.That(copy.GetComponentsInChildren<Rigidbody>(), Is.Empty);
            Assert.That(copy.GetComponentsInChildren<XRBaseInteractable>(), Is.Empty);
            Assert.That(copy.GetComponentsInChildren<GemModel>(), Is.Empty);
            Assert.That(copy.GetComponentsInChildren<MeshRenderer>().Length, Is.GreaterThan(1),
                "gem plus Inclusions");
        }

        [UnityTest]
        public IEnumerator Copy_StaysClearOfPanelAndGem()
        {
            Build();
            yield return null;
            Hold();
            _details.Flow.APressed();
            yield return null;

            // No head: the panel and the copy both go to world left (-X) of the Gem.
            float gemX = _gem.transform.position.x;
            float copyRight = _loupe.Copy.position.x + 0.10f;
            float panelLeft = gemX - 0.15f - 0.12f;
            Assert.That(copyRight, Is.LessThan(panelLeft));
        }

        [UnityTest]
        public IEnumerator TurnedOff_NoCopy_PanelStillOpens()
        {
            Build();
            Set(_loupe, "_isOn", false);
            yield return null;
            Hold();
            _details.Flow.APressed();
            yield return null;

            Assert.That(_details.Flow.IsOpen, Is.True);
            Assert.That(_loupe.Copy, Is.Null);
        }

        [UnityTest]
        public IEnumerator Unwired_NoCopy_PanelStillOpens()
        {
            Build();
            Set(_loupe, "_details", null);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("unwired"));
            _loupe.enabled = false;
            _loupe.enabled = true;
            yield return null;
            Hold();
            _details.Flow.APressed();
            yield return null;

            Assert.That(_details.Flow.IsOpen, Is.True);
            Assert.That(_loupe.Copy, Is.Null);
        }

        [UnityTest]
        public IEnumerator Disable_CleansUpCopy()
        {
            Build();
            yield return null;
            Hold();
            _details.Flow.APressed();
            yield return null;
            Assert.That(_loupe.Copy, Is.Not.Null);

            _loupe.enabled = false;
            yield return null;

            Assert.That(GameObject.Find("LoupeCopy"), Is.Null);
        }

        private void Hold() =>
            _manager.SelectEnter((IXRSelectInteractor)_interactor,
                (IXRSelectInteractable)_gem.GetComponent<XRGrabInteractable>());

        private void Build()
        {
            _manager = new GameObject("manager", typeof(XRInteractionManager))
                .GetComponent<XRInteractionManager>();
            _manager.transform.SetParent(_root.transform);

            var interactorGo = new GameObject("interactor");
            interactorGo.transform.SetParent(_root.transform);
            interactorGo.AddComponent<SphereCollider>().isTrigger = true;
            _interactor = interactorGo.AddComponent<XRDirectInteractor>();

            var entry = ScriptableObject.CreateInstance<GemCatalogEntry>();
            Set(entry, "_gemName", "Ruby");
            Set(entry, "_inclusionSeed", 7);
            Set(entry, "_inclusions", new[]
            {
                new InclusionCount(InclusionKind.Pinpoint, 6),
                new InclusionCount(InclusionKind.Needle, 1),
            });
            var gemGo = new GameObject("gem");
            gemGo.SetActive(false);
            gemGo.transform.SetParent(_root.transform);
            gemGo.AddComponent<BoxCollider>();
            gemGo.AddComponent<Rigidbody>();
            gemGo.AddComponent<XRGrabInteractable>();
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "Visual";
            Object.Destroy(visual.GetComponent<Collider>());
            visual.transform.SetParent(gemGo.transform, false);
            visual.transform.localScale = Vector3.one * 0.1f;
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

            var legendGo = new GameObject("legend", typeof(TextMeshProUGUI));
            legendGo.transform.SetParent(_root.transform);
            _legend = legendGo.GetComponent<TextMeshProUGUI>();
            var loupeGo = new GameObject("loupe");
            loupeGo.SetActive(false);
            loupeGo.transform.SetParent(_root.transform);
            _loupe = loupeGo.AddComponent<LoupeView>();
            Set(_loupe, "_details", _details);
            Set(_loupe, "_legend", _legend);
            Set(_loupe, "_inclusionMaterial",
                new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            loupeGo.SetActive(true);
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);
    }
}
