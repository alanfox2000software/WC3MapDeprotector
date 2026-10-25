using System.Net;
using System.Text;
using System.Text.Json;

namespace WC3MapDeprotector.War3AI.Network
{
    /// <summary>
    /// Aggregated network statistics for Warcraft III traffic.
    /// </summary>
    public class NetworkStatistics
    {
        public long TotalPackets { get; set; }
        public long TotalBytes { get; set; }
        public long ChatMessagesCount { get; set; }
        public long ActionPacketsCount { get; set; }
        public long PingPongCount { get; set; }
        public long GameInfoCount { get; set; }
        public DateTime? FirstPacketTime { get; set; }
        public DateTime? LastPacketTime { get; set; }
        public string DetectedGameName { get; set; }
        public string DetectedMapPath { get; set; }

        /// <summary>
        /// True if match simulation is active (after countdown or upon receiving lockstep Action packets).
        /// </summary>
        public bool IsInGame { get; set; }

        /// <summary>
        /// Total accumulated in-game simulation milliseconds elapsed since match start.
        /// </summary>
        public long InGameMilliseconds { get; set; }

        /// <summary>
        /// Total in-game simulation TimeSpan.
        /// </summary>
        public TimeSpan InGameTime => TimeSpan.FromMilliseconds(InGameMilliseconds);

        /// <summary>
        /// Formatted MM:SS (or HH:MM:SS) string representation of the active in-game match timer.
        /// </summary>
        public string FormattedInGameTime => IsInGame || InGameMilliseconds > 0
            ? (InGameTime.TotalHours >= 1
                ? $"{((int)InGameTime.TotalHours):D2}:{InGameTime.Minutes:D2}:{InGameTime.Seconds:D2}"
                : $"{((int)InGameTime.TotalMinutes):D2}:{InGameTime.Seconds:D2}")
            : "Pre-Game";
    }

    /// <summary>
    /// High-level network monitor that combines packet sniffing (raw sockets/UDP)
    /// and ETW activity tracking for Warcraft III.
    /// </summary>
    public class War3NetworkMonitor : IDisposable
    {
        public War3NetworkSniffer Sniffer { get; }
        public War3NetworkTracker Tracker { get; }
        public War3GameSessionRecorder SessionRecorder { get; }
        public War3PlayerRoster PlayerRoster { get; }

        private readonly Queue<W3GSPacket> _packets = new();
        private readonly List<War3NetworkActivityEvent> _activities = new();
        private readonly object _lock = new();

        public int MaxPacketsInMemory { get; set; } = 2000;
        public bool AutoRecordSession { get; set; } = true;
        public NetworkStatistics Stats { get; } = new();

        public event Action<W3GSPacket> PacketReceived;
        public event Action<War3NetworkActivityEvent> ActivityDetected;
        public event Action<string> StatusChanged;

        public bool IsRunning => Sniffer.IsRunning || Tracker.IsRunning;

        public War3NetworkMonitor()
        {
            Sniffer = new War3NetworkSniffer();
            Tracker = new War3NetworkTracker();
            PlayerRoster = new War3PlayerRoster();
            SessionRecorder = new War3GameSessionRecorder { PlayerRoster = PlayerRoster };

            Sniffer.PacketReceived += OnSnifferPacketReceived;
            Sniffer.StatusChanged += msg => StatusChanged?.Invoke(msg);
            Sniffer.ErrorOccurred += ex => StatusChanged?.Invoke($"[Sniffer Error] {ex.Message}");

            Tracker.ActivityDetected += OnTrackerActivityDetected;
            Tracker.StatusChanged += msg => StatusChanged?.Invoke(msg);

            SessionRecorder.StatusChanged += msg => StatusChanged?.Invoke(msg);
            PlayerRoster.RosterChanged += msg => StatusChanged?.Invoke(msg);
        }

