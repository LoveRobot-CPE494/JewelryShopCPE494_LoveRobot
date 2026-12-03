using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Inputs;

namespace JewelryShop.Editor
{
    /// <summary>
    /// Repoints XRI sample input references in the loaded scenes at the same-named actions of
    /// Shortcuts.inputactions (ADR-0028, #278). Changes are prefab-instance overrides in the scene;
    /// prefab assets and everything not pointing at one of the four sample assets stay untouched.
    /// The human saves the scenes.
    /// </summary>
    internal static class XriShortcutRepoint
    {
        internal const string ShortcutsPath = "Assets/Input/Shortcuts.inputactions";
        private const string SampleRoot = "Assets/Samples/XR Interaction Toolkit/";

        private static readonly HashSet<string> s_sampleFiles = new HashSet<string>
        {
            "XRI Default Input Actions.inputactions",
            "XR Interaction Controller Controls.inputactions",
            "XR Interaction Hand Controls.inputactions",
            "XR Interaction Simulator Controls.inputactions",
        };

        internal enum Outcome { NotSample, Changed, Unmatched }

        internal struct Result
        {
            public int References, Assets, Deduped, Unmatched;
        }

        internal static bool IsSampleAsset(string path) =>
            !string.IsNullOrEmpty(path) && path.StartsWith(SampleRoot, StringComparison.Ordinal)
            && s_sampleFiles.Contains(Path.GetFileName(path));

        /// <summary>The matching rule: same map name + action name, else reported, never guessed.</summary>
        internal static Outcome Classify<T>(string assetPath, string map, string action,
            IReadOnlyDictionary<string, T> targets, out T target) where T : class
        {
            target = null;
            if (!IsSampleAsset(assetPath)) return Outcome.NotSample;
            return targets.TryGetValue(Key(map, action), out target) && target != null
                ? Outcome.Changed : Outcome.Unmatched;
        }

        private static string Key(string map, string action) => map + "/" + action;

        [MenuItem("JewelryShop/Repoint XRI Controls")]
        private static void Menu()
        {
            if (Application.isPlaying) { Debug.LogWarning("Repoint XRI Controls: leave Play Mode first."); return; }
            var scenes = new List<Scene>();
            for (var i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isLoaded) scenes.Add(SceneManager.GetSceneAt(i));
            var r = Run(scenes);
            Debug.Log($"Repoint XRI Controls: {r.References} references, {r.Assets} asset references repointed, " +
                $"{r.Deduped} duplicate asset entries removed, {r.Unmatched} unmatched, over {scenes.Count} scene(s). " +
                "Scenes are marked dirty, not saved: check moving/grabbing/teleporting, then save.");
        }

        internal static Result Run(IEnumerable<Scene> scenes)
        {
            var result = new Result();
            var shortcuts = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ShortcutsPath);
            if (shortcuts == null)
            {
                Debug.LogWarning($"Repoint XRI Controls: {ShortcutsPath} not found; nothing changed.");
                return result;
            }

            var targets = BuildTargets();
            Undo.IncrementCurrentGroup();
            foreach (var scene in scenes)
            {
                var changed = false;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var component in root.GetComponentsInChildren<Component>(true))
                        if (component != null) // null = missing script
                            changed |= RepointComponent(component, shortcuts, targets, ref result);
                if (changed) EditorSceneManager.MarkSceneDirty(scene);
            }
            Undo.SetCurrentGroupName("Repoint XRI Controls");
            return result;
        }

        private static Dictionary<string, InputActionReference> BuildTargets()
        {
            var map = new Dictionary<string, InputActionReference>(StringComparer.OrdinalIgnoreCase);
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(ShortcutsPath))
            {
                // The importer adds a hidden twin of every reference for back-compat; skip those.
                if (!(o is InputActionReference r) || r.hideFlags.HasFlag(HideFlags.HideInHierarchy)) continue;
                var action = r.action;
                if (action?.actionMap != null) map[Key(action.actionMap.name, action.name)] = r;
            }
            return map;
        }

        private static bool RepointComponent(Component component, InputActionAsset shortcuts,
            Dictionary<string, InputActionReference> targets, ref Result result)
        {
            var so = new SerializedObject(component);
            var assetsChanged = false;
            var it = so.GetIterator();
            var enter = true;
            while (it.Next(enter))
            {
                enter = it.propertyType == SerializedPropertyType.Generic;
                if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                var value = it.objectReferenceValue;
                var path = AssetDatabase.GetAssetPath(value);
                if (value is InputActionAsset)
                {
                    if (!IsSampleAsset(path)) continue;
                    Debug.Log($"Repoint XRI Controls: {Describe(component)} {it.propertyPath}: asset '{value.name}' -> Shortcuts", component);
                    it.objectReferenceValue = shortcuts;
                    result.Assets++;
                    assetsChanged = true;
                }
                else if (value is InputActionReference reference)
                {
                    var action = reference.action;
                    var map = action?.actionMap?.name;
                    var outcome = Classify(path, map, action?.name, targets, out var target);
                    if (outcome == Outcome.NotSample) continue;
                    if (outcome == Outcome.Unmatched)
                    {
                        Debug.LogWarning($"Repoint XRI Controls: {Describe(component)} {it.propertyPath}: no Shortcuts action for '{map}/{action?.name}' ({reference.name}); left unchanged.", component);
                        result.Unmatched++;
                        continue;
                    }
                    Debug.Log($"Repoint XRI Controls: {Describe(component)} {it.propertyPath}: {map}/{action.name} -> Shortcuts", component);
                    it.objectReferenceValue = target;
                    result.References++;
                }
            }

            if (assetsChanged && component is InputActionManager) result.Deduped += Dedupe(so);
            return so.ApplyModifiedProperties();
        }

        // Several sample assets collapse into one Shortcuts entry; list it once.
        private static int Dedupe(SerializedObject manager)
        {
            var list = manager.FindProperty("m_ActionAssets");
            var removed = 0;
            for (var i = list.arraySize - 1; i > 0; i--)
            {
                var item = list.GetArrayElementAtIndex(i).objectReferenceValue;
                for (var j = 0; j < i; j++)
                {
                    if (list.GetArrayElementAtIndex(j).objectReferenceValue != item) continue;
                    list.GetArrayElementAtIndex(i).objectReferenceValue = null; // else Delete only nulls it
                    list.DeleteArrayElementAtIndex(i);
                    removed++;
                    break;
                }
            }
            return removed;
        }

        private static string Describe(Component c)
        {
            var path = c.gameObject.name;
            for (var t = c.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
            return $"{c.gameObject.scene.name}:{path} [{c.GetType().Name}]";
        }
    }
}
