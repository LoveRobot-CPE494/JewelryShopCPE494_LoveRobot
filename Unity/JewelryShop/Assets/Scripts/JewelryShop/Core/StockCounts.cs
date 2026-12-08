using System;
using System.Collections.Generic;

namespace JewelryShop.Core
{
    /// <summary>
    /// Stock Count of each Gem, following the real Gem Tray (ADR-0045). Before any Robot Status
    /// it is the catalog's stored number (lowered by Checkout, so the Storefront demos alone);
    /// after one it is how many of the Gem's Tray Holes <c>holes</c> reports full. Also picks
    /// the Tray Hole each Order line takes. Each Tray Hole belongs to one Gem: a hole paired to
    /// two Gems is counted for both.
    /// </summary>
    public sealed class StockCounts
    {
        private readonly Dictionary<GemKey, int> _storedStockCounts = new Dictionary<GemKey, int>();
        private Dictionary<int, bool> _holes; // null until a status carrying holes has arrived

        private Dictionary<GemKey, List<int>> _holesByGem; // null until a status carried hole_gems

        /// <summary>Replaces the latest <c>hole_gems</c> (hole id to Gem name such as
        /// "Round Red"). From then on a Gem's Tray Holes are the ids named for it; names that do
        /// not parse are ignored. An empty map counts as arrived.</summary>
        public void SetHoleGems(IReadOnlyDictionary<int, string> holeGems)
        {
            var map = new Dictionary<GemKey, List<int>>();
            foreach (var hole in holeGems)
            {
                if (!GemKey.TryParse(hole.Value, out var key)) continue;
                if (!map.TryGetValue(key, out var ids)) map[key] = ids = new List<int>();
                ids.Add(hole.Key);
            }
            foreach (var ids in map.Values) ids.Sort();
            _holesByGem = map;
        }

        /// <summary>The Tray Hole ids of a Gem: the ones Robot Status named for it once
        /// <c>hole_gems</c> arrived (none if no hole names it), else
        /// <paramref name="catalogHoles"/>.</summary>
        public IReadOnlyList<int> HolesOf(GemKey key, IReadOnlyList<int> catalogHoles)
        {
            if (_holesByGem == null) return catalogHoles;
            return _holesByGem.TryGetValue(key, out var ids) ? ids : Array.Empty<int>();
        }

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
        /// number on first sight; <paramref name="gemHoles"/> are the Gem's Tray Hole ids (may
        /// be null).</summary>
        public int StockCount(GemKey key, IReadOnlyList<int> gemHoles, int startingStock)
        {
            if (_holes == null)
            {
                _storedStockCounts.TryAdd(key, startingStock);
                return _storedStockCounts[key];
            }
            int count = 0;
            var seen = new HashSet<int>();
            foreach (var id in FullHoles(HolesOf(key, gemHoles)))
                if (seen.Add(id)) count++;
            return count;
        }

        /// <summary>Payment went through. Before a status: lowers the stored numbers as
        /// <see cref="Order.CheckoutSucceeded"/> does. After one: the holes alone decide, so
        /// nothing is lowered. Either way the Order is emptied.</summary>
        public void CheckoutSucceeded(Order order)
        {
            if (_holes == null) order.CheckoutSucceeded(_storedStockCounts);
            else order.Clear();
        }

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
                foreach (var id in FullHoles(HolesOf(line.Key, holesOf(line.Key))))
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