        public bool Start(int? targetProcessId = null, IPAddress bindAddress = null)
        {
            var snifferStarted = Sniffer.Start(bindAddress);

            if (targetProcessId.HasValue && targetProcessId.Value > 0)
            {
                Tracker.Start(targetProcessId.Value);
            }

            if (AutoRecordSession && !SessionRecorder.IsRecording)
            {
                SessionRecorder.StartSession(Stats.DetectedGameName, Stats.DetectedMapPath);
            }

            return snifferStarted;
        }

        public void Stop()
        {
            Sniffer.Stop();
            Tracker.Stop();
            if (SessionRecorder.IsRecording)
            {
                SessionRecorder.StopSession();
            }
        }

        private void OnSnifferPacketReceived(W3GSPacket packet)
        {
            lock (_lock)
            {
                if (_packets.Count >= MaxPacketsInMemory)
                {
                    _packets.Dequeue();
                }
                _packets.Enqueue(packet);

                Stats.TotalPackets++;
                Stats.TotalBytes += packet.Length;
                Stats.LastPacketTime = packet.Timestamp;
                if (!Stats.FirstPacketTime.HasValue)
                {
                    Stats.FirstPacketTime = packet.Timestamp;
                }

                if (packet.PacketType == W3GSPacketType.CountdownStart || packet.PacketType == W3GSPacketType.CountdownEnd)
                {
                    Stats.IsInGame = true;
                }
                else if (packet.PacketType == W3GSPacketType.GameOver)
                {
                    Stats.IsInGame = false;
                }

                switch (packet.PacketType)
                {
                    case W3GSPacketType.ChatMessage:
                    case W3GSPacketType.ChatOthers:
                        Stats.ChatMessagesCount++;
                        break;
                    case W3GSPacketType.Action:
                        Stats.ActionPacketsCount++;
                        if (packet.Fields.TryGetValue("TimeStep", out var tsStr) && int.TryParse(tsStr, out var timeStep))
                        {
                            Stats.IsInGame = true;
                            Stats.InGameMilliseconds += timeStep;
                        }
                        break;
                    case W3GSPacketType.Ping:
                    case W3GSPacketType.Pong:
                        Stats.PingPongCount++;
                        break;
                    case W3GSPacketType.GameInfo:
                        Stats.GameInfoCount++;
                        if (packet.Fields.TryGetValue("GameName", out var gName) && !string.IsNullOrWhiteSpace(gName))
                        {
                            Stats.DetectedGameName = gName;
                        }
                        if (packet.Fields.TryGetValue("MapPath", out var mMap) && !string.IsNullOrWhiteSpace(mMap))
                        {
                            Stats.DetectedMapPath = mMap;
                        }
                        break;
                }

                // Automatically stamp in-game simulation time on every packet captured during the match
                if (Stats.IsInGame || Stats.InGameMilliseconds > 0)
                {
                    packet.InGameMilliseconds = Stats.InGameMilliseconds;
                    packet.InGameTime = TimeSpan.FromMilliseconds(Stats.InGameMilliseconds);
                    packet.Fields["InGameTime"] = packet.FormattedInGameTime;
                    packet.Fields["InGameMilliseconds"] = Stats.InGameMilliseconds.ToString();
                }

                PlayerRoster.ProcessPacket(packet);

                if (AutoRecordSession)
                {
                    if (!SessionRecorder.IsRecording && (packet.PacketType == W3GSPacketType.Action || packet.PacketType == W3GSPacketType.CountdownStart || packet.PacketType == W3GSPacketType.CountdownEnd))
                    {
                        SessionRecorder.StartSession(Stats.DetectedGameName, Stats.DetectedMapPath);
                    }
                    SessionRecorder.ProcessPacket(packet);
                }
            }

            PacketReceived?.Invoke(packet);
        }

        private void OnTrackerActivityDetected(War3NetworkActivityEvent activity)
        {
            lock (_lock)
            {
                if (_activities.Count >= MaxPacketsInMemory)
                {
                    _activities.RemoveAt(0);
                }
                _activities.Add(activity);
            }

            ActivityDetected?.Invoke(activity);
        }

