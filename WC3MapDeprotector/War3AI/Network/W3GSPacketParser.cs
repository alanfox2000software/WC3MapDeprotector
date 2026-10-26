using System.Globalization;
using System.Text;

namespace WC3MapDeprotector.War3AI.Network
{
    /// <summary>
    /// Dissects raw packet streams or datagrams into structured Warcraft III (W3GS/BNCS) packets.
    /// </summary>
    public static class W3GSPacketParser
    {
        public const byte W3GS_MAGIC = 0xF7;
        public const byte BNCS_MAGIC = 0xFF;
        public const byte GPROXY_MAGIC = 0xF8;

        /// <summary>
        /// Parses all valid Warcraft III packets from a byte buffer.
        /// Handles concatenated packets within a single TCP segment or UDP datagram.
        /// </summary>
        public static List<W3GSPacket> ParsePackets(byte[] buffer, int offset, int length, string protocol = "TCP", string source = "", string destination = "")
        {
            var packets = new List<W3GSPacket>();
            if (buffer == null || length < 4 || offset < 0 || offset + length > buffer.Length)
            {
                return packets;
            }

            var index = offset;
            var end = offset + length;

            while (index + 4 <= end)
            {
                var magic = buffer[index];
                if (magic != W3GS_MAGIC && magic != BNCS_MAGIC && magic != GPROXY_MAGIC)
                {
                    // Scan forward to locate next potential magic byte
                    index++;
                    continue;
                }

                var packetId = buffer[index + 1];
                var packetLength = BitConverter.ToUInt16(buffer, index + 2);

                if (packetLength < 4 || packetLength > 65535)
                {
                    // Invalid packet length header, advance by 1 byte to re-sync
                    index++;
                    continue;
                }

                if (index + packetLength > end)
                {
                    // Incomplete packet in this segment - stopped at boundary
                    break;
                }

                var rawBytes = new byte[packetLength];
                Buffer.BlockCopy(buffer, index, rawBytes, 0, packetLength);

                var payloadLength = packetLength - 4;
                var payload = new byte[payloadLength];
                if (payloadLength > 0)
                {
                    Buffer.BlockCopy(buffer, index + 4, payload, 0, payloadLength);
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
                    PacketName = GetPacketTypeName(magic, packetId)
                };

                DissectPacket(packet);
                packets.Add(packet);

                index += packetLength;
            }

            return packets;
        }

        /// <summary>
        /// Dissects the payload of a packet into typed fields and a human-readable summary.
        /// </summary>
        public static void DissectPacket(W3GSPacket packet)
        {
            if (packet == null || packet.Payload == null)
            {
                return;
            }

            if (packet.Magic == W3GS_MAGIC)
            {
                DissectW3GSPacket(packet);
            }
            else if (packet.Magic == BNCS_MAGIC)
            {
                DissectBNCSPacket(packet);
            }
            else if (packet.Magic == GPROXY_MAGIC)
            {
                packet.Summary = $"[GProxy] Packet ID 0x{packet.PacketId:X2} (Len: {packet.Length})";
            }
        }

