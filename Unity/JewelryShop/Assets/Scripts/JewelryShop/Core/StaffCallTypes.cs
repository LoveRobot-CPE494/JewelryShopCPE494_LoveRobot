namespace JewelryShop.Core
{
    /// <summary>Which end of the Staff Call this session runs on.</summary>
    public enum StaffCallRole { Customer, Staff }

    /// <summary>
    /// Customer: Idle, Calling, StaffComing, InCall. Staff: Idle, Incoming, Serving.
    /// </summary>
    public enum StaffCallState { Idle, Calling, StaffComing, InCall, Incoming, Serving }

    /// <summary>
    /// What crosses the link. Customer sends Call and Cancel; Staff sends Answer and Arrived;
    /// either sends HangUp. Resume (Staff to Customer) picks a held call back up after the link
    /// returns. ReturnCard (Staff to Customer) sends the Payment Card to the Card Pocket
    /// (ADR-0033). ShowCertificate (Staff to Customer) shows the held Gem's Certificate;
    /// CertificateNoGem (Customer to Staff) says no Gem is held. Append only: the values are on
    /// the wire.
    /// </summary>
    public enum StaffCallMessage : byte
    {
        Call, Cancel, Answer, HangUp, Arrived, Resume, ReturnCard, ShowCertificate,
        CertificateNoGem,
    }

    /// <summary>
    /// Spawns, moves and removes Cheryll (the Staff Avatar). Host side only: scene
    /// synchronization is off, so she must be spawned from a networked prefab at runtime,
    /// never placed in a scene.
    /// She exists from the moment the link connects until it drops (ADR-0022).
    /// </summary>
    public interface ICheryllSpawner
    {
        /// <summary>Make her networked copy appear (link connected); safe if already there.</summary>
        void Spawn();

        /// <summary>Remove her networked copy (link dropped); safe when she is not there.</summary>
        void Despawn();

        /// <summary>Answer: get to the Serving Spot (run, stay or warp, see CheryllGoTo).</summary>
        void GoToServingSpot();

        /// <summary>Hang-up: run back out through the Staff Door to the Staff Rest Area (warps if no route).</summary>
        void GoToStaffRestArea();
    }

    /// <summary>Safe fallback when no prefab is wired: Cheryll simply never appears.</summary>
    public sealed class NullCheryllSpawner : ICheryllSpawner
    {
        /// <inheritdoc />
        public void Spawn() { }

        /// <inheritdoc />
        public void Despawn() { }

        /// <inheritdoc />
        public void GoToServingSpot() { }

        /// <inheritdoc />
        public void GoToStaffRestArea() { }
    }
}
