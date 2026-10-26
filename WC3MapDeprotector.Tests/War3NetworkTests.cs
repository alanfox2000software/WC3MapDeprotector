using System.Net;
using System.Text;
using WC3MapDeprotector.War3AI;
using WC3MapDeprotector.War3AI.Network;

namespace WC3MapDeprotector.Tests
{
    public class War3NetworkTests
    {
        [Fact]
        public void W3GSPacketParser_dissects_chat_message_packet()
        {
            // Build W3GS Chat Message packet (0xF7, 0x1E)
            // Header: 0xF7, 0x1E, LenLo, LenHi
            // Payload: Sender(1), TargetCount(0), ChatFlag(0x20=All), "gl hf!\0"
            var textBytes = Encoding.UTF8.GetBytes("gl hf!\0");
            var payload = new byte[3 + textBytes.Length];
            payload[0] = 1; // Sender ID = 1
            payload[1] = 0; // Target count = 0
            payload[2] = 0x20; // All
            Buffer.BlockCopy(textBytes, 0, payload, 3, textBytes.Length);

            var packetBuffer = CreateW3GSPacketBuffer(0x1E, payload);
            var packets = W3GSPacketParser.ParsePackets(packetBuffer, 0, packetBuffer.Length, "TCP", "192.168.1.10:6112", "192.168.1.20:6112");

            Assert.Single(packets);
            var packet = packets[0];
            Assert.Equal(W3GSPacketType.ChatMessage, packet.PacketType);
            Assert.Equal("1", packet.Fields["SenderId"]);
            Assert.Equal("All", packet.Fields["ChatTarget"]);
            Assert.Equal("gl hf!", packet.Fields["Message"]);
            Assert.Contains("gl hf!", packet.Summary);
        }

        [Fact]
        public void W3GSPacketParser_dissects_game_info_packet()
        {
            // 0x2F GameInfo packet
            // Product(4) + Version(4) + GameId(4) + Checksum(4) + GameName\0 + Flag(1) + MapPath\0 + Host\0
            using var ms = new MemoryStream();
            using var writer = new BinaryWriter(ms, Encoding.ASCII);

            writer.Write(Encoding.ASCII.GetBytes("WAR3"));
            writer.Write((uint)26); // 1.26
            writer.Write((uint)9999); // Game ID
            writer.Write((uint)0xDEADBEEF); // Map Checksum
            writer.Write(Encoding.UTF8.GetBytes("DotA 6.88 Fix\0"));
            writer.Write((byte)0); // Password/flag
            writer.Write(Encoding.UTF8.GetBytes("Maps\\Download\\DotA_v6.88.w3x\0"));
            writer.Write(Encoding.UTF8.GetBytes("HostCaptain\0"));

            var payload = ms.ToArray();
            var packetBuffer = CreateW3GSPacketBuffer(0x2F, payload);

            var packets = W3GSPacketParser.ParsePackets(packetBuffer, 0, packetBuffer.Length, "UDP", "192.168.1.1:6112", "255.255.255.255:6112");

            Assert.Single(packets);
            var packet = packets[0];
            Assert.Equal(W3GSPacketType.GameInfo, packet.PacketType);
            Assert.Equal("DotA 6.88 Fix", packet.Fields["GameName"]);
            Assert.Equal("Maps\\Download\\DotA_v6.88.w3x", packet.Fields["MapPath"]);
            Assert.Equal("HostCaptain", packet.Fields["HostName"]);
            Assert.Contains("DotA 6.88 Fix", packet.Summary);
        }

        [Fact]
        public void W3GSPacketParser_dissects_player_info_packet()
        {
            // 0x06 PlayerInfo: PlayerId(1) + PlayerName\0
            var nameBytes = Encoding.UTF8.GetBytes("IllidanStormrage\0");
            var payload = new byte[1 + nameBytes.Length];
            payload[0] = 3; // Player ID 3
            Buffer.BlockCopy(nameBytes, 0, payload, 1, nameBytes.Length);

            var packetBuffer = CreateW3GSPacketBuffer(0x06, payload);
            var packets = W3GSPacketParser.ParsePackets(packetBuffer, 0, packetBuffer.Length);

            Assert.Single(packets);
            var packet = packets[0];
            Assert.Equal(W3GSPacketType.PlayerInfo, packet.PacketType);
            Assert.Equal("3", packet.Fields["PlayerId"]);
            Assert.Equal("IllidanStormrage", packet.Fields["PlayerName"]);
            Assert.Contains("IllidanStormrage", packet.Summary);
        }

        [Fact]
        public void W3GSPacketParser_dissects_player_left_packet()
        {
            // 0x07 PlayerLeft: PlayerId(1) + Reason(4)
            var payload = new byte[5];
            payload[0] = 2; // Player ID 2
            BitConverter.GetBytes((uint)0x07).CopyTo(payload, 1); // Left voluntarily

            var packetBuffer = CreateW3GSPacketBuffer(0x07, payload);
            var packets = W3GSPacketParser.ParsePackets(packetBuffer, 0, packetBuffer.Length);

            Assert.Single(packets);
            var packet = packets[0];
            Assert.Equal(W3GSPacketType.PlayerLeft, packet.PacketType);
            Assert.Equal("2", packet.Fields["PlayerId"]);
            Assert.Equal("Left voluntarily", packet.Fields["Reason"]);
            Assert.Contains("Left voluntarily", packet.Summary);
        }

        [Fact]
        public void W3GSPacketParser_dissects_ping_and_pong_packets()
        {
            var tickBytes = BitConverter.GetBytes((uint)54321);
            var pingBuffer = CreateW3GSPacketBuffer(0x01, tickBytes);
            var pongBuffer = CreateW3GSPacketBuffer(0x42, tickBytes);

            var pingPackets = W3GSPacketParser.ParsePackets(pingBuffer, 0, pingBuffer.Length);
            var pongPackets = W3GSPacketParser.ParsePackets(pongBuffer, 0, pongBuffer.Length);

            Assert.Single(pingPackets);
            Assert.Equal(W3GSPacketType.Ping, pingPackets[0].PacketType);
            Assert.Equal("54321", pingPackets[0].Fields["Ticks"]);

            Assert.Single(pongPackets);
            Assert.Equal(W3GSPacketType.Pong, pongPackets[0].PacketType);
            Assert.Equal("54321", pongPackets[0].Fields["Ticks"]);
        }

