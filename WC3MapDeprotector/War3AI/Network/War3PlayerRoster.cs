using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;

namespace WC3MapDeprotector.War3AI.Network
{
    /// <summary>
    /// Profile and economic ledger for a player in a Warcraft III match.
    /// Tracks names, teams, colors, races, live/estimated gold and wood/crystal,
    /// tributes, and tactical spending.
    /// </summary>
    public class PlayerProfile
    {
        public byte PlayerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string DisplayName => !string.IsNullOrWhiteSpace(Name) ? $"{Name} (P#{PlayerId})" : $"Player #{PlayerId}";
        public string Team { get; set; } = "Team 1";
        public string Color { get; set; } = "Red";
        public string Race { get; set; } = "Unknown";
        public bool IsHuman { get; set; } = true;
        public bool IsHost { get; set; }

        // Live / Synced Resources
        public int? CurrentGold { get; set; }
        public int? CurrentWoodOrCrystal { get; set; }
        public string ResourceSource { get; set; } = "None"; // "HUD_OCR", "MAP_SYNC", "INVESTED"
        public DateTime? LastResourceUpdateTime { get; set; }

        // Economic Investment Ledger (Cumulative spending on units, buildings, upgrades)
        public long TotalGoldInvested { get; set; }
        public long TotalLumberInvested { get; set; }

        // Resource Transfers / Tributes (0x51 Action)
        public long GoldTributesSent { get; set; }
        public long GoldTributesReceived { get; set; }
        public long LumberTributesSent { get; set; }
        public long LumberTributesReceived { get; set; }

        // Tactical Statistics
        public int BuildingsPlacedCount { get; set; }
        public int UpgradesCount { get; set; }
        public int UnitsTrainedCount { get; set; }
        public int TotalActionsCount { get; set; }
        public int ChatMessagesCount { get; set; }

        // Hellhalt / Tower Defense Metrics
        public int? LaneValue { get; set; }
        public int? Income { get; set; }
        public int? Score { get; set; }
        public int LeaksCount { get; set; }
        public int MercenariesSentCount { get; set; }

        public string FormattedValue => LaneValue.HasValue
            ? LaneValue.Value.ToString("N0", CultureInfo.InvariantCulture)
            : (TotalGoldInvested > 0 ? $"{TotalGoldInvested.ToString("N0", CultureInfo.InvariantCulture)} (est)" : "-");

        public string FormattedIncome => Income.HasValue
            ? $"+{Income.Value.ToString("N0", CultureInfo.InvariantCulture)}"
            : (MercenariesSentCount > 0 ? $"+{(MercenariesSentCount * 2).ToString("N0", CultureInfo.InvariantCulture)} (est)" : "-");

        public string FormattedScore => Score.HasValue
            ? Score.Value.ToString("N0", CultureInfo.InvariantCulture)
            : "-";

        public string FormattedLeaks => LeaksCount > 0
            ? $"{LeaksCount} leak(s)"
            : "0";

        // In-Game Activity Timestamps
        public TimeSpan? FirstActionGameTime { get; set; }
        public TimeSpan? LastActionGameTime { get; set; }
        public string FormattedLastActionGameTime => LastActionGameTime.HasValue
            ? $"{((int)LastActionGameTime.Value.TotalMinutes):D2}:{LastActionGameTime.Value.Seconds:D2}"
            : "-";

        public string FormattedGold => CurrentGold.HasValue
            ? CurrentGold.Value.ToString("N0", CultureInfo.InvariantCulture)
            : (TotalGoldInvested > 0 ? $"~{TotalGoldInvested.ToString("N0", CultureInfo.InvariantCulture)} (inv)" : "-");

        public string FormattedWoodOrCrystal => CurrentWoodOrCrystal.HasValue
            ? CurrentWoodOrCrystal.Value.ToString("N0", CultureInfo.InvariantCulture)
            : (TotalLumberInvested > 0 ? $"~{TotalLumberInvested.ToString("N0", CultureInfo.InvariantCulture)} (inv)" : "-");
    }

