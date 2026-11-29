using JewelryShop.Core;
using JewelryShop.Networking;
using UnityEngine;

namespace JewelryShop.Storefront
{
    /// <summary>
    /// Quest side of the Staff Console's read-only Order panel (#71): sends the Order Tray's
    /// Order over the Staff Link on every change and once whenever the link (re)connects.
    /// </summary>
    public sealed class OrderLinkSender : MonoBehaviour
    {
        [SerializeField] private OrderTray _tray;
        [SerializeField] private StaffLinkBehaviour _link;

        private StaffLinkFacade _facade;

        private void Start()
        {
            if (_tray == null || _link == null || _link.Facade == null)
            {
                Debug.LogWarning("OrderLinkSender: tray or link is unwired; "
                    + "the Staff Console will not see the Order.", this);
                return;
            }
            _facade = _link.Facade;
            _tray.Order.Changed += Send;
            _facade.ConnectionChanged += OnConnectionChanged;
        }

        private void OnDestroy()
        {
            if (_facade == null) return;
            _tray.Order.Changed -= Send;
            _facade.ConnectionChanged -= OnConnectionChanged;
        }

        private void OnConnectionChanged(bool isConnected)
        {
            if (isConnected) Send();
        }

        private void Send() => _facade.SendOrder(_tray.Order);
    }
}
