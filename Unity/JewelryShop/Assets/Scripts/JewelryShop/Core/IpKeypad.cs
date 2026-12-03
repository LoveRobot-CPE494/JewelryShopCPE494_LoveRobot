namespace JewelryShop.Core
{
    /// <summary>Which address the Settings screen is editing (ADR-0023, ADR-0027).</summary>
    public enum AddressField
    {
        /// <summary>The Staff PC (Staff Link).</summary>
        Host,
        /// <summary>The Robot PC (Teleop, Robot Panel).</summary>
        Robot,
    }

    /// <summary>
    /// Editing rule of the VR numeric keypad: digits and dots, backspace, clear, at most
    /// <see cref="MaxLength"/> characters, one field at a time. Whether the text is a valid
    /// address is only decided on <see cref="TryCommit"/>.
    /// </summary>
    public sealed class IpKeypad
    {
        /// <summary>Longest IPv4 text, 255.255.255.255.</summary>
        public const int MaxLength = 15;

        /// <summary>The field being edited.</summary>
        public AddressField Field { get; private set; }

        /// <summary>The text typed so far.</summary>
        public string Text { get; private set; } = "";

        /// <summary>Starts editing a field from its current value.</summary>
        public void Select(AddressField field, string current)
        {
            Field = field;
            Text = current ?? "";
        }

        /// <summary>Appends a digit or dot; false when refused (other char, or full).</summary>
        public bool Press(char c)
        {
            if (c != '.' && (c < '0' || c > '9')) return false;
            if (Text.Length >= MaxLength) return false;
            Text += c;
            return true;
        }

        /// <summary>Removes the last character; nothing on empty text.</summary>
        public void Backspace()
        {
            if (Text.Length > 0) Text = Text.Substring(0, Text.Length - 1);
        }

        /// <summary>Empties the text.</summary>
        public void Clear() => Text = "";

        /// <summary>True, with the address, when the text is valid IPv4.</summary>
        public bool TryCommit(out string address)
        {
            address = Text;
            return HostAddressResolver.IsValidIPv4(Text);
        }
    }
}