        private static void DissectW3GSPacket(W3GSPacket packet)
        {
            var payload = packet.Payload;
            switch (packet.PacketType)
            {
                case W3GSPacketType.Ping:
                case W3GSPacketType.Pong:
                    DissectPingPong(packet);
                    break;

                case W3GSPacketType.ChatMessage:
                case W3GSPacketType.ChatOthers:
                    DissectChatMessage(packet);
                    break;

                case W3GSPacketType.GameInfo:
                    DissectGameInfo(packet);
                    break;

                case W3GSPacketType.PlayerInfo:
                    DissectPlayerInfo(packet);
                    break;

                case W3GSPacketType.SlotInfoJoin:
                    DissectSlotInfoJoin(packet);
                    break;

                case W3GSPacketType.SlotInfo:
                    DissectSlotInfo(packet);
                    break;

                case W3GSPacketType.PlayerLeft:
                    DissectPlayerLeft(packet);
                    break;

                case W3GSPacketType.CountdownStart:
                    packet.Summary = "[Countdown] Game starting countdown started";
                    packet.Fields["Event"] = "CountdownStart";
                    break;

                case W3GSPacketType.CountdownEnd:
                    packet.Summary = "[Countdown] Game starting now (loading map)";
                    packet.Fields["Event"] = "CountdownEnd";
                    break;

                case W3GSPacketType.GameOver:
                    packet.Summary = "[Game Over] Match has concluded";
                    packet.Fields["Event"] = "GameOver";
                    break;

                case W3GSPacketType.PauseGame:
                    packet.Summary = "[Pause] Game paused by player";
                    packet.Fields["Event"] = "PauseGame";
                    break;

                case W3GSPacketType.ResumeGame:
                    packet.Summary = "[Resume] Game resumed";
                    packet.Fields["Event"] = "ResumeGame";
                    break;

                case W3GSPacketType.StartLag:
                    packet.Summary = "[Lag] Waiting for lagging player screen activated";
                    packet.Fields["Event"] = "StartLag";
                    break;

                case W3GSPacketType.StopLag:
                    packet.Summary = "[Lag] Lag screen closed";
                    packet.Fields["Event"] = "StopLag";
                    break;

                case W3GSPacketType.DropRequest:
                    packet.Summary = "[Drop] Lagging player drop vote requested";
                    packet.Fields["Event"] = "DropRequest";
                    break;

                case W3GSPacketType.SetTeam:
                    packet.Summary = "[Lobby] Player changed team";
                    packet.Fields["Event"] = "SetTeam";
                    break;

                case W3GSPacketType.SetColor:
                    packet.Summary = "[Lobby] Player changed slot color";
                    packet.Fields["Event"] = "SetColor";
                    break;

                case W3GSPacketType.SyncData:
                case W3GSPacketType.SyncDataModern:
                    DissectSyncData(packet);
                    break;

                case W3GSPacketType.Action:
                    DissectAction(packet);
                    break;

                case W3GSPacketType.MapCheck:
                    DissectMapCheck(packet);
                    break;

                case W3GSPacketType.MapSize:
                    DissectMapSize(packet);
                    break;

                default:
                    packet.Summary = $"[W3GS] {packet.PacketName} (0x{packet.PacketId:X2}) - {payload.Length} payload bytes";
                    break;
            }
        }

        private static void DissectPingPong(W3GSPacket packet)
        {
            var payload = packet.Payload;
            if (payload.Length >= 4)
            {
                var ticks = BitConverter.ToUInt32(payload, 0);
                packet.Fields["Ticks"] = ticks.ToString();
                packet.Summary = $"[{packet.PacketName}] Tick: {ticks}";
            }
            else
            {
                packet.Summary = $"[{packet.PacketName}]";
            }
        }

        private static void DissectChatMessage(W3GSPacket packet)
        {
            var payload = packet.Payload;
            if (payload.Length < 2)
            {
                packet.Summary = "[Chat] Empty chat packet";
                return;
            }

            var senderId = payload[0];
            packet.Fields["SenderId"] = senderId.ToString();

            // W3GS Chat Message Format:
            // [0] Sender Player ID
            // [1] Target count
            // [2..2+targetCount-1] Target player IDs
            // [offset] Chat Flag (0x20 = All, 0x21 = Allies, 0x22 = Observers, 0x23 = Private)
            // [offset+1..] Null-terminated chat string
            var offset = 1;
            var targetCount = payload[offset++];
            var targets = new List<byte>();

            if (targetCount > 0 && offset + targetCount <= payload.Length)
            {
                for (var i = 0; i < targetCount; i++)
                {
                    targets.Add(payload[offset++]);
                }
            }

            var chatFlag = (byte)0x20;
            if (offset < payload.Length)
            {
                chatFlag = payload[offset++];
            }

            var targetDesc = chatFlag switch
            {
                0x20 => "All",
                0x21 => "Allies",
                0x22 => "Observers",
                0x23 => "Private",
                _ => $"Mode 0x{chatFlag:X2}"
            };

            packet.Fields["ChatTarget"] = targetDesc;
            if (targets.Count > 0)
            {
                packet.Fields["TargetPlayerIds"] = string.Join(",", targets);
            }

            // Extract the string from offset to null byte or end
            var message = ReadNullTerminatedString(payload, offset, out _);
            if (string.IsNullOrEmpty(message) && payload.Length > 2)
            {
                // Fallback scan: search for any printable ASCII sequence in payload
                message = ExtractFirstAsciiString(payload, 1);
            }

            packet.Fields["Message"] = message ?? string.Empty;
            packet.Summary = $"[Chat] Player {senderId} ({targetDesc}): \"{message}\"";
        }

