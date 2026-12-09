using System;
using System.Collections.Generic;

namespace JewelryShop.Core
{
    /// <summary>
    /// Stock Count of each Gem, kept by the Storefront itself: each Gem starts at its catalog
    /// number and a Checkout lowers it. The robot's <c>holes</c> never change it (ADR-0045
    /// superseded on this point); they only pick the Tray Hole each Order line takes.
    /// Each Tray Hole belongs to one Gem.
    /// </summary>
    public sealed class StockCounts
    {
        private readonly Dictionary<GemKey, int> _storedStockCounts = new Dictionary<GemKey, int>();
        private Dictionary<int, bool> _holes; // null until a status carrying holes has arrived

        /// <summary>True once a Robot Status with <c>holes</c> has arrived.</summary>
        public bool HasStatus => _holes != null;

        /// <summary>Replaces the latest <c>holes</c> (hole id to full). An empty map counts as
        /// arrived.</summary>
        public void SetHoles(IReadOnlyDictionary<int, bool> holes)
        {
            var copy = new Dictionary<int, bool>();
            foreach (var hole in holes) copy[hole.Key] = hole.Value;
            _holes = copy;
        }

        /// <summary>Stock Count of a Gem. <paramref name="startingStock"/> seeds the stored
        /// number on first sight.</summary>
        public int StockCount(GemKey key, int startingStock)
        {
            _storedStockCounts.TryAdd(key, startingStock);
            return _storedStockCounts[key];
        }

        /// <summary>Payment went through: lowers the stored numbers (<see
        /// cref="Order.CheckoutSucceeded"/>) and empties the Order.</summary>
        public void CheckoutSucceeded(Order order) => order.CheckoutSucceeded(_storedStockCounts);

        /// <summary>
        /// The Tray Hole ids of an Order, one per line in line order: each line takes the first
        /// of its Gem's holes that is full and not taken by an earlier line. When any line cannot
        /// get one (no status yet, or every hole empty or taken) it returns false and no ids.
        /// </summary>
        public bool TryOrderHoles(Order order, Func<GemKey, IReadOnlyList<int>> holesOf,
            out List<int> ids)
        {
            ids = null;
            if (_holes == null) return false;
            var taken = new HashSet<int>();
            var result = new List<int>();
            foreach (var line in order.Lines)
            {
                int pick = -1;
                foreach (var id in FullHoles(holesOf(line.Key)))
                    if (!taken.Contains(id)) { pick = id; break; }
                if (pick < 0) return false;
                taken.Add(pick);
                result.Add(pick);
            }
            ids = result;
            return true;
        }

        // The ids among gemHoles (null allowed) that the latest status reports full, in order.
        private IEnumerable<int> FullHoles(IReadOnlyList<int> gemHoles)
        {
            if (gemHoles == null) yield break;
            foreach (var id in gemHoles)
                if (_holes.TryGetValue(id, out var isFull) && isFull) yield return id;
        }
    }
}
