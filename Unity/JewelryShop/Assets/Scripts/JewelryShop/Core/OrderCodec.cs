using System;

namespace JewelryShop.Core
{
    /// <summary>
    /// The wire form of an Order for the Staff Link (#71): one count byte, then per line the Cut
    /// byte, the Color byte and the price as a big-endian int32. Names are not sent; the Staff
    /// Console shows Cut + Color. Decode treats every input as untrusted.
    /// </summary>
    public static class OrderCodec
    {
        private const int LineBytes = 6;

        /// <summary>The bytes to put on the wire (at most 255 lines are sent).</summary>
        public static byte[] Encode(Order order)
        {
            int count = Math.Min(order.Lines.Count, byte.MaxValue);
            var data = new byte[1 + count * LineBytes];
            data[0] = (byte)count;
            for (int i = 0; i < count; i++)
            {
                var line = order.Lines[i];
                int at = 1 + i * LineBytes;
                data[at] = (byte)line.Key.Cut;
                data[at + 1] = (byte)line.Key.Color;
                data[at + 2] = (byte)(line.PriceBaht >> 24);
                data[at + 3] = (byte)(line.PriceBaht >> 16);
                data[at + 4] = (byte)(line.PriceBaht >> 8);
                data[at + 5] = (byte)line.PriceBaht;
            }
            return data;
        }

        /// <summary>False for anything malformed (wrong length, unknown Cut/Color, negative
        /// price); the caller ignores it.</summary>
        public static bool TryDecode(byte[] data, out Order order)
        {
            order = null;
            if (data == null || data.Length < 1 || data.Length != 1 + data[0] * LineBytes)
                return false;
            var decoded = new Order(Math.Max(1, (int)data[0]));
            for (int i = 0; i < data[0]; i++)
            {
                int at = 1 + i * LineBytes;
                var cut = (GemCut)data[at];
                var color = (GemColor)data[at + 1];
                int price = (data[at + 2] << 24) | (data[at + 3] << 16)
                    | (data[at + 4] << 8) | data[at + 5];
                if (!Enum.IsDefined(typeof(GemCut), cut) || !Enum.IsDefined(typeof(GemColor), color)
                    || price < 0) return false;
                decoded.Add(new GemKey(cut, color), price, int.MaxValue);
            }
            order = decoded;
            return true;
        }
    }
}