        [Fact]
        public void W3GSPacketParser_parses_multiple_packets_in_single_buffer()
        {
            var ping1 = CreateW3GSPacketBuffer(0x01, BitConverter.GetBytes((uint)100));
            var ping2 = CreateW3GSPacketBuffer(0x01, BitConverter.GetBytes((uint)200));

            var combined = new byte[ping1.Length + ping2.Length];
            Buffer.BlockCopy(ping1, 0, combined, 0, ping1.Length);
            Buffer.BlockCopy(ping2, 0, combined, ping1.Length, ping2.Length);

            var packets = W3GSPacketParser.ParsePackets(combined, 0, combined.Length);

            Assert.Equal(2, packets.Count);
            Assert.Equal("100", packets[0].Fields["Ticks"]);
            Assert.Equal("200", packets[1].Fields["Ticks"]);
        }

        [Fact]
        public void War3StreamReassembler_reassembles_split_packets()
        {
            var reassembler = new War3StreamReassembler();
            var ping = CreateW3GSPacketBuffer(0x01, BitConverter.GetBytes((uint)9999));

            // Split across two chunks: chunk 1 has 3 bytes (incomplete header), chunk 2 has the rest
            var chunk1 = new byte[3];
            var chunk2 = new byte[ping.Length - 3];
            Buffer.BlockCopy(ping, 0, chunk1, 0, 3);
            Buffer.BlockCopy(ping, 3, chunk2, 0, ping.Length - 3);

            var result1 = reassembler.AddData("conn1", chunk1, 0, chunk1.Length, "TCP", "src", "dst");
            Assert.Empty(result1); // Not enough for complete packet

            var result2 = reassembler.AddData("conn1", chunk2, 0, chunk2.Length, "TCP", "src", "dst");
            Assert.Single(result2);
            Assert.Equal(W3GSPacketType.Ping, result2[0].PacketType);
            Assert.Equal("9999", result2[0].Fields["Ticks"]);
        }

        [Fact]
        public void RawPacketDecoder_decodes_ipv4_tcp_packet()
        {
            var payload = new byte[] { 0xF7, 0x01, 0x08, 0x00, 0x01, 0x02, 0x03, 0x04 };
            var rawIp = CreateSyntheticIPv4TcpPacket(
                srcIp: IPAddress.Parse("192.168.1.100"),
                dstIp: IPAddress.Parse("192.168.1.200"),
                srcPort: 6112,
                dstPort: 54321,
                payload: payload);

            var decoded = RawPacketDecoder.Decode(rawIp, 0, rawIp.Length);

            Assert.True(decoded.IsValid);
            Assert.Equal("TCP", decoded.Protocol);
            Assert.Equal(6112, decoded.SourcePort);
            Assert.Equal(54321, decoded.DestinationPort);
            Assert.True(RawPacketDecoder.MatchesPort(decoded, 6112, 6119));

            var extracted = decoded.ExtractPayload();
            Assert.Equal(payload, extracted);
        }

        [Fact]
        public void RawPacketDecoder_decodes_ipv4_udp_packet()
        {
            var payload = new byte[] { 0xF7, 0x2F, 0x04, 0x00 };
            var rawIp = CreateSyntheticIPv4UdpPacket(
                srcIp: IPAddress.Parse("10.0.0.1"),
                dstIp: IPAddress.Parse("10.0.0.255"),
                srcPort: 6112,
                dstPort: 6112,
                payload: payload);

            var decoded = RawPacketDecoder.Decode(rawIp, 0, rawIp.Length);

            Assert.True(decoded.IsValid);
            Assert.Equal("UDP", decoded.Protocol);
            Assert.Equal(6112, decoded.SourcePort);
            Assert.Equal(6112, decoded.DestinationPort);
            Assert.True(RawPacketDecoder.MatchesPort(decoded, 6112, 6119));

            var extracted = decoded.ExtractPayload();
            Assert.Equal(payload, extracted);
        }

        [Fact]
        public void W3GSPacketParser_dissects_ingame_actions()
        {
            // Build W3GS Action Packet (0x48) with in-game commands:
            // timeStep: 100ms
            // Player 1 block (actionLength):
            //   0x11: Order Point (targetX = 1200f, targetY = -3400f)
            //   0x19: Train Unit ('hfoo')
            //   0x68: Minimap Ping (500f, 600f)
            // Player 2 block:
            //   0x60: Trigger Sync Data (Tag: "HERO\0", Data: "Paladin\0")
            using var ms = new MemoryStream();
            using var writer = new BinaryWriter(ms);

            writer.Write((ushort)100); // TimeStep: 100ms

            // Player 1 commands
            using var p1Ms = new MemoryStream();
            using var p1Writer = new BinaryWriter(p1Ms);

            // Action 0x11: Unit order point target
            p1Writer.Write((byte)0x11);
            p1Writer.Write((byte)0); // flags
            p1Writer.Write((uint)0xD0003); // orderId (e.g. smart/attack/move)
            p1Writer.Write((ulong)12345); // selection
            p1Writer.Write(1200.0f); // X
            p1Writer.Write(-3400.0f); // Y

            // Action 0x19: Train unit (hfoo -> 'o','o','f','h')
            p1Writer.Write((byte)0x19);
            p1Writer.Write((byte)0); // flags
            p1Writer.Write((uint)0xD0004); // orderId
            p1Writer.Write((ulong)67890); // selection
            p1Writer.Write(new byte[] { (byte)'o', (byte)'o', (byte)'f', (byte)'h' }); // hfoo

            // Action 0x68: Minimap ping
            p1Writer.Write((byte)0x68);
            p1Writer.Write(500.0f); // X
            p1Writer.Write(600.0f); // Y
            p1Writer.Write((uint)3000); // duration

            var p1Bytes = p1Ms.ToArray();

            // Player 2 commands (Custom Map Sync Data)
            using var p2Ms = new MemoryStream();
            using var p2Writer = new BinaryWriter(p2Ms);
            p2Writer.Write((byte)0x60);
            p2Writer.Write(Encoding.UTF8.GetBytes("HERO\0"));
            p2Writer.Write(Encoding.UTF8.GetBytes("Paladin\0"));
            var p2Bytes = p2Ms.ToArray();

            // Write Player 1 block
            writer.Write((byte)1); // Player ID 1
            writer.Write((ushort)p1Bytes.Length);
            writer.Write(p1Bytes);

            // Write Player 2 block
            writer.Write((byte)2); // Player ID 2
            writer.Write((ushort)p2Bytes.Length);
            writer.Write(p2Bytes);

            var payload = ms.ToArray();
            var packetBuffer = CreateW3GSPacketBuffer(0x48, payload);

            var packets = W3GSPacketParser.ParsePackets(packetBuffer, 0, packetBuffer.Length);

            Assert.Single(packets);
            var packet = packets[0];
            Assert.Equal(W3GSPacketType.Action, packet.PacketType);
            Assert.Equal("100", packet.Fields["TimeStep"]);
            Assert.Equal("1200.0", packet.Fields["Action_1_TargetX"]);
            Assert.Equal("-3400.0", packet.Fields["Action_1_TargetY"]);
            Assert.Equal("hfoo", packet.Fields["Action_2_FourCC"]);
            Assert.Equal("500", packet.Fields["Action_3_PingX"]);
            Assert.Equal("600", packet.Fields["Action_3_PingY"]);
            Assert.Equal("HERO", packet.Fields["Action_4_SyncTag"]);
            Assert.Equal("Paladin", packet.Fields["Action_4_SyncValue"]);

            Assert.Contains("Turn 100ms", packet.Summary);
            Assert.Contains("1200, -3400", packet.Summary);
            Assert.Contains("Footman", packet.Summary);
            Assert.Contains("Minimap Ping (500, 600)", packet.Summary);
            Assert.Contains("Map Sync [HERO: \"Paladin\"]", packet.Summary);
        }

