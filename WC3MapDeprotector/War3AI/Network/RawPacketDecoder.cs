using System.Net;

namespace WC3MapDeprotector.War3AI.Network
{
    /// <summary>
    /// Decoded IPv4 packet metadata containing protocol, endpoints, and payload boundaries.
    /// </summary>
    public class DecodedIpPacket
    {
        public bool IsValid { get; set; }
        public string Protocol { get; set; } = "Unknown";
        public byte ProtocolNumber { get; set; }
        public IPAddress SourceAddress { get; set; }
        public IPAddress DestinationAddress { get; set; }
        public int SourcePort { get; set; }
        public int DestinationPort { get; set; }
        public int HeaderLength { get; set; }
        public int PayloadOffset { get; set; }
        public int PayloadLength { get; set; }
        public byte[] RawBuffer { get; set; }

        public string SourceEndPoint => $"{SourceAddress}:{SourcePort}";
        public string DestinationEndPoint => $"{DestinationAddress}:{DestinationPort}";

        public byte[] ExtractPayload()
        {
            if (!IsValid || PayloadLength <= 0 || RawBuffer == null || PayloadOffset + PayloadLength > RawBuffer.Length)
            {
                return Array.Empty<byte>();
            }

            var payload = new byte[PayloadLength];
            Buffer.BlockCopy(RawBuffer, PayloadOffset, payload, 0, PayloadLength);
            return payload;
        }
    }

    /// <summary>
    /// Decodes raw IPv4 packets and their underlying TCP/UDP segments.
    /// </summary>
    public static class RawPacketDecoder
    {
        public const byte PROTOCOL_TCP = 6;
        public const byte PROTOCOL_UDP = 17;

        /// <summary>
        /// Decodes a raw IPv4 packet buffer starting with the IPv4 header.
        /// </summary>
        public static DecodedIpPacket Decode(byte[] buffer, int offset, int length)
        {
            var result = new DecodedIpPacket
            {
                IsValid = false,
                RawBuffer = buffer
            };

            if (buffer == null || length < 20 || offset < 0 || offset + length > buffer.Length)
            {
                return result;
            }

            var versionAndIhl = buffer[offset];
            var version = (versionAndIhl >> 4) & 0x0F;
            if (version != 4)
            {
                // Only IPv4 is parsed here
                return result;
            }

            var ihl = versionAndIhl & 0x0F;
            var ipHeaderLength = ihl * 4;
            if (ipHeaderLength < 20 || offset + ipHeaderLength > offset + length)
            {
                return result;
            }

            var totalIpLength = (ushort)((buffer[offset + 2] << 8) | buffer[offset + 3]);
            if (totalIpLength < ipHeaderLength || totalIpLength > length)
            {
                totalIpLength = (ushort)length;
            }

            var protocol = buffer[offset + 9];
            var srcIpBytes = new byte[4];
            var dstIpBytes = new byte[4];
            Buffer.BlockCopy(buffer, offset + 12, srcIpBytes, 0, 4);
            Buffer.BlockCopy(buffer, offset + 16, dstIpBytes, 0, 4);

            result.SourceAddress = new IPAddress(srcIpBytes);
            result.DestinationAddress = new IPAddress(dstIpBytes);
            result.ProtocolNumber = protocol;

            var transportOffset = offset + ipHeaderLength;
            var transportLength = totalIpLength - ipHeaderLength;

            if (protocol == PROTOCOL_TCP)
            {
                if (transportLength < 20)
                {
                    return result;
                }

                result.Protocol = "TCP";
                result.SourcePort = (buffer[transportOffset] << 8) | buffer[transportOffset + 1];
                result.DestinationPort = (buffer[transportOffset + 2] << 8) | buffer[transportOffset + 3];

                var dataOffset = (buffer[transportOffset + 12] >> 4) & 0x0F;
                var tcpHeaderLength = dataOffset * 4;
                if (tcpHeaderLength < 20 || tcpHeaderLength > transportLength)
                {
                    return result;
                }

                result.HeaderLength = ipHeaderLength + tcpHeaderLength;
                result.PayloadOffset = transportOffset + tcpHeaderLength;
                result.PayloadLength = transportLength - tcpHeaderLength;
                result.IsValid = true;
                return result;
            }

            if (protocol == PROTOCOL_UDP)
            {
                if (transportLength < 8)
                {
                    return result;
                }

                result.Protocol = "UDP";
                result.SourcePort = (buffer[transportOffset] << 8) | buffer[transportOffset + 1];
                result.DestinationPort = (buffer[transportOffset + 2] << 8) | buffer[transportOffset + 3];

                var udpLength = (buffer[transportOffset + 4] << 8) | buffer[transportOffset + 5];
                var udpPayloadLength = Math.Min(transportLength - 8, udpLength - 8);
                if (udpPayloadLength < 0)
                {
                    udpPayloadLength = 0;
                }

                result.HeaderLength = ipHeaderLength + 8;
                result.PayloadOffset = transportOffset + 8;
                result.PayloadLength = udpPayloadLength;
                result.IsValid = true;
                return result;
            }

            return result;
        }

        /// <summary>
        /// Checks whether the decoded packet involves any of the given ports (either source or destination).
        /// </summary>
        public static bool MatchesPort(DecodedIpPacket packet, int startPort, int endPort)
        {
            if (packet == null || !packet.IsValid)
            {
                return false;
            }

            return (packet.SourcePort >= startPort && packet.SourcePort <= endPort) ||
                   (packet.DestinationPort >= startPort && packet.DestinationPort <= endPort);
        }
    }
}