        private static void DissectGameInfo(W3GSPacket packet)
        {
            var payload = packet.Payload;
            // 0x2F GameInfo packet format:
            // [0..3] Product ID ('WAR3' or 'W3XP')
            // [4..7] Version (uint32)
            // [8..11] Game ID (uint32)
            // [12..15] Map checksum / unknown (uint32)
            // [16..] Game Name (null-terminated)
            // [..] Password flag (1 byte)
            // [..] Map Path (null-terminated)
            // [..] Host Name (null-terminated)
            var offset = 0;
            if (payload.Length >= 16)
            {
                var productId = Encoding.ASCII.GetString(payload, 0, 4);
                var version = BitConverter.ToUInt32(payload, 4);
                var gameId = BitConverter.ToUInt32(payload, 8);

                packet.Fields["ProductId"] = productId;
                packet.Fields["Version"] = version.ToString();
                packet.Fields["GameId"] = gameId.ToString();
                offset = 16;
            }

            var gameName = ReadNullTerminatedString(payload, offset, out var afterGameName);
            offset = afterGameName;

            if (offset < payload.Length)
            {
                offset++; // Skip password / status byte
            }

            var mapPath = ReadNullTerminatedString(payload, offset, out var afterMap);
            offset = afterMap;

            var hostName = ReadNullTerminatedString(payload, offset, out _);

            packet.Fields["GameName"] = gameName ?? string.Empty;
            packet.Fields["MapPath"] = mapPath ?? string.Empty;
            packet.Fields["HostName"] = hostName ?? string.Empty;

            var summaryParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(gameName))
            {
                summaryParts.Add($"Game: '{gameName}'");
            }
            if (!string.IsNullOrWhiteSpace(mapPath))
            {
                summaryParts.Add($"Map: '{Path.GetFileName(mapPath)}'");
            }
            if (!string.IsNullOrWhiteSpace(hostName))
            {
                summaryParts.Add($"Host: '{hostName}'");
            }

            packet.Summary = summaryParts.Count > 0 ? $"[Game Info] {string.Join(" | ", summaryParts)}" : "[Game Info] LAN game broadcast";
        }

        private static void DissectPlayerInfo(W3GSPacket packet)
        {
            var payload = packet.Payload;
            if (payload.Length < 1)
            {
                packet.Summary = "[Player Info] Empty player packet";
                return;
            }

            var playerId = payload[0];
            packet.Fields["PlayerId"] = playerId.ToString();

            var playerName = ReadNullTerminatedString(payload, 1, out _);
            if (string.IsNullOrWhiteSpace(playerName))
            {
                playerName = ExtractFirstAsciiString(payload, 1);
            }

            packet.Fields["PlayerName"] = playerName ?? $"Player {playerId}";
            packet.Summary = $"[Player Info] Player #{playerId} '{packet.Fields["PlayerName"]}'";
        }

        private static void DissectSlotInfoJoin(W3GSPacket packet)
        {
            var payload = packet.Payload;
            if (payload == null || payload.Length < 3)
            {
                packet.Summary = "[Slot Info] Empty packet";
                return;
            }

            var offset = 2; // skip slotInfoLength
            var slotCount = payload[offset++];
            var occupiedCount = 0;

            for (var i = 0; i < slotCount && offset + 9 <= payload.Length; i++)
            {
                var slotId = payload[offset++];
                var dlStatus = payload[offset++];
                var slotStatus = payload[offset++];
                offset += 6; // skip computer, team, color, race, diff, handicap
                if (slotStatus == 2) occupiedCount++;
            }

            offset += 6; // skip randomSeed, layout, playerCount
            if (offset < payload.Length)
            {
                var joinId = payload[offset++];
                var joinName = ReadNullTerminatedString(payload, offset, out _);
                packet.Fields["PlayerId"] = joinId.ToString();
                packet.Fields["PlayerName"] = joinName;
                packet.Summary = $"[Lobby Join] Player #{joinId} '{joinName}' joined ({occupiedCount} players in lobby)";
            }
            else
            {
                packet.Summary = $"[Slot Info] {occupiedCount} active player slots";
            }
        }

