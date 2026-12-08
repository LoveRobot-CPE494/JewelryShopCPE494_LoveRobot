using System;
using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.HandMenus
{
    /// <summary>
    /// Holds the Robot Panel's Scale and Speed picks (<see cref="TeleopChoices"/>) for the app
    /// run, in memory only: nothing is saved to the asset. The asset stays loaded while the
    /// Storefront is shown, so the picks survive leaving and re-entering AR Mode (#238). Wire the
    /// one asset into the Left Hand Menu Behaviour.
    /// </summary>
    [CreateAssetMenu(menuName = "JewelryShop/Teleop Choices", fileName = "TeleopChoices")]
    public sealed class TeleopChoicesAsset : ScriptableObject
    {
        [NonSerialized] private TeleopChoices _choices;

        /// <summary>The picks of this app run; Scale 1x and no Speed until changed.</summary>
        public TeleopChoices Choices => _choices ??= new TeleopChoices();

        // A single-scene load unloads assets no scene references; the Storefront has none.
        private void OnEnable() => hideFlags |= HideFlags.DontUnloadUnusedAsset;
    }
}
