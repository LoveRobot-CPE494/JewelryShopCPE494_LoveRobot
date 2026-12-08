using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace JewelryShop.Core
{
    /// <summary>The paper Receipt's text (#91, #550): header, date and time, Order number, one line
    /// per Gem (repeats included), the total and the card footer. Built from a snapshot of the
    /// Order's lines taken at approval.</summary>
    public static class ReceiptText
    {
        public const string Header = "LoveRobot Jewelry";
        private const string DateFormat = "dd MMM yyyy  HH:mm";

        /// <summary>Header, "dd MMM yyyy  HH:mm", "Order #0001", "Name  ฿price" per Gem,
        /// "Total ฿sum", then "APPROVED CARD •••• 0494"; an unknown name shows its Cut + Color.
        /// <paramref name="when"/> is passed in so the text never reads the clock.</summary>
        public static string Build(IReadOnlyList<OrderLine> lines, Func<GemKey, string> nameOf,
            int orderNumber, DateTime when)
        {
            var sb = new StringBuilder(Header).Append('\n')
                .Append(when.ToString(DateFormat, CultureInfo.InvariantCulture)).Append('\n')
                .Append("Order #").Append(orderNumber.ToString("D4", CultureInfo.InvariantCulture))
                .Append('\n');
            int total = 0;
            foreach (var line in lines)
            {
                var name = nameOf?.Invoke(line.Key);
                sb.Append(string.IsNullOrEmpty(name) ? line.Key.ToString() : name)
                  .Append("  ").Append(OrderPanelText.FormatBaht(line.PriceBaht)).Append('\n');
                total += line.PriceBaht;
            }
            return sb.Append("Total ").Append(OrderPanelText.FormatBaht(total)).Append('\n')
                .Append("APPROVED CARD •••• ").Append(CardDigits.LastFour).ToString();
        }

        /// <summary>How many text lines the Receipt has; the paper's length follows it.</summary>
        public static int LineCount(string text)
        {
            int count = 1;
            foreach (var c in text) if (c == '\n') count++;
            return count;
        }
    }
}
