using System.Globalization;
using System.Text;
using System.Text.Json;

namespace WC3MapDeprotector.War3AI.Network
{
    /// <summary>
    /// Represents a high-level strategic event extracted from in-game network packets for AI analysis.
    /// </summary>
    public class GameStrategicEvent
    {
        public TimeSpan GameTime { get; set; }
        public string FormattedTime => $"{((int)GameTime.TotalMinutes):D2}:{GameTime.Seconds:D2}";
        public long GameMilliseconds { get; set; }
        public byte PlayerId { get; set; }
        public string EventType { get; set; } // "PLACE_BUILDING", "UPGRADE_UNIT", "TRAIN_UNIT", "RESEARCH_TECH", "HERO_SKILL", "MINIMAP_PING", "CHAT", "EVENT"
        public string Name { get; set; }
        public string FourCC { get; set; }
        public float? CoordinateX { get; set; }
        public float? CoordinateY { get; set; }
        public string TargetUnitId { get; set; }
        public string Details { get; set; }
        public DateTime WallClockTime { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// Continuously logs and formats in-game Warcraft III network traffic into AI-ready documents:
    /// 1. A structured JSON Lines (.jsonl) dataset for machine learning / programmatic AI ingestion.
    /// 2. A comprehensive Markdown (.md) Strategic Dossier with build orders, timings, and an AI analysis prompt.
    /// </summary>
    public class War3GameSessionRecorder : IDisposable
    {
        private readonly object _lock = new();
        private StreamWriter _jsonlWriter;
        private string _sessionFolder;
        private string _jsonlFilePath;
        private string _markdownFilePath;

        private long _accumulatedGameTimeMs;
        private DateTime? _sessionStartTime;
        private bool _isRecording;

        public bool IsRecording => _isRecording;
        public string CurrentSessionFolder => _sessionFolder;
        public string CurrentMarkdownPath => _markdownFilePath;
        public string CurrentJsonlPath => _jsonlFilePath;

        public string OutputDirectory { get; set; } = "GameRecordings";
        public string DetectedGameName { get; set; }
        public string DetectedMapPath { get; set; }
        public War3PlayerRoster PlayerRoster { get; set; }

        public List<GameStrategicEvent> RecordedEvents { get; } = new();
        public event Action<string> StatusChanged;

        /// <summary>
        /// Starts a new recording session and prepares the output files.
        /// </summary>
        public bool StartSession(string gameName = null, string mapPath = null)
        {
            lock (_lock)
            {
                if (_isRecording)
                {
                    return true;
                }

                try
                {
                    DetectedGameName = gameName;
                    DetectedMapPath = mapPath;
                    _sessionStartTime = DateTime.Now;
                    _accumulatedGameTimeMs = 0;
                    RecordedEvents.Clear();

                    var safeGameName = string.IsNullOrWhiteSpace(gameName)
                        ? "WarcraftMatch"
                        : string.Concat(gameName.Split(Path.GetInvalidFileNameChars()));
                    if (safeGameName.Length > 30)
                    {
                        safeGameName = safeGameName[..30];
                    }

                    var timeStamp = _sessionStartTime.Value.ToString("yyyyMMdd_HHmmss");
                    var dirName = $"{timeStamp}_{safeGameName}";

                    var targetDir = Path.IsPathRooted(OutputDirectory)
                        ? Path.Combine(OutputDirectory, dirName)
                        : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, OutputDirectory, dirName);

                    Directory.CreateDirectory(targetDir);
                    _sessionFolder = targetDir;

                    _jsonlFilePath = Path.Combine(targetDir, "match_events.jsonl");
                    _markdownFilePath = Path.Combine(targetDir, "ai_strategy_report.md");

                    _jsonlWriter = new StreamWriter(new FileStream(_jsonlFilePath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite), Encoding.UTF8)
                    {
                        AutoFlush = true
                    };

                    _isRecording = true;
                    StatusChanged?.Invoke($"AI Session Recording started in: {targetDir}");
                    return true;
                }
                catch (Exception ex)
                {
                    StatusChanged?.Invoke($"Failed to start session recording: {ex.Message}");
                    _isRecording = false;
                    return false;
                }
            }
        }

        /// <summary>
        /// Processes a captured packet and logs relevant strategic events to the live AI record.
        /// </summary>
        public void ProcessPacket(W3GSPacket packet)
        {
            if (!_isRecording || packet == null)
            {
                return;
            }

            lock (_lock)
            {
                // Accumulate game lockstep time from 0x48 Action packets
                if (packet.PacketType == W3GSPacketType.Action && packet.Fields.TryGetValue("TimeStep", out var tsStr) &&
                    int.TryParse(tsStr, out var timeStep))
                {
                    _accumulatedGameTimeMs += timeStep;
                }

                var gameTime = TimeSpan.FromMilliseconds(_accumulatedGameTimeMs);

                // Handle Game Discovery / Map Info
                if (packet.PacketType == W3GSPacketType.GameInfo)
                {
                    if (packet.Fields.TryGetValue("GameName", out var gName) && !string.IsNullOrWhiteSpace(gName))
                    {
                        DetectedGameName = gName;
                    }
                    if (packet.Fields.TryGetValue("MapPath", out var mMap) && !string.IsNullOrWhiteSpace(mMap))
                    {
                        DetectedMapPath = mMap;
                    }
                    return;
                }

                // Handle Chat Messages
                if (packet.PacketType == W3GSPacketType.ChatMessage || packet.PacketType == W3GSPacketType.ChatOthers)
                {
                    var senderId = packet.Fields.TryGetValue("SenderId", out var sId) && byte.TryParse(sId, out var id) ? id : (byte)0;
                    var target = packet.Fields.TryGetValue("ChatTarget", out var ct) ? ct : "All";
                    var message = packet.Fields.TryGetValue("Message", out var msg) ? msg : string.Empty;

                    if (!string.IsNullOrWhiteSpace(message))
                    {
                        LogEvent(new GameStrategicEvent
                        {
                            GameTime = gameTime,
                            GameMilliseconds = _accumulatedGameTimeMs,
                            PlayerId = senderId,
                            EventType = "CHAT",
                            Name = $"Chat ({target})",
                            Details = $"[{target}] \"{message}\""
                        });
                    }
                    return;
                }

                // Handle Match Flow Events
                if (packet.PacketType == W3GSPacketType.PlayerLeft)
                {
                    var pId = packet.Fields.TryGetValue("PlayerId", out var plId) && byte.TryParse(plId, out var id) ? id : (byte)0;
                    var reason = packet.Fields.TryGetValue("Reason", out var r) ? r : "Left match";
                    LogEvent(new GameStrategicEvent
                    {
                        GameTime = gameTime,
                        GameMilliseconds = _accumulatedGameTimeMs,
                        PlayerId = pId,
                        EventType = "PLAYER_LEFT",
                        Name = "Player Left",
                        Details = reason
                    });
                    return;
                }

                if (packet.PacketType == W3GSPacketType.GameOver)
                {
                    LogEvent(new GameStrategicEvent
                    {
                        GameTime = gameTime,
                        GameMilliseconds = _accumulatedGameTimeMs,
                        EventType = "GAME_OVER",
                        Name = "Game Over",
                        Details = "Match has concluded"
                    });
                    return;
                }

                if (packet.PacketType == W3GSPacketType.PauseGame || packet.PacketType == W3GSPacketType.ResumeGame)
                {
                    LogEvent(new GameStrategicEvent
                    {
                        GameTime = gameTime,
                        GameMilliseconds = _accumulatedGameTimeMs,
                        EventType = "GAME_FLOW",
                        Name = packet.PacketName,
                        Details = packet.Summary
                    });
                    return;
                }

                // Handle In-Game Actions (0x48)
                if (packet.PacketType == W3GSPacketType.Action)
                {
                    ExtractActionEvents(packet, gameTime);
                }
            }
        }

        private void ExtractActionEvents(W3GSPacket packet, TimeSpan gameTime)
        {
            // Inspect extracted fields for individual player actions
            for (var i = 1; i <= 50; i++)
            {
                var pfx = $"Action_{i}";
                if (!packet.Fields.TryGetValue($"{pfx}_Id", out _))
                {
                    break;
                }

                var playerId = packet.Fields.TryGetValue($"{pfx}_PlayerId", out var pIdStr) && byte.TryParse(pIdStr, out var pId) ? pId : (byte)0;

                // 1. Building Placement (0x11 with Place order)
                if (packet.Fields.TryGetValue($"{pfx}_TargetX", out var xStr) &&
                    packet.Fields.TryGetValue($"{pfx}_TargetY", out var yStr) &&
                    float.TryParse(xStr, NumberStyles.Float, CultureInfo.InvariantCulture, out var targetX) &&
                    float.TryParse(yStr, NumberStyles.Float, CultureInfo.InvariantCulture, out var targetY))
                {
                    var orderName = packet.Fields.TryGetValue($"{pfx}_OrderName", out var ord) ? ord : "Order Point";
                    var unitId = packet.Fields.TryGetValue($"{pfx}_UnitId", out var uId) ? uId : null;

                    var isPlacement = orderName.Contains("Place ") || orderName.Contains("build");
                    LogEvent(new GameStrategicEvent
                    {
                        GameTime = gameTime,
                        GameMilliseconds = _accumulatedGameTimeMs,
                        PlayerId = playerId,
                        EventType = isPlacement ? "PLACE_BUILDING" : "MOVE_ORDER",
                        Name = orderName,
                        CoordinateX = targetX,
                        CoordinateY = targetY,
                        TargetUnitId = unitId,
                        Details = isPlacement
                            ? $"Placed {orderName} at coordinates ({targetX:F0}, {targetY:F0})"
                            : $"Ordered {orderName} to coordinates ({targetX:F0}, {targetY:F0})"
                    });
                    continue;
                }

                // 2. Unit & Building Upgrades / Training / Tech (0x19)
                if (packet.Fields.TryGetValue($"{pfx}_FourCC", out var fourCC))
                {
                    var resolvedName = packet.Fields.TryGetValue($"{pfx}_ResolvedName", out var rName) ? rName : fourCC;
                    var category = packet.Fields.TryGetValue($"{pfx}_Category", out var cat) ? cat : "Unknown";
                    var targetUnitId = packet.Fields.TryGetValue($"{pfx}_UnitId", out var uId) ? uId : null;

                    string eventType;
                    string details;

                    if (category == "BuildingUpgrade")
                    {
                        eventType = "UPGRADE_UNIT";
                        details = $"Upgraded building [{targetUnitId}] to '{resolvedName}' ({fourCC})";
                    }
                    else if (category == "Research")
                    {
                        eventType = "RESEARCH_TECH";
                        details = $"Researched technology '{resolvedName}' ({fourCC})";
                    }
                    else if (category == "Hero")
                    {
                        eventType = "HERO_SUMMON";
                        details = $"Summoned/Revived Hero '{resolvedName}' ({fourCC})";
                    }
                    else
                    {
                        eventType = "TRAIN_UNIT";
                        details = $"Trained unit '{resolvedName}' ({fourCC}) at building [{targetUnitId}]";
                    }

                    LogEvent(new GameStrategicEvent
                    {
                        GameTime = gameTime,
                        GameMilliseconds = _accumulatedGameTimeMs,
                        PlayerId = playerId,
                        EventType = eventType,
                        Name = resolvedName,
                        FourCC = fourCC,
                        TargetUnitId = targetUnitId,
                        Details = details
                    });
                    continue;
                }

                // 3. Minimap Pings (0x68)
                if (packet.Fields.TryGetValue($"{pfx}_PingX", out var pxStr) &&
                    packet.Fields.TryGetValue($"{pfx}_PingY", out var pyStr) &&
                    float.TryParse(pxStr, NumberStyles.Float, CultureInfo.InvariantCulture, out var pingX) &&
                    float.TryParse(pyStr, NumberStyles.Float, CultureInfo.InvariantCulture, out var pingY))
                {
                    LogEvent(new GameStrategicEvent
                    {
                        GameTime = gameTime,
                        GameMilliseconds = _accumulatedGameTimeMs,
                        PlayerId = playerId,
                        EventType = "MINIMAP_PING",
                        Name = "Minimap Ping",
                        CoordinateX = pingX,
                        CoordinateY = pingY,
                        Details = $"Pinged minimap at ({pingX:F0}, {pingY:F0})"
                    });
                    continue;
                }

                // 4. Hero Skill Learning (0x6F)
                if (packet.Fields.TryGetValue($"{pfx}_Skill", out var skillFourCC))
                {
                    var skillName = packet.Fields.TryGetValue($"{pfx}_SkillName", out var sName) ? sName : skillFourCC;
                    LogEvent(new GameStrategicEvent
                    {
                        GameTime = gameTime,
                        GameMilliseconds = _accumulatedGameTimeMs,
                        PlayerId = playerId,
                        EventType = "HERO_SKILL",
                        Name = skillName,
                        FourCC = skillFourCC,
                        Details = $"Learned hero ability '{skillName}' ({skillFourCC})"
                    });
                    continue;
                }

                // 5. Custom Map Sync Data (0x60 / 0x77)
                if (packet.Fields.TryGetValue($"{pfx}_SyncTag", out var syncTag) &&
                    packet.Fields.TryGetValue($"{pfx}_SyncValue", out var syncVal))
                {
                    LogEvent(new GameStrategicEvent
                    {
                        GameTime = gameTime,
                        GameMilliseconds = _accumulatedGameTimeMs,
                        PlayerId = playerId,
                        EventType = "MAP_SYNC",
                        Name = syncTag,
                        Details = $"Custom map synced [{syncTag}]: \"{syncVal}\""
                    });
                }
            }
        }

        private void LogEvent(GameStrategicEvent ev)
        {
            RecordedEvents.Add(ev);

            // Stream write to JSONL immediately
            if (_jsonlWriter != null)
            {
                var prof = PlayerRoster?.GetPlayer(ev.PlayerId);
                var playerName = prof?.Name;

                var entry = new
                {
                    game_time = ev.FormattedTime,
                    game_ms = ev.GameMilliseconds,
                    player = ev.PlayerId,
                    player_name = playerName,
                    lane_value = prof?.LaneValue,
                    income = prof?.Income,
                    score = prof?.Score,
                    leaks = prof?.LeaksCount ?? 0,
                    type = ev.EventType,
                    name = ev.Name,
                    fourcc = ev.FourCC,
                    x = ev.CoordinateX,
                    y = ev.CoordinateY,
                    target_unit = ev.TargetUnitId,
                    details = ev.Details
                };

                var json = JsonSerializer.Serialize(entry);
                _jsonlWriter.WriteLine(json);
            }
        }

        /// <summary>
        /// Stops the current recording session and generates the Markdown AI Strategy Dossier.
        /// </summary>
        public void StopSession()
        {
            lock (_lock)
            {
                if (!_isRecording)
                {
                    return;
                }

                _isRecording = false;

                try
                {
                    _jsonlWriter?.Flush();
                    _jsonlWriter?.Dispose();
                }
                catch { }
                _jsonlWriter = null;

                // Generate comprehensive Markdown AI Strategy Report
                GenerateMarkdownStrategyReport();

                StatusChanged?.Invoke($"Session finalized. AI Strategy Report saved to: {_markdownFilePath}");
            }
        }

        /// <summary>
        /// Compiles the captured match history into an AI-ready Markdown strategy document.
        /// </summary>
        public void GenerateMarkdownStrategyReport()
        {
            if (string.IsNullOrWhiteSpace(_markdownFilePath))
            {
                return;
            }

            var sb = new StringBuilder();
            var duration = TimeSpan.FromMilliseconds(_accumulatedGameTimeMs);

            sb.AppendLine("# Warcraft III Match Strategy Dossier");
            sb.AppendLine();
            sb.AppendLine("> **AI Ingestion Note**: This document contains high-fidelity chronological telemetry recorded from Warcraft III network packets. It includes exact build order timings, map coordinate placements, structure upgrades, tech tree research, and player communication.");
            sb.AppendLine();
            sb.AppendLine("## 1. Match Overview");
            sb.AppendLine($"- **Date & Time**: {_sessionStartTime:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"- **Game Title**: {DetectedGameName ?? "Custom Game"}");
            sb.AppendLine($"- **Map**: {DetectedMapPath ?? "Unknown Map"}");
            sb.AppendLine($"- **Recorded In-Game Duration**: {((int)duration.TotalMinutes):D2}:{duration.Seconds:D2} ({_accumulatedGameTimeMs:N0} ms)");
            sb.AppendLine($"- **Total Strategic Events Captured**: {RecordedEvents.Count:N0}");
            sb.AppendLine();

            // Player Roster & Economic Ledger
            var knownPlayerIds = new HashSet<byte>();
            if (PlayerRoster != null)
            {
                foreach (var p in PlayerRoster.Players)
                {
                    if (p.PlayerId > 0) knownPlayerIds.Add(p.PlayerId);
                }
            }
            foreach (var ev in RecordedEvents)
            {
                if (ev.PlayerId > 0) knownPlayerIds.Add(ev.PlayerId);
            }
            var sortedPlayerIds = knownPlayerIds.OrderBy(id => id).ToList();

            sb.AppendLine("## 2. Player Roster & Hellhalt / TD Economic Ledger");
            sb.AppendLine("| Player | Team | Race | Value | Income | Score | Leaks | Gold (Live) | Wood / Crystal | Gold Inv. | Lumber Inv. | Tributes | Total Actions |");
            sb.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |");

            foreach (var pId in sortedPlayerIds)
            {
                var prof = PlayerRoster?.GetPlayer(pId);
                var nameDisplay = prof != null && !string.IsNullOrWhiteSpace(prof.Name) ? $"**{prof.Name}** (P#{pId})" : $"Player #{pId}";
                var team = prof?.Team ?? "Team 1";
                var race = prof?.Race ?? "Unknown";
                var val = prof?.FormattedValue ?? "-";
                var inc = prof?.FormattedIncome ?? "-";
                var scr = prof?.FormattedScore ?? "-";
                var lks = prof?.FormattedLeaks ?? "0";
                var gold = prof?.FormattedGold ?? "-";
                var wood = prof?.FormattedWoodOrCrystal ?? "-";
                var goldInv = prof != null && prof.TotalGoldInvested > 0 ? prof.TotalGoldInvested.ToString("N0", CultureInfo.InvariantCulture) : "-";
                var lumberInv = prof != null && prof.TotalLumberInvested > 0 ? prof.TotalLumberInvested.ToString("N0", CultureInfo.InvariantCulture) : "-";
                var tributes = prof != null && (prof.GoldTributesSent > 0 || prof.GoldTributesReceived > 0 || prof.LumberTributesSent > 0 || prof.LumberTributesReceived > 0)
                    ? $"{prof.GoldTributesSent.ToString("N0", CultureInfo.InvariantCulture)}g / {prof.GoldTributesReceived.ToString("N0", CultureInfo.InvariantCulture)}g"
                    : "0 / 0";
                var actions = RecordedEvents.Count(e => e.PlayerId == pId);

                sb.AppendLine($"| {nameDisplay} | {team} | {race} | {val} | {inc} | {scr} | {lks} | {gold} | {wood} | {goldInv} | {lumberInv} | {tributes} | {actions.ToString("N0", CultureInfo.InvariantCulture)} |");
            }
            sb.AppendLine();

            // Build Order Timeline for each player (First 7 minutes)
            sb.AppendLine("## 3. Opening Build Orders (First 7 Minutes)");
            sb.AppendLine("Key milestones in base construction, unit production, and technology.");
            sb.AppendLine();

            foreach (var p in sortedPlayerIds)
            {
                var prof = PlayerRoster?.GetPlayer(p);
                var pTitle = prof != null && !string.IsNullOrWhiteSpace(prof.Name) ? $"{prof.Name} (Player #{p})" : $"Player #{p}";
                sb.AppendLine($"### {pTitle} Build Order Timeline");
                var openingEvents = RecordedEvents
                    .Where(e => e.PlayerId == p && e.GameMilliseconds <= 420000 &&
                                (e.EventType == "PLACE_BUILDING" || e.EventType == "UPGRADE_UNIT" || e.EventType == "TRAIN_UNIT" || e.EventType == "RESEARCH_TECH" || e.EventType == "HERO_SUMMON"))
                    .ToList();

                if (openingEvents.Count == 0)
                {
                    sb.AppendLine("*No construction or training events detected in the first 7 minutes.*");
                }
                else
                {
                    sb.AppendLine("| Time | Event | Object / FourCC | Map Coordinates | Details |");
                    sb.AppendLine("| :--- | :--- | :--- | :--- | :--- |");
                    foreach (var ev in openingEvents)
                    {
                        var coords = ev.CoordinateX.HasValue && ev.CoordinateY.HasValue
                            ? $"({ev.CoordinateX:F0}, {ev.CoordinateY:F0})"
                            : "-";
                        sb.AppendLine($"| `{ev.FormattedTime}` | **{ev.EventType}** | `{ev.Name}` (`{ev.FourCC ?? "-"}`) | {coords} | {ev.Details} |");
                    }
                }
                sb.AppendLine();
            }

            // Upgrades & Technology Progress
            sb.AppendLine("## 4. Technology & Unit Upgrades Progression");
            var upgradeEvents = RecordedEvents
                .Where(e => e.EventType == "UPGRADE_UNIT" || e.EventType == "RESEARCH_TECH")
                .ToList();

            if (upgradeEvents.Count == 0)
            {
                sb.AppendLine("*No tech upgrades or researches recorded.*");
            }
            else
            {
                sb.AppendLine("| Time | Player | Type | Upgrade / Tech Name | FourCC | Base Unit ID |");
                sb.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- |");
                foreach (var ev in upgradeEvents)
                {
                    var pName = PlayerRoster?.GetPlayer(ev.PlayerId)?.Name ?? $"Player #{ev.PlayerId}";
                    sb.AppendLine($"| `{ev.FormattedTime}` | {pName} | {ev.EventType} | **{ev.Name}** | `{ev.FourCC}` | `{ev.TargetUnitId ?? "-"}` |");
                }
            }
            sb.AppendLine();

            // Structure Placements & Coordinates Map
            sb.AppendLine("## 5. Structure Placements & Defense Layout");
            var placementEvents = RecordedEvents.Where(e => e.EventType == "PLACE_BUILDING").ToList();
            if (placementEvents.Count == 0)
            {
                sb.AppendLine("*No building placements recorded.*");
            }
            else
            {
                sb.AppendLine("| Time | Player | Structure | Coordinates (X, Y) | Builder Unit ID |");
                sb.AppendLine("| :--- | :--- | :--- | :--- | :--- |");
                foreach (var ev in placementEvents)
                {
                    var pName = PlayerRoster?.GetPlayer(ev.PlayerId)?.Name ?? $"Player #{ev.PlayerId}";
                    sb.AppendLine($"| `{ev.FormattedTime}` | {pName} | **{ev.Name}** | ({ev.CoordinateX:F0}, {ev.CoordinateY:F0}) | `{ev.TargetUnitId ?? "-"}` |");
                }
            }
            sb.AppendLine();

            // In-Game Chat Transcript
            sb.AppendLine("## 6. In-Game Chat Log");
            var chatEvents = RecordedEvents.Where(e => e.EventType == "CHAT").ToList();
            if (chatEvents.Count == 0)
            {
                sb.AppendLine("*No chat messages captured.*");
            }
            else
            {
                sb.AppendLine("| Time | Player | Channel | Message |");
                sb.AppendLine("| :--- | :--- | :--- | :--- |");
                foreach (var ev in chatEvents)
                {
                    var pName = PlayerRoster?.GetPlayer(ev.PlayerId)?.Name ?? $"Player #{ev.PlayerId}";
                    sb.AppendLine($"| `{ev.FormattedTime}` | {pName} | {ev.Name} | {ev.Details} |");
                }
            }
            sb.AppendLine();

            // AI Strategic Analysis Prompt
            sb.AppendLine("---");
            sb.AppendLine("## 7. AI Strategic Coaching & Analysis Prompt");
            sb.AppendLine("```markdown");
            sb.AppendLine("You are an elite competitive Warcraft III coach and esports strategist. Analyze the match telemetry provided above:");
            sb.AppendLine();
            sb.AppendLine("1. Build Order & Timings Analysis:");
            sb.AppendLine("   - Evaluate the players' opening build order timings compared to standard competitive benchmarks.");
            sb.AppendLine("   - Were there significant idle production gaps or resource bottlenecks?");
            sb.AppendLine();
            sb.AppendLine("2. Macro Economy & Resource Utilization (Gold & Wood/Crystal):");
            sb.AppendLine("   - Assess the economic investment ledger: how efficiently were gold and lumber/crystal converted into army and infrastructure?");
            sb.AppendLine("   - Did any player float excessive unspent resources (bank accumulation) rather than reinvesting?");
            sb.AppendLine("   - If tributes were exchanged between allies, were resources allocated to the optimal power-spike player?");
            sb.AppendLine();
            sb.AppendLine("3. Base Architecture & Defensive Placement:");
            sb.AppendLine("   - Analyze the building and tower placement coordinates (X, Y).");
            sb.AppendLine("   - Did the placement create an effective defensive choke point or leave vulnerable attack avenues?");
            sb.AppendLine();
            sb.AppendLine("4. Tech Transition & Upgrade Decisions:");
            sb.AppendLine("   - Assess the timing of Tier 2 / Tier 3 upgrades and unit researches.");
            sb.AppendLine("   - Was the upgrade timing optimal to counter the opponent's strategy?");
            sb.AppendLine();
            sb.AppendLine("5. Hellhalt / Tower Defense (LTD) Tactics & Lane Economy:");
            sb.AppendLine("   - Assess each player's Lane Value progression versus wave difficulty: were defenses overbuilt or underbuilt?");
            sb.AppendLine("   - Analyze worker/lumber income reinvestment and mercenary sends: did offensive sends disrupt the opponent's build?");
            sb.AppendLine("   - If leaks occurred, identify the defensive flaw (e.g. lack of splash, armor mismatch, insufficient DPS).");
            sb.AppendLine();
            sb.AppendLine("6. Actionable Strategic Takeaways:");
            sb.AppendLine("   - Give 3 concrete, high-impact tactical recommendations to improve macro and unit composition.");
            sb.AppendLine("```");

            File.WriteAllText(_markdownFilePath, sb.ToString(), Encoding.UTF8);
        }

        public void Dispose()
        {
            StopSession();
        }
    }
}
