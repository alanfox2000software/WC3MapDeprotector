using System.Text;

namespace WC3MapDeprotector.War3AI.Network
{
    /// <summary>
    /// Represents a captured and dissected Warcraft III network packet (W3GS or BNCS).
    /// </summary>
    public class W3GSPacket
    {
        public DateTime Timestamp { get; set; } = DateTime.Now;

        /// <summary>
        /// In-game simulation time since the match started, calculated from lockstep Action turn steps (0x48).
        /// Null if the packet occurred before the match began (lobby/loading screen).
        /// </summary>
        public TimeSpan? InGameTime { get; set; }

        /// <summary>
        /// In-game simulation milliseconds elapsed since match start.
        /// </summary>
        public long? InGameMilliseconds { get; set; }

        /// <summary>
        /// Formatted MM:SS (or HH:MM:SS) string representation of the in-game simulation time.
        /// </summary>
        public string FormattedInGameTime
        {
            get
            {
                if (!InGameTime.HasValue)
                {
                    return "-";
                }
                var t = InGameTime.Value;
                return t.TotalHours >= 1
                    ? $"{((int)t.TotalHours):D2}:{t.Minutes:D2}:{t.Seconds:D2}"
                    : $"{((int)t.TotalMinutes):D2}:{t.Seconds:D2}";
            }
        }

        /// <summary>
        /// High-precision MM:SS.fff representation of the in-game time.
        /// </summary>
        public string FormattedInGameTimePrecise => InGameTime.HasValue
            ? $"{FormattedInGameTime}.{InGameTime.Value.Milliseconds:D3}"
            : "-";

        public string Protocol { get; set; } = "TCP";
        public string SourceEndPoint { get; set; } = string.Empty;
        public string DestinationEndPoint { get; set; } = string.Empty;

        /// <summary>
        /// Magic header byte: 0xF7 for W3GS, 0xFF for BNCS, 0xF8 for GProxy.
        /// </summary>
        public byte Magic { get; set; } = 0xF7;

        /// <summary>
        /// The message/command ID from the packet header.
        /// </summary>
        public byte PacketId { get; set; }

        /// <summary>
        /// Total packet length in bytes as specified in the 4-byte header (includes header + payload).
        /// </summary>
        public ushort Length { get; set; }

        /// <summary>
        /// Payload data excluding the 4-byte header.
        /// </summary>
        public byte[] Payload { get; set; } = Array.Empty<byte>();

        /// <summary>
        /// Complete raw packet bytes (header + payload).
        /// </summary>
        public byte[] RawBytes { get; set; } = Array.Empty<byte>();

        /// <summary>
        /// Identified W3GS packet type enum.
        /// </summary>
        public W3GSPacketType PacketType { get; set; } = W3GSPacketType.Unknown;

        /// <summary>
        /// Human-readable name of the packet.
        /// </summary>
        public string PacketName { get; set; } = "Unknown";

        /// <summary>
        /// One-line summary of decoded content (e.g. chat text, player name, game title).
        /// </summary>
        public string Summary { get; set; } = string.Empty;

        /// <summary>
        /// Extracted key-value fields from payload parsing.
        /// </summary>
        public Dictionary<string, string> Fields { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Generates a standard Wireshark-style hex and ASCII side-by-side dump of the packet.
        /// </summary>
        public string GetHexDump()
        {
            var bytes = RawBytes != null && RawBytes.Length > 0 ? RawBytes : Payload;
            if (bytes == null || bytes.Length == 0)
            {
                return "[Empty packet]";
            }

            var sb = new StringBuilder();
            var timeHeader = InGameTime.HasValue
                ? $"--- Packet 0x{PacketId:X2} ({PacketName}) | Game Time: {FormattedInGameTime} ({InGameMilliseconds} ms) | Length: {Length} bytes | {Protocol} {SourceEndPoint} -> {DestinationEndPoint} ---"
                : $"--- Packet 0x{PacketId:X2} ({PacketName}) | Length: {Length} bytes | {Protocol} {SourceEndPoint} -> {DestinationEndPoint} ---";
            sb.AppendLine(timeHeader);

            for (var offset = 0; offset < bytes.Length; offset += 16)
            {
                sb.Append($"{offset:X4}: ");

                var count = Math.Min(16, bytes.Length - offset);
                for (var i = 0; i < 16; i++)
                {
                    if (i < count)
                    {
                        sb.Append($"{bytes[offset + i]:X2} ");
                    }
                    else
                    {
                        sb.Append("   ");
                    }

                    if (i == 7)
                    {
                        sb.Append(" ");
                    }
                }

                sb.Append(" ");
                for (var i = 0; i < count; i++)
                {
                    var b = bytes[offset + i];
                    sb.Append(b >= 32 && b <= 126 ? (char)b : '.');
                }

                sb.AppendLine();
            }

            return sb.ToString();
        }

        public override string ToString()
        {
            var timePrefix = InGameTime.HasValue
                ? $"[{FormattedInGameTime} | {Timestamp:HH:mm:ss.fff}]"
                : $"[{Timestamp:HH:mm:ss.fff}]";
            return $"{timePrefix} [{Protocol}] {SourceEndPoint} -> {DestinationEndPoint} | {PacketName} (0x{PacketId:X2}) | {Summary}";
        }
    }
}