        [Fact]
        public void W3GSPacketParser_dissects_building_placement_and_unit_upgrades()
        {
            // Scenario:
            // 1. Worker places a Farm (order: humanfarm 0x000D0038) at (X=2500, Y=1800)
            // 2. Scout Tower [ID 0x000000010000002A] upgrades to Guard Tower ('hgtw')
            // 3. Town Hall [ID 0x000000020000003B] upgrades to Keep ('hkee')
            // 4. Blacksmith researches Iron Forged Swords ('Rhme')
            using var ms = new MemoryStream();
            using var writer = new BinaryWriter(ms);
            writer.Write((ushort)50); // 50ms turn

            using var p1Ms = new MemoryStream();
            using var p1Writer = new BinaryWriter(p1Ms);

            // 1. Place Farm at (2500, 1800)
            p1Writer.Write((byte)0x11);
            p1Writer.Write((byte)0); // flags
            p1Writer.Write((uint)0x000D0038); // humanfarm orderId
            p1Writer.Write((ulong)0x1000); // Peasant unit ID
            p1Writer.Write(2500.0f); // targetX
            p1Writer.Write(1800.0f); // targetY

            // 2. Upgrade Tower to Guard Tower ('hgtw' -> 'w','t','g','h')
            p1Writer.Write((byte)0x19);
            p1Writer.Write((byte)0); // flags
            p1Writer.Write((uint)0xD0005);
            p1Writer.Write((uint)0x0000002A); // selection1 (Tower instance ID)
            p1Writer.Write((uint)0x00000001); // selection2
            p1Writer.Write(new byte[] { (byte)'w', (byte)'t', (byte)'g', (byte)'h' }); // hgtw

            // 3. Upgrade Town Hall to Keep ('hkee' -> 'e','e','k','h')
            p1Writer.Write((byte)0x19);
            p1Writer.Write((byte)0);
            p1Writer.Write((uint)0xD0006);
            p1Writer.Write((uint)0x0000003B); // Town Hall instance ID
            p1Writer.Write((uint)0x00000002);
            p1Writer.Write(new byte[] { (byte)'e', (byte)'e', (byte)'k', (byte)'h' }); // hkee

            // 4. Research Iron Forged Swords ('Rhme' -> 'e','m','h','R')
            p1Writer.Write((byte)0x19);
            p1Writer.Write((byte)0);
            p1Writer.Write((uint)0xD0007);
            p1Writer.Write((ulong)0x3000);
            p1Writer.Write(new byte[] { (byte)'e', (byte)'m', (byte)'h', (byte)'R' }); // Rhme

            var p1Bytes = p1Ms.ToArray();
            writer.Write((byte)1); // Player 1
            writer.Write((ushort)p1Bytes.Length);
            writer.Write(p1Bytes);

            var payload = ms.ToArray();
            var packetBuffer = CreateW3GSPacketBuffer(0x48, payload);

            var packets = W3GSPacketParser.ParsePackets(packetBuffer, 0, packetBuffer.Length);

            Assert.Single(packets);
            var packet = packets[0];

            // Verify Building Placement
            Assert.Equal("2500.0", packet.Fields["Action_1_TargetX"]);
            Assert.Equal("1800.0", packet.Fields["Action_1_TargetY"]);
            Assert.Contains("humanfarm", packet.Fields["Action_1_OrderName"]);
            Assert.Contains("Place Farm", packet.Summary);
            Assert.Contains("2500, 1800", packet.Summary);

            // Verify Tower Upgrade to Guard Tower
            Assert.Equal("hgtw", packet.Fields["Action_2_FourCC"]);
            Assert.Equal("Guard Tower", packet.Fields["Action_2_ResolvedName"]);
            Assert.Equal("BuildingUpgrade", packet.Fields["Action_2_Category"]);
            Assert.Equal("0x0000002A00000001", packet.Fields["Action_2_UnitId"]);
            Assert.Contains("Upgrade Unit [0x0000002A] -> 'Guard Tower' (hgtw)", packet.Summary);

            // Verify Town Hall Upgrade to Keep
            Assert.Equal("hkee", packet.Fields["Action_3_FourCC"]);
            Assert.Equal("Keep", packet.Fields["Action_3_ResolvedName"]);
            Assert.Equal("BuildingUpgrade", packet.Fields["Action_3_Category"]);
            Assert.Contains("Upgrade Unit [0x0000003B] -> 'Keep' (hkee)", packet.Summary);

            // Verify Tech Research
            Assert.Equal("Rhme", packet.Fields["Action_4_FourCC"]);
            Assert.Equal("Iron Forged Swords", packet.Fields["Action_4_ResolvedName"]);
            Assert.Equal("Research", packet.Fields["Action_4_Category"]);
            Assert.Contains("Research 'Iron Forged Swords' (Rhme)", packet.Summary);
        }

        [Fact]
        public void W3GSPacketParser_dissects_pause_resume_and_sync()
        {
            var pauseBuffer = CreateW3GSPacketBuffer(0x22, Array.Empty<byte>());
            var resumeBuffer = CreateW3GSPacketBuffer(0x23, Array.Empty<byte>());

            var pausePackets = W3GSPacketParser.ParsePackets(pauseBuffer, 0, pauseBuffer.Length);
            var resumePackets = W3GSPacketParser.ParsePackets(resumeBuffer, 0, resumeBuffer.Length);

            Assert.Single(pausePackets);
            Assert.Equal(W3GSPacketType.PauseGame, pausePackets[0].PacketType);
            Assert.Contains("Game paused", pausePackets[0].Summary);

            Assert.Single(resumePackets);
            Assert.Equal(W3GSPacketType.ResumeGame, resumePackets[0].PacketType);
            Assert.Contains("Game resumed", resumePackets[0].Summary);
        }

