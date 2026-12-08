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
    // The Loupe View opens with the held Loupe held up to the held Gem Model (ADR-0029, ADR-0032).
    [TestFixture]
    public class LoupeViewTests
    {
        private GameObject _root;
        private XRInteractionManager _manager;
        private XRDirectInteractor _interactor;
        private XRDirectInteractor _loupeHand;
        private PocketItem _loupeItem;
        private Transform _head;
        private Transform _lensCenter;
        private GemModel _gem;
        private GemDetailsBehaviour _details;
        private LoupeView _loupe;
        private TextMeshPro _legend;
        private Material _gemMaterial;

        [SetUp]
        public void SetUp() => _root = new GameObject("LoupeViewTestRoot");

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // Not DestroyImmediate: TextMeshPro unregisters from its update loop only on a frame.
            Object.Destroy(_root);
            Object.Destroy(_gemMaterial);
            yield return null;
        }

        [UnityTest]
        public IEnumerator LateUpdate_GemThroughLoupe_ShowsCopyInLens()
        {
            Build();
            yield return null;
            Hold();
            yield return null;
            Assert.That(_loupe.Copy, Is.Null, "Loupe not near, no copy");

            yield return HoldLoupeUntilCopy();
            yield return Settle(() => Mathf.Abs(_lensCenter.position.z - 0.4628f) < 0.0005f);
            Assert.That(_loupe.Copy, Is.Not.Null);
            var size = _loupe.Copy.GetComponentInChildren<MeshRenderer>().bounds.size;
            var expectedSize = 0.08f * _loupe.Copy.localScale.x; // root scale 1 = the lens
            Assert.That(Mathf.Max(size.x, Mathf.Max(size.y, size.z)),
                Is.EqualTo(expectedSize).Within(0.001f));
            Assert.That(_legend.text, Is.EqualTo("Inclusions: pinpoints, needle"));
            Assert.That(_legend.gameObject.activeSelf, Is.True);
            Assert.That(_legend.transform.position.y,
                Is.GreaterThan(_lensCenter.position.y + 0.04f), "legend clears the top of the lens");
            Assert.That(_legend.transform.position.z,
                Is.EqualTo(_lensCenter.position.z - 0.10f).Within(0.001f));
            var gemOverlay = _loupe.Copy.Find("Gem").GetComponent<MeshRenderer>().sharedMaterial;
            Assert.That(gemOverlay.GetFloat("_FacetShading"), Is.EqualTo(1f));
            var tint = gemOverlay.GetColor("_BaseColor");
            Assert.That(tint.r, Is.EqualTo(0.85f).Within(0.001f));
            Assert.That(tint.g, Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(tint.a, Is.EqualTo(1f));
            var markOverlay = _loupe.Copy.GetComponentsInChildren<MeshRenderer>()[1].sharedMaterial;
            Assert.That(markOverlay.renderQueue, Is.GreaterThan(gemOverlay.renderQueue));
            Assert.That(_loupe.Copy.position.z,
                Is.EqualTo(_lensCenter.position.z - 0.03f).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator Copy_ZoomsOutWithDistanceAndStaysVisibleWhenShiftedSideways()
        {
            Build();
            yield return null;
            Hold();
            yield return HoldLoupeUntilCopy();

            var copy = _loupe.Copy;
            Assert.That(copy, Is.Not.Null);
            yield return Settle(() => Mathf.Abs(_lensCenter.position.z - 0.4628f) < 0.0005f);
            yield return SettleLoupe();
            var nearScale = copy.localScale.x;
            _loupeHand.transform.position = new Vector3(0.06f, 0f, 0.28f);
            yield return SettleLoupe();

            Assert.That(_loupe.Copy, Is.SameAs(copy));
            Assert.That(copy.localScale.x, Is.LessThan(nearScale * 0.8f));
        }

        [UnityTest]
        public IEnumerator LateUpdate_LoupeMovedAway_HidesCopyAndLegend()
        {
            Build();
            yield return null;
            Hold();
            yield return HoldLoupeUntilCopy();
            Assert.That(_loupe.Copy, Is.Not.Null);

            _loupeHand.transform.position = new Vector3(0f, 0f, 0.1f); // beyond the hide distance
            yield return Settle(() => _loupe.Copy == null);

            Assert.That(_loupe.Copy, Is.Null);
            Assert.That(_legend.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator LateUpdate_PanelOpenWithoutLoupe_NoCopy()
        {
            Build();
            yield return null;
            Hold();
            _details.Flow.Toggle();
            yield return null;

            Assert.That(_details.Flow.IsOpen, Is.True);
            Assert.That(_loupe.Copy, Is.Null);
        }

        [UnityTest]
        public IEnumerator LateUpdate_LoupeNotHeld_NoCopy()
        {
            Build();
            yield return null;
            Hold();
            _loupeItem.transform.position = new Vector3(0f, 0f, 0.45f); // near, but not in a hand
            yield return null;

            Assert.That(_loupe.Copy, Is.Null);
        }

        [UnityTest]
        public IEnumerator LateUpdate_GemNotHeld_NoCopy()
        {
            Build();
            yield return null;
            yield return HoldLoupeUntilCopy();

            Assert.That(_loupe.Copy, Is.Null);
        }

        [UnityTest]
        public IEnumerator LateUpdate_GemLetGo_ClosesCopy()
        {
            Build();
            yield return null;
            Hold();
            yield return HoldLoupeUntilCopy();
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
            yield return HoldLoupeUntilCopy();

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
            yield return HoldLoupeUntilCopy();

            var copy = _loupe.Copy.gameObject;
            Assert.That(copy.GetComponentsInChildren<Collider>(), Is.Empty);
            Assert.That(copy.GetComponentsInChildren<Rigidbody>(), Is.Empty);
            Assert.That(copy.GetComponentsInChildren<XRBaseInteractable>(), Is.Empty);
            Assert.That(copy.GetComponentsInChildren<GemModel>(), Is.Empty);
            Assert.That(copy.GetComponentsInChildren<MeshRenderer>().Length, Is.GreaterThan(1),
                "gem plus Inclusions");
        }

        [UnityTest]
        public IEnumerator LateUpdate_TurnedOff_NoCopy()
        {
            Build();
            Set(_loupe, "_isOn", false);
            yield return null;
            Hold();
            yield return HoldLoupeUntilCopy();

            Assert.That(_loupe.Copy, Is.Null);
        }

        [UnityTest]
        public IEnumerator LateUpdate_Unwired_NoCopy()
        {
            Build();
            Set(_loupe, "_loupe", null);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("unwired"));
            _loupe.enabled = false;
            _loupe.enabled = true;
            yield return null;
            Hold();
            yield return HoldLoupeUntilCopy();

            Assert.That(_loupe.Copy, Is.Null);
        }

        [UnityTest]
        public IEnumerator OnDisable_ShownCopy_IsDestroyed()
        {
            Build();
            yield return null;
            Hold();
            yield return HoldLoupeUntilCopy();
            Assert.That(_loupe.Copy, Is.Not.Null);

            _loupe.enabled = false;
            yield return null;

            Assert.That(GameObject.Find("LoupeCopy"), Is.Null);
        }

        [UnityTest]
        public IEnumerator LateUpdate_CutCalloutsWired_ShowsPartAndInclusionLabelsFacingHead()
        {
            Build();
            var plan = LoupeLabelPlanSettings.Defaults;
            plan.MaxLabels = 6; // all six at once; the default cap of 3 is an EditMode test
            plan.FacingArcHalfDeg = 180f; // the whole Gem; the arc is its own test below
            Set(_loupe, "_labelPlan", plan);
            Set(_gem.Entry, "_inclusions", new[] { new InclusionCount(InclusionKind.Silk, 4) });
            Set(_loupe, "_cutCallouts", new[] { Callouts((
                "Table", "the flat top that lets light in", Vector3.up * 0.5f),
                ("Crown", "the sloped facets above the widest edge", Vector3.zero),
                ("Girdle", "the thin edge around the widest part", Vector3.zero),
                ("Pavilion", "the cone below that bounces light back up", Vector3.zero),
                ("Culet", "the tiny point at the bottom", Vector3.zero),
                ("Empty", "", Vector3.zero)) });
            yield return null;
            Hold();
            yield return null;
            yield return HoldLoupeUntilCopy();
            yield return SettleLoupe();

            var labels = _loupe.Copy.GetComponentsInChildren<TextMeshPro>();
            // Five named Cut parts plus Silk. The entry with no description is skipped.
            Assert.That(labels.Length, Is.EqualTo(6));
            Assert.That(labels[0].GetParsedText(), Is.EqualTo("Table\nthe flat top\nthat lets light\nin"));
            Assert.That(labels[0].textInfo.lineCount, Is.EqualTo(4));
            Assert.That(labels[5].GetParsedText(),
                Is.EqualTo("Silk\nfine fibers\nthat give the\nstone a soft\nsheen"));
            for (var i = 0; i < labels.Length; i++)
            {
                var label = labels[i];
                var heading = label.textInfo.characterInfo[0];
                var expectedHeadingColor = i < 5
                    ? new Color32(159, 230, 255, 255) : new Color32(255, 215, 138, 255);
                var headingStyle = FontStyles.Bold | FontStyles.Underline;
                Assert.That(heading.style & headingStyle, Is.EqualTo(headingStyle));
                Assert.That(heading.color, Is.EqualTo(expectedHeadingColor));
                Assert.That(_legend.transform.position.y,
                    Is.GreaterThan(label.transform.position.y + label.rectTransform.rect.height * 0.5f));
            }
            var copy = _loupe.Copy;
            Assert.That(_legend.text, Is.EqualTo("Inclusions: silk"));
            var lines = copy.GetComponentsInChildren<LineRenderer>();
            Assert.That(lines.Length, Is.EqualTo(6));
            var tableLabel = labels[0].transform;
            var tableLine = lines[0];
            var ringRadius = Vector3.Distance(tableLine.GetPosition(1), copy.position);
            var lensRadius = 0.04f;
            Assert.That(ringRadius, Is.GreaterThanOrEqualTo(lensRadius), "ring clears the rim");
            Assert.That(ringRadius, Is.GreaterThanOrEqualTo(0.04f * copy.localScale.x),
                "ring clears the copy");
            foreach (var line in lines)
                Assert.That(Vector3.Distance(line.GetPosition(1), copy.position),
                    Is.EqualTo(ringRadius).Within(0.001f), "every line ends on one ring");
            foreach (var label in labels)
                Assert.That(Vector3.Distance(label.transform.position, copy.position),
                    Is.GreaterThan(ringRadius), "labels sit outside the ring");
            // Table is the top of the Gem: its label is straight up from the copy center.
            Assert.That(tableLabel.position.y, Is.GreaterThan(copy.position.y + ringRadius));
            Assert.That(tableLine.GetPosition(0).y, Is.GreaterThan(copy.position.y));
            var initialAngle = Mathf.Atan2(tableLabel.position.y - copy.position.y,
                tableLabel.position.x - copy.position.x);

            _gem.transform.Find("Visual").localRotation = Quaternion.Euler(0f, 0f, 90f);
            yield return null;

            foreach (var label in labels)
                Assert.That(Vector3.Angle(label.transform.forward,
                    label.transform.position - _head.position), Is.LessThan(0.1f));
            var turnedAngle = Mathf.Atan2(tableLabel.position.y - copy.position.y,
                tableLabel.position.x - copy.position.x);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(initialAngle * Mathf.Rad2Deg,
                turnedAngle * Mathf.Rad2Deg)), Is.GreaterThan(45f),
                "label slides round the ring");
            Assert.That(Vector3.Distance(tableLine.GetPosition(1), copy.position),
                Is.EqualTo(ringRadius).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator LateUpdate_NoCutCalloutsWired_ShowsOnlyInclusionCalloutsAndWarnsOnce()
        {
            Build();
            var plan = LoupeLabelPlanSettings.Defaults;
            plan.FacingArcHalfDeg = 180f; // random Inclusion points must all stay labelled
            Set(_loupe, "_labelPlan", plan);
            LogAssert.Expect(
                LogType.Warning, new System.Text.RegularExpressions.Regex("no Cut Callouts"));
            yield return null;
            Hold();
            yield return null;
            yield return HoldLoupeUntilCopy();
            yield return SettleLoupe();
            Assert.That(_loupe.Copy.GetComponentsInChildren<TextMeshPro>().Length, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator LateUpdate_CloseWithCalloutOutsideArc_ShowsDiamondAndHintUntilTurnedIn()
        {
            Build();
            var plan = LoupeLabelPlanSettings.Defaults;
            plan.FacingArcHalfDeg = 10f;
            Set(_loupe, "_labelPlan", plan);
            Set(_gem.Entry, "_inclusions", new InclusionCount[0]);
            Set(_loupe, "_cutCallouts", new[] { Callouts(
                ("Table", "the flat top that lets light in", Vector3.up * 0.5f),
                ("Crown", "the sloped facets above the widest edge", Vector3.zero)) });
            yield return null;
            Hold();
            yield return null;
            yield return HoldLoupeUntilCopy();
            yield return SettleLoupe();

            // Table is 90 degrees off facing the eye, Crown dead centre.
            Assert.That(_loupe.Copy.GetComponentsInChildren<TextMeshPro>().Length, Is.EqualTo(1));
            var marks = GameObject.Find("LoupeMarks").transform;
            Assert.That(ActiveCount(marks, "Hidden Callout"), Is.EqualTo(1));
            var hint = GameObject.Find("LoupeHint").GetComponent<TextMeshPro>();
            Assert.That(hint.text, Is.EqualTo("Turn the Gem: 1 more around the Gem"));

            // Turning the Gem to put the Table's side toward the eye brings it into the arc.
            _gem.transform.Find("Visual").localRotation = Quaternion.Euler(-90f, 0f, 0f);
            yield return null;

            Assert.That(_loupe.Copy.GetComponentsInChildren<TextMeshPro>().Length, Is.EqualTo(2));
            Assert.That(ActiveCount(marks, "Hidden Callout"), Is.EqualTo(0));
            Assert.That(GameObject.Find("LoupeHint"), Is.Null, "no hint with nothing hidden");
        }

        private static int ActiveCount(Transform parent, string childName)
        {
            var count = 0;
            foreach (Transform child in parent)
                if (child.name == childName && child.gameObject.activeSelf) count++;
            return count;
        }

        private static CutCallouts Callouts(params (string name, string line, Vector3 point)[] parts)
        {
            var asset = ScriptableObject.CreateInstance<CutCallouts>();
            var partType = typeof(CutCallouts).GetNestedType(
                "Part", BindingFlags.NonPublic | BindingFlags.Public);
            var array = System.Array.CreateInstance(partType, parts.Length);
            for (var i = 0; i < parts.Length; i++)
            {
                var part = System.Activator.CreateInstance(partType);
                partType.GetField("Name").SetValue(part, parts[i].name);
                partType.GetField("Line").SetValue(part, parts[i].line);
                partType.GetField("Point").SetValue(part, parts[i].point);
                array.SetValue(part, i);
            }
            Set(asset, "_parts", array);
            return asset;
        }

        private IEnumerator HoldLoupeUntilCopy()
        {
            HoldLoupeAt(0.05f);
            yield return Settle(() => _loupe.Copy != null); // the grab lands first
        }

        // A grab lands over a frame or two; wait for the outcome, never past 30 frames.
        private static IEnumerator Settle(System.Func<bool> done)
        {
            for (var i = 0; i < 30 && !done(); i++) yield return null;
        }

        // The held Loupe glides into the hand on physics steps, and frames can pass with no step,
        // so wait until the lens holds still across physics steps, then one frame so the copy
        // and its Callouts follow the final lens pose.
        private IEnumerator SettleLoupe()
        {
            var fixedStep = new WaitForFixedUpdate();
            var last = _lensCenter.position;
            for (int i = 0, still = 0; i < 250 && still < 5; i++)
            {
                yield return fixedStep;
                var now = _lensCenter.position;
                still = (now - last).sqrMagnitude < 1e-12f ? still + 1 : 0;
                last = now;
            }
            yield return null;
        }

        // The Gem Model sits at z 0.5; move the lens to its front.
        private void HoldLoupeAt(float gap)
        {
            _loupeHand.transform.position = _loupeItem.transform.position =
                new Vector3(0f, 0f, 0.5f - gap);
            Physics.SyncTransforms(); // the held body starts from this pose
            _manager.SelectEnter((IXRSelectInteractor)_loupeHand,
                (IXRSelectInteractable)_loupeItem.GetComponent<XRGrabInteractable>());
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
            // The grab carries the Gem Model to its hand.
            interactorGo.transform.position = new Vector3(0f, 0f, 0.5f);
            interactorGo.AddComponent<SphereCollider>().isTrigger = true;
            _interactor = interactorGo.AddComponent<XRDirectInteractor>();

            var loupeHandGo = new GameObject("loupeHand");
            loupeHandGo.transform.SetParent(_root.transform);
            loupeHandGo.AddComponent<SphereCollider>().isTrigger = true;
            _loupeHand = loupeHandGo.AddComponent<XRDirectInteractor>();

            _head = new GameObject("head").transform;
            _head.SetParent(_root.transform);

            var loupeItemGo = new GameObject("loupeItem");
            loupeItemGo.SetActive(false);
            loupeItemGo.transform.SetParent(_root.transform);
            loupeItemGo.AddComponent<BoxCollider>();
            loupeItemGo.AddComponent<Rigidbody>();
            loupeItemGo.AddComponent<XRGrabInteractable>();
            _loupeItem = loupeItemGo.AddComponent<PocketItem>();
            var loupeGeometry = loupeItemGo.AddComponent<LoupeGeometry>();
            _lensCenter = Child(loupeItemGo.transform, "Front Rim");
            _lensCenter.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var frontLens = Child(loupeItemGo.transform, "Front Lens");
            var backLens = Child(loupeItemGo.transform, "Back Lens");
            var handle = Child(loupeItemGo.transform, "Handle");
            Set(loupeGeometry, "_frontRim", _lensCenter);
            Set(loupeGeometry, "_frontLens", frontLens);
            Set(loupeGeometry, "_backLens", backLens);
            Set(loupeGeometry, "_handle", handle);
            typeof(LoupeGeometry).GetMethod("ApplyDimensions", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(loupeGeometry, null);
            loupeItemGo.SetActive(true);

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
            gemGo.transform.position = new Vector3(0f, 0f, 0.5f);
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "Visual";
            Object.Destroy(visual.GetComponent<Collider>());
            visual.transform.SetParent(gemGo.transform, false);
            visual.transform.localScale = Vector3.one * 0.1f;
            _gemMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            _gemMaterial.SetColor("_BaseColor", new Color(0.85f, 0.25f, 0.25f, 0.6f));
            visual.GetComponent<MeshRenderer>().sharedMaterial = _gemMaterial;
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

            var legendGo = new GameObject("legend", typeof(TextMeshPro));
            legendGo.transform.SetParent(_root.transform);
            _legend = legendGo.GetComponent<TextMeshPro>();
            var loupeGo = new GameObject("loupe");
            loupeGo.SetActive(false);
            loupeGo.transform.SetParent(_root.transform);
            _loupe = loupeGo.AddComponent<LoupeView>();
            Set(_loupe, "_details", _details);
            Set(_loupe, "_loupe", _loupeItem);
            Set(_loupe, "_head", _head);
            Set(_loupe, "_legend", _legend);
            Set(_loupe, "_inclusionMaterial",
                new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            var overlay = new Material(Shader.Find("JewelryShop/LoupeOverlay"));
            overlay.renderQueue = 4000;
            Set(_loupe, "_overlayMaterial", overlay);
            loupeGo.SetActive(true);
        }

        private static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);
    }
}