        /// <summary>
        /// Retrieves the most recent captured packets, optionally filtered.
        /// </summary>
        public List<W3GSPacket> GetPackets(int maxCount = 500, W3GSPacketType? typeFilter = null, string textSearch = null)
        {
            lock (_lock)
            {
                IEnumerable<W3GSPacket> query = _packets;

                if (typeFilter.HasValue && typeFilter.Value != W3GSPacketType.Unknown)
                {
                    query = query.Where(p => p.PacketType == typeFilter.Value);
                }

                if (!string.IsNullOrWhiteSpace(textSearch))
                {
                    var lower = textSearch.ToLowerInvariant();
                    query = query.Where(p =>
                        (p.Summary != null && p.Summary.ToLowerInvariant().Contains(lower)) ||
                        (p.PacketName != null && p.PacketName.ToLowerInvariant().Contains(lower)) ||
                        (p.SourceEndPoint != null && p.SourceEndPoint.Contains(lower)) ||
                        (p.DestinationEndPoint != null && p.DestinationEndPoint.Contains(lower)) ||
                        p.Fields.Values.Any(v => v != null && v.ToLowerInvariant().Contains(lower)));
                }

                return query.TakeLast(maxCount).ToList();
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                _packets.Clear();
                _activities.Clear();
                PlayerRoster.Clear();
                Stats.TotalPackets = 0;
                Stats.TotalBytes = 0;
                Stats.ChatMessagesCount = 0;
                Stats.ActionPacketsCount = 0;
                Stats.PingPongCount = 0;
                Stats.GameInfoCount = 0;
                Stats.FirstPacketTime = null;
                Stats.LastPacketTime = null;
                Stats.DetectedGameName = null;
                Stats.DetectedMapPath = null;
                Stats.IsInGame = false;
                Stats.InGameMilliseconds = 0;
            }
        }

        /// <summary>
        /// Exports captured packets to a readable text log file with hex dumps and in-game time stamps.
        /// </summary>
        public void ExportToText(string filePath)
        {
            var packets = GetPackets(int.MaxValue);
            var sb = new StringBuilder();
            sb.AppendLine($"# Warcraft III Packet Capture Log");
            sb.AppendLine($"# Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"# Match In-Game Duration: {Stats.FormattedInGameTime} ({Stats.InGameMilliseconds:N0} ms)");
            sb.AppendLine($"# Total Packets: {packets.Count}");
            sb.AppendLine(new string('=', 80));
            sb.AppendLine();

            foreach (var packet in packets)
            {
                var timeInfo = packet.InGameTime.HasValue
                    ? $"[GameTime: {packet.FormattedInGameTime} ({packet.InGameMilliseconds:N0} ms) | WallClock: {packet.Timestamp:HH:mm:ss.fff}]"
                    : $"[WallClock: {packet.Timestamp:HH:mm:ss.fff}]";
                sb.AppendLine($"{timeInfo} {packet.PacketName} (0x{packet.PacketId:X2}) | {packet.Summary}");
                sb.AppendLine(packet.GetHexDump());
                foreach (var field in packet.Fields)
                {
                    sb.AppendLine($"   {field.Key}: {field.Value}");
                }
                sb.AppendLine();
            }

            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }

        /// <summary>
        /// Exports captured packets to structured JSON including in-game match simulation times.
        /// </summary>
        public void ExportToJson(string filePath)
        {
            var packets = GetPackets(int.MaxValue);
            var exportList = packets.Select(p => new
            {
                Timestamp = p.Timestamp.ToString("o"),
                InGameTime = p.FormattedInGameTime,
                InGameMilliseconds = p.InGameMilliseconds,
                p.Protocol,
                p.SourceEndPoint,
                p.DestinationEndPoint,
                Magic = $"0x{p.Magic:X2}",
                PacketId = $"0x{p.PacketId:X2}",
                p.PacketName,
                p.Length,
                p.Summary,
                p.Fields,
                PayloadHex = Convert.ToHexString(p.Payload)
            });

            var json = JsonSerializer.Serialize(exportList, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filePath, json, Encoding.UTF8);
        }

        public void Dispose()
        {
            Stop();
            Sniffer.Dispose();
            Tracker.Dispose();
            SessionRecorder.Dispose();
        }
    }
}