        [Fact]
        public void War3NetworkMonitor_tracks_stats_and_exports_logs()
        {
            using var monitor = new War3NetworkMonitor();

            // Feed synthetic ping packet
            var ping = CreateW3GSPacketBuffer(0x01, BitConverter.GetBytes((uint)123));
            monitor.Sniffer.ProcessPayloadData(ping, "TCP", "1.1.1.1:6112", "2.2.2.2:6112");

            // Feed synthetic chat packet
            var textBytes = Encoding.UTF8.GetBytes("gg wp\0");
            var chatPayload = new byte[3 + textBytes.Length];
            chatPayload[0] = 1;
            chatPayload[1] = 0;
            chatPayload[2] = 0x20;
            Buffer.BlockCopy(textBytes, 0, chatPayload, 3, textBytes.Length);
            var chat = CreateW3GSPacketBuffer(0x1E, chatPayload);
            monitor.Sniffer.ProcessPayloadData(chat, "TCP", "1.1.1.1:6112", "2.2.2.2:6112");

            Assert.Equal(2, monitor.Stats.TotalPackets);
            Assert.Equal(1, monitor.Stats.ChatMessagesCount);
            Assert.Equal(1, monitor.Stats.PingPongCount);

            var packets = monitor.GetPackets(50);
            Assert.Equal(2, packets.Count);

            var chats = monitor.GetPackets(50, typeFilter: W3GSPacketType.ChatMessage);
            Assert.Single(chats);
            Assert.Equal("gg wp", chats[0].Fields["Message"]);

            // Test export
            var tempTxt = Path.GetTempFileName();
            var tempJson = Path.GetTempFileName();
            try
            {
                monitor.ExportToText(tempTxt);
                Assert.True(File.Exists(tempTxt));
                var textContent = File.ReadAllText(tempTxt);
                Assert.Contains("ChatMessage", textContent);
                Assert.Contains("gg wp", textContent);

                monitor.ExportToJson(tempJson);
                Assert.True(File.Exists(tempJson));
                var jsonContent = File.ReadAllText(tempJson);
                Assert.Contains("ChatMessage", jsonContent);
                Assert.Contains("gg wp", jsonContent);
            }
            finally
            {
                try { File.Delete(tempTxt); } catch { }
                try { File.Delete(tempJson); } catch { }
            }
        }

        [Fact]
        public void War3GameSessionRecorder_records_events_and_generates_ai_documents()
        {
            var tempDir = Path.Combine(Path.GetTempPath(), "War3RecordingsTest_" + Guid.NewGuid().ToString("N")[..8]);
            try
            {
                using var recorder = new War3GameSessionRecorder
                {
                    OutputDirectory = tempDir
                };

                var started = recorder.StartSession("Championship Match", "Maps\\(2)EchoIsles.w3x");
                Assert.True(started);

                // 1. Placement of Farm
                using var p1Ms = new MemoryStream();
                using var p1Writer = new BinaryWriter(p1Ms);
                p1Writer.Write((byte)0x11);
                p1Writer.Write((byte)0);
                p1Writer.Write((uint)0x000D0038); // Place Farm
                p1Writer.Write((ulong)0x1000); // Peasant ID
                p1Writer.Write(2100.0f); // X
                p1Writer.Write(-1500.0f); // Y
                var p1Bytes = p1Ms.ToArray();

                using var actionMs = new MemoryStream();
                using var actionWriter = new BinaryWriter(actionMs);
                actionWriter.Write((ushort)250); // 250ms
                actionWriter.Write((byte)1); // Player 1
                actionWriter.Write((ushort)p1Bytes.Length);
                actionWriter.Write(p1Bytes);

                var actionPacketBytes = CreateW3GSPacketBuffer(0x48, actionMs.ToArray());
                var actionPackets = W3GSPacketParser.ParsePackets(actionPacketBytes, 0, actionPacketBytes.Length);
                Assert.Single(actionPackets);
                recorder.ProcessPacket(actionPackets[0]);

                // 2. Chat packet
                var chatBytes = Encoding.UTF8.GetBytes("good luck have fun\0");
                var chatPayload = new byte[3 + chatBytes.Length];
                chatPayload[0] = 1;
                chatPayload[1] = 0;
                chatPayload[2] = 0x20;
                Buffer.BlockCopy(chatBytes, 0, chatPayload, 3, chatBytes.Length);
                var chatPackets = W3GSPacketParser.ParsePackets(CreateW3GSPacketBuffer(0x1E, chatPayload), 0, 4 + chatPayload.Length);
                Assert.Single(chatPackets);
                recorder.ProcessPacket(chatPackets[0]);

                // 3. Stop session
                recorder.StopSession();

                // Assert files were created
                Assert.True(File.Exists(recorder.CurrentJsonlPath), "JSONL file was not created");
                Assert.True(File.Exists(recorder.CurrentMarkdownPath), "Markdown file was not created");

                // Check JSONL content
                var jsonlLines = File.ReadAllLines(recorder.CurrentJsonlPath);
                Assert.True(jsonlLines.Length >= 2);
                Assert.Contains("PLACE_BUILDING", jsonlLines[0]);
                Assert.Contains("2100", jsonlLines[0]);
                Assert.Contains("CHAT", jsonlLines[1]);
                Assert.Contains("good luck have fun", jsonlLines[1]);

                // Check Markdown AI Strategy Report content
                var mdContent = File.ReadAllText(recorder.CurrentMarkdownPath);
                Assert.Contains("# Warcraft III Match Strategy Dossier", mdContent);
                Assert.Contains("Championship Match", mdContent);
                Assert.Contains("(2)EchoIsles.w3x", mdContent);
                Assert.Contains("Opening Build Orders", mdContent);
                Assert.Contains("Place Farm", mdContent);
                Assert.Contains("good luck have fun", mdContent);
                Assert.Contains("AI Strategic Coaching & Analysis Prompt", mdContent);
            }
            finally
            {
                try
                {
                    if (Directory.Exists(tempDir))
                    {
                        Directory.Delete(tempDir, true);
                    }
                }
                catch { }
            }
        }