        private static void DissectSlotInfo(W3GSPacket packet)
        {
            var payload = packet.Payload;
            if (payload == null || payload.Length < 3)
            {
                packet.Summary = "[Slot Info]";
                return;
            }

            var offset = 2;
            var slotCount = payload[offset++];
            packet.Summary = $"[Slot Info] Lobby layout updated ({slotCount} slots)";
        }

        private static void DissectPlayerLeft(W3GSPacket packet)
        {
            var payload = packet.Payload;
            if (payload.Length < 1)
            {
                packet.Summary = "[Player Left] Empty packet";
                return;
            }

            var playerId = payload[0];
            packet.Fields["PlayerId"] = playerId.ToString();

            var reasonDesc = "Left game";
            if (payload.Length >= 5)
            {
                var reason = BitConverter.ToUInt32(payload, 1);
                packet.Fields["ReasonCode"] = $"0x{reason:X8}";
                reasonDesc = reason switch
                {
                    0x01 => "Connection lost / timed out",
                    0x07 => "Left voluntarily",
                    0x08 => "Desynchronized / dropped",
                    0x09 => "Bad packet / protocol error",
                    _ => $"Reason 0x{reason:X2}"
                };
            }

            packet.Fields["Reason"] = reasonDesc;
            packet.Summary = $"[Player Left] Player #{playerId} ({reasonDesc})";
        }

        private static void DissectSyncData(W3GSPacket packet)
        {
            var payload = packet.Payload;
            if (payload == null || payload.Length < 1)
            {
                packet.Summary = "[Sync Data] Empty payload";
                return;
            }

            var offset = 0;
            var prefix = ReadNullTerminatedString(payload, offset, out var afterPrefix);
            offset = afterPrefix;
            var data = ReadNullTerminatedString(payload, offset, out _);

            if (string.IsNullOrWhiteSpace(prefix))
            {
                prefix = ExtractFirstAsciiString(payload, 0) ?? "Sync";
            }

            packet.Fields["SyncPrefix"] = prefix;
            packet.Fields["SyncData"] = data ?? string.Empty;
            packet.Summary = !string.IsNullOrWhiteSpace(data)
                ? $"[Sync Data] '{prefix}': \"{data}\""
                : $"[Sync Data] '{prefix}'";
        }

        private static void DissectAction(W3GSPacket packet)
        {
            var payload = packet.Payload;
            if (payload.Length < 2)
            {
                packet.Summary = $"[Action] Turn Sync ({payload.Length} bytes)";
                return;
            }

            var timeStep = BitConverter.ToUInt16(payload, 0);
            packet.Fields["TimeStep"] = timeStep.ToString();

            // In W3GS lockstep multiplayer, 0x48 carries orders for each player in this turn
            // Format:
            // [0..1] timeStep (uint16)
            // Followed by player action blocks:
            // [offset] playerId (byte)
            // [offset+1..offset+2] actionLength (uint16)
            // [offset+3 .. offset+3+actionLength-1] action commands
            var offset = 2;
            var playerSummaries = new List<string>();
            var actionCounter = 0;

            while (offset + 3 <= payload.Length)
            {
                var playerId = payload[offset];
                var actionLength = BitConverter.ToUInt16(payload, offset + 1);
                offset += 3;

                if (offset + actionLength > payload.Length)
                {
                    break;
                }

                var blockEnd = offset + actionLength;
                var subActions = new List<string>();

                while (offset < blockEnd)
                {
                    actionCounter++;
                    var actionId = payload[offset++];
                    var desc = DissectSubAction(actionId, payload, ref offset, blockEnd, packet, playerId, actionCounter);
                    if (!string.IsNullOrWhiteSpace(desc))
                    {
                        subActions.Add(desc);
                    }
                }

                if (subActions.Count > 0)
                {
                    playerSummaries.Add($"P#{playerId}: {string.Join("; ", subActions)}");
                }

                offset = blockEnd;
            }

            if (playerSummaries.Count > 0)
            {
                packet.Summary = $"[Action] Turn {timeStep}ms | {string.Join(" | ", playerSummaries)}";
            }
            else
            {
                packet.Summary = $"[Action] Turn Sync {timeStep}ms (Keepalive)";
            }
        }

