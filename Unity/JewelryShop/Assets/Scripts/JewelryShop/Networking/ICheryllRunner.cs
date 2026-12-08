using UnityEngine;

namespace JewelryShop.Networking
{
    /// <summary>
    /// Runs Cheryll on her own to a world point. Lives here because Networking cannot see the
    /// StaffConsole assembly that implements it.
    /// </summary>
    public interface ICheryllRunner
    {
        /// <summary>Start running to the point; false (and no run) when no route exists.</summary>
        bool TryRunTo(Vector3 point);

        /// <summary>Stop a run in progress.</summary>
        void CancelRun();
    }
}