    /// <summary>
    /// Manages the roster of all players in a match, resolving player names,
    /// tracking gold and wood/crystal across network syncs, tributes, and OCR.
    /// </summary>
    public class War3PlayerRoster
    {
        private readonly ConcurrentDictionary<byte, PlayerProfile> _players = new();
        private readonly object _lock = new();
        private readonly object _rosterLock = new();
        private volatile List<PlayerProfile> _cachedPlayers = new();
        private volatile bool _isDirty = true;

        public IReadOnlyCollection<PlayerProfile> Players
        {
            get
            {
                if (_isDirty)
                {
                    lock (_rosterLock)
                    {
                        if (_isDirty)
                        {
                            _cachedPlayers = _players.Values.OrderBy(p => p.PlayerId).ToList();
                            _isDirty = false;
                        }
                    }
                }
                return _cachedPlayers;
            }
        }

        public event Action<PlayerProfile> PlayerUpdated;
        public event Action<string> RosterChanged;

        public PlayerProfile GetPlayer(byte playerId)
        {
            return _players.TryGetValue(playerId, out var profile) ? profile : null;
        }

        public PlayerProfile GetOrAddPlayer(byte playerId, string defaultName = null)
        {
            var added = false;
            var profile = _players.GetOrAdd(playerId, id =>
            {
                added = true;
                var p = new PlayerProfile
                {
                    PlayerId = id,
                    Name = defaultName ?? $"Player {id}",
                    Color = GetColorName(id),
                    Team = $"Team {(id <= 6 ? 1 : 2)}"
                };
                RosterChanged?.Invoke($"Discovered Player #{id} '{p.Name}'");
                return p;
            });
            if (added)
            {
                _isDirty = true;
            }
            return profile;
        }

        public void RegisterPlayer(byte playerId, string name, string team = null, string color = null, string race = null, bool isHuman = true, bool isHost = false)
        {
            if (playerId == 0 && string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            var added = false;
            var profile = _players.GetOrAdd(playerId, id =>
            {
                added = true;
                return new PlayerProfile { PlayerId = id };
            });
            if (added)
            {
                _isDirty = true;
            }

            lock (_lock)
            {
                if (!string.IsNullOrWhiteSpace(name) && !name.StartsWith("Player ", StringComparison.OrdinalIgnoreCase))
                {
                    profile.Name = name.Trim();
                }

                if (!string.IsNullOrWhiteSpace(team)) profile.Team = team;
                if (!string.IsNullOrWhiteSpace(color)) profile.Color = color;
                if (!string.IsNullOrWhiteSpace(race)) profile.Race = race;
                profile.IsHuman = isHuman;
                if (isHost) profile.IsHost = true;
            }

            PlayerUpdated?.Invoke(profile);
            RosterChanged?.Invoke($"Updated profile for Player #{playerId}: '{profile.Name}' [{profile.Race}, {profile.Color}, {profile.Team}]");
        }

        /// <summary>
        /// Updates a player's live gold and wood/crystal from a validated source (Map sync, HUD OCR, or tribute).
        /// </summary>
        public void UpdatePlayerResources(byte playerId, int? gold, int? woodOrCrystal, string source = "MAP_SYNC")
        {
            var profile = GetOrAddPlayer(playerId);
            lock (_lock)
            {
                if (gold.HasValue) profile.CurrentGold = gold.Value;
                if (woodOrCrystal.HasValue) profile.CurrentWoodOrCrystal = woodOrCrystal.Value;
                profile.ResourceSource = source;
                profile.LastResourceUpdateTime = DateTime.Now;
            }

            PlayerUpdated?.Invoke(profile);
        }

        /// <summary>
        /// Updates custom map stats (Value, Income, Score, Leaks) for Hellhalt, Legion TD, and Castle Fight.
        /// </summary>
        public void UpdateCustomStats(byte playerId, int? laneValue, int? income, int? score, int? leaks, string source = "HELLHALT_SYNC")
        {
            var profile = GetOrAddPlayer(playerId);
            lock (_lock)
            {
                if (laneValue.HasValue) profile.LaneValue = laneValue.Value;
                if (income.HasValue) profile.Income = income.Value;
                if (score.HasValue) profile.Score = score.Value;
                if (leaks.HasValue) profile.LeaksCount = leaks.Value;
                profile.ResourceSource = source;
                profile.LastResourceUpdateTime = DateTime.Now;
            }

            PlayerUpdated?.Invoke(profile);
            RosterChanged?.Invoke($"Updated Hellhalt stats for Player #{playerId}: Val={profile.FormattedValue}, Inc={profile.FormattedIncome}, Score={profile.FormattedScore}, Leaks={profile.FormattedLeaks}");
        }

        /// <summary>
        /// Records leaked creeps for a player.
        /// </summary>
        public void RecordLeaks(byte playerId, int leakCount = 1)
        {
            var profile = GetOrAddPlayer(playerId);
            lock (_lock)
            {
                profile.LeaksCount += leakCount;
            }

            PlayerUpdated?.Invoke(profile);
            RosterChanged?.Invoke($"Player #{playerId} '{profile.Name}' leaked {leakCount} creep(s) (Total: {profile.LeaksCount})");
        }

        /// <summary>
        /// Finds a player by screen name or partial name match.
        /// </summary>
        public PlayerProfile FindPlayerByName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            var cleanName = name.Trim();
            return _players.Values.FirstOrDefault(p =>
                string.Equals(p.Name, cleanName, StringComparison.OrdinalIgnoreCase) ||
                (cleanName.Length >= 3 && p.Name.StartsWith(cleanName, StringComparison.OrdinalIgnoreCase)) ||
                (p.Name.Length >= 3 && cleanName.StartsWith(p.Name, StringComparison.OrdinalIgnoreCase)));
        }