        [Fact]
        public void War3PlayerRoster_dissects_player_names_and_resources()
        {
            var roster = new War3PlayerRoster();

            // 1. Process 0x06 PlayerInfo packet for Player 1: "Arthas"
            var nameBytes1 = Encoding.UTF8.GetBytes("Arthas\0");
            var p1Payload = new byte[1 + nameBytes1.Length];
            p1Payload[0] = 1;
            Buffer.BlockCopy(nameBytes1, 0, p1Payload, 1, nameBytes1.Length);
            var p1Packets = W3GSPacketParser.ParsePackets(CreateW3GSPacketBuffer(0x06, p1Payload), 0, 4 + p1Payload.Length);
            roster.ProcessPacket(p1Packets[0]);

            // 2. Process 0x06 PlayerInfo packet for Player 2: "Thrall"
            var nameBytes2 = Encoding.UTF8.GetBytes("Thrall\0");
            var p2Payload = new byte[1 + nameBytes2.Length];
            p2Payload[0] = 2;
            Buffer.BlockCopy(nameBytes2, 0, p2Payload, 1, nameBytes2.Length);
            var p2Packets = W3GSPacketParser.ParsePackets(CreateW3GSPacketBuffer(0x06, p2Payload), 0, 4 + p2Payload.Length);
            roster.ProcessPacket(p2Packets[0]);

            var p1 = roster.GetPlayer(1);
            var p2 = roster.GetPlayer(2);
            Assert.NotNull(p1);
            Assert.NotNull(p2);
            Assert.Equal("Arthas", p1.Name);
            Assert.Equal("Thrall", p2.Name);

            // 3. Custom Map Resource Sync via 0x60 BlzSendSyncData
            // Player 1 syncs Gold: "1:850" and Wood/Crystal: "1:320"
            using var syncMs = new MemoryStream();
            using var syncWriter = new BinaryWriter(syncMs);
            syncWriter.Write((ushort)50); // TimeStep

            using var p1SyncMs = new MemoryStream();
            using var p1SyncWriter = new BinaryWriter(p1SyncMs);
            p1SyncWriter.Write((byte)0x60);
            p1SyncWriter.Write(Encoding.UTF8.GetBytes("GOLD\0"));
            p1SyncWriter.Write(Encoding.UTF8.GetBytes("1:850\0"));
            p1SyncWriter.Write((byte)0x60);
            p1SyncWriter.Write(Encoding.UTF8.GetBytes("CRYSTAL\0"));
            p1SyncWriter.Write(Encoding.UTF8.GetBytes("1:320\0"));
            var p1SyncBytes = p1SyncMs.ToArray();

            syncWriter.Write((byte)1);
            syncWriter.Write((ushort)p1SyncBytes.Length);
            syncWriter.Write(p1SyncBytes);

            var syncPayload = syncMs.ToArray();
            var syncPackets = W3GSPacketParser.ParsePackets(CreateW3GSPacketBuffer(0x48, syncPayload), 0, 4 + syncPayload.Length);
            roster.ProcessPacket(syncPackets[0]);

            Assert.Equal(850, p1.CurrentGold);
            Assert.Equal(320, p1.CurrentWoodOrCrystal);

            // 4. In-game Tribute (Action 0x51): Player 1 sends 200 Gold and 100 Lumber to Player 2
            using var tribMs = new MemoryStream();
            using var tribWriter = new BinaryWriter(tribMs);
            tribWriter.Write((ushort)50);

            using var p1TribMs = new MemoryStream();
            using var p1TribWriter = new BinaryWriter(p1TribMs);
            p1TribWriter.Write((byte)0x51);
            p1TribWriter.Write((byte)2); // To Player 2
            p1TribWriter.Write((uint)200); // 200 Gold
            p1TribWriter.Write((uint)100); // 100 Lumber
            var p1TribBytes = p1TribMs.ToArray();

            tribWriter.Write((byte)1);
            tribWriter.Write((ushort)p1TribBytes.Length);
            tribWriter.Write(p1TribBytes);

            var tribPayload = tribMs.ToArray();
            var tribPackets = W3GSPacketParser.ParsePackets(CreateW3GSPacketBuffer(0x48, tribPayload), 0, 4 + tribPayload.Length);
            roster.ProcessPacket(tribPackets[0]);

            Assert.Equal(650, p1.CurrentGold); // 850 - 200
            Assert.Equal(220, p1.CurrentWoodOrCrystal); // 320 - 100
            Assert.Equal(200, p1.GoldTributesSent);
            Assert.Equal(100, p1.LumberTributesSent);

            Assert.Equal(200, p2.GoldTributesReceived);
            Assert.Equal(100, p2.LumberTributesReceived);
            Assert.Equal(200, p2.CurrentGold); // 0 + 200
            Assert.Equal(100, p2.CurrentWoodOrCrystal); // 0 + 100

            // 5. Training unit spending (hfoo = 135 gold)
            using var trainMs = new MemoryStream();
            using var trainWriter = new BinaryWriter(trainMs);
            trainWriter.Write((ushort)50);

            using var p1TrainMs = new MemoryStream();
            using var p1TrainWriter = new BinaryWriter(p1TrainMs);
            p1TrainWriter.Write((byte)0x19);
            p1TrainWriter.Write((byte)0);
            p1TrainWriter.Write((uint)0xD0004);
            p1TrainWriter.Write((ulong)1);
            p1TrainWriter.Write(new byte[] { (byte)'o', (byte)'o', (byte)'f', (byte)'h' }); // hfoo: 135g
            var p1TrainBytes = p1TrainMs.ToArray();

            trainWriter.Write((byte)1);
            trainWriter.Write((ushort)p1TrainBytes.Length);
            trainWriter.Write(p1TrainBytes);

            var trainPayload = trainMs.ToArray();
            var trainPackets = W3GSPacketParser.ParsePackets(CreateW3GSPacketBuffer(0x48, trainPayload), 0, 4 + trainPayload.Length);
            roster.ProcessPacket(trainPackets[0]);

            Assert.Equal(135, p1.TotalGoldInvested);
            Assert.Equal(515, p1.CurrentGold); // 650 - 135

            // 6. Verify formatting in AI Strategy Report
            var tempDir = Path.Combine(Path.GetTempPath(), "War3RosterReportTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                using var recorder = new War3GameSessionRecorder
                {
                    OutputDirectory = tempDir,
                    PlayerRoster = roster
                };
                recorder.StartSession("Roster Test Match", "Maps\\TestMap.w3x");
                recorder.ProcessPacket(tribPackets[0]);
                recorder.ProcessPacket(trainPackets[0]);
                recorder.StopSession();

                var md = File.ReadAllText(recorder.CurrentMarkdownPath);
                Assert.Contains("Arthas", md);
                Assert.Contains("Thrall", md);
                Assert.Contains("515", md);
                Assert.Contains("220", md);
                Assert.Contains("135", md);
                Assert.Contains("200g / 0g", md);
            }
            finally
            {
                if (Directory.Exists(tempDir))
                {
                    try { Directory.Delete(tempDir, true); } catch { }
                }
            }
        }

