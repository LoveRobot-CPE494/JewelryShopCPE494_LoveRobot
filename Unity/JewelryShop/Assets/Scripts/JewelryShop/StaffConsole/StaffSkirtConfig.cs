using System;
using System.Collections.Generic;
using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.StaffConsole
{
    /// <summary>Data-only skirt sway and flare tuning (ADR-0018).</summary>
    [CreateAssetMenu(fileName = "StaffSkirtConfig",
        menuName = "JewelryShop/Staff Console/Skirt Config")]
    public sealed class StaffSkirtConfig : ScriptableObject
    {
        [SerializeField] private SkirtSettings _settings = SkirtSettings.Defaults;

        [Tooltip("The Seated Skirt Lock: every skirt joint's local rotation while seated. " +
            "Capture it in Play Mode with the Jump Skirt's 'Capture Seated Skirt Pose'.")]
        [SerializeField] private SeatedSkirtJoint[] _seatedPose = Array.Empty<SeatedSkirtJoint>();

        /// <summary>The settings, validated; invalid values log a warning.</summary>
        public SkirtSettings Settings
        {
            get
            {
                var warnings = new List<string>();
                var valid = _settings.Validated(warnings);
                foreach (var warning in warnings)
                    Debug.LogWarning($"{name}: {warning}", this);
                return valid;
            }
        }

        /// <summary>The locked seated skirt shape; empty when none is captured.</summary>
        public IReadOnlyList<SeatedSkirtJoint> SeatedPose => _seatedPose;

        /// <summary>Replace the locked seated skirt shape (the capture context menu).</summary>
        public void SetSeatedPose(SeatedSkirtJoint[] pose) =>
            _seatedPose = pose ?? Array.Empty<SeatedSkirtJoint>();
    }

    /// <summary>One skirt joint of the Seated Skirt Lock, by its VRoid bone name.</summary>
    [Serializable]
    public struct SeatedSkirtJoint
    {
        public string Joint;
        public Quaternion LocalRotation;
    }
}
