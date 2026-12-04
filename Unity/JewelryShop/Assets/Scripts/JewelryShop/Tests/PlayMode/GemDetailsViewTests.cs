using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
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
    // The Gem Details Panel's tiles follow a real XRI selection, bars included.
    [TestFixture]
    public class GemDetailsViewTests
    {
        private static readonly string[] TileNames = { "_cut", "_color", "_clarity", "_carat" };

        private GameObject _root;
        private XRInteractionManager _manager;
        private XRDirectInteractor _interactor;
        private GemModel _gem;
        private GemDetailsBehaviour _details;
        private GemDetailsView _view;
        private TMP_Text _headline;

        [SetUp]
        public void SetUp() => _root = new GameObject("GemDetailsViewTestRoot");

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // Not DestroyImmediate: TextMeshPro unregisters from its update loop only on a frame.
            Object.Destroy(_root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Open_Diamond_ShowsHeadlineAndColorTileBar()
        {
            Build("F");
            yield return null;
            Open();
            yield return null;

            Assert.That(_headline.text, Is.EqualTo("0.5 ct Diamond"));
            Assert.That(Track("_color").gameObject.activeSelf, Is.True);
            Assert.That(Marker("_color").anchorMin.x, Is.EqualTo(2f / 22f).Within(1e-5f));
        }

        [UnityTest]
        public IEnumerator Open_ColorGradeDThenZ_MarkerMovesFromStartToEnd()
        {
            Build("D");
            yield return null;
            Open();
            yield return null;
            Assert.That(Marker("_color").anchorMin.x, Is.EqualTo(0f).Within(1e-5f));

            Set(_gem.Entry, "_colorGrade", "Z");
            Close();
            yield return null;
            Open();
            yield return null;
            Assert.That(Marker("_color").anchorMin.x, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(Marker("_color").anchorMax.x, Is.EqualTo(1f).Within(1e-5f));
        }

        [UnityTest]
        public IEnumerator Open_GemWithoutColorGrade_ColorTrackHidden()
        {
            Build("");
            yield return null;
            Open();
            yield return null;

            Assert.That(_details.Flow.IsOpen, Is.True);
            Assert.That(Track("_color").gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator Open_InvalidGrade_ColorTrackHidden()
        {
            Build("A");
            yield return null;
            Open();
            yield return null;

            Assert.That(Track("_color").gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator Open_UnwiredTile_OneWarningPerPieceAndPanelStillWorks()
        {
            Build("F");
            Set(Tile("_clarity"), "_text", null);
            Set(_view, "_summary", null);
            LogAssert.Expect(LogType.Warning, new Regex("summary"));
            LogAssert.Expect(LogType.Warning, new Regex("clarity text"));
            yield return null;
            Open();
            yield return null;
            Close();
            yield return null;
            Open(); // a second open must not warn again
            yield return null;

            Assert.That(_details.Flow.IsOpen, Is.True);
            Assert.That(_headline.text, Is.EqualTo("0.5 ct Diamond"));
        }

        [UnityTest]
        public IEnumerator Open_Sizes_AppliedThroughPanelScale()
        {
            Build("F");
            var rect = new GameObject("rect", typeof(RectTransform))
                .GetComponent<RectTransform>();
            rect.SetParent(_root.transform, false);
            rect.localScale = Vector3.one * 0.001f; // 1 canvas unit = 1 mm
            Set(_view, "_panelRect", rect);
            yield return null;
            Open(); // the panel's first activation enables the view
            yield return null;

            Assert.That(rect.sizeDelta.x, Is.EqualTo(250f).Within(1e-3f));
            Assert.That(_headline.fontSize, Is.EqualTo(15f).Within(1e-3f));
        }

        [UnityTest]
        public IEnumerator Open_ViewUnwiredTextWired_ShowsPlainTextWithoutWarning()
        {
            Build("F");
            var fallback = NewText("fallback");
            Set(_details, "_view", null);
            Set(_details, "_text", fallback);
            yield return null;
            Open();
            yield return null;

            Assert.That(fallback.text, Does.StartWith("0.5 ct Diamond\n"));
            Assert.That(fallback.text, Does.Contain("Color: F · Colorless"));
        }

        private void Open()
        {
            _manager.SelectEnter((IXRSelectInteractor)_interactor,
                (IXRSelectInteractable)_gem.GetComponent<XRGrabInteractable>());
            _details.Flow.Toggle();
        }

        private void Close()
        {
            _details.Flow.Toggle();
            _manager.SelectExit((IXRSelectInteractor)_interactor,
                (IXRSelectInteractable)_gem.GetComponent<XRGrabInteractable>());
        }

        private object Tile(string name) => GetField(_view, name);

        private RectTransform Track(string name) =>
            (RectTransform)GetField(Tile(name), "_barTrack");

        private RectTransform Marker(string name) =>
            (RectTransform)GetField(Tile(name), "_marker");

        private TMP_Text NewText(string name)
        {
            var go = new GameObject(name, typeof(TextMeshProUGUI));
            go.transform.SetParent(_root.transform);
            return go.GetComponent<TMP_Text>();
        }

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
            Set(entry, "_carat", 0.5f);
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

            var panel = new GameObject("panel");
            panel.transform.SetParent(_root.transform);
            var viewGo = new GameObject("view");
            viewGo.SetActive(false);
            viewGo.transform.SetParent(panel.transform);
            _view = viewGo.AddComponent<GemDetailsView>();
            _headline = NewText("headline");
            Set(_view, "_headline", _headline);
            Set(_view, "_summary", NewText("summary"));
            Set(_view, "_price", NewText("price"));
            foreach (var name in TileNames) WireTile(Tile(name), name);
            viewGo.SetActive(true);

            var detailsGo = new GameObject("details");
            detailsGo.SetActive(false);
            detailsGo.transform.SetParent(_root.transform);
            _details = detailsGo.AddComponent<GemDetailsBehaviour>();
            Set(_details, "_interactor", _interactor);
            Set(_details, "_panel", panel);
            Set(_details, "_view", _view);
            detailsGo.SetActive(true);
        }

        private void WireTile(object tile, string name)
        {
            foreach (var field in new[]
                { "_label", "_text", "_subLine", "_barStartLabel", "_barEndLabel" })
                Set(tile, field, NewText(name + field));
            var track = new GameObject(name + "Track", typeof(RectTransform))
                .GetComponent<RectTransform>();
            track.SetParent(_root.transform, false);
            var marker = new GameObject(name + "Marker", typeof(RectTransform))
                .GetComponent<RectTransform>();
            marker.SetParent(track, false);
            Set(tile, "_barTrack", track);
            Set(tile, "_marker", marker);
        }

        private static object GetField(object target, string field) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(target);

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);
    }
}