        [Fact]
        public void War3NetworkMonitor_tracks_and_logs_in_game_time()
        {
            using var monitor = new War3NetworkMonitor { AutoRecordSession = false };

            // 1. Process Pre-Game packet (0x06 PlayerInfo)
            var nameBytes = Encoding.UTF8.GetBytes("Arthas\0");
            var pInfoPayload = new byte[1 + nameBytes.Length];
            pInfoPayload[0] = 1;
            Buffer.BlockCopy(nameBytes, 0, pInfoPayload, 1, nameBytes.Length);
            var preGamePackets = W3GSPacketParser.ParsePackets(CreateW3GSPacketBuffer(0x06, pInfoPayload), 0, 4 + pInfoPayload.Length);

            // Feed to monitor
            typeof(War3NetworkMonitor)
                .GetMethod("OnSnifferPacketReceived", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.Invoke(monitor, new object[] { preGamePackets[0] });

            Assert.False(monitor.Stats.IsInGame);
            Assert.Equal("Pre-Game", monitor.Stats.FormattedInGameTime);
            Assert.Null(preGamePackets[0].InGameTime);
            Assert.Equal("-", preGamePackets[0].FormattedInGameTime);

            // 2. Countdown packet (0x0B CountdownEnd) -> Match starts
            var cdPackets = W3GSPacketParser.ParsePackets(CreateW3GSPacketBuffer(0x0B, Array.Empty<byte>()), 0, 4);
            typeof(War3NetworkMonitor)
                .GetMethod("OnSnifferPacketReceived", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.Invoke(monitor, new object[] { cdPackets[0] });

            Assert.True(monitor.Stats.IsInGame);

            // 3. Action packet 1 (0x48): TimeStep = 100ms
            using var ms1 = new MemoryStream();
            using var w1 = new BinaryWriter(ms1);
            w1.Write((ushort)100);
            var a1Packets = W3GSPacketParser.ParsePackets(CreateW3GSPacketBuffer(0x48, ms1.ToArray()), 0, 6);
            typeof(War3NetworkMonitor)
                .GetMethod("OnSnifferPacketReceived", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.Invoke(monitor, new object[] { a1Packets[0] });

            Assert.Equal(100, monitor.Stats.InGameMilliseconds);
            Assert.Equal("00:00", monitor.Stats.FormattedInGameTime);
            Assert.Equal(100, a1Packets[0].InGameMilliseconds);
            Assert.Equal("00:00", a1Packets[0].FormattedInGameTime);
            Assert.Equal("00:00", a1Packets[0].Fields["InGameTime"]);

            // 4. Action packet 2 (0x48): TimeStep = 65000ms (1 minute 5 seconds)
            using var ms2 = new MemoryStream();
            using var w2 = new BinaryWriter(ms2);
            w2.Write((ushort)65000);
            var a2Packets = W3GSPacketParser.ParsePackets(CreateW3GSPacketBuffer(0x48, ms2.ToArray()), 0, 6);
            typeof(War3NetworkMonitor)
                .GetMethod("OnSnifferPacketReceived", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.Invoke(monitor, new object[] { a2Packets[0] });

            Assert.Equal(65100, monitor.Stats.InGameMilliseconds);
            Assert.Equal("01:05", monitor.Stats.FormattedInGameTime);
            Assert.Equal(65100, a2Packets[0].InGameMilliseconds);
            Assert.Equal("01:05", a2Packets[0].FormattedInGameTime);

            // 5. In-game Chat packet (0x1E): mid-game chat should inherit 01:05
            var chatBytes = Encoding.UTF8.GetBytes("gg wp\0");
            var chatPayload = new byte[3 + chatBytes.Length];
            chatPayload[0] = 1;
            chatPayload[1] = 0;
            chatPayload[2] = 0x20;
            Buffer.BlockCopy(chatBytes, 0, chatPayload, 3, chatBytes.Length);
            var chatPackets = W3GSPacketParser.ParsePackets(CreateW3GSPacketBuffer(0x1E, chatPayload), 0, 4 + chatPayload.Length);
            typeof(War3NetworkMonitor)
                .GetMethod("OnSnifferPacketReceived", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.Invoke(monitor, new object[] { chatPackets[0] });

            Assert.Equal(65100, chatPackets[0].InGameMilliseconds);
            Assert.Equal("01:05", chatPackets[0].FormattedInGameTime);

            // 6. Test Text & JSON exports
            var tempTextPath = Path.Combine(Path.GetTempPath(), $"w3_text_{Guid.NewGuid():N}.txt");
            var tempJsonPath = Path.Combine(Path.GetTempPath(), $"w3_json_{Guid.NewGuid():N}.json");
            try
            {
                monitor.ExportToText(tempTextPath);
                var textLog = File.ReadAllText(tempTextPath);
                Assert.Contains("Match In-Game Duration: 01:05", textLog);
                Assert.Contains("[GameTime: 01:05", textLog);

                monitor.ExportToJson(tempJsonPath);
                var jsonLog = File.ReadAllText(tempJsonPath);
                Assert.Contains("\"InGameTime\": \"01:05\"", jsonLog);
                Assert.Contains("\"InGameMilliseconds\": 65100", jsonLog);
            }
            finally
            {
                if (File.Exists(tempTextPath)) try { File.Delete(tempTextPath); } catch { }
                if (File.Exists(tempJsonPath)) try { File.Delete(tempJsonPath); } catch { }
            }

            // 7. Clear monitor
            monitor.Clear();
            Assert.False(monitor.Stats.IsInGame);
            Assert.Equal(0, monitor.Stats.InGameMilliseconds);
            Assert.Equal("Pre-Game", monitor.Stats.FormattedInGameTime);
        }

        [Fact]
        public void War3PlayerRoster_tracks_hellhalt_value_income_score_and_leaks()
        {
            var roster = new War3PlayerRoster();

            // 1. Register players
            roster.RegisterPlayer(1, "Arthas");
            roster.RegisterPlayer(2, "Thrall");

            var p1 = roster.GetPlayer(1);
            var p2 = roster.GetPlayer(2);
            Assert.NotNull(p1);
            Assert.NotNull(p2);

            // 2. Test Hellhalt Sync Data (0x60 BlzSendSyncData)
            // Player 1 sends individual metrics
            using var syncMs1 = new MemoryStream();
            using var syncWriter1 = new BinaryWriter(syncMs1);
            syncWriter1.Write((ushort)50); // TimeStep

            using var p1SyncMs = new MemoryStream();
            using var p1SyncWriter = new BinaryWriter(p1SyncMs);
            p1SyncWriter.Write((byte)0x60);
            p1SyncWriter.Write(Encoding.UTF8.GetBytes("VAL\0"));
            p1SyncWriter.Write(Encoding.UTF8.GetBytes("1:1850\0"));
            p1SyncWriter.Write((byte)0x60);
            p1SyncWriter.Write(Encoding.UTF8.GetBytes("INC\0"));
            p1SyncWriter.Write(Encoding.UTF8.GetBytes("1:95\0"));
            p1SyncWriter.Write((byte)0x60);
            p1SyncWriter.Write(Encoding.UTF8.GetBytes("SCORE\0"));
            p1SyncWriter.Write(Encoding.UTF8.GetBytes("1:4200\0"));
            var p1SyncBytes = p1SyncMs.ToArray();

            syncWriter1.Write((byte)1);
            syncWriter1.Write((ushort)p1SyncBytes.Length);
            syncWriter1.Write(p1SyncBytes);

            var syncPackets1 = W3GSPacketParser.ParsePackets(CreateW3GSPacketBuffer(0x48, syncMs1.ToArray()), 0, 4 + (int)syncMs1.Length);
            roster.ProcessPacket(syncPackets1[0]);

            Assert.Equal(1850, p1.LaneValue);
            Assert.Equal(95, p1.Income);
            Assert.Equal(4200, p1.Score);

            // Player 2 sends combined Hellhalt stat packet: "P=2,V=1600,I=80,S=3900,L=1"
            using var syncMs2 = new MemoryStream();
            using var syncWriter2 = new BinaryWriter(syncMs2);
            syncWriter2.Write((ushort)50);

            using var p2SyncMs = new MemoryStream();
            using var p2SyncWriter = new BinaryWriter(p2SyncMs);
            p2SyncWriter.Write((byte)0x60);
            p2SyncWriter.Write(Encoding.UTF8.GetBytes("HH_STAT\0"));
            p2SyncWriter.Write(Encoding.UTF8.GetBytes("P=2,V=1600,I=80,S=3900,L=1\0"));
            var p2SyncBytes = p2SyncMs.ToArray();

            syncWriter2.Write((byte)2);
            syncWriter2.Write((ushort)p2SyncBytes.Length);
            syncWriter2.Write(p2SyncBytes);

            var syncPackets2 = W3GSPacketParser.ParsePackets(CreateW3GSPacketBuffer(0x48, syncMs2.ToArray()), 0, 4 + (int)syncMs2.Length);
            roster.ProcessPacket(syncPackets2[0]);

            Assert.Equal(1600, p2.LaneValue);
            Assert.Equal(80, p2.Income);
            Assert.Equal(3900, p2.Score);
            Assert.Equal(1, p2.LeaksCount);

            // 3. Test Automated Chat Leak Announcements
            var leakChatBytes1 = Encoding.UTF8.GetBytes("Arthas leaked 3 creeps!\0");
            var chatPayload1 = new byte[3 + leakChatBytes1.Length];
            chatPayload1[0] = 0; // System/Host sender
            chatPayload1[1] = 0;
            chatPayload1[2] = 0x20;
            Buffer.BlockCopy(leakChatBytes1, 0, chatPayload1, 3, leakChatBytes1.Length);
            var leakPacket1 = W3GSPacketParser.ParsePackets(CreateW3GSPacketBuffer(0x1E, chatPayload1), 0, 4 + chatPayload1.Length);
            roster.ProcessPacket(leakPacket1[0]);

            Assert.Equal(3, p1.LeaksCount);

            // Additional leak announcement
            var leakChatBytes2 = Encoding.UTF8.GetBytes("[Hellhalt] Arthas has leaked 1 unit!\0");
            var chatPayload2 = new byte[3 + leakChatBytes2.Length];
            chatPayload2[0] = 0;
            chatPayload2[1] = 0;
            chatPayload2[2] = 0x20;
            Buffer.BlockCopy(leakChatBytes2, 0, chatPayload2, 3, leakChatBytes2.Length);
            var leakPacket2 = W3GSPacketParser.ParsePackets(CreateW3GSPacketBuffer(0x1E, chatPayload2), 0, 4 + chatPayload2.Length);
            roster.ProcessPacket(leakPacket2[0]);

            Assert.Equal(4, p1.LeaksCount);

            // 4. Test Multiboard OCR Parser
            var multiboardText = "=== Scoreboard ===\nArthas\t1950\t110\t4500\t4\nThrall\t1750\t90\t4100\t1\n";
            var parsedRows = War3VisionAnalyzer.ParseMultiboardRows(multiboardText);
            Assert.Equal(2, parsedRows.Count);
            Assert.Equal("Arthas", parsedRows[0].PlayerName);
            Assert.Equal(1950, parsedRows[0].Value);
            Assert.Equal(110, parsedRows[0].Income);
            Assert.Equal(4, parsedRows[0].Leaks);
            Assert.Equal(4500, parsedRows[0].Score);

            // 5. Test AI Strategy Report table format
            var tempDir = Path.Combine(Path.GetTempPath(), "War3HellhaltReportTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                using var recorder = new War3GameSessionRecorder
                {
                    OutputDirectory = tempDir,
                    PlayerRoster = roster
                };
                recorder.StartSession("Hellhalt Survival v5.0", "Maps\\Download\\Hellhalt.w3x");
                recorder.ProcessPacket(syncPackets1[0]);
                recorder.StopSession();

                var md = File.ReadAllText(recorder.CurrentMarkdownPath);
                Assert.Contains("Hellhalt / TD Economic Ledger", md);
                Assert.Contains("1,850", md);
                Assert.Contains("+95", md);
                Assert.Contains("4,200", md);
                Assert.Contains("4 leak(s)", md);
            }
            finally
            {
                if (Directory.Exists(tempDir))
                {
                    try { Directory.Delete(tempDir, true); } catch { }
                }
            }
        }

        #region Helper Methods

        private static byte[] CreateW3GSPacketBuffer(byte packetId, byte[] payload)
        {
            var length = 4 + (payload?.Length ?? 0);
            var buffer = new byte[length];
            buffer[0] = 0xF7;
            buffer[1] = packetId;
            buffer[2] = (byte)(length & 0xFF);
            buffer[3] = (byte)((length >> 8) & 0xFF);
            if (payload != null && payload.Length > 0)
            {
                Buffer.BlockCopy(payload, 0, buffer, 4, payload.Length);
            }
            return buffer;
        }

        private static byte[] CreateSyntheticIPv4TcpPacket(IPAddress srcIp, IPAddress dstIp, int srcPort, int dstPort, byte[] payload)
        {
            const int ipHeaderLen = 20;
            const int tcpHeaderLen = 20;
            var totalLen = ipHeaderLen + tcpHeaderLen + payload.Length;
            var buffer = new byte[totalLen];

            // IPv4 Header
            buffer[0] = 0x45; // Version 4, IHL 5 (20 bytes)
            buffer[1] = 0x00; // DSCP
            buffer[2] = (byte)((totalLen >> 8) & 0xFF);
            buffer[3] = (byte)(totalLen & 0xFF);
            buffer[8] = 64; // TTL
            buffer[9] = 6;  // Protocol: TCP
            Buffer.BlockCopy(srcIp.GetAddressBytes(), 0, buffer, 12, 4);
            Buffer.BlockCopy(dstIp.GetAddressBytes(), 0, buffer, 16, 4);

            // TCP Header
            var tcpOffset = ipHeaderLen;
            buffer[tcpOffset + 0] = (byte)((srcPort >> 8) & 0xFF);
            buffer[tcpOffset + 1] = (byte)(srcPort & 0xFF);
            buffer[tcpOffset + 2] = (byte)((dstPort >> 8) & 0xFF);
            buffer[tcpOffset + 3] = (byte)(dstPort & 0xFF);
            buffer[tcpOffset + 12] = (byte)(5 << 4); // Data offset: 5 (20 bytes)
            buffer[tcpOffset + 13] = 0x18; // PSH, ACK

            // Payload
            Buffer.BlockCopy(payload, 0, buffer, ipHeaderLen + tcpHeaderLen, payload.Length);
            return buffer;
        }

        private static byte[] CreateSyntheticIPv4UdpPacket(IPAddress srcIp, IPAddress dstIp, int srcPort, int dstPort, byte[] payload)
        {
            const int ipHeaderLen = 20;
            const int udpHeaderLen = 8;
            var udpLen = udpHeaderLen + payload.Length;
            var totalLen = ipHeaderLen + udpLen;
            var buffer = new byte[totalLen];

            // IPv4 Header
            buffer[0] = 0x45; // Version 4, IHL 5
            buffer[2] = (byte)((totalLen >> 8) & 0xFF);
            buffer[3] = (byte)(totalLen & 0xFF);
            buffer[8] = 64; // TTL
            buffer[9] = 17; // Protocol: UDP
            Buffer.BlockCopy(srcIp.GetAddressBytes(), 0, buffer, 12, 4);
            Buffer.BlockCopy(dstIp.GetAddressBytes(), 0, buffer, 16, 4);

            // UDP Header
            var udpOffset = ipHeaderLen;
            buffer[udpOffset + 0] = (byte)((srcPort >> 8) & 0xFF);
            buffer[udpOffset + 1] = (byte)(srcPort & 0xFF);
            buffer[udpOffset + 2] = (byte)((dstPort >> 8) & 0xFF);
            buffer[udpOffset + 3] = (byte)(dstPort & 0xFF);
            buffer[udpOffset + 4] = (byte)((udpLen >> 8) & 0xFF);
            buffer[udpOffset + 5] = (byte)(udpLen & 0xFF);

            // Payload
            Buffer.BlockCopy(payload, 0, buffer, ipHeaderLen + udpHeaderLen, payload.Length);
            return buffer;
        }

        [Fact]
        public void W3GSPacketParser_ReadNullTerminatedString_respects_max_offset()
        {
            var buffer = Encoding.UTF8.GetBytes("AlphaBetaGammaDelta");
            
            // Limit search to index 5 ("Alpha")
            var str1 = W3GSPacketParser.ReadNullTerminatedString(buffer, 0, out var nextOffset1, 5);
            Assert.Equal("Alpha", str1);
            Assert.Equal(5, nextOffset1);

            // Buffer containing null within boundary
            var bufferWithNull = Encoding.UTF8.GetBytes("Hero\0UnusedTail");
            bufferWithNull[4] = 0; // null byte
            var str2 = W3GSPacketParser.ReadNullTerminatedString(bufferWithNull, 0, out var nextOffset2, 10);
            Assert.Equal("Hero", str2);
            Assert.Equal(5, nextOffset2);

            // Offset beyond maxOffset
            var str3 = W3GSPacketParser.ReadNullTerminatedString(buffer, 8, out var nextOffset3, 5);
            Assert.Equal(string.Empty, str3);
            Assert.Equal(8, nextOffset3);
        }

        [Fact]
        public void War3PlayerRoster_FindPlayerByName_guards_against_short_substring_noise()
        {
            var roster = new War3PlayerRoster();
            roster.RegisterPlayer(1, "TheAshes#3164", "Team 1", "Red", "Human", true, true);
            roster.RegisterPlayer(2, "MalfY#2456", "Team 1", "Blue", "Orc", true, false);

            // Full name match
            Assert.NotNull(roster.FindPlayerByName("TheAshes#3164"));
            
            // Prefix match of length >= 3
            Assert.NotNull(roster.FindPlayerByName("TheAshes"));
            Assert.NotNull(roster.FindPlayerByName("MalfY"));

            // Substring query longer than player name
            Assert.NotNull(roster.FindPlayerByName("MalfY#2456_ExtraSuffix"));

            // Short single/double character queries should return null to prevent false positive matches
            Assert.Null(roster.FindPlayerByName("T"));
            Assert.Null(roster.FindPlayerByName("Th"));
            Assert.Null(roster.FindPlayerByName("M"));
            Assert.Null(roster.FindPlayerByName(""));
        }

        [Fact]
        public void FileFormatPredictor_predicts_extensions_without_allocating_on_large_buffers()
        {
            // MDX
            var mdxBytes = Encoding.ASCII.GetBytes("MDLXVERS\0\0\0\0some content");
            Assert.Equal(".mdx", FileFormatPredictor.PredictUnknownFileExtension(mdxBytes));

            // BLP
            var blpBytes = Encoding.ASCII.GetBytes("BLP1\0\0\0\0header");
            Assert.Equal(".blp", FileFormatPredictor.PredictUnknownFileExtension(blpBytes));

            // SLK
            var slkBytes = Encoding.ASCII.GetBytes("ID;PWXL;N;E\nB;X1;Y1;D0\nC;X1;Y1;K\"Test\"\nE\n");
            Assert.Equal(".slk", FileFormatPredictor.PredictUnknownFileExtension(slkBytes));

            // MP3
            var mp3Bytes = new byte[100];
            mp3Bytes[0] = (byte)'I';
            mp3Bytes[1] = (byte)'D';
            mp3Bytes[2] = (byte)'3';
            // Mark as binary so ID3 kicks in
            for (var i = 10; i < 60; i++) mp3Bytes[i] = 0x88;
            Assert.Equal(".mp3", FileFormatPredictor.PredictUnknownFileExtension(mp3Bytes));

            // Plain text on larger buffer
            var txtBytes = new byte[70000];
            Array.Fill(txtBytes, (byte)'A');
            Assert.Equal(".txt", FileFormatPredictor.PredictUnknownFileExtension(txtBytes));
        }

        [Fact]
        public void StormMPQArchive_MarshalUnmanagedArrayToStruct_guards_null_or_invalid_counts()
        {
            var resNull = StormMPQArchive.MarshalUnmanagedArrayToStruct<int>(IntPtr.Zero, 10);
            Assert.Empty(resNull);

            var resZero = StormMPQArchive.MarshalUnmanagedArrayToStruct<int>((IntPtr)0x1234, 0);
            Assert.Empty(resZero);

            var resNeg = StormMPQArchive.MarshalUnmanagedArrayToStruct<int>((IntPtr)0x1234, -5);
            Assert.Empty(resNeg);
        }

        #endregion
    }
}