        private static string DissectSubAction(byte actionId, byte[] payload, ref int offset, int blockEnd, W3GSPacket packet, byte playerId, int actionIdx)
        {
            var prefix = $"Action_{actionIdx}";
            packet.Fields[$"{prefix}_PlayerId"] = playerId.ToString();
            packet.Fields[$"{prefix}_Id"] = $"0x{actionId:X2}";

            switch (actionId)
            {
                case 0x01:
                    packet.Fields[$"{prefix}_Type"] = "PauseGame";
                    return "Pause Game";

                case 0x02:
                    packet.Fields[$"{prefix}_Type"] = "ResumeGame";
                    return "Resume Game";

                case 0x03:
                    var speed = offset < blockEnd ? payload[offset++] : (byte)0;
                    var speedDesc = speed switch { 1 => "Slow", 2 => "Normal", 3 => "Fast", _ => speed.ToString() };
                    packet.Fields[$"{prefix}_Speed"] = speedDesc;
                    return $"Set Speed: {speedDesc}";

                case 0x04:
                    return "Increase Speed";

                case 0x05:
                    return "Decrease Speed";

                case 0x06:
                    var saveName = ReadNullTerminatedString(payload, offset, out offset, blockEnd);
                    packet.Fields[$"{prefix}_SaveName"] = saveName;
                    return $"Save Game: '{saveName}'";

                case 0x07:
                    if (offset + 4 <= blockEnd) offset += 4;
                    return "Save Game Finished";

                case 0x10:
                    // Unit order with no target (e.g. Stop, Hold Position)
                    // [1 byte flags] [4 bytes orderId] [8 bytes selection]
                    if (offset + 13 <= blockEnd)
                    {
                        var orderId = BitConverter.ToUInt32(payload, offset + 1);
                        offset += 13;
                        packet.Fields[$"{prefix}_OrderId"] = $"0x{orderId:X8}";
                        return $"Order NoTarget (0x{orderId:X8})";
                    }
                    offset = blockEnd;
                    return "Order NoTarget";

                case 0x11:
                    // Unit order with point target (e.g. Move, Patrol, Attack Ground, Place Building)
                    // [1 flags] [4 orderId] [8 selection] [4 float X] [4 float Y]
                    if (offset + 21 <= blockEnd)
                    {
                        var orderId = BitConverter.ToUInt32(payload, offset + 1);
                        var sel1 = BitConverter.ToUInt32(payload, offset + 5);
                        var sel2 = BitConverter.ToUInt32(payload, offset + 9);
                        var targetX = BitConverter.ToSingle(payload, offset + 13);
                        var targetY = BitConverter.ToSingle(payload, offset + 17);
                        offset += 21;

                        var orderDesc = War3ActionCatalog.ResolveOrderId(orderId);
                        packet.Fields[$"{prefix}_OrderId"] = $"0x{orderId:X8}";
                        packet.Fields[$"{prefix}_OrderName"] = orderDesc;
                        packet.Fields[$"{prefix}_TargetX"] = targetX.ToString("F1", CultureInfo.InvariantCulture);
                        packet.Fields[$"{prefix}_TargetY"] = targetY.ToString("F1", CultureInfo.InvariantCulture);
                        packet.Fields[$"{prefix}_UnitId"] = $"0x{sel1:X8}{sel2:X8}";

                        var xStr = targetX.ToString("F0", CultureInfo.InvariantCulture);
                        var yStr = targetY.ToString("F0", CultureInfo.InvariantCulture);
                        if (orderDesc.Contains("Place "))
                        {
                            return $"{orderDesc} at ({xStr}, {yStr})";
                        }
                        return $"Order {orderDesc} at ({xStr}, {yStr})";
                    }
                    offset = blockEnd;
                    return "Order Point";

                case 0x12:
                    // Unit order with target unit/object (e.g. Attack unit, Follow)
                    if (offset + 29 <= blockEnd)
                    {
                        var orderId = BitConverter.ToUInt32(payload, offset + 1);
                        var targetX = BitConverter.ToSingle(payload, offset + 13);
                        var targetY = BitConverter.ToSingle(payload, offset + 17);
                        offset += 29;
                        var orderDesc = War3ActionCatalog.ResolveOrderId(orderId);
                        packet.Fields[$"{prefix}_OrderId"] = $"0x{orderId:X8}";
                        packet.Fields[$"{prefix}_OrderName"] = orderDesc;
                        var xStr = targetX.ToString("F0", CultureInfo.InvariantCulture);
                        var yStr = targetY.ToString("F0", CultureInfo.InvariantCulture);
                        return $"Order Target {orderDesc} at ({xStr}, {yStr})";
                    }
                    offset = blockEnd;
                    return "Order Target";

                case 0x13:
                    // Drop/give item
                    if (offset + 37 <= blockEnd) offset += 37;
                    else offset = blockEnd;
                    return "Drop Item";

                case 0x14:
                    if (offset + 42 <= blockEnd) offset += 42;
                    else offset = blockEnd;
                    return "Order Point+Object";

                case 0x16:
                    // Selection change: [1 byte mode] [2 bytes count] [count * 8 bytes unit IDs]
                    if (offset + 3 <= blockEnd)
                    {
                        var mode = payload[offset++];
                        var count = BitConverter.ToUInt16(payload, offset);
                        offset += 2;
                        var modeDesc = mode == 1 ? "Add" : (mode == 2 ? "Remove" : "Set");
                        var bytesToSkip = count * 8;
                        if (offset + bytesToSkip <= blockEnd) offset += bytesToSkip;
                        else offset = blockEnd;
                        packet.Fields[$"{prefix}_SelectionMode"] = modeDesc;
                        packet.Fields[$"{prefix}_SelectionCount"] = count.ToString();
                        return $"Select {count} ({modeDesc})";
                    }
                    offset = blockEnd;
                    return "Select Units";

                case 0x17:
                    // Assign group / subgroup
                    if (offset + 9 <= blockEnd) offset += 9;
                    else offset = blockEnd;
                    return "Subgroup Change";

                case 0x19:
                    // Train unit / research tech / buy item / upgrade building
                    // [1 byte flags] [4 bytes orderId] [8 bytes selection] [4 bytes FourCC]
                    if (offset + 17 <= blockEnd)
                    {
                        var sel1 = BitConverter.ToUInt32(payload, offset + 5);
                        var sel2 = BitConverter.ToUInt32(payload, offset + 9);
                        var fourCC = FormatFourCC(payload, offset + 13);
                        offset += 17;

                        var (resolvedName, category) = War3ActionCatalog.ResolveFourCC(fourCC);
                        packet.Fields[$"{prefix}_FourCC"] = fourCC;
                        packet.Fields[$"{prefix}_ResolvedName"] = resolvedName;
                        packet.Fields[$"{prefix}_Category"] = category.ToString();
                        packet.Fields[$"{prefix}_UnitId"] = $"0x{sel1:X8}{sel2:X8}";

                        if (category == War3ActionCatalog.ObjectCategory.BuildingUpgrade)
                        {
                            packet.Fields[$"{prefix}_Action"] = "UpgradeBuilding";
                            return $"Upgrade Unit [0x{sel1:X8}] -> '{resolvedName}' ({fourCC})";
                        }
                        if (category == War3ActionCatalog.ObjectCategory.Research)
                        {
                            packet.Fields[$"{prefix}_Action"] = "ResearchTech";
                            return $"Research '{resolvedName}' ({fourCC})";
                        }
                        if (category == War3ActionCatalog.ObjectCategory.Hero)
                        {
                            packet.Fields[$"{prefix}_Action"] = "ReviveHero";
                            return $"Summon/Revive Hero '{resolvedName}' ({fourCC})";
                        }
                        return $"Train/Build '{resolvedName}' ({fourCC}) on Unit [0x{sel1:X8}]";
                    }
                    offset = blockEnd;
                    return "Train/Build";

                case 0x1A:
                    // Cancel train unit / research / upgrade
                    if (offset + 4 <= blockEnd)
                    {
                        var fourCC = FormatFourCC(payload, offset);
                        offset += 4;
                        var (resolvedName, _) = War3ActionCatalog.ResolveFourCC(fourCC);
                        packet.Fields[$"{prefix}_FourCC"] = fourCC;
                        packet.Fields[$"{prefix}_ResolvedName"] = resolvedName;
                        return $"Cancel '{resolvedName}' ({fourCC})";
                    }
                    offset = blockEnd;
                    return "Cancel Train";

                case 0x1B:
                    // Swap item slots
                    if (offset + 2 <= blockEnd)
                    {
                        var from = payload[offset++];
                        var to = payload[offset++];
                        return $"Swap Item {from}->{to}";
                    }
                    offset = blockEnd;
                    return "Swap Item";

                case 0x50:
                    // Change alliance
                    if (offset + 5 <= blockEnd)
                    {
                        var other = payload[offset++];
                        offset += 4; // Skip alliance flags
                        return $"Alliance with P#{other}";
                    }
                    offset = blockEnd;
                    return "Alliance";

                case 0x51:
                    // Transfer resources to ally
                    if (offset + 9 <= blockEnd)
                    {
                        var to = payload[offset++];
                        var gold = BitConverter.ToUInt32(payload, offset);
                        var lumber = BitConverter.ToUInt32(payload, offset + 4);
                        offset += 8;
                        packet.Fields[$"{prefix}_ToPlayer"] = to.ToString();
                        packet.Fields[$"{prefix}_TransferGold"] = gold.ToString();
                        packet.Fields[$"{prefix}_TransferLumber"] = lumber.ToString();
                        return $"Transfer ({gold}g, {lumber}w) to P#{to}";
                    }
                    offset = blockEnd;
                    return "Transfer Resources";

                case 0x60:
                case 0x77:
                    // Custom map sync data (BlzSendSyncData)
                    var syncPrefix = ReadNullTerminatedString(payload, offset, out offset, blockEnd);
                    var syncData = ReadNullTerminatedString(payload, offset, out offset, blockEnd);
                    packet.Fields[$"{prefix}_SyncTag"] = syncPrefix;
                    packet.Fields[$"{prefix}_SyncValue"] = syncData;
                    var shortData = syncData.Length > 20 ? syncData[..20] + "..." : syncData;
                    return $"Map Sync [{syncPrefix}: \"{shortData}\"]";

                case 0x61:
                    return "ESC Key";

                case 0x66:
                    return "Choose Skill Menu";

                case 0x67:
                    return "Choose Build Menu";

                case 0x68:
                    // Minimap ping
                    if (offset + 12 <= blockEnd)
                    {
                        var pingX = BitConverter.ToSingle(payload, offset);
                        var pingY = BitConverter.ToSingle(payload, offset + 4);
                        offset += 12;
                        packet.Fields[$"{prefix}_PingX"] = pingX.ToString("F0", CultureInfo.InvariantCulture);
                        packet.Fields[$"{prefix}_PingY"] = pingY.ToString("F0", CultureInfo.InvariantCulture);
                        return $"Minimap Ping ({pingX.ToString("F0", CultureInfo.InvariantCulture)}, {pingY.ToString("F0", CultureInfo.InvariantCulture)})";
                    }
                    offset = blockEnd;
                    return "Minimap Ping";

                case 0x6F:
                    // Hero learn skill
                    if (offset + 4 <= blockEnd)
                    {
                        var skillFourCC = FormatFourCC(payload, offset);
                        offset += 4;
                        var (skillName, _) = War3ActionCatalog.ResolveFourCC(skillFourCC);
                        packet.Fields[$"{prefix}_Skill"] = skillFourCC;
                        packet.Fields[$"{prefix}_SkillName"] = skillName;
                        return $"Learn Skill '{skillName}' ({skillFourCC})";
                    }
                    offset = blockEnd;
                    return "Learn Skill";

                case 0x75:
                    if (offset + 8 <= blockEnd) offset += 8;
                    else offset = blockEnd;
                    return "Dialog Button";

                default:
                    // Unknown action command, advance to block end to be safe
                    offset = blockEnd;
                    return $"Action 0x{actionId:X2}";
            }
        }

