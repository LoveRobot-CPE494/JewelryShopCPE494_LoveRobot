using UnityEngine;

namespace JewelryShop.StaffConsole
{
    /// <summary>The Seated Skirt Lock: seated, the skirt holds one captured shape over the lap,
    /// the same on every sit (the springs alone land it over or under the thighs depending on
    /// how she sat down). <see cref="StaffConsoleJumpSkirt"/> adds it at runtime.</summary>
    [DefaultExecutionOrder(11010)] // After Vrm10Instance (11000) has solved the springs.
    public sealed class StaffConsoleSeatedSkirtLock : MonoBehaviour
    {
        private StaffConsoleJumpSkirt _skirt;

        public void Init(StaffConsoleJumpSkirt skirt) => _skirt = skirt;

        private void LateUpdate()
        {
            if (_skirt == null || !_skirt.isActiveAndEnabled)
                return;
            var weight = _skirt.SeatWeight;
            if (weight <= 0f)
                return;
            foreach (var (joint, localRotation) in _skirt.SeatedPose)
                joint.localRotation = Quaternion.Slerp(joint.localRotation, localRotation, weight);
        }
    }
}
