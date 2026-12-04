namespace JewelryShop.Core
{
    /// <summary>
    /// The Customer's side of the shared track (#111): what the Staff Console plays now, worked
    /// out from its last message. Nothing to follow while the Staff Link is down or the messages
    /// stopped (the Staff turned the music off): the Customer then plays its own tracks.
    /// </summary>
    public sealed class MusicFollower
    {
        /// <summary>The Staff Console repeats its track this often.</summary>
        public const double RepeatSeconds = 2;

        /// <summary>Without a message for this long, there is nothing to follow.</summary>
        public const double StaleSeconds = 3 * RepeatSeconds;

        /// <summary>Further apart than this, the Customer jumps to the Staff's position.</summary>
        public const float ToleranceSeconds = 1f;

        private MusicTrackState _state;
        private double _receivedSeconds;
        private bool _hasState;

        /// <summary>The Staff Console said what it plays.</summary>
        public void Receive(MusicTrackState state, double nowSeconds)
        {
            _state = state;
            _receivedSeconds = nowSeconds;
            _hasState = true;
        }

        /// <summary>The Staff Link dropped.</summary>
        public void Clear() => _hasState = false;

        /// <summary>The track to play and where in it now; false to play its own.</summary>
        public bool TryGetTarget(double nowSeconds, out MusicTrackState target)
        {
            target = default;
            var ageSeconds = nowSeconds - _receivedSeconds;
            if (!_hasState || ageSeconds > StaleSeconds) return false;
            target = new MusicTrackState(
                _state.TrackName, _state.PositionSeconds + (float)ageSeconds);
            return true;
        }
    }
}
