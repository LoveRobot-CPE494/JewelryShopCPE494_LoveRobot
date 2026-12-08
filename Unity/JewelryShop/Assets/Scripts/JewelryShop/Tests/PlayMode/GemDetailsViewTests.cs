using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using JewelryShop.Core;
using JewelryShop.Storefront;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Tests
{
    // The Gem Details Panel's rows, dots and Grade Tag follow a real XRI selection.
    [TestFixture]
    public class GemDetailsViewTests
    {
        private GameObject _root;
        private XRInteractionManager _manager;
        private XRDirectInteractor _interactor;
        private GemModel _gem;
        private GemDetailsBehaviour _details;
        private GemDetailsView _view;
        private TMP_Text _headline;
        private RectTransform _rows;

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
        public IEnumerator Open_Diamond_ShowsHeadlineInfoAndFourRows()
        {
            Build();
            yield return null;
            Open();
            yield return null;

            Assert.That(_headline.text, Is.EqualTo("0.5 ct Diamond"));
            Assert.That(_rows.childCount, Is.EqualTo(4));
            Assert.That(Texts(Row(0), "Label"), Is.EqualTo("CUT"));
            Assert.That(Texts(Row(2), "Label"), Is.EqualTo("CLARITY"));
            Assert.That(Texts(Row(1), "Sentence"), Is.EqualTo("Looks completely white."));
        }

        [UnityTest]
        public IEnumerator Open_DiamondClarity_ElevenDotsGemDotLargestTagNamesTheStep()
        {
            Build();
            yield return null;
            Open();
            yield return null;

            var clarity = Row(2);
            var dots = Active(clarity, "Dot");
            Assert.That(dots.Count, Is.EqualTo(11));
            Assert.That(dots[6].sizeDelta.x, Is.GreaterThan(dots[5].sizeDelta.x));
            Assert.That(dots[6].sizeDelta.x, Is.GreaterThan(dots[10].sizeDelta.x));
            Assert.That(Active(clarity, "Grade Tag").Count, Is.EqualTo(1));
            Assert.That(Texts(clarity, "Grade Tag/Tag text"), Is.EqualTo("VS1"));
            Assert.That(Texts(clarity, "Scale start"), Is.EqualTo("I3"));
            Assert.That(Texts(clarity, "Scale end"), Is.EqualTo("FL"));
        }

        [UnityTest]
        public IEnumerator Open_ClarityAtWorstEnd_TagStaysInsideTheRow()
        {
            Build(clarity: "I3");
            yield return null;
            Open();
            yield return null;

            var row = Row(2);
            var tag = Active(row, "Grade Tag")[0];
            Assert.That(tag.anchoredPosition.x, Is.GreaterThanOrEqualTo(0f));
            Assert.That(tag.anchoredPosition.x + tag.sizeDelta.x,
                Is.LessThanOrEqualTo(((RectTransform)row).sizeDelta.x));
        }

        [UnityTest]
        public IEnumerator Open_ColoredGem_CutAndColorRowsHaveNoDotsNoTag()
        {
            Build(colorGrade: "", cutGrade: "", clarity: "Eye-clean", colorQuality: "Deep red");
            yield return null;
            Open();
            yield return null;

            foreach (int i in new[] { 0, 1, 3 })
            {
                Assert.That(Active(Row(i), "Dot"), Is.Empty, "row " + i);
                Assert.That(Active(Row(i), "Grade Tag"), Is.Empty, "row " + i);
            }
            Assert.That(Active(Row(2), "Dot").Count, Is.EqualTo(4));
            Assert.That(Texts(Row(1), "Sentence"), Is.EqualTo("Looks deep red in the light."));
        }

        [UnityTest]
        public IEnumerator Open_ReopenWithFewerSteps_ExtraDotsHidden()
        {
            Build();
            yield return null;
            Open();
            yield return null;
            Set(_gem.Entry, "_clarity", "Eye-clean");
            Close();
            yield return null;
            Open();
            yield return null;

            Assert.That(Active(Row(2), "Dot").Count, Is.EqualTo(4));
            Assert.That(_rows.childCount, Is.EqualTo(4));
        }

        [UnityTest]
        public IEnumerator Open_GroundNoGlassMaterial_NavyAtEightyEightPercent()
        {
            Build();
            var ground = new GameObject("ground", typeof(Image)).GetComponent<Image>();
            ground.transform.SetParent(_root.transform, false);
            Set(_view, "_ground", ground);
            yield return null;
            Open();
            yield return null;

            Assert.That(ground.color.a, Is.EqualTo(0.88f).Within(1e-3f));
            Assert.That(ground.color.r, Is.EqualTo(0x0E / 255f).Within(1e-3f));
            Assert.That(ground.color.g, Is.EqualTo(0x1B / 255f).Within(1e-3f));
            Assert.That(ground.color.b, Is.EqualTo(0x2B / 255f).Within(1e-3f));
        }

        // The glass blurs the camera's Opaque Texture, which is on only while the panel shows.
        [UnityTest]
        public IEnumerator Open_GlassMaterial_TurnsOnOpaqueTextureUntilClosed()
        {
            Build();
            var camera = new GameObject("camera", typeof(Camera)) { tag = "MainCamera" };
            camera.transform.SetParent(_root.transform, false);
            var cameraData = camera.GetComponent<Camera>().GetUniversalAdditionalCameraData();
            cameraData.requiresColorOption = CameraOverrideOption.Off;
            var ground = new GameObject("ground", typeof(Image)).GetComponent<Image>();
            ground.transform.SetParent(_root.transform, false);
            var glass = new Material(Shader.Find("JewelryShop/GemPanelGlass"));
            Set(_view, "_ground", ground);
            Set(_view, "_glassMaterial", glass);
            _view.gameObject.SetActive(false); // re-enable so it reads the camera
            _view.gameObject.SetActive(true);
            yield return null;
            Open();
            yield return null;

            Assert.That(cameraData.requiresColorOption, Is.EqualTo(CameraOverrideOption.On));
            _view.gameObject.SetActive(false);
            Assert.That(cameraData.requiresColorOption, Is.EqualTo(CameraOverrideOption.Off));
            Object.Destroy(glass);
        }

        [UnityTest]
        public IEnumerator Open_RowsTallerThanPanel_PanelGrowsDownwardAndTopStays()
        {
            Build();
            var rect = new GameObject("rect", typeof(RectTransform))
                .GetComponent<RectTransform>();
            rect.SetParent(_root.transform, false);
            Set(_view, "_panelRect", rect);
            var price = new GameObject("price box", typeof(Image)).GetComponent<Image>();
            price.rectTransform.SetParent(rect, false);
            price.rectTransform.sizeDelta = new Vector2(144f, 26f);
            price.rectTransform.anchoredPosition = new Vector2(0f, 8f);
            Set(_view, "_priceBorder", price);
            Set(_view, "_bodyTextMm", 20f); // big text: the rows run past 280 mm
            yield return null;
            Open();
            yield return null;

            const float rowGapMm = 4f, priceTopMm = 8f + 26f; // Price box: 8 up, 26 tall
            float rowsBottom = -Row(3).anchoredPosition.y + Row(3).sizeDelta.y;
            Assert.That(rect.sizeDelta.y, Is.GreaterThan(280f));
            Assert.That(rect.sizeDelta.y, Is.GreaterThanOrEqualTo(
                -_rows.anchoredPosition.y + rowsBottom + rowGapMm + priceTopMm - 0.01f));
            Assert.That((1f - rect.pivot.y) * rect.sizeDelta.y, Is.EqualTo(140f).Within(1e-3f),
                "top stays 140 mm above the pivot");
        }

        [UnityTest]
        public IEnumerator Open_LongGemName_HeadlineWrapsAndPushesInfoAndRowsDown()
        {
            Build();
            var headline = _headline.rectTransform;
            headline.SetParent(_root.transform, false);
            headline.anchorMin = new Vector2(0f, 1f);
            headline.anchorMax = new Vector2(0f, 1f);
            headline.pivot = new Vector2(0f, 1f);
            headline.sizeDelta = new Vector2(144f, 18f);
            Set(_gem.Entry, "_gemName", "Vivid Pinkish Purple Sapphire Of Many Words");
            yield return null;
            Open();
            yield return null;

            var info = Field<TMP_Text>(_view, "_info").rectTransform;
            Assert.That(_headline.textWrappingMode, Is.EqualTo(TextWrappingModes.Normal));
            Assert.That(headline.sizeDelta.y, Is.GreaterThan(18f + 1f));
            Assert.That(-info.anchoredPosition.y,
                Is.GreaterThanOrEqualTo(-headline.anchoredPosition.y + headline.sizeDelta.y));
            Assert.That(-_rows.anchoredPosition.y,
                Is.GreaterThanOrEqualTo(-info.anchoredPosition.y + info.sizeDelta.y));
        }

        [UnityTest]
        public IEnumerator Open_UnwiredInfoAndRows_OneWarningPerPieceAndPanelStillWorks()
        {
            Build();
            Set(_view, "_info", null);
            Set(_view, "_rows", null);
            LogAssert.Expect(LogType.Warning, new Regex("info"));
            LogAssert.Expect(LogType.Warning, new Regex("ground"));
            LogAssert.Expect(LogType.Warning, new Regex("rows container"));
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
            Build();
            var rect = new GameObject("rect", typeof(RectTransform))
                .GetComponent<RectTransform>();
            rect.SetParent(_root.transform, false);
            rect.localScale = Vector3.one * 0.001f; // 1 canvas unit = 1 mm
            Set(_view, "_panelRect", rect);
            yield return null;
            Open(); // the panel's first activation enables the view
            yield return null;

            Assert.That(rect.sizeDelta.x, Is.EqualTo(160f).Within(1e-3f));
            Assert.That(rect.sizeDelta.y, Is.EqualTo(280f).Within(1e-3f));
            Assert.That(_headline.fontSize, Is.EqualTo(15f).Within(1e-3f));
            Assert.That(Row(0).Find("Sentence").GetComponent<TMP_Text>().fontSize,
                Is.EqualTo(8f).Within(1e-3f));
        }

        // The open animation starts the panel at scale 0; sizes must come from the authored
        // canvas scale, not the live one (here 1 unit = 2 mm).
        [UnityTest]
        public IEnumerator Show_PanelScaleZero_RowsAndFontsSizedAsAtFullScale()
        {
            Build();
            var rect = new GameObject("rect", typeof(RectTransform))
                .GetComponent<RectTransform>();
            rect.SetParent(_root.transform, false);
            rect.localScale = Vector3.zero;
            Set(_view, "_panelRect", rect);
            Set(_view, "_canvasScale", 0.002f);
            yield return null;
            Open();
            yield return null;

            Assert.That(_headline.fontSize, Is.EqualTo(7.5f).Within(1e-3f));
            Assert.That(Field<TMP_Text>(_view, "_info").fontSize, Is.EqualTo(4f).Within(1e-3f));
            Assert.That(Field<TMP_Text>(_view, "_price").fontSize, Is.EqualTo(7.5f).Within(1e-3f));
            Assert.That(Row(0).Find("Sentence").GetComponent<TMP_Text>().fontSize,
                Is.EqualTo(4f).Within(1e-3f));
            Assert.That(Row(0).sizeDelta.x, Is.EqualTo(72f).Within(1e-3f));
        }

        [UnityTest]
        public IEnumerator Open_InfoLine_WrapsOntoTwoLines()
        {
            Build();
            yield return null;
            Open();
            yield return null;

            Assert.That(Field<TMP_Text>(_view, "_info").textWrappingMode,
                Is.EqualTo(TextWrappingModes.Normal));
        }

        [UnityTest]
        public IEnumerator Open_LongSentence_GradeLineStartsBelowTheWholeSentence()
        {
            Build(colorGrade: "", cutGrade: "", clarity: "Eye-clean",
                colorQuality: "Vivid purplish pink with a very long and wordy name");
            yield return null;
            Open();
            yield return null;

            var sentence = Row(1).Find("Sentence").GetComponent<TMP_Text>();
            var grade = (RectTransform)Row(1).Find("Grade");
            Assert.That(sentence.preferredHeight, Is.GreaterThan(sentence.fontSize * 2.5f));
            Assert.That(-grade.anchoredPosition.y,
                Is.GreaterThanOrEqualTo(sentence.preferredHeight - 0.01f));
            for (int i = 0; i < 3; i++)
                Assert.That(-Row(i + 1).anchoredPosition.y,
                    Is.GreaterThanOrEqualTo(-Row(i).anchoredPosition.y + Row(i).sizeDelta.y),
                    "row " + (i + 1));
        }

        [UnityTest]
        public IEnumerator Open_WideTag_WidthIsMeasuredAndStaysInsideTheRow()
        {
            Build(colorGrade: "", cutGrade: "", clarity: "Heavily included");
            yield return null;
            Open();
            yield return null;

            var row = Row(2);
            var tag = Active(row, "Grade Tag")[0];
            var text = row.Find("Grade Tag/Tag text").GetComponent<TMP_Text>();
            Assert.That(tag.sizeDelta.x,
                Is.EqualTo(text.GetPreferredValues("Heavily included").x + 5f).Within(0.5f));
            Assert.That(tag.anchoredPosition.x, Is.GreaterThanOrEqualTo(0f));
            Assert.That(tag.anchoredPosition.x + tag.sizeDelta.x,
                Is.LessThanOrEqualTo(row.sizeDelta.x + 1e-3f));
        }

        [UnityTest]
        public IEnumerator ShowRows_FewerRowsThanViews_ExtraRowsHidden()
        {
            Build();
            yield return null;
            Open();
            yield return null;
            typeof(GemDetailsView).GetMethod("ShowRows",
                    BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(_view, new object[]
                {
                    new[] { new GemRow("Cut", "s", "g"), new GemRow("Color", "s", "g") },
                });

            Assert.That(Row(1).gameObject.activeSelf, Is.True);
            Assert.That(Row(2).gameObject.activeSelf, Is.False);
            Assert.That(Row(3).gameObject.activeSelf, Is.False);
        }

        // The behaviour calls Show before it activates the panel, so the rows' texts are built
        // under an inactive hierarchy and must still be measured once it turns on.
        [UnityTest]
        public IEnumerator Show_BeforePanelIsActive_RowsAreMeasuredAfterActivation()
        {
            Build();
            yield return null;
            var panel = Field<GameObject>(_details, "_panel");
            _rows.SetParent(panel.transform, false);
            panel.SetActive(false);
            var diamond = new GemDetails("Diamond",
                new GemKey(GemCut.Round, GemColor.Clear), 0.5f, "VS1", 52000, "", "F",
                "Excellent", "", "Diamond (carbon)", "10", "Untreated", "Botswana");
            _view.Show(GemDetailsContent.Build(diamond));
            panel.SetActive(true);
            yield return null;

            for (int i = 0; i < 4; i++)
            {
                var sentence = (RectTransform)Row(i).Find("Sentence");
                Assert.That(sentence.sizeDelta.y, Is.GreaterThan(0f), "sentence " + i);
                Assert.That(sentence.GetComponent<TMP_Text>().preferredHeight,
                    Is.GreaterThan(0f), "measured " + i);
                if (i > 0)
                    Assert.That(-Row(i).anchoredPosition.y,
                        Is.GreaterThanOrEqualTo(-Row(i - 1).anchoredPosition.y
                            + Row(i - 1).sizeDelta.y), "row " + i);
            }
            var tag = Active(Row(2), "Grade Tag")[0];
            Assert.That(tag.sizeDelta.x, Is.GreaterThan(5f));
            Assert.That(tag.sizeDelta.x, Is.EqualTo(Row(2).Find("Grade Tag/Tag text")
                .GetComponent<TMP_Text>().GetPreferredValues("VS1").x + 5f).Within(0.5f));
        }

        // Rows' bottom plus the header, Price and padding must fit the 16 x 28 cm panel. The
        // header and Price are prefab text, so their heights are estimated from the 8 mm body
        // and 15 mm headline sizes: pad 8 + headline 18 + info 2 x 9.6 + gaps 8 + Price 26 + pad 8.
        [UnityTest]
        public IEnumerator Open_Diamond_RowsHeightFitsBelowHeaderAndAbovePrice()
        {
            Build();
            yield return null;
            Open();
            yield return null;

            const float headerMm = 8f + 18f + 2f * 9.6f + 8f;
            const float priceAndPaddingMm = 26f + 8f;
            float rowsBottom = -Row(3).anchoredPosition.y + Row(3).sizeDelta.y;
            Assert.That(headerMm + rowsBottom + priceAndPaddingMm, Is.LessThanOrEqualTo(280f),
                "rows " + rowsBottom + " mm");
        }

        [UnityTest]
        public IEnumerator Open_ViewUnwiredTextWired_ShowsPlainTextWithoutWarning()
        {
            Build();
            var fallback = NewText("fallback");
            Set(_details, "_view", null);
            Set(_details, "_text", fallback);
            yield return null;
            Open();
            yield return null;

            Assert.That(fallback.text, Does.StartWith("0.5 ct Diamond\n"));
            Assert.That(fallback.text, Does.Contain("Color: F · Colorless"));
        }

        // A companion panel (#503) reads the side, anchor and offset the panel is placed with.
        [UnityTest]
        public IEnumerator Shown_SideSwitchAndGemMove_ReportedSideFlipsAndAnchorFollowsGem()
        {
            Build();
            // Neither the grab nor gravity moves the Gem, so the test sets where it is.
            var grab = _gem.GetComponent<XRGrabInteractable>();
            grab.trackPosition = false;
            grab.trackRotation = false;
            _gem.GetComponent<Rigidbody>().isKinematic = true;
            yield return null;
            Open();
            MoveGem(new Vector3(1f, 2f, 3f));
            yield return null;

            Assert.That(_details.IsShown, Is.True);
            Assert.That(_details.IsOnRight, Is.False);
            Assert.That(_details.Anchor, Is.EqualTo(new Vector3(1f, 2f, 3f)));
            Assert.That(_details.Right, Is.EqualTo(Vector3.right));
            Assert.That(_details.SideOffsetM, Is.GreaterThan(0f));
            Assert.That(_details.SideFadeAlpha, Is.EqualTo(1f));

            Set(_details, "_isRequestedRight", true);
            for (int i = 0; i < 120 && !_details.IsOnRight; i++) yield return null;
            MoveGem(new Vector3(-1f, 2f, 0f));
            yield return null;

            Assert.That(_details.IsOnRight, Is.True);
            Assert.That(_details.Anchor, Is.EqualTo(new Vector3(-1f, 2f, 0f)));
        }

        // Moves the body too, so physics does not put the Gem back where it was.
        private void MoveGem(Vector3 position)
        {
            _gem.GetComponent<Rigidbody>().position = position;
            _gem.transform.position = position;
        }

        [UnityTest]
        public IEnumerator Closed_AfterShown_ExposedValuesAreCleared()
        {
            Build();
            yield return null;
            Open();
            yield return null;
            Close();
            yield return null;

            Assert.That(_details.IsShown, Is.False);
            Assert.That(_details.IsOnRight, Is.False);
            Assert.That(_details.Anchor, Is.EqualTo(Vector3.zero));
            Assert.That(_details.Right, Is.EqualTo(Vector3.zero));
            Assert.That(_details.SideOffsetM, Is.EqualTo(0f));
            Assert.That(_details.SideFadeAlpha, Is.EqualTo(0f));
        }

        [UnityTest]
        public IEnumerator Disabled_WhileShown_ExposedValuesAreCleared()
        {
            Build();
            yield return null;
            Open();
            yield return null;
            _details.enabled = false;

            Assert.That(_details.IsShown, Is.False);
            Assert.That(_details.IsOnRight, Is.False);
            Assert.That(_details.Anchor, Is.EqualTo(Vector3.zero));
            Assert.That(_details.Right, Is.EqualTo(Vector3.zero));
            Assert.That(_details.SideOffsetM, Is.EqualTo(0f));
            Assert.That(_details.SideFadeAlpha, Is.EqualTo(0f));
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

        private RectTransform Row(int index) => (RectTransform)_rows.GetChild(index);

        private static string Texts(Transform row, string child) =>
            row.Find(child).GetComponent<TMP_Text>().text;

        private static List<RectTransform> Active(Transform row, string child) =>
            row.Cast<Transform>().Where(t => t.name == child && t.gameObject.activeSelf)
                .Select(t => (RectTransform)t).ToList();

        private TMP_Text NewText(string name)
        {
            var go = new GameObject(name, typeof(TextMeshProUGUI));
            go.transform.SetParent(_root.transform);
            return go.GetComponent<TMP_Text>();
        }

        private void Build(string colorGrade = "F", string cutGrade = "Excellent",
            string clarity = "VS1", string colorQuality = "")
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
            Set(entry, "_cutGrade", cutGrade);
            Set(entry, "_clarity", clarity);
            Set(entry, "_colorQuality", colorQuality);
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
            Set(_view, "_info", NewText("info"));
            Set(_view, "_price", NewText("price"));
            _rows = new GameObject("rows", typeof(RectTransform)).GetComponent<RectTransform>();
            _rows.SetParent(_root.transform, false);
            Set(_view, "_rows", _rows);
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

        private static T Field<T>(object target, string field) => (T)GetField(target, field);

        private static object GetField(object target, string field) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(target);

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);
    }
}
