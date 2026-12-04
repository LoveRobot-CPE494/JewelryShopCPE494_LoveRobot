using System;
using System.Text;

namespace JewelryShop.Core
{
    /// <summary>
    /// The wire form of a <see cref="MusicTrackState"/> for the Staff Link (#111): the position as
    /// big-endian int32 milliseconds, then the name in UTF-8. Decode treats input as untrusted.
    /// </summary>
    public static class MusicTrackCodec
    {
        private const int HeaderBytes = 4;
        private const int MaxNameBytes = 256;
        private static readonly Encoding s_utf8 = new UTF8Encoding(false, true);

        /// <summary>The bytes to put on the wire; null if the name cannot be sent.</summary>
        public static byte[] Encode(MusicTrackState state)
        {
            var name = s_utf8.GetBytes(state.TrackName);
            if (name.Length == 0 || name.Length > MaxNameBytes) return null;
            var positionMs = (int)(state.PositionSeconds * 1000f);
            var data = new byte[HeaderBytes + name.Length];
            data[0] = (byte)(positionMs >> 24);
            data[1] = (byte)(positionMs >> 16);
            data[2] = (byte)(positionMs >> 8);
            data[3] = (byte)positionMs;
            name.CopyTo(data, HeaderBytes);
            return data;
        }

        /// <summary>False for anything malformed; the caller ignores it.</summary>
        public static bool TryDecode(byte[] data, out MusicTrackState state)
        {
            state = default;
            if (data == null || data.Length <= HeaderBytes
                || data.Length > HeaderBytes + MaxNameBytes) return false;
            var positionMs = (data[0] << 24) | (data[1] << 16) | (data[2] << 8) | data[3];
            if (positionMs < 0) return false;
            try
            {
                var name = s_utf8.GetString(data, HeaderBytes, data.Length - HeaderBytes);
                state = new MusicTrackState(name, positionMs / 1000f);
                return true;
            }
            catch (ArgumentException) // not valid UTF-8
            {
                return false;
            }
        }
    }
}