        public static string FormatFourCC(byte[] buffer, int offset)
        {
            if (buffer == null || offset + 4 > buffer.Length)
            {
                return "????";
            }

            var chars = new char[4];
            for (var i = 0; i < 4; i++)
            {
                // In WC3 memory, FourCC is stored in little-endian order (e.g. 'hfoo' is bytes 'o','o','f','h')
                var b = buffer[offset + (3 - i)];
                chars[i] = b >= 32 && b <= 126 ? (char)b : '?';
            }
            return new string(chars);
        }

        private static void DissectMapCheck(W3GSPacket packet)
        {
            var payload = packet.Payload;
            if (payload.Length >= 4)
            {
                var fileSize = BitConverter.ToUInt32(payload, 0);
                packet.Fields["MapFileSize"] = fileSize.ToString();
                packet.Summary = $"[Map Check] File size: {fileSize:N0} bytes";
            }
            else
            {
                packet.Summary = "[Map Check]";
            }
        }

        private static void DissectMapSize(W3GSPacket packet)
        {
            var payload = packet.Payload;
            if (payload.Length >= 4)
            {
                var size = BitConverter.ToUInt32(payload, 0);
                packet.Fields["FileSize"] = size.ToString();
                packet.Summary = $"[Map Size] {size:N0} bytes";
            }
            else
            {
                packet.Summary = "[Map Size]";
            }
        }