        /// <summary>
        /// Records investment in units, structures, or tech upgrades.
        /// </summary>
        public void RecordSpending(byte playerId, int goldCost, int lumberCost)
        {
            var profile = GetOrAddPlayer(playerId);
            lock (_lock)
            {
                profile.TotalGoldInvested += goldCost;
                profile.TotalLumberInvested += lumberCost;

                // Deduct from current balance if known
                if (profile.CurrentGold.HasValue && profile.CurrentGold.Value >= goldCost)
                {
                    profile.CurrentGold -= goldCost;
                }
                if (profile.CurrentWoodOrCrystal.HasValue && profile.CurrentWoodOrCrystal.Value >= lumberCost)
                {
                    profile.CurrentWoodOrCrystal -= lumberCost;
                }
            }

            PlayerUpdated?.Invoke(profile);
        }

        /// <summary>
        /// Records in-game gold and lumber transfers between allies (Action 0x51).
        /// </summary>
        public void RecordTribute(byte fromPlayer, byte toPlayer, uint gold, uint lumber)
        {
            var sender = GetOrAddPlayer(fromPlayer);
            var receiver = GetOrAddPlayer(toPlayer);

            lock (_lock)
            {
                sender.GoldTributesSent += gold;
                sender.LumberTributesSent += lumber;

                receiver.GoldTributesReceived += gold;
                receiver.LumberTributesReceived += lumber;

                if (sender.CurrentGold.HasValue) sender.CurrentGold -= (int)gold;
                if (sender.CurrentWoodOrCrystal.HasValue) sender.CurrentWoodOrCrystal -= (int)lumber;

                receiver.CurrentGold = (receiver.CurrentGold ?? 0) + (int)gold;
                receiver.CurrentWoodOrCrystal = (receiver.CurrentWoodOrCrystal ?? 0) + (int)lumber;
                if (receiver.ResourceSource == "None")
                {
                    receiver.ResourceSource = "TRIBUTE";
                }
            }

            PlayerUpdated?.Invoke(sender);
            PlayerUpdated?.Invoke(receiver);
        }

