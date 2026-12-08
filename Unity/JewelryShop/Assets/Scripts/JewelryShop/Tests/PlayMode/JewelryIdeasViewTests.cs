using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using JewelryShop.Core;
using JewelryShop.Storefront;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Tests
{
    // The Jewelry Ideas Panel follows the Gem Details Panel (spec #503).
    [TestFixture]
    public class JewelryIdeasViewTests
    {
        private GameObject _root;
        private XRInteractionManager _manager;
        private XRDirectInteractor _interactor;
        private GemModel _gem;
        private GemDetailsBehaviour _details;
        private JewelryIdeasBehaviour _ideas;
        private GameObject _panel;
        private TMP_Text _title, _chip, _summary;
        private Image _mark;

        [SetUp]
        public void SetUp() => _root = new GameObject("JewelryIdeasTestRoot");

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Open_ShowsDefaultIdeaWithGemColorTint()
        {
            Build();
            yield return null;
            Open();
            yield return null;

            Assert.That(_panel.activeSelf, Is.True);
            Assert.That(_title.text, Is.EqualTo("Solitaire ring"));
            Assert.That(_chip.text, Is.EqualTo("1.15 ct Blue Sapphire"));
            Assert.That(_summary.text, Is.EqualTo("Ring · Yellow gold · 4 prongs"));
            Assert.That((Color32)_mark.color, Is.EqualTo(new Color32(0x6A, 0x9C, 0xFB, 0xFF)));
        }

        [UnityTest]
        public IEnumerator OpenAndClose_FollowsGemDetailsPanel()
        {
            Build();
            yield return null;
            Open();
            yield return null;
            Assert.That(_panel.activeSelf, Is.True);

            _details.Flow.Toggle();
            yield return null;
            Assert.That(_panel.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator Open_SitsOnTheOtherSideOfTheGemAndFlipsWithIt()
        {
            Build();
            var grab = _gem.GetComponent<XRGrabInteractable>();
            grab.trackPosition = false;
            grab.trackRotation = false;
            _gem.GetComponent<Rigidbody>().isKinematic = true;
            yield return null;
            Open();
            yield return null;

            Assert.That(_details.IsOnRight, Is.False);
            float offset = JewelryIdeasBehaviour.OffsetM(_details.SideOffsetM, 0.36f);
            Assert.That(offset, Is.GreaterThanOrEqualTo(0.18f + GemDetailsBehaviour.GemClearanceM));
            var expected = _details.Anchor + _details.Right * offset; // details is on the left
            Assert.That(_panel.transform.position.x, Is.EqualTo(expected.x).Within(1e-3f));

            Set(_details, "_isRequestedRight", true);
            for (int i = 0; i < 120 && !_details.IsOnRight; i++) yield return null;
            yield return null;
            expected = _details.Anchor - _details.Right * offset;
            Assert.That(_panel.transform.position.x, Is.EqualTo(expected.x).Within(1e-3f));
        }

        [UnityTest]
        public IEnumerator Open_UnwiredPieces_OneWarningEachAndRestStillShows()
        {
            Build();
            Set(_viewRef, "_summary", null);
            LogAssert.Expect(LogType.Warning, new Regex("summary"));
            LogAssert.Expect(LogType.Warning, new Regex("ground"));
            LogAssert.Expect(LogType.Warning, new Regex("chip tile"));
            LogAssert.Expect(LogType.Warning, new Regex("summary tile"));
            yield return null;
            Open();
            yield return null;
            _details.Flow.Toggle(); // close, then reopen: no second warning
            yield return null;
            _details.Flow.Toggle();
            yield return null;

            Assert.That(_title.text, Is.EqualTo("Solitaire ring"));
        }

        private JewelryIdeasView _viewRef;

        private void Open()
        {
            _manager.SelectEnter((IXRSelectInteractor)_interactor,
                (IXRSelectInteractable)_gem.GetComponent<XRGrabInteractable>());
            _details.Flow.Toggle();
        }

        private TMP_Text NewText(string name)
        {
            var go = new GameObject(name, typeof(TextMeshProUGUI));
            go.transform.SetParent(_root.transform);
            return go.GetComponent<TMP_Text>();
        }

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
            Set(entry, "_gemName", "Blue Sapphire");
            Set(entry, "_carat", 1.15f);
            Set(entry, "_color", GemColor.Blue);
            var gemGo = new GameObject("gem");
            gemGo.SetActive(false);
            gemGo.transform.SetParent(_root.transform);
            gemGo.AddComponent<BoxCollider>();
            gemGo.AddComponent<Rigidbody>();
            gemGo.AddComponent<XRGrabInteractable>();
            _gem = gemGo.AddComponent<GemModel>();
            Set(_gem, "_entry", entry);
            gemGo.SetActive(true);

            var detailsPanel = new GameObject("details panel");
            detailsPanel.transform.SetParent(_root.transform);
            var detailsGo = new GameObject("details");
            detailsGo.SetActive(false);
            detailsGo.transform.SetParent(_root.transform);
            _details = detailsGo.AddComponent<GemDetailsBehaviour>();
            Set(_details, "_interactor", _interactor);
            Set(_details, "_panel", detailsPanel);
            detailsGo.SetActive(true);

            _panel = new GameObject("ideas panel");
            _panel.transform.SetParent(_root.transform);
            var viewGo = new GameObject("view");
            viewGo.SetActive(false);
            viewGo.transform.SetParent(_panel.transform);
            _viewRef = viewGo.AddComponent<JewelryIdeasView>();
            _title = NewText("title");
            _chip = NewText("chip");
            _summary = NewText("summary");
            _mark = new GameObject("mark", typeof(Image)).GetComponent<Image>();
            _mark.transform.SetParent(_root.transform);
            Set(_viewRef, "_title", _title);
            Set(_viewRef, "_gemChip", _chip);
            Set(_viewRef, "_summary", _summary);
            Set(_viewRef, "_tintMark", _mark);
            viewGo.SetActive(true);

            var ideasGo = new GameObject("ideas");
            ideasGo.SetActive(false);
            ideasGo.transform.SetParent(_root.transform);
            _ideas = ideasGo.AddComponent<JewelryIdeasBehaviour>();
            Set(_ideas, "_details", _details);
            Set(_ideas, "_panel", _panel);
            Set(_ideas, "_view", _viewRef);
            ideasGo.SetActive(true);
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);
    }
}