        private static void DissectBNCSPacket(W3GSPacket packet)
        {
            packet.Summary = $"[Battle.net BNCS] Packet ID 0x{packet.PacketId:X2} (Length: {packet.Length} bytes)";
            var text = ExtractFirstAsciiString(packet.Payload, 0);
            if (!string.IsNullOrWhiteSpace(text))
            {
                packet.Fields["ExtractedText"] = text;
                packet.Summary += $" - \"{text}\"";
            }
        }

        public static string ReadNullTerminatedString(byte[] buffer, int offset, out int nextOffset, int maxOffset = -1)
        {
            if (buffer == null || offset < 0 || offset >= buffer.Length)
            {
                nextOffset = offset;
                return string.Empty;
            }

            var limit = maxOffset >= 0 ? Math.Min(buffer.Length, maxOffset) : buffer.Length;
            if (offset >= limit)
            {
                nextOffset = offset;
                return string.Empty;
            }

            var nullIndex = offset;
            while (nullIndex < limit && buffer[nullIndex] != 0)
            {
                nullIndex++;
            }

            var length = nullIndex - offset;
            nextOffset = nullIndex < limit && buffer[nullIndex] == 0 ? nullIndex + 1 : nullIndex;

            if (length == 0)
            {
                return string.Empty;
            }

            try
            {
                // Try UTF-8 first; fallback to ASCII
                return Encoding.UTF8.GetString(buffer, offset, length);
            }
            catch
            {
                return Encoding.ASCII.GetString(buffer, offset, length);
            }
        }