        /// <summary>
        /// Inspects a captured network packet to automatically discover player names,
        /// slot setups, resource syncs, tributes, and purchases.
        /// </summary>
        public void ProcessPacket(W3GSPacket packet)
        {
            if (packet == null)
            {
                return;
            }

            // 1. Player Info Packet (0x06)
            if (packet.PacketType == W3GSPacketType.PlayerInfo &&
                packet.Fields.TryGetValue("PlayerId", out var pIdStr) &&
                byte.TryParse(pIdStr, out var playerId))
            {
                var name = packet.Fields.TryGetValue("PlayerName", out var pName) ? pName : null;
                RegisterPlayer(playerId, name);
                return;
            }

            // 2. Slot Info Join Packet (0x04)
            if (packet.PacketType == W3GSPacketType.SlotInfoJoin)
            {
                DissectSlotInfoJoin(packet);
                return;
            }

            // 3. Slot Info Packet (0x09)
            if (packet.PacketType == W3GSPacketType.SlotInfo)
            {
                DissectSlotInfo(packet);
                return;
            }

            // 4. Game Info (0x2F) - Host name
            if (packet.PacketType == W3GSPacketType.GameInfo &&
                packet.Fields.TryGetValue("HostName", out var hostName) &&
                !string.IsNullOrWhiteSpace(hostName))
            {
                RegisterPlayer(1, hostName, isHost: true);
                return;
            }

            // 5. In-Game Chat (0x1E / 0x28)
            if (packet.PacketType == W3GSPacketType.ChatMessage || packet.PacketType == W3GSPacketType.ChatOthers)
            {
                if (packet.Fields.TryGetValue("SenderId", out var chatSenderStr) &&
                    byte.TryParse(chatSenderStr, out var chatSenderId))
                {
                    var profile = GetOrAddPlayer(chatSenderId);
                    profile.ChatMessagesCount++;
                }

                // Check for automated leak announcements in chat:
                if (packet.Fields.TryGetValue("Message", out var chatMsg) && !string.IsNullOrWhiteSpace(chatMsg))
                {
                    CheckForLeakAnnouncement(chatMsg);
                }
                return;
            }

            // 6. In-Game Actions (0x48)
            if (packet.PacketType == W3GSPacketType.Action)
            {
                ProcessActionPacket(packet);
            }
        }

        private void ProcessActionPacket(W3GSPacket packet)
        {
            for (var i = 1; i <= 50; i++)
            {
                var pfx = $"Action_{i}";
                if (!packet.Fields.TryGetValue($"{pfx}_Id", out _))
                {
                    break;
                }

                var playerId = packet.Fields.TryGetValue($"{pfx}_PlayerId", out var pIdStr) && byte.TryParse(pIdStr, out var pId) ? pId : (byte)0;
                var profile = GetOrAddPlayer(playerId);
                profile.TotalActionsCount++;

                if (packet.InGameTime.HasValue)
                {
                    if (!profile.FirstActionGameTime.HasValue)
                    {
                        profile.FirstActionGameTime = packet.InGameTime;
                    }
                    profile.LastActionGameTime = packet.InGameTime;
                }

                // A. Resource Transfer (0x51)
                if (packet.Fields.TryGetValue($"{pfx}_TransferGold", out var goldStr) &&
                    packet.Fields.TryGetValue($"{pfx}_TransferLumber", out var lumberStr) &&
                    uint.TryParse(goldStr, out var gold) &&
                    uint.TryParse(lumberStr, out var lumber))
                {
                    var toPlayer = byte.TryParse(packet.Fields.TryGetValue($"{pfx}_ToPlayer", out var toStr) ? toStr : "0", out var to) ? to : (byte)0;
                    if (toPlayer > 0)
                    {
                        RecordTribute(playerId, toPlayer, gold, lumber);
                    }
                }

                // B. Building Placement (0x11)
                if (packet.Fields.TryGetValue($"{pfx}_OrderName", out var ordName) &&
                    (ordName.Contains("Place ") || ordName.Contains("build")))
                {
                    profile.BuildingsPlacedCount++;
                }

                // C. Upgrades and Training (0x19)
                if (packet.Fields.TryGetValue($"{pfx}_FourCC", out var fourCC))
                {
                    var cat = packet.Fields.TryGetValue($"{pfx}_Category", out var c) ? c : "Unknown";
                    if (cat == "BuildingUpgrade") profile.UpgradesCount++;
                    else if (cat == "Unit") profile.UnitsTrainedCount++;

                    // Look up standard costs
                    var (costG, costL) = War3ActionCatalog.GetCosts(fourCC);
                    if (costG > 0 || costL > 0)
                    {
                        RecordSpending(playerId, costG, costL);

                        // In Hellhalt / Tower Defense, unit/building spending builds Lane Value
                        if (!profile.LaneValue.HasValue || profile.TotalGoldInvested > profile.LaneValue.Value)
                        {
                            profile.LaneValue = (int)profile.TotalGoldInvested;
                        }
                    }

                    // If unit cost lumber, it is typically a mercenary send -> increases income & send count
                    if (cat == "Unit" && costL > 0)
                    {
                        profile.MercenariesSentCount++;
                        var incEst = Math.Max(1, costL / 20);
                        profile.Income = (profile.Income ?? 5) + incEst;
                    }
                }

                // D. Custom Map Resource & Metric Sync Data (0x60 / 0x77)
                if (packet.Fields.TryGetValue($"{pfx}_SyncTag", out var syncTag) &&
                    packet.Fields.TryGetValue($"{pfx}_SyncValue", out var syncVal))
                {
                    if (TryParseResourceSync(syncTag, syncVal, out var syncGold, out var syncLumber, out var targetPlayer))
                    {
                        var targetId = targetPlayer ?? playerId;
                        UpdatePlayerResources(targetId, syncGold, syncLumber, $"MAP_SYNC ({syncTag})");
                    }

                    if (TryParseHellhaltCustomStats(syncTag, syncVal, out var val, out var inc, out var scr, out var lks, out var hhTarget))
                    {
                        var targetId = hhTarget ?? playerId;
                        UpdateCustomStats(targetId, val, inc, scr, lks, $"MAP_SYNC ({syncTag})");
                    }
                }
            }
        }

