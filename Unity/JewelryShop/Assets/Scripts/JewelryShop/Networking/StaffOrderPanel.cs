using JewelryShop.Core;
using TMPro;
using UnityEngine;

namespace JewelryShop.Networking
{
    /// <summary>
    /// Staff Console, read-only: lists the Customer's current Order as it arrives over the Staff
    /// Link (#71). Empties when the Customer clears the Order or the link drops. Text only, no
    /// controls. Rows reuse <see cref="OrderPanelText"/>; the Staff side has no Gem catalog, so
    /// names read as Cut + Color.
    /// </summary>
    public sealed class StaffOrderPanel : MonoBehaviour
    {
        [SerializeField] private StaffLinkBehaviour _link;
        [SerializeField] private TMP_Text _nameColumn;
        [SerializeField] private TMP_Text _priceColumn;
        [SerializeField] private TMP_Text _total;
        [Tooltip("Optional; shown while the Order is empty.")]
        [SerializeField] private TMP_Text _hint;

        private StaffLinkFacade _facade;

        private void Start()
        {
            if (_link == null || _link.Facade == null || _nameColumn == null
                || _priceColumn == null || _total == null)
            {
                Debug.LogWarning(
                    "StaffOrderPanel: link or a text field is unwired; panel stays blank.", this);
                return;
            }
            _facade = _link.Facade;
            _facade.OrderReceived += Show;
            _facade.ConnectionChanged += OnConnectionChanged;
            Show(new Order());
        }

        private void OnDestroy()
        {
            if (_facade == null) return;
            _facade.OrderReceived -= Show;
            _facade.ConnectionChanged -= OnConnectionChanged;
        }

        private void OnConnectionChanged(bool isConnected)
        {
            if (!isConnected) Show(new Order());
        }

        private void Show(Order order)
        {
            var rows = OrderPanelText.Rows(order, null);
            _nameColumn.text = OrderPanelText.NameColumn(rows);
            _priceColumn.text = OrderPanelText.PriceColumn(rows);
            _total.text = OrderPanelText.TotalText(order);
            bool empty = order.Lines.Count == 0;
            _total.gameObject.SetActive(!empty);
            if (_hint != null)
            {
                _hint.text = "No Order yet";
                _hint.gameObject.SetActive(empty);
            }
        }
    }
}
