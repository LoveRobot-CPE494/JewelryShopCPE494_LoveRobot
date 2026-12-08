using System;

namespace JewelryShop.Core
{
    /// <summary>What Staff help acts on, on the Quest.</summary>
    public interface IStaffHelpTarget
    {
        /// <summary>Send the Payment Card back to the Card Pocket, wherever it is.</summary>
        void ReturnCardToPocket();

        /// <summary>Show the Certificate of the Gem Model held in either hand.</summary>
        /// <returns>False, and nothing shown, when no Gem Model is held.</returns>
        bool ShowCertificate();
    }

    /// <summary>
    /// Staff help on the Quest (ADR-0033): turns a Staff request into its action. The Staff Call
    /// session hands requests over only while In call; the Storefront dev key calls it directly.
    /// </summary>
    public static class StaffHelpRule
    {
        /// <summary>
        /// Act on one request; messages that are not Staff help do nothing. With no Gem held,
        /// ShowCertificate calls <paramref name="onNoGem"/> (the reply to the Staff), if any.
        /// </summary>
        public static void Apply(
            StaffCallMessage request, IStaffHelpTarget target, Action onNoGem = null)
        {
            if (request == StaffCallMessage.ReturnCard) target.ReturnCardToPocket();
            else if (request == StaffCallMessage.ShowCertificate && !target.ShowCertificate())
                onNoGem?.Invoke();
        }
    }
}
