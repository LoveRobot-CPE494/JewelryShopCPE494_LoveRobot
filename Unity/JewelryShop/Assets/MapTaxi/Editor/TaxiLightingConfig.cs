using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace JewelryShop.MapTaxi.Editor
{
    /// <summary>Controls MapTaxi light intensities in both scenes.</summary>
    public sealed class TaxiLightingConfig : ScriptableObject
    {
        [SerializeField, Range(0f, 1f)] private float _localIntensityMultiplier = 0.018f;
        [SerializeField, Range(0f, 1f)] private float _sunIntensityMultiplier = 0.45f;

        internal void Apply()
        {
            const string Folder = "Assets/MapTaxi/";
            const string ShopPath = Folder + "TaxiShop.prefab";
            const string GroundsPath = Folder + "TaxiGrounds.prefab";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "JiwveryMap.fbx");
            if (source == null)
                throw new InvalidOperationException("The MapTaxi FBX source is missing.");

            // Read the source intensities on each Apply so repeated edits do not compound.
            var original = new Dictionary<string, Light>();
            foreach (var light in source.GetComponentsInChildren<Light>(true))
                original.Add(light.name, light);

            var shop = PrefabUtility.LoadPrefabContents(ShopPath);
            try
            {
                var grounds = PrefabUtility.LoadPrefabContents(GroundsPath);
                try
                {
                    var lighting = shop.transform.Find("Taxi Lighting");
                    var sun = grounds.transform.Find("Taxi Sun")?.GetComponent<Light>();
                    if (lighting == null || sun == null)
                        throw new InvalidOperationException("MapTaxi lighting object is missing.");

                    var localLights = lighting.GetComponentsInChildren<Light>(true);
                    var originalSun = original["Sun"];
                    foreach (var light in localLights)
                        light.intensity = original[light.name].intensity *
                            _localIntensityMultiplier;
                    sun.intensity = originalSun.intensity * _sunIntensityMultiplier;

                    SavePrefab(shop, ShopPath);
                    SavePrefab(grounds, GroundsPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(grounds);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(shop);
            }
        }

        private static void SavePrefab(GameObject contents, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(contents, path, out var saved);
            if (!saved)
                throw new InvalidOperationException($"Could not save {path}.");
        }
    }

    [CustomEditor(typeof(TaxiLightingConfig))]
    internal sealed class TaxiLightingConfigEditor : UnityEditor.Editor
    {
        /// <summary>Shows the multipliers and applies them to the shared prefabs.</summary>
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (!GUILayout.Button("Apply Taxi Lighting"))
                    return;

                var config = (TaxiLightingConfig)target;
                config.Apply();
                AssetDatabase.SaveAssetIfDirty(config);
            }
        }
    }
}