        private void DissectSlotInfoJoin(W3GSPacket packet)
        {
            var payload = packet.Payload;
            if (payload == null || payload.Length < 3)
            {
                return;
            }

            var offset = 2; // Skip 2-byte slotInfoLength
            var slotCount = payload[offset++];

            for (var i = 0; i < slotCount && offset + 9 <= payload.Length; i++)
            {
                var slotId = payload[offset++];
                var dlStatus = payload[offset++];
                var slotStatus = payload[offset++]; // 0=Open, 1=Closed, 2=Occupied
                var computer = payload[offset++];
                var team = payload[offset++];
                var color = payload[offset++];
                var race = payload[offset++];
                var difficulty = payload[offset++];
                var handicap = payload[offset++];

                var player = GetOrAddPlayer(slotId);
                player.Team = $"Team {team + 1}";
                player.Color = GetColorName(color);
                player.Race = GetRaceName(race);
                player.IsHuman = computer == 0;
            }

            // Skip randomSeed (4), layoutStyle (1), playerCount (1)
            offset += 6;

            // PlayerInfo block for joining player
            if (offset < payload.Length)
            {
                var joinPlayerId = payload[offset++];
                var joinPlayerName = W3GSPacketParser.ReadNullTerminatedString(payload, offset, out _);
                if (!string.IsNullOrWhiteSpace(joinPlayerName))
                {
                    RegisterPlayer(joinPlayerId, joinPlayerName);
                }
            }
        }

        private void DissectSlotInfo(W3GSPacket packet)
        {
            var payload = packet.Payload;
            if (payload == null || payload.Length < 3)
            {
                return;
            }

            var offset = 2;
            var slotCount = payload[offset++];

            for (var i = 0; i < slotCount && offset + 9 <= payload.Length; i++)
            {
                var slotId = payload[offset++];
                offset += 3; // skip dlStatus, slotStatus, computer
                var team = payload[offset++];
                var color = payload[offset++];
                var race = payload[offset++];
                offset += 2; // skip diff, handicap

                var player = GetOrAddPlayer(slotId);
                player.Team = $"Team {team + 1}";
                player.Color = GetColorName(color);
                player.Race = GetRaceName(race);
            }
        }

