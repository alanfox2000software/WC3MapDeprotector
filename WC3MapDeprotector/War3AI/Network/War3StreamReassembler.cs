using System.Collections.Concurrent;

namespace WC3MapDeprotector.War3AI.Network
{
    /// <summary>
    /// Reassembles streamed TCP segments into discrete W3GS packets per connection session.
    /// Handles fragmentation, multi-packet segments, and resynchronization after stream corruption.
    /// </summary>
    public class War3StreamReassembler
    {
        private class SessionBuffer
        {
            public MemoryStream Stream { get; } = new();
            public DateTime LastActivity { get; set; } = DateTime.Now;
            public readonly object SyncRoot = new();
        }

        private readonly ConcurrentDictionary<string, SessionBuffer> _sessions = new(StringComparer.OrdinalIgnoreCase);
        private const int MaxSessionBufferSize = 1024 * 1024; // 1 MB max buffer per connection to prevent memory leaks

        /// <summary>
        /// Appends new data to the connection stream and returns all completed W3GS packets.
        /// </summary>
        public List<W3GSPacket> AddData(string connectionKey, byte[] data, int offset, int length, string protocol, string source, string destination)
        {
            var packets = new List<W3GSPacket>();
            if (data == null || length <= 0)
            {
                return packets;
            }

            var session = _sessions.GetOrAdd(connectionKey, _ => new SessionBuffer());

            lock (session.SyncRoot)
            {
                session.LastActivity = DateTime.Now;

                // Protect against memory exhaustion if an unknown protocol is flooding the port
                if (session.Stream.Length + length > MaxSessionBufferSize)
                {
                    session.Stream.SetLength(0);
                }

                session.Stream.Write(data, offset, length);

                var buffer = session.Stream.GetBuffer();
                var currentLength = (int)session.Stream.Length;
                var cursor = 0;

                while (cursor + 4 <= currentLength)
                {
                    var magic = buffer[cursor];
                    if (magic != W3GSPacketParser.W3GS_MAGIC &&
                        magic != W3GSPacketParser.BNCS_MAGIC &&
                        magic != W3GSPacketParser.GPROXY_MAGIC)
                    {
                        cursor++;
                        continue;
                    }

                    var packetId = buffer[cursor + 1];
                    var packetLength = BitConverter.ToUInt16(buffer, cursor + 2);

                    if (packetLength < 4)
                    {
                        cursor++;
                        continue;
                    }

                    if (cursor + packetLength > currentLength)
                    {
                        // Packet is incomplete; wait for next segment
                        break;
                    }

                    var rawBytes = new byte[packetLength];
                    Buffer.BlockCopy(buffer, cursor, rawBytes, 0, packetLength);

                    var payloadLength = packetLength - 4;
                    var payload = new byte[payloadLength];
                    if (payloadLength > 0)
                    {
                        Buffer.BlockCopy(buffer, cursor + 4, payload, 0, payloadLength);
                    }

                    var packet = new W3GSPacket
                    {
                        Timestamp = DateTime.Now,
                        Protocol = protocol,
                        SourceEndPoint = source,
                        DestinationEndPoint = destination,
                        Magic = magic,
                        PacketId = packetId,
                        Length = packetLength,
                        RawBytes = rawBytes,
                        Payload = payload,
                        PacketType = Enum.IsDefined(typeof(W3GSPacketType), packetId) ? (W3GSPacketType)packetId : W3GSPacketType.Unknown,
                        PacketName = W3GSPacketParser.GetPacketTypeName(magic, packetId)
                    };

                    W3GSPacketParser.DissectPacket(packet);
                    packets.Add(packet);

                    cursor += packetLength;
                }

                // Compact leftover bytes
                if (cursor > 0)
                {
                    var remaining = currentLength - cursor;
                    if (remaining > 0)
                    {
                        Buffer.BlockCopy(buffer, cursor, buffer, 0, remaining);
                    }
                    session.Stream.SetLength(remaining);
                    session.Stream.Position = remaining;
                }
            }

            return packets;
        }

        /// <summary>
        /// Cleans up idle sessions that have had no traffic for the specified timeout.
        /// </summary>
        public void CleanupIdleSessions(TimeSpan timeout)
        {
            var cutoff = DateTime.Now - timeout;
            foreach (var kvp in _sessions.ToArray())
            {
                if (kvp.Value.LastActivity < cutoff)
                {
                    if (_sessions.TryRemove(kvp.Key, out var removed))
                    {
                        try { removed.Stream.Dispose(); } catch { }
                    }
                }
            }
        }

        public void Clear()
        {
            foreach (var session in _sessions.Values)
            {
                try { session.Stream.Dispose(); } catch { }
            }
            _sessions.Clear();
        }
    }
}
