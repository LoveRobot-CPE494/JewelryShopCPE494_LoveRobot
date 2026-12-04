namespace JewelryShop.Core
{
    /// <summary>The track the Staff Console plays and how far into it, in seconds.</summary>
    public readonly struct MusicTrackState
    {
        public MusicTrackState(string trackName, float positionSeconds)
        {
            TrackName = trackName;
            PositionSeconds = positionSeconds;
        }

        /// <summary>The audio clip's name: both ends may list their tracks in another order.</summary>
        public string TrackName { get; }

        /// <summary>Seconds from the start of the track.</summary>
        public float PositionSeconds { get; }
    }
}
