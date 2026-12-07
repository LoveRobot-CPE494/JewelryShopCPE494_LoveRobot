using UnityEngine;

namespace JewelryShop.StaffConsole
{
    [CreateAssetMenu(fileName = "StaffCertificateConfig",
        menuName = "JewelryShop/Staff Console/Certificate Config")]
    public sealed class StaffCertificateConfig : ScriptableObject
    {
        [Tooltip("Press Y while idle to toggle a blank Certificate locally for pose testing.")]
        [SerializeField] private bool _debugOfflinePreview;

        public bool DebugOfflinePreview => _debugOfflinePreview;
    }
}
