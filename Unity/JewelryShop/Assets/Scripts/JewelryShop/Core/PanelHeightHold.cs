using System;

namespace JewelryShop.Core
{
    /// <summary>The Gem Details Panel's height: held where it opened, so a shaky hand near the
    /// face does not bob it up and down. A move past the deadband makes it glide to the new
    /// height, then hold again.</summary>
    public struct PanelHeightHold
    {
        /// <summary>How far the Gem may move up or down before the panel follows, in metres.
        /// </summary>
        public const float DeadbandM = 0.10f;
        /// <summary>How fast the panel glides to a new height, in metres per second.</summary>
        public const float FollowMPerS = 0.5f;
        private const float SettleM = 0.005f;

        private float _y;
        private bool _isFollowing;

        /// <summary>Holds the panel at this height, e.g. when it opens.</summary>
        public void Reset(float y)
        {
            _y = y;
            _isFollowing = false;
        }

        /// <summary>The panel's height this frame, for a Gem-side target height.</summary>
        public float Next(float targetY, float deltaSeconds)
        {
            if (Math.Abs(targetY - _y) > DeadbandM) _isFollowing = true;
            if (!_isFollowing) return _y;
            float step = FollowMPerS * deltaSeconds, gap = targetY - _y;
            _y = Math.Abs(gap) <= step ? targetY : _y + Math.Sign(gap) * step;
            if (Math.Abs(targetY - _y) < SettleM) _isFollowing = false;
            return _y;
        }
    }
}
