namespace JewelryShop.Core
{
    /// <summary>
    /// AR Mode passthrough or the plain background (spec 019, #240). Pure: the Teleop scene reads
    /// what is available and applies the answer. Anything missing means the plain background, with
    /// the reason in words for the log.
    /// </summary>
    public readonly struct PassthroughDecision
    {
        /// <summary>True: show passthrough. False: keep the plain background.</summary>
        public bool UsePassthrough { get; }

        /// <summary>Why, in a sentence for the log.</summary>
        public string Reason { get; }

        private PassthroughDecision(bool usePassthrough, string reason)
        {
            UsePassthrough = usePassthrough;
            Reason = reason;
        }

        /// <summary>Decide before the camera manager is switched on.</summary>
        public static PassthroughDecision Evaluate(
            bool hasCamera, bool hasCameraManager, bool isXrLoaderActive)
        {
            if (!hasCamera)
                return Plain("no camera is wired to the passthrough controller");
            if (!hasCameraManager)
                return Plain("no AR Camera Manager is wired (or AR Foundation is not installed)");
            if (!isXrLoaderActive)
                return Plain("no XR loader is running (headset not connected, or OpenXR is off)");
            return new PassthroughDecision(true, "passthrough requested");
        }

        /// <summary>Check once the camera manager is on: its subsystem must be running.</summary>
        public static PassthroughDecision Confirm(
            bool isSubsystemRunning, bool isSessionUnsupported)
        {
            if (isSessionUnsupported)
                return Plain("the XR session reports AR as unsupported "
                    + "(turn on 'Passthrough over Meta Horizon Link' in the Link app)");
            if (!isSubsystemRunning)
                return Plain("the camera subsystem did not start in time (is the Meta Quest "
                    + "Camera (Passthrough) OpenXR feature enabled, and Link passthrough on?)");
            return new PassthroughDecision(true, "passthrough is on");
        }

        private static PassthroughDecision Plain(string why) =>
            new PassthroughDecision(false, "plain background: " + why);
    }
}
