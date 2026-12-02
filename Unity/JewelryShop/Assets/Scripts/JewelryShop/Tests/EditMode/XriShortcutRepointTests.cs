using System;
using System.Collections.Generic;
using System.Linq;
using JewelryShop.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Inputs;

namespace JewelryShop.Tests
{
    /// <summary>The XRI repoint menu (#278, ADR-0028): matching rule plus a temporary-scene run.</summary>
    [TestFixture]
    public sealed class XriShortcutRepointTests
    {
        private const string Sample =
            "Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets/XRI Default Input Actions.inputactions";

        private readonly Dictionary<string, string> _index = new Dictionary<string, string>
        {
            ["XRI Left Interaction/Select"] = "target",
        };

        [Test]
        public void Classify_SameMapAndActionName_ReturnsTarget()
        {
            var outcome = XriShortcutRepoint.Classify(Sample, "XRI Left Interaction", "Select", _index, out var target);
            Assert.AreEqual(XriShortcutRepoint.Outcome.Changed, outcome);
            Assert.AreEqual("target", target);
        }

        [Test]
        public void Classify_UnknownName_IsUnmatched()
        {
            var outcome = XriShortcutRepoint.Classify(Sample, "XRI Left Interaction", "Nope", _index, out var target);
            Assert.AreEqual(XriShortcutRepoint.Outcome.Unmatched, outcome);
            Assert.IsNull(target);
        }

        [TestCase("Assets/Input/Shortcuts.inputactions")]
        [TestCase("Assets/Other/XRI Default Input Actions.inputactions")]
        [TestCase("Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets/Something Else.inputactions")]
        [TestCase("")]
        public void Classify_NonSampleAsset_IsNotSample(string path)
        {
            var outcome = XriShortcutRepoint.Classify(path, "XRI Left Interaction", "Select", _index, out _);
            Assert.AreEqual(XriShortcutRepoint.Outcome.NotSample, outcome);
        }

        [Test]
        public void Run_SceneComponents_RepointsOnlySampleReferences()
        {
            var sample = AssetDatabase.FindAssets("t:InputActionAsset").Select(AssetDatabase.GUIDToAssetPath)
                .Where(XriShortcutRepoint.IsSampleAsset).ToList();
            Assert.IsNotEmpty(sample, "XRI sample input assets missing");
            var sampleRef = AssetDatabase.LoadAllAssetsAtPath(sample[0]).OfType<InputActionReference>()
                .First(r => !r.hideFlags.HasFlag(HideFlags.HideInHierarchy));
            var sampleAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(sample[0]);
            var foreign = InputActionAsset.FromJson("{\"maps\":[{\"name\":\"M\",\"actions\":[{\"name\":\"A\"}]}]}");
            var foreignRef = InputActionReference.Create(foreign.FindAction("M/A"));

            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = new GameObject("Probe");
                go.SetActive(false); // inactive objects count too
                SceneManager.MoveGameObjectToScene(go, scene);
                // InputActionProperty is a nested struct holding the reference, like XRInputButtonReader.
                var driver = go.AddComponent<TrackedPoseDriver>();
                driver.positionInput = new InputActionProperty(sampleRef);
                driver.rotationInput = new InputActionProperty(foreignRef);
                var manager = go.AddComponent<InputActionManager>();
                manager.actionAssets = new List<InputActionAsset> { sampleAsset, sampleAsset };

                var result = XriShortcutRepoint.Run(new[] { scene });

                var shortcuts = XriShortcutRepoint.ShortcutsPath;
                Assert.AreEqual(shortcuts, AssetDatabase.GetAssetPath(driver.positionInput.reference));
                Assert.AreSame(foreignRef, driver.rotationInput.reference);
                Assert.AreEqual(1, manager.actionAssets.Count, "duplicates collapse");
                Assert.AreEqual(shortcuts, AssetDatabase.GetAssetPath(manager.actionAssets[0]));
                Assert.AreEqual(0, result.Unmatched);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
