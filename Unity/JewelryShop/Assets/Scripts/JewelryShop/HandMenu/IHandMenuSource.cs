using JewelryShop.Core;

namespace JewelryShop.HandMenus
{
    /// <summary>
    /// A scene component that owns a <see cref="HandMenu"/> a <see cref="HandMenuView"/> can draw.
    /// </summary>
    public interface IHandMenuSource
    {
        HandMenu Menu { get; }
    }
}
