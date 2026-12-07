using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using JewelryShop.Core;
using JewelryShop.StaffConsole;
using JewelryShop.Storefront;
using TMPro;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JewelryShop.Tests
{
    // The Storefront dev key (O) shows the held Gem's Certificate, facing the Customer, with no
    // Staff Call (ADR-0033). Key presses ride a fake keyboard.
    [TestFixture]
    public class CertificateHologramTests
    {
        private GameObject _root;
        private Keyboard _keyboard;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("CertificateTestRoot");
            var settings = InputSystem.settings;
            _background = settings.backgroundBehavior;
            _editorInput = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
            foreach (var hologram in Object.FindObjectsByType<CertificateHologram>(
                FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.Destroy(hologram.gameObject);
            Object.Destroy(_root);
            yield return null;
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator Cheryll_ReachesAndLowersWithoutAbruptJointRotation()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/CheryllNetworked.prefab");
            var avatar = Object.Instantiate(prefab, _root.transform);
            var animator = avatar.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var card = CertificateHologram.Create(1f);
            var joints = new (HumanBodyBones Bone, float LimitDeg)[]
            {
                (HumanBodyBones.RightUpperArm, 6f),
                (HumanBodyBones.RightLowerArm, 7f),
                (HumanBodyBones.RightHand, 11f),
                (HumanBodyBones.RightThumbDistal, 4.2f),
                (HumanBodyBones.RightIndexIntermediate, 4f)
            };
            var bones = System.Array.ConvertAll(joints, joint => animator.GetBoneTransform(joint.Bone));
            var previous = new Quaternion[bones.Length];
            var peaks = new float[bones.Length];
            var previousCaptureRate = Time.captureFramerate;
            Time.captureFramerate = 60;
            try
            {
                for (var frame = 0; frame < 18; frame++) yield return null;
                for (int i = 0; i < bones.Length; i++) previous[i] = bones[i].localRotation;
                card.Show("Certificate", () => Vector3.zero, animator);

                for (var frame = 0; frame < 152; frame++)
                {
                    if (frame == 84) card.Hide();
                    yield return null;
                    for (int i = 0; i < bones.Length; i++)
                    {
                        var current = bones[i].localRotation;
                        peaks[i] = Mathf.Max(peaks[i], Quaternion.Angle(previous[i], current));
                        previous[i] = current;
                    }
                }

                for (int i = 0; i < joints.Length; i++)
                    Assert.That(peaks[i], Is.LessThan(joints[i].LimitDeg), $"{joints[i].Bone} snapped.");
            }
            finally
            {
                Time.captureFramerate = previousCaptureRate;
            }
        }

        [UnityTest]
        public IEnumerator Cheryll_LiftsWithHerPalmUp_AndKeepsHerHandClearOfTheSkirt()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/CheryllNetworked.prefab");
            var avatar = Object.Instantiate(prefab, _root.transform);
            var animator = avatar.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            yield return null;
            yield return null;

            var wrist = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var index = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            var middle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var little = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var body = System.Array.Find(avatar.GetComponentsInChildren<SkinnedMeshRenderer>(),
                renderer => renderer.name == "Body");
            const int clothIndex = 2; // Cheryll's Body_slot2_mat clothing submesh.
            var cloth = new GameObject("Baked Certificate preview cloth");
            cloth.transform.SetParent(body.transform, false);
            var surface = cloth.AddComponent<MeshCollider>();
            var baked = new Mesh();
            var sampledCloth = new Mesh();
            var triangles = body.sharedMesh.GetTriangles(clothIndex);
            var vertices = new List<Vector3>();
            var card = CertificateHologram.Create(1f);
            card.Show("Certificate", () => Vector3.zero, animator);
            var furthestInside = 0f;
            try
            {
                var palmUp = 0f;
                var handSamples = new[] { wrist, index, middle, little };
                for (int sample = 0; sample < 108; sample++)
                {
                    yield return new WaitForSeconds(0.02f);
                    if (sample == 54)
                    {
                        var palmNormal = Vector3.Cross(middle.position - wrist.position, index.position - little.position);
                        palmUp = Vector3.Dot(palmNormal.normalized, Vector3.up);
                        card.Hide();
                    }
                    body.BakeMesh(baked);
                    baked.GetVertices(vertices);
                    sampledCloth.SetVertices(vertices);
                    sampledCloth.SetTriangles(triangles, 0);
                    surface.sharedMesh = null;
                    surface.sharedMesh = sampledCloth;
                    Physics.SyncTransforms();

                    foreach (var joint in handSamples)
                    {
                        var point = joint.position;
                        if (point.y > hips.position.y + 0.065f) continue;
                        var outward = Vector3.ProjectOnPlane(point - hips.position, Vector3.up).normalized;
                        if (surface.Raycast(new Ray(point + outward * 0.6f, -outward), out var hit, 0.6f))
                            furthestInside = Mathf.Max(furthestInside, 0.6f - hit.distance);
                    }
                }

                Assert.That(palmUp > 0.85f && furthestInside < 0.008f, Is.True,
                    $"Expected an upward palm and skirt clearance. Palm up: {palmUp:F2}. Inside skirt: {furthestInside:F3} m.");
            }
            finally
            {
                surface.sharedMesh = null;
                Object.Destroy(baked);
                Object.Destroy(sampledCloth);
            }
        }

        [UnityTest]
        public IEnumerator Cheryll_GripsBeforeLifting_AndKeepsTheBottomEdgeOnHerRightHand()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/CheryllNetworked.prefab");
            var avatar = Object.Instantiate(prefab, _root.transform);
            var animator = avatar.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var thumb = animator.GetBoneTransform(HumanBodyBones.RightThumbDistal);
            var thumbAxis = thumb.localPosition.normalized;
            var card = CertificateHologram.Create(1.3f);
            card.Show("Certificate", () => Vector3.zero, animator);
            var renderers = card.GetComponentsInChildren<Renderer>();
            Assert.That(renderers, Is.All.Property(nameof(Renderer.forceRenderingOff)).True);

            var timeout = Time.realtimeSinceStartup + 3f;
            while (renderers[0].forceRenderingOff && Time.realtimeSinceStartup < timeout)
                yield return null;
            Assert.That(renderers, Is.All.Property(nameof(Renderer.forceRenderingOff)).False);
            var pickupHeight = card.transform.position.y;

            yield return new WaitForSeconds(0.55f);
            Assert.That(card.transform.position.y, Is.GreaterThan(pickupHeight + 0.05f));

            animator.transform.Rotate(0f, 90f, 0f);
            yield return null;
            yield return null;
            var pose = animator.GetComponent<CertificatePresentationPose>();
            var bottom = card.transform.TransformPoint(new Vector3(0f, -0.15f, 0.003f));
            Assert.That(Vector3.Distance(bottom, pose.BottomContact), Is.LessThan(0.001f));
            Assert.That(Vector3.Dot(-card.transform.forward, animator.transform.forward), Is.GreaterThan(0.99f));

            Assert.That(Vector3.Dot(thumb.position - bottom, -card.transform.forward), Is.GreaterThan(0f),
                "The thumb should wrap around to the front of the sheet.");
            var thumbDirection = thumb.TransformDirection(thumbAxis);
            Assert.That(Mathf.Abs(Vector3.Dot(thumbDirection, card.transform.right)), Is.GreaterThan(0.5f));
            Assert.That(Vector3.Dot(thumbDirection, card.transform.up), Is.InRange(0.2f, 0.8f));
            foreach (var bone in new[] { HumanBodyBones.RightIndexDistal, HumanBodyBones.RightMiddleDistal,
                HumanBodyBones.RightRingDistal, HumanBodyBones.RightLittleDistal })
            {
                var finger = animator.GetBoneTransform(bone);
                Assert.That(Vector3.Dot(finger.position - bottom, -card.transform.forward), Is.LessThan(0f),
                    bone + " should stay behind the sheet.");
            }
        }

        [UnityTest]
        public IEnumerator StaffY_OfflinePreviewRequiresConfig_AndTogglesABlankCertificate()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/CheryllNetworked.prefab");
            var avatar = Object.Instantiate(prefab, _root.transform);
            avatar.SetActive(false);
            var animator = avatar.GetComponentInChildren<Animator>(true);
            var movement = animator.gameObject.AddComponent<StaffConsoleMovement>();
            movement.enabled = false;
            var help = animator.gameObject.AddComponent<StaffCertificateHelp>();
            Set(help, "_movement", movement);
            var config = ScriptableObject.CreateInstance<StaffCertificateConfig>();
            Set(help, "_config", config);
            avatar.SetActive(true);
            try
            {
                yield return Tap(Key.Y);
                Assert.That(FindHologram(), Is.Null);

                Set(config, "_debugOfflinePreview", true);
                yield return Tap(Key.Y);
                var hologram = FindHologram();
                Assert.That(hologram, Is.Not.Null);
                Assert.That(hologram.IsShown, Is.True);
                Assert.That(animator.GetBool(CertificatePresentationPose.HoldingCertificate), Is.True);
                foreach (var text in hologram.GetComponentsInChildren<TMP_Text>())
                    Assert.That(text.text, Is.Empty);

                yield return Tap(Key.Y);
                Assert.That(hologram.IsShown, Is.False);
                Assert.That(animator.GetBool(CertificatePresentationPose.HoldingCertificate), Is.False);
            }
            finally
            {
                Object.Destroy(config);
            }
        }
