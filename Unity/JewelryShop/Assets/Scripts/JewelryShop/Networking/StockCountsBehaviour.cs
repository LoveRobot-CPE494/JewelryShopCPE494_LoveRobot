using JewelryShop.Core;
using UnityEngine;

namespace JewelryShop.Networking
{
    /// <summary>The scene's composition root for Stock Counts (ADR-0045): owns the one
    /// <see cref="StockCounts"/> and hands it out. The Order Tray, the Gem Models and the Robot
    /// Panel each hold a reference to it; put one in each scene that uses them.</summary>
    public sealed class StockCountsBehaviour : MonoBehaviour
    {
        /// <summary>The stock counts every reader and the Robot Status path share.</summary>
        public StockCounts StockCounts { get; } = new StockCounts();
    }
}