        /// <summary>
        /// Parses custom map sync strings (e.g. from Hellhalt, Legion TD, DotA, Castle Fight)
        /// to extract gold, lumber/crystal, and target player ID.
        /// </summary>
        public static bool TryParseResourceSync(string tag, string data, out int? gold, out int? lumber, out byte? targetPlayerId)
        {
            gold = null;
            lumber = null;
            targetPlayerId = null;

            if (string.IsNullOrWhiteSpace(tag) || string.IsNullOrWhiteSpace(data))
            {
                return false;
            }

            var upperTag = tag.ToUpperInvariant();

            // Match tags: "GOLD", "GLD", "LUMBER", "WOOD", "CRYSTAL", "RES", "STAT", "INCOME"
            var isGoldTag = upperTag.Contains("GOLD") || upperTag.Contains("GLD");
            var isLumberTag = upperTag.Contains("WOOD") || upperTag.Contains("LUMBER") || upperTag.Contains("CRYST");
            var isCombinedTag = upperTag.Contains("RES") || upperTag.Contains("STAT") || upperTag.Contains("ECON");

            if (!isGoldTag && !isLumberTag && !isCombinedTag)
            {
                return false;
            }

            // Pattern 1: "playerId:amount" (e.g. "1:450")
            var colonMatch = Regex.Match(data, @"^(\d{1,2}):(\d+)$");
            if (colonMatch.Success)
            {
                targetPlayerId = byte.Parse(colonMatch.Groups[1].Value);
                var val = int.Parse(colonMatch.Groups[2].Value);
                if (isGoldTag) gold = val;
                else if (isLumberTag) lumber = val;
                return true;
            }

            // Pattern 2: "G=450,W=120" or "gold=450,wood=120"
            var gMatch = Regex.Match(data, @"(?:G|GOLD)=(\d+)", RegexOptions.IgnoreCase);
            var wMatch = Regex.Match(data, @"(?:W|WOOD|CRYSTAL|LUMBER)=(\d+)", RegexOptions.IgnoreCase);
            var pMatch = Regex.Match(data, @"(?:P|PLAYER)=(\d+)", RegexOptions.IgnoreCase);

            if (pMatch.Success)
            {
                targetPlayerId = byte.Parse(pMatch.Groups[1].Value);
            }

            if (gMatch.Success || wMatch.Success)
            {
                if (gMatch.Success) gold = int.Parse(gMatch.Groups[1].Value);
                if (wMatch.Success) lumber = int.Parse(wMatch.Groups[1].Value);
                return true;
            }

            // Pattern 3: Simple integer in gold or lumber tag (e.g. tag="GOLD", data="450")
            if (int.TryParse(data, out var simpleVal) && simpleVal >= 0)
            {
                if (isGoldTag) gold = simpleVal;
                else if (isLumberTag) lumber = simpleVal;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Parses custom map sync strings (Hellhalt, Legion TD, Castle Fight)
        /// to extract Lane Value, Income, Score, and Leaks.
        /// </summary>
        public static bool TryParseHellhaltCustomStats(string tag, string data, out int? laneValue, out int? income, out int? score, out int? leaks, out byte? targetPlayerId)
        {
            laneValue = null;
            income = null;
            score = null;
            leaks = null;
            targetPlayerId = null;

            if (string.IsNullOrWhiteSpace(tag) || string.IsNullOrWhiteSpace(data))
            {
                return false;
            }

            var upperTag = tag.ToUpperInvariant();
            var isValTag = upperTag.Contains("VAL") || upperTag.Contains("LANE");
            var isIncTag = upperTag.Contains("INC") || upperTag.Contains("INCOME");
            var isScoreTag = upperTag.Contains("SCORE") || upperTag.Contains("PTS");
            var isLeakTag = upperTag.Contains("LEAK");
            var isCombinedTag = upperTag.Contains("STAT") || upperTag.Contains("HH") || upperTag.Contains("HELL") || upperTag.Contains("LTD") || upperTag.Contains("BOARD");

            if (!isValTag && !isIncTag && !isScoreTag && !isLeakTag && !isCombinedTag)
            {
                return false;
            }

            // Pattern 1: "playerId:amount" (e.g. "1:1450" for tag VAL)
            var colonMatch = Regex.Match(data, @"^(\d{1,2}):(\d+)$");
            if (colonMatch.Success)
            {
                targetPlayerId = byte.Parse(colonMatch.Groups[1].Value);
                var val = int.Parse(colonMatch.Groups[2].Value);
                if (isValTag) laneValue = val;
                else if (isIncTag) income = val;
                else if (isScoreTag) score = val;
                else if (isLeakTag) leaks = val;
                return true;
            }

            // Pattern 2: Key-Value pairs: "P=1,V=1450,I=85,S=4200,L=2"
            var pMatch = Regex.Match(data, @"(?:P|PLAYER)=(\d+)", RegexOptions.IgnoreCase);
            var vMatch = Regex.Match(data, @"(?:V|VAL|VALUE)=(\d+)", RegexOptions.IgnoreCase);
            var iMatch = Regex.Match(data, @"(?:I|INC|INCOME)=(\d+)", RegexOptions.IgnoreCase);
            var sMatch = Regex.Match(data, @"(?:S|SCORE|PTS)=(\d+)", RegexOptions.IgnoreCase);
            var lMatch = Regex.Match(data, @"(?:L|LEAK|LEAKS)=(\d+)", RegexOptions.IgnoreCase);

            if (pMatch.Success) targetPlayerId = byte.Parse(pMatch.Groups[1].Value);
            if (vMatch.Success) laneValue = int.Parse(vMatch.Groups[1].Value);
            if (iMatch.Success) income = int.Parse(iMatch.Groups[1].Value);
            if (sMatch.Success) score = int.Parse(sMatch.Groups[1].Value);
            if (lMatch.Success) leaks = int.Parse(lMatch.Groups[1].Value);

            if (laneValue.HasValue || income.HasValue || score.HasValue || leaks.HasValue)
            {
                return true;
            }

            // Pattern 3: Simple integer for specific tag (e.g. tag="VAL", data="1450")
            if (int.TryParse(data, out var num) && num >= 0)
            {
                if (isValTag) laneValue = num;
                else if (isIncTag) income = num;
                else if (isScoreTag) score = num;
                else if (isLeakTag) leaks = num;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Inspects in-game chat messages for automated map leak announcements:
        /// e.g. "Arthas leaked 3 creeps!", "[Hellhalt] Thrall has leaked 2 units!"
        /// </summary>
        public void CheckForLeakAnnouncement(string msg)
        {
            if (string.IsNullOrWhiteSpace(msg))
            {
                return;
            }

            var leakMatch = Regex.Match(msg, @"(?:\[.*?\]\s*)?(\b[\w\d_\-]{2,16}\b)\s+(?:has\s+)?leaked\b(?:\s*(\d+))?", RegexOptions.IgnoreCase);
            if (leakMatch.Success)
            {
                var candidateName = leakMatch.Groups[1].Value.Trim();
                var leakCount = leakMatch.Groups[2].Success && int.TryParse(leakMatch.Groups[2].Value, out var lc) ? lc : 1;

                var player = FindPlayerByName(candidateName);
                if (player != null)
                {
                    RecordLeaks(player.PlayerId, leakCount);
                }
            }
        }

        public static string GetColorName(byte color)
        {
            return color switch
            {
                0 => "Red",
                1 => "Blue",
                2 => "Teal",
                3 => "Purple",
                4 => "Yellow",
                5 => "Orange",
                6 => "Green",
                7 => "Pink",
                8 => "Gray",
                9 => "Light Blue",
                10 => "Dark Green",
                11 => "Brown",
                12 => "Maroon",
                13 => "Navy",
                14 => "Turquoise",
                15 => "Violet",
                16 => "Wheat",
                17 => "Peach",
                18 => "Mint",
                19 => "Lavender",
                20 => "Coal",
                21 => "Snow",
                22 => "Emerald",
                23 => "Peanut",
                _ => $"Color {color}"
            };
        }

        public static string GetRaceName(byte race)
        {
            return race switch
            {
                0x01 => "Human",
                0x02 => "Orc",
                0x04 => "Night Elf",
                0x08 => "Undead",
                0x20 => "Random",
                _ => "Custom/Neutral"
            };
        }

        public void Clear()
        {
            _players.Clear();
            _isDirty = true;
        }
    }
}