#endif

        [UnityTest]
        public IEnumerator DevKey_HeldGem_KeepsItsHeading_AndStaysVisible()
        {
            var head = NewHead(new Vector3(0f, 1.6f, 0f), Quaternion.Euler(0f, 90f, 0f));
            Build();
            yield return null;
            Hold(_left, _rubyGrab);

            yield return TapExpectingAnchorWarning();
            var hologram = FindHologram();

            Assert.That(hologram, Is.Not.Null);
            Assert.That(hologram.IsShown, Is.True);
            Assert.That(hologram.GetComponentInChildren<Collider>(true), Is.Null);
            var away = Vector3.ProjectOnPlane(
                hologram.transform.position - head.position, Vector3.up).normalized;
            Assert.That(Vector3.Dot(hologram.transform.forward, away), Is.GreaterThan(0.98f));
            var heading = hologram.transform.rotation;
            head.position += Vector3.forward;
            yield return null;
            Assert.That(Quaternion.Angle(hologram.transform.rotation, heading), Is.LessThan(0.1f));

            yield return new WaitForSeconds(10.2f);

            Assert.That(hologram.IsShown, Is.True);
        }

        [UnityTest]
        public IEnumerator DevKey_GemInEitherHand_ShowsCertificate(
            [Values(true, false)] bool isLeft)
        {
            NewHead(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Build();
            yield return null;
            Hold(isLeft ? _left : _right, _rubyGrab);

            yield return TapExpectingAnchorWarning();

            Assert.That(FindHologram().IsShown, Is.True);
        }

        [UnityTest]
        public IEnumerator DevKey_SecondPress_HidesTheCertificate()
        {
            NewHead(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Build();
            yield return null;
            Hold(_left, _rubyGrab);
            yield return TapExpectingAnchorWarning();
            Assert.That(FindHologram().IsShown, Is.True);

            yield return Tap();

            Assert.That(FindHologram().IsShown, Is.False);
        }

        [UnityTest]
        public IEnumerator DevKey_SecondPressAfterLettingGo_HidesTheCertificate()
        {
            NewHead(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Build();
            yield return null;
            Hold(_left, _rubyGrab);
            yield return TapExpectingAnchorWarning();
            _manager.SelectExit((IXRSelectInteractor)_left, (IXRSelectInteractable)_rubyGrab);

            yield return Tap();

            Assert.That(FindHologram().IsShown, Is.False);
        }

        [UnityTest]
        public IEnumerator DevKey_DifferentGem_SecondPressHides_ThirdPressShowsNewGem()
        {
            NewHead(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Build();
            yield return null;
            Hold(_left, _rubyGrab);
            yield return TapExpectingAnchorWarning();
            _manager.SelectExit((IXRSelectInteractor)_left, (IXRSelectInteractable)_rubyGrab);
            Hold(_right, _sapphireGrab);

            yield return Tap();
            Assert.That(FindHologram().IsShown, Is.False);
            yield return Tap();

            var holograms = Object.FindObjectsByType<CertificateHologram>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.That(holograms, Has.Length.EqualTo(1));
            Assert.That(holograms[0].IsShown, Is.True);
            Assert.That(holograms[0].GetComponent<TMP_Text>().text, Does.Contain("Sapphire"));
            Assert.That(holograms[0].GetComponent<TMP_Text>().text, Does.Not.Contain("Ruby"));
        }

        [UnityTest]
        public IEnumerator DevKey_NoGemHeld_ShowsNothing()
        {
            NewHead(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Build();
            yield return null;

            yield return Tap();

            Assert.That(FindHologram(), Is.Null);
        }

        [UnityTest]
        public IEnumerator StateChanged_LeavingInCall_HidesTheCertificate()
        {
            NewHead(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Build();
            yield return null;
            Hold(_left, _rubyGrab);
            yield return TapExpectingAnchorWarning();

            ChangeState(StaffCallState.InCall);
            Assert.That(FindHologram().IsShown, Is.True);
            ChangeState(StaffCallState.Idle);

            Assert.That(FindHologram().IsShown, Is.False);
        }

        private XRInteractionManager _manager;
        private XRDirectInteractor _left;
        private XRDirectInteractor _right;
        private XRGrabInteractable _rubyGrab;
        private XRGrabInteractable _sapphireGrab;
        private StaffHelpBehaviour _help;

        private static CertificateHologram FindHologram() =>
            Object.FindFirstObjectByType<CertificateHologram>(FindObjectsInactive.Include);

        private Transform NewHead(Vector3 position, Quaternion rotation)
        {
            var head = new GameObject("head", typeof(Camera)) { tag = "MainCamera" };
            head.transform.SetParent(_root.transform);
            head.transform.SetPositionAndRotation(position, rotation);
            return head.transform;
        }

        private void Build()
        {
            _manager = new GameObject("manager", typeof(XRInteractionManager))
                .GetComponent<XRInteractionManager>();
            _manager.transform.SetParent(_root.transform);
            _left = NewHand("left hand");
            _right = NewHand("right hand");
            _rubyGrab = NewGem("Ruby");
            _sapphireGrab = NewGem("Sapphire");

            var helpGo = new GameObject("staff help");
            helpGo.SetActive(false);
            helpGo.transform.SetParent(_root.transform);
            _help = helpGo.AddComponent<StaffHelpBehaviour>();
            LogAssert.Expect(LogType.Warning, new Regex("Staff Call not wired"));
            LogAssert.Expect(LogType.Warning, new Regex("Payment Card not wired"));
            helpGo.SetActive(true);
        }

        private XRDirectInteractor NewHand(string name)
        {
            var hand = new GameObject(name);
            hand.transform.SetParent(_root.transform);
            hand.AddComponent<SphereCollider>().isTrigger = true;
            return hand.AddComponent<XRDirectInteractor>();
        }

        private XRGrabInteractable NewGem(string gemName)
        {
            var entry = ScriptableObject.CreateInstance<GemCatalogEntry>();
            Set(entry, "_gemName", gemName);
            var gemGo = new GameObject(gemName);
            gemGo.SetActive(false);
            gemGo.transform.SetParent(_root.transform);
            gemGo.AddComponent<BoxCollider>();
            gemGo.AddComponent<Rigidbody>();
            var grab = gemGo.AddComponent<XRGrabInteractable>();
            Set(gemGo.AddComponent<GemModel>(), "_entry", entry);
            gemGo.SetActive(true);
            return grab;
        }

        private void Hold(XRDirectInteractor hand, XRGrabInteractable grab) =>
            _manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)grab);

        // Stands in for the Staff Call session leaving a state.
        private void ChangeState(StaffCallState state) =>
            typeof(StaffHelpBehaviour)
                .GetMethod("OnStateChanged", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(_help, new object[] { state });

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(target, value);

        // The first Show finds no Staff Avatar hand and warns once.
        private IEnumerator TapExpectingAnchorWarning()
        {
            LogAssert.Expect(LogType.Warning, new Regex("no Certificate anchor wired"));
            yield return Tap();
        }

        private IEnumerator Tap(Key key = Key.O)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }
    }
}
