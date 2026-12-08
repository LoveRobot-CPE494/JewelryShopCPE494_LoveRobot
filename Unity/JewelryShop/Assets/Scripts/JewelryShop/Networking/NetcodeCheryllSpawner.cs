using JewelryShop.Core;
using Unity.Netcode;
using UnityEngine;

namespace JewelryShop.Networking
{
    /// <summary>
    /// Host side: spawns Cheryll's networked copy where the Staff's own Cheryll stands and
    /// despawns it. Answer sends the Staff's Cheryll to the Serving Spot (she stays if already in
    /// the Storefront, runs if a route exists, else warps); Hang Up runs her back out through the
    /// Staff Door to the Rest Seat and sits her there (seats her at once if no route; without a
    /// Rest Seat, runs or warps to the Staff Rest Area). The copy follows her.
    /// The prefab must be registered on both ends (StaffLinkBehaviour does it).
    /// </summary>
    internal sealed class NetcodeCheryllSpawner : ICheryllSpawner
    {
        private readonly GameObject _prefab;
        private readonly Transform _servingSpot;
        private readonly Transform _roomPoint;
        private readonly Transform _source;
        private readonly StorefrontZone _zone;
        private readonly ICheryllRunner _runner;
        private NetworkObject _spawned;

        public NetcodeCheryllSpawner(
            GameObject prefab, Transform servingSpot, Transform roomPoint, Transform source,
            StorefrontZone zone, ICheryllRunner runner)
        {
            _prefab = prefab;
            _servingSpot = servingSpot;
            _roomPoint = roomPoint;
            _source = source;
            _zone = zone;
            _runner = runner;
            if (_zone == null)
                Debug.LogWarning("NetcodeCheryllSpawner: no Storefront Zone; Answer treats Cheryll "
                    + "as outside the Storefront.");
            if (_runner == null)
                Debug.LogWarning(
                    "NetcodeCheryllSpawner: Cheryll has no runner; Answer and Hang Up warp her.");
        }

        public void Spawn()
        {
            if (_spawned != null) return;
            var pose = _source != null ? _source : _roomPoint;
            var position = pose != null ? pose.position : Vector3.zero;
            var rotation = pose != null ? pose.rotation : Quaternion.identity;
            var instance = Object.Instantiate(_prefab, position, rotation);
            _spawned = instance.GetComponent<NetworkObject>();
            var avatar = instance.GetComponent<CheryllNetworkAvatar>();
            if (avatar != null) avatar.Follow(_source);
            _spawned.Spawn(true);
        }

        public void Despawn()
        {
            if (_spawned == null) return;
            // Already gone when the host shut down; Despawn on a stopped manager would throw.
            if (_spawned.IsSpawned) _spawned.Despawn(true);
            else Object.Destroy(_spawned.gameObject);
            _spawned = null;
        }

        public void GoToServingSpot()
        {
            // Cancel first: a run back must not carry on when she stays or warps.
            _runner?.CancelRun();
            if (_source == null || _servingSpot == null) return;
            var isInStorefront = _zone != null && _zone.Contains(_source.position);
            // Only ask for a route when she is leaving: starting a run is the route check.
            var isRouteFound = !isInStorefront && _runner != null
                && _runner.TryRunTo(_servingSpot.position);
            if (CheryllGoTo.Decide(isInStorefront, isRouteFound, true) != CheryllMove.Warp) return;
            Debug.LogWarning(
                "NetcodeCheryllSpawner: no route to the Serving Spot; warping Cheryll.");
            Warp(_source, _servingSpot);
        }

        public void GoToStaffRestArea()
        {
            // Cancel first: a failed TryRunTo does not stop a run already under way.
            _runner?.CancelRun();
            // Back to the bench: run there and sit, or sit at once when no route exists.
            if (_runner != null && _runner.TryRunToRestSeat()) return;
            if (_runner != null && _runner.SitAtRestSeat())
            {
                Debug.LogWarning("NetcodeCheryllSpawner: no route to the Rest Seat; seating Cheryll.");
                return;
            }
            if (_source == null || _roomPoint == null) return;
            var isRouteFound = _runner != null && _runner.TryRunTo(_roomPoint.position);
            // Hang Up never stays, so where she stands does not matter.
            if (CheryllGoTo.Decide(false, isRouteFound, isAnswer: false) != CheryllMove.Warp)
                return;
            Debug.LogWarning(
                "NetcodeCheryllSpawner: no route to the Staff Rest Area; warping Cheryll.");
            Warp(_source, _roomPoint);
        }

        // A CharacterController overrides direct teleports, so switch it off for the jump.
        internal static void Warp(Transform who, Transform to)
        {
            if (who == null || to == null) return;
            var controller = who.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            who.SetPositionAndRotation(to.position, to.rotation);
            if (controller != null) controller.enabled = true;
        }
    }
}