        public static string ExtractFirstAsciiString(byte[] buffer, int startOffset, int minLength = 3)
        {
            if (buffer == null || startOffset >= buffer.Length)
            {
                return null;
            }

            var current = new StringBuilder();
            for (var i = startOffset; i < buffer.Length; i++)
            {
                var b = buffer[i];
                if (b >= 32 && b <= 126)
                {
                    current.Append((char)b);
                }
                else if (b == 0)
                {
                    if (current.Length >= minLength)
                    {
                        return current.ToString();
                    }
                    current.Clear();
                }
                else
                {
                    if (current.Length >= minLength)
                    {
                        return current.ToString();
                    }
                    current.Clear();
                }
            }

            return current.Length >= minLength ? current.ToString() : null;
        }

        public static string GetPacketTypeName(byte magic, byte packetId)
        {
            if (magic == W3GS_MAGIC)
            {
                if (Enum.IsDefined(typeof(W3GSPacketType), packetId))
                {
                    return ((W3GSPacketType)packetId).ToString();
                }
                return $"W3GS_0x{packetId:X2}";
            }
            if (magic == BNCS_MAGIC)
            {
                return $"BNCS_0x{packetId:X2}";
            }
            if (magic == GPROXY_MAGIC)
            {
                return $"GPROXY_0x{packetId:X2}";
            }
            return $"Packet_0x{packetId:X2}";
        }
    }
}
