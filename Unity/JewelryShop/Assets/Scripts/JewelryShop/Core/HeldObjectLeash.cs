using System;

namespace JewelryShop.Core
{
    /// <summary>Tunables of the held-object leash (#377).</summary>
    [Serializable]
    public struct HeldObjectLeashSettings
    {
        /// <summary>Farther than this from the Controller is stuck; 0 or less: off.</summary>
        public float DistanceM;
        /// <summary>Stuck this long snaps it back; 0 or less snaps at once.</summary>
        public float StuckSeconds;

        /// <summary>The spec #374 defaults: 0.5 m for 1 s.</summary>
        public static HeldObjectLeashSettings Defaults => new HeldObjectLeashSettings
        {
            DistanceM = 0.5f,
            StuckSeconds = 1f,
        };
    }

    /// <summary>The leash's answer for one frame.</summary>
    public readonly struct HeldObjectLeashStep
    {
        /// <summary>A step from its parts.</summary>
        public HeldObjectLeashStep(float secondsBeyond, bool isSnapDue)
        {
            SecondsBeyond = secondsBeyond;
            IsSnapDue = isSnapDue;
        }

        /// <summary>Time beyond the distance so far; feed it back next frame.</summary>
        public float SecondsBeyond { get; }
        /// <summary>True when the held object should jump to its Controller now.</summary>
        public bool IsSnapDue { get; }
    }

    /// <summary>Snaps a held object stuck away from its Controller back to it (#377).</summary>
    public static class HeldObjectLeash
    {
        /// <summary>One frame of the leash; within the distance or after a snap the time starts
        /// over.</summary>
        public static HeldObjectLeashStep Next(float distanceM, float secondsBeyond,
            float deltaSeconds, HeldObjectLeashSettings settings)
        {
            if (settings.DistanceM <= 0f || distanceM <= settings.DistanceM)
                return new HeldObjectLeashStep(0f, false);
            var beyond = secondsBeyond + deltaSeconds;
            return beyond >= settings.StuckSeconds
                ? new HeldObjectLeashStep(0f, true)
                : new HeldObjectLeashStep(beyond, false);
        }
    }
}
