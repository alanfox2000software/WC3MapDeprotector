using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace WC3MapDeprotector.War3AI
{
    public class HoldWaveRequirement
    {
        [JsonPropertyName("amount")]
        public int Amount { get; set; }

        [JsonPropertyName("goldValue")]
        public int GoldValue { get; set; }

        public override string ToString() => $"{Amount} ({GoldValue} gold)";
    }

    public class HoldWaveData
    {
        [JsonPropertyName("mid")]
        public Dictionary<string, HoldWaveRequirement> Mid { get; set; } = new();

        [JsonPropertyName("corner")]
        public Dictionary<string, HoldWaveRequirement> Corner { get; set; } = new();
    }

    public class UnitUpgradeRef
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = "";

        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("icon")]
        public string Icon { get; set; } = "";

        public override string ToString() => string.IsNullOrWhiteSpace(Name) ? Icon : Name;
    }

    public class UnitAbilityData
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("description")]
        public string Description { get; set; } = "";

        [JsonPropertyName("type")]
        public string Type { get; set; } = ""; // Passive, Aura, Active
    }

    public class HellhaltUnitStats
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = "";

        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("tier")]
        public int Tier { get; set; }

        [JsonPropertyName("isUpgraded")]
        public bool IsUpgraded { get; set; }

        [JsonPropertyName("upgradeStatus")]
        public string UpgradeStatus { get; set; } = "UNUPPED";

        [JsonPropertyName("race")]
        public string Race { get; set; } = "";

        [JsonPropertyName("icon")]
        public string Icon { get; set; } = "";

        [JsonPropertyName("hitPoints")]
        public int HitPoints { get; set; }

        [JsonPropertyName("mana")]
        public int? Mana { get; set; }

        [JsonPropertyName("range")]
        public int Range { get; set; }

        [JsonPropertyName("damageMin")]
        public int DamageMin { get; set; }

        [JsonPropertyName("damageMax")]
        public int DamageMax { get; set; }

        [JsonPropertyName("damageType")]
        public string DamageType { get; set; } = "";

        [JsonPropertyName("armor")]
        public int Armor { get; set; }

        [JsonPropertyName("armorType")]
        public string ArmorType { get; set; } = "";

        [JsonPropertyName("attackClassification")]
        public string AttackClassification { get; set; } = "Ranged"; // Melee / Ranged

        [JsonPropertyName("weaponType")]
        public string WeaponType { get; set; } = "missile";

        [JsonPropertyName("attackCooldown")]
        public double AttackCooldown { get; set; }

        [JsonPropertyName("dps")]
        public double Dps { get; set; }

        [JsonPropertyName("sight")]
        public int Sight { get; set; }

        [JsonPropertyName("goldCost")]
        public int GoldCost { get; set; }

        [JsonPropertyName("lumberCost")]
        public int LumberCost { get; set; }

        [JsonPropertyName("buildTime")]
        public double BuildTime { get; set; }

        [JsonPropertyName("holdWaves")]
        public HoldWaveData HoldWaves { get; set; } = new();

        [JsonPropertyName("upgradesFrom")]
        public List<UnitUpgradeRef> UpgradesFrom { get; set; } = new();

        [JsonPropertyName("upgradesTo")]
        public List<UnitUpgradeRef> UpgradesTo { get; set; } = new();

        [JsonPropertyName("abilities")]
        public List<UnitAbilityData> Abilities { get; set; } = new();

        [JsonPropertyName("upgradeCost")]
        public int? UpgradeCost { get; set; }

        [JsonPropertyName("upgrade2Cost")]
        public string Upgrade2Cost { get; set; }

        [JsonIgnore]
        public int? ParsedUpgrade2Cost => int.TryParse(Upgrade2Cost, out var val) ? val : null;

        [JsonPropertyName("totalGoldCost")]
        public int? TotalGoldCost { get; set; }

        [JsonPropertyName("dpsText")]
        public string DpsText { get; set; }

        [JsonPropertyName("dpsPerGold")]
        public string DpsPerGold { get; set; }

        [JsonPropertyName("canHoldLevel1")]
        public string CanHoldLevel1 { get; set; }

        [JsonPropertyName("dpsForLevel1")]
        public string DpsForLevel1 { get; set; }

        [JsonPropertyName("valueForLevel1")]
        public int? ValueForLevel1 { get; set; }

        [JsonPropertyName("strategyNotes")]
        public string StrategyNotes { get; set; }

        [JsonPropertyName("abilityAura")]
        public string AbilityAura { get; set; }

        public override string ToString() => $"[T{Tier}] {Name} (HP: {HitPoints}, Dmg: {DamageMin}-{DamageMax} {DamageType}, Armor: {Armor} {ArmorType}, Gold: {GoldCost})";
    }

    /// <summary>
    /// Repository and database manager for Hellhalt TD unit statistics, combat profiles,
    /// costs, upgrade trees, and wave holding requirements.
    /// </summary>
    public class HellhaltUnitDatabase
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        private readonly Dictionary<string, HellhaltUnitStats> _unitsById = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, HellhaltUnitStats> _unitsByName = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, HellhaltUnitStats> _unitsByAlphaNumeric = new(StringComparer.OrdinalIgnoreCase);

        private static string ToAlphaNumericKey(string str) => Regex.Replace(str ?? "", @"[^a-zA-Z0-9]", "").ToLowerInvariant();
        private readonly object _lock = new();
        private string _activeFilePath;

        public static HellhaltUnitDatabase Instance { get; } = new();

        public int Count
        {
            get
            {
                lock (_lock)
                {
                    return _unitsById.Count;
                }
            }
        }

        public HellhaltUnitDatabase(string customJsonPath = null)
        {
            Load(customJsonPath);
        }

        public void Load(string customJsonPath = null)
        {
            lock (_lock)
            {
                _unitsById.Clear();
                _unitsByName.Clear();
                _unitsByAlphaNumeric.Clear();

                var candidates = new List<string>();
                if (!string.IsNullOrWhiteSpace(customJsonPath))
                {
                    candidates.Add(customJsonPath);
                }

                candidates.Add(Path.Combine(AppContext.BaseDirectory, "War3AI", "Data", "hellhalt_units.json"));
                candidates.Add(Path.Combine(AppContext.BaseDirectory, "Data", "hellhalt_units.json"));
                candidates.Add(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "WC3MapDeprotector", "War3AI", "Data", "hellhalt_units.json"));
                candidates.Add(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "War3AI", "Data", "hellhalt_units.json"));

                string found = candidates.FirstOrDefault(File.Exists);
                if (found == null) return;

                _activeFilePath = Path.GetFullPath(found);
                var json = File.ReadAllText(_activeFilePath);
                var list = JsonSerializer.Deserialize<List<HellhaltUnitStats>>(json, JsonOptions);

                if (list != null)
                {
                    foreach (var u in list)
                    {
                        if (!string.IsNullOrWhiteSpace(u.Id)) _unitsById[u.Id] = u;
                        if (!string.IsNullOrWhiteSpace(u.Name))
                        {
                            _unitsByName[u.Name] = u;
                            var alpha = ToAlphaNumericKey(u.Name);
                            if (!string.IsNullOrEmpty(alpha)) _unitsByAlphaNumeric[alpha] = u;
                        }
                    }
                }
            }
        }

        public HellhaltUnitStats GetUnit(string nameOrSlug)
        {
            if (string.IsNullOrWhiteSpace(nameOrSlug)) return null;

            lock (_lock)
            {
                if (_unitsById.TryGetValue(nameOrSlug, out var u)) return u;
                if (_unitsByName.TryGetValue(nameOrSlug, out u)) return u;

                var resolved = HellhaltProphetUnitRecognizer.ResolveUnitName(nameOrSlug);
                if (_unitsByName.TryGetValue(resolved, out u)) return u;
                if (_unitsById.TryGetValue(resolved, out u)) return u;

                // Alphanumeric normalization fallback (handles "NightCrawler" -> "Nightcrawler", "BoneWarrior" -> "Bone Warrior", etc.)
                var alphaKey = ToAlphaNumericKey(nameOrSlug);
                if (!string.IsNullOrEmpty(alphaKey) && _unitsByAlphaNumeric.TryGetValue(alphaKey, out u)) return u;

                var alphaResolved = ToAlphaNumericKey(resolved);
                if (!string.IsNullOrEmpty(alphaResolved) && _unitsByAlphaNumeric.TryGetValue(alphaResolved, out u)) return u;

                return null;
            }
        }

        public IReadOnlyList<HellhaltUnitStats> GetAllUnits()
        {
            lock (_lock)
            {
                return _unitsById.Values.Distinct().ToList();
            }
        }

        public IEnumerable<HellhaltUnitStats> GetUnitsByTier(int tier)
        {
            lock (_lock)
            {
                return _unitsById.Values.Distinct().Where(u => u.Tier == tier).ToList();
            }
        }

        public IEnumerable<HellhaltUnitStats> SearchUnits(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return GetAllUnits();
            lock (_lock)
            {
                return _unitsById.Values.Distinct()
                    .Where(u => (u.Name != null && u.Name.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                                (u.Id != null && u.Id.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                                (u.Abilities != null && u.Abilities.Any(a => a.Name != null && a.Name.Contains(query, StringComparison.OrdinalIgnoreCase))))
                    .ToList();
            }
        }

        public void AddOrUpdateUnit(HellhaltUnitStats unit, bool autoSave = true)
        {
            if (unit == null) return;
            if (string.IsNullOrWhiteSpace(unit.Id) && !string.IsNullOrWhiteSpace(unit.Name))
            {
                unit.Id = unit.Name.Trim().ToLowerInvariant().Replace(" ", "-");
            }

            lock (_lock)
            {
                if (!string.IsNullOrWhiteSpace(unit.Id)) _unitsById[unit.Id] = unit;
                if (!string.IsNullOrWhiteSpace(unit.Name))
                {
                    _unitsByName[unit.Name] = unit;
                    var alpha = ToAlphaNumericKey(unit.Name);
                    if (!string.IsNullOrEmpty(alpha)) _unitsByAlphaNumeric[alpha] = unit;
                }

                if (autoSave && !string.IsNullOrWhiteSpace(_activeFilePath))
                {
                    Save(_activeFilePath);
                }
            }
        }

        public void Save(string path = null)
        {
            lock (_lock)
            {
                var savePath = path ?? _activeFilePath;
                if (string.IsNullOrWhiteSpace(savePath)) return;

                var list = _unitsById.Values.Distinct().OrderBy(u => u.Tier).ThenBy(u => u.Name).ToList();
                var json = JsonSerializer.Serialize(list, JsonOptions);
                var dir = Path.GetDirectoryName(savePath);
                if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(savePath, json);
            }
        }

        public static List<List<string>> ParseTsvRows(string tsvContent)
        {
            var rows = new List<List<string>>();
            if (string.IsNullOrWhiteSpace(tsvContent)) return rows;

            var currentRow = new List<string>();
            var currentCell = new System.Text.StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < tsvContent.Length; i++)
            {
                char c = tsvContent[i];

                if (c == '"')
                {
                    if (inQuotes && i + 1 < tsvContent.Length && tsvContent[i + 1] == '"')
                    {
                        currentCell.Append('"');
                        i++; // Skip escaped quote
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == '\t' && !inQuotes)
                {
                    currentRow.Add(currentCell.ToString().Trim());
                    currentCell.Clear();
                }
                else if ((c == '\r' || c == '\n') && !inQuotes)
                {
                    if (c == '\r' && i + 1 < tsvContent.Length && tsvContent[i + 1] == '\n')
                    {
                        i++; // Skip LF
                    }
                    currentRow.Add(currentCell.ToString().Trim());
                    currentCell.Clear();

                    if (currentRow.Any(cell => !string.IsNullOrWhiteSpace(cell)))
                    {
                        rows.Add(currentRow);
                    }
                    currentRow = new List<string>();
                }
                else
                {
                    currentCell.Append(c);
                }
            }

            if (currentCell.Length > 0 || currentRow.Count > 0)
            {
                currentRow.Add(currentCell.ToString().Trim());
                if (currentRow.Any(cell => !string.IsNullOrWhiteSpace(cell)))
                {
                    rows.Add(currentRow);
                }
            }

            return rows;
        }

        public int ImportFromTsv(string tsvContent, bool autoSave = true)
        {
            if (string.IsNullOrWhiteSpace(tsvContent)) return 0;
            var rows = ParseTsvRows(tsvContent);
            if (rows.Count <= 1) return 0;

            int imported = 0;
            // Row 0 is header: Units, Unup / Up, Gold, Upgrade, Upgrade 2, Total Gold Cost, Attack Type, Armor Type, Dmg Value m, Attack Speed, Range, Armour Value, Hp Value, Ability/Aura, DPS, DPS/Gold, Can hold lvl 1?, Dps for lvl 1, Value 1, Rank / Note
            for (int r = 1; r < rows.Count; r++)
            {
                var row = rows[r];
                if (row.Count == 0 || string.IsNullOrWhiteSpace(row[0])) continue;

                string rawName = row[0];
                string cleanRaw = Regex.Replace(rawName, @"\s+", " ").Trim();
                if (string.IsNullOrWhiteSpace(cleanRaw)) continue;

                string name = cleanRaw;
                string upTo = null;
                string upFrom = null;

                var toMatch = Regex.Match(cleanRaw, @"^(.*?)\s*\((?:to|into)\s+([^)]+)\)\s*$", RegexOptions.IgnoreCase);
                if (toMatch.Success)
                {
                    name = toMatch.Groups[1].Value.Trim();
                    upTo = toMatch.Groups[2].Value.Trim();
                }
                else
                {
                    var fromMatch = Regex.Match(cleanRaw, @"^(.*?)\s*\(from\s+([^)]+)\)\s*$", RegexOptions.IgnoreCase);
                    if (fromMatch.Success)
                    {
                        name = fromMatch.Groups[1].Value.Trim();
                        var fromParts = fromMatch.Groups[2].Value.Split(new[] { "->", "," }, StringSplitOptions.RemoveEmptyEntries);
                        if (fromParts.Length > 0)
                        {
                            upFrom = fromParts[0].Trim();
                        }
                    }
                    else
                    {
                        var parenMatch = Regex.Match(cleanRaw, @"^(.*?)\s*\(([^)]+)\)\s*$");
                        if (parenMatch.Success)
                        {
                            var basePart = parenMatch.Groups[1].Value.Trim();
                            var inner = parenMatch.Groups[2].Value.Trim();

                            if (inner.Equals("Hero", StringComparison.OrdinalIgnoreCase) ||
                                inner.Equals("Ghost", StringComparison.OrdinalIgnoreCase) ||
                                inner.Equals("Necrolite", StringComparison.OrdinalIgnoreCase))
                            {
                                name = cleanRaw;
                            }
                            else if (inner.Equals("unup", StringComparison.OrdinalIgnoreCase))
                            {
                                name = basePart;
                            }
                            else if (basePart.Equals("Moon Guard", StringComparison.OrdinalIgnoreCase))
                            {
                                name = "Moon Guard";
                                upTo = "Warden";
                            }
                            else if (basePart.Equals("Komodo", StringComparison.OrdinalIgnoreCase))
                            {
                                name = "Komodo";
                                upTo = "Trident";
                            }
                            else if (basePart.Equals("Spawn of dragon", StringComparison.OrdinalIgnoreCase))
                            {
                                name = "Spawn of Dragon";
                                upTo = "Dragon Aspect";
                            }
                            else if (basePart.Equals("Infantry", StringComparison.OrdinalIgnoreCase) && inner.Equals("Zeus", StringComparison.OrdinalIgnoreCase))
                            {
                                name = "Infantry";
                                upTo = "Zeus";
                            }
                            else if (basePart.Equals("Zeus", StringComparison.OrdinalIgnoreCase) && inner.Equals("Infantry", StringComparison.OrdinalIgnoreCase))
                            {
                                name = "Zeus";
                                upFrom = "Infantry";
                            }
                            else if (basePart.Equals("Watcher", StringComparison.OrdinalIgnoreCase) && inner.Equals("Violet", StringComparison.OrdinalIgnoreCase))
                            {
                                name = "Watcher";
                                upTo = "Violet";
                            }
                            else if (basePart.Equals("Archer", StringComparison.OrdinalIgnoreCase) && inner.Contains("Elite Archer"))
                            {
                                name = "Archer";
                                upTo = "Elite Archer";
                            }
                            else if (basePart.Equals("Oceanus", StringComparison.OrdinalIgnoreCase) && inner.Contains("Aqua Spirit"))
                            {
                                name = "Oceanus";
                                upFrom = "Aqua Spirit";
                            }
                            else
                            {
                                name = basePart;
                            }
                        }
                    }
                }

                // Canonical renames & aliases
                if (name.Equals("Dragon aspect", StringComparison.OrdinalIgnoreCase)) name = "Dragon Aspect";
                if (name.Equals("HedgeDog", StringComparison.OrdinalIgnoreCase)) name = "Hedgehog";
                if (name.Equals("NightMare", StringComparison.OrdinalIgnoreCase)) name = "Nightmare";
                if (name.Equals("GateGuard", StringComparison.OrdinalIgnoreCase)) name = "Gateguard";
                if (name.Equals("NeoTank", StringComparison.OrdinalIgnoreCase)) name = "Neotank";
                if (name.Equals("SteamRoller", StringComparison.OrdinalIgnoreCase)) name = "Steamroller";
                if (name.Equals("Carrion spitter", StringComparison.OrdinalIgnoreCase)) name = "Carrion Spitter";
                if (name.Equals("FrostWolf", StringComparison.OrdinalIgnoreCase)) name = "Frost Wolf";

                var unit = GetUnit(name) ?? GetUnit(cleanRaw) ?? new HellhaltUnitStats
                {
                    Name = name,
                    Id = Regex.Replace(name.ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-')
                };

                // Column 1: Unup / Up
                string stage = row.Count > 1 ? row[1].Trim() : "";
                if (stage.Equals("Unup", StringComparison.OrdinalIgnoreCase))
                {
                    unit.UpgradeStatus = "UNUPPED";
                    unit.IsUpgraded = false;
                }
                else if (stage.Equals("Up", StringComparison.OrdinalIgnoreCase))
                {
                    unit.UpgradeStatus = "UPGRADED";
                    unit.IsUpgraded = true;
                }
                else if (stage.Equals("Upup", StringComparison.OrdinalIgnoreCase))
                {
                    unit.UpgradeStatus = "MAX";
                    unit.IsUpgraded = true;
                }
                else if (upFrom != null)
                {
                    unit.UpgradeStatus = "UPGRADED";
                    unit.IsUpgraded = true;
                }
                else if (unit.UpgradeCost.HasValue && unit.UpgradeCost.Value > 0)
                {
                    unit.UpgradeStatus = "UNUPPED";
                    unit.IsUpgraded = false;
                }

                // Column 2: Gold
                if (row.Count > 2 && int.TryParse(row[2], out var gold) && gold > 0)
                {
                    unit.GoldCost = gold;
                }

                // Column 3: Upgrade
                if (row.Count > 3 && int.TryParse(row[3], out var upCost) && upCost > 0)
                {
                    unit.UpgradeCost = upCost;
                }

                // Column 4: Upgrade 2
                if (row.Count > 4 && !string.IsNullOrWhiteSpace(row[4]) && !row[4].StartsWith("#"))
                {
                    unit.Upgrade2Cost = row[4].Trim();
                }

                // Column 5: Total Gold Cost
                if (row.Count > 5 && int.TryParse(row[5], out var totCost) && totCost > 0)
                {
                    unit.TotalGoldCost = totCost;
                }

                // Column 6: Attack Type
                if (row.Count > 6 && !string.IsNullOrWhiteSpace(row[6]))
                {
                    string at = row[6].Trim();
                    if (at.Equals("Pierce", StringComparison.OrdinalIgnoreCase)) at = "Piercing";
                    unit.DamageType = at;
                }

                // Column 7: Armor Type
                if (row.Count > 7 && !string.IsNullOrWhiteSpace(row[7]))
                {
                    unit.ArmorType = row[7].Trim();
                }

                // Column 8: Dmg Value m
                if (row.Count > 8 && !string.IsNullOrWhiteSpace(row[8]) && !row[8].StartsWith("#"))
                {
                    var dmgMatch = Regex.Match(row[8], @"^(\d+)\s*-\s*(\d+)$");
                    if (dmgMatch.Success)
                    {
                        unit.DamageMin = int.Parse(dmgMatch.Groups[1].Value);
                        unit.DamageMax = int.Parse(dmgMatch.Groups[2].Value);
                    }
                    else if (int.TryParse(row[8].Trim(), out var singleDmg))
                    {
                        unit.DamageMin = singleDmg;
                        unit.DamageMax = singleDmg;
                    }
                }

                // Column 9: Attack Speed
                if (row.Count > 9 && double.TryParse(row[9], NumberStyles.Any, CultureInfo.InvariantCulture, out var speed) && speed > 0)
                {
                    unit.AttackCooldown = speed;
                }

                // Column 10: Range
                if (row.Count > 10 && !string.IsNullOrWhiteSpace(row[10]))
                {
                    var rangeMatch = Regex.Match(row[10], @"(\d+)");
                    if (rangeMatch.Success)
                    {
                        unit.Range = int.Parse(rangeMatch.Groups[1].Value);
                    }
                    if (unit.Range <= 180 || row[10].Contains("melee", StringComparison.OrdinalIgnoreCase))
                    {
                        unit.AttackClassification = "Melee";
                        unit.WeaponType = "normal";
                    }
                    else
                    {
                        unit.AttackClassification = "Ranged";
                        unit.WeaponType = "missile";
                    }
                }

                // Column 11: Armour Value
                if (row.Count > 11 && int.TryParse(row[11], out var armor))
                {
                    unit.Armor = armor;
                }

                // Column 12: Hp Value
                if (row.Count > 12 && int.TryParse(row[12], out var hp) && hp > 0)
                {
                    unit.HitPoints = hp;
                }

                // Column 13: Ability/Aura
                if (row.Count > 13 && !string.IsNullOrWhiteSpace(row[13]))
                {
                    string abStr = row[13].Trim();
                    if (!abStr.Equals("n/a", StringComparison.OrdinalIgnoreCase) && !abStr.Equals("none", StringComparison.OrdinalIgnoreCase))
                    {
                        unit.AbilityAura = abStr;
                        if (unit.Abilities.Count == 0)
                        {
                            var segments = abStr.Split(new[] { "\n\n", "\r\n\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                            foreach (var seg in segments)
                            {
                                var cleanSeg = seg.Trim();
                                if (string.IsNullOrWhiteSpace(cleanSeg)) continue;
                                var abMatch = Regex.Match(cleanSeg, @"^(.*?)\s*[-:]\s*(.*)$", RegexOptions.Singleline);
                                if (abMatch.Success)
                                {
                                    string abName = abMatch.Groups[1].Value.Trim();
                                    string abDesc = abMatch.Groups[2].Value.Trim();
                                    string abType = abName.Contains("Aura", StringComparison.OrdinalIgnoreCase) ? "Aura" : "Passive";
                                    unit.Abilities.Add(new UnitAbilityData { Name = abName, Description = abDesc, Type = abType });
                                }
                                else
                                {
                                    unit.Abilities.Add(new UnitAbilityData { Name = cleanSeg, Type = cleanSeg.Contains("Aura", StringComparison.OrdinalIgnoreCase) ? "Aura" : "Passive" });
                                }
                            }
                        }
                    }
                }

                // Column 14: DPS
                if (row.Count > 14 && !string.IsNullOrWhiteSpace(row[14]) && !row[14].StartsWith("#"))
                {
                    unit.DpsText = row[14].Trim();
                    if (unit.Dps == 0)
                    {
                        var dpsMatch = Regex.Match(row[14], @"^([\d\.]+)\s*-\s*([\d\.]+)$");
                        if (dpsMatch.Success &&
                            double.TryParse(dpsMatch.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var d1) &&
                            double.TryParse(dpsMatch.Groups[2].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var d2))
                        {
                            unit.Dps = Math.Round((d1 + d2) / 2.0, 1);
                        }
                        else if (double.TryParse(row[14], NumberStyles.Any, CultureInfo.InvariantCulture, out var singleDps))
                        {
                            unit.Dps = Math.Round(singleDps, 1);
                        }
                    }
                }

                // Column 15: DPS/Gold
                if (row.Count > 15 && !string.IsNullOrWhiteSpace(row[15]) && !row[15].StartsWith("#"))
                {
                    unit.DpsPerGold = row[15].Trim();
                }

                // Column 16: Can hold lvl 1?
                if (row.Count > 16 && !string.IsNullOrWhiteSpace(row[16]))
                {
                    unit.CanHoldLevel1 = row[16].Trim().ToLowerInvariant();
                }

                // Column 17: Dps for lvl 1
                if (row.Count > 17 && !string.IsNullOrWhiteSpace(row[17]) && !row[17].StartsWith("#"))
                {
                    unit.DpsForLevel1 = row[17].Trim();
                }

                // Column 18: Value 1
                if (row.Count > 18 && int.TryParse(row[18], out var val1) && val1 > 0)
                {
                    unit.ValueForLevel1 = val1;
                }

                // Column 19: Rank / Note
                if (row.Count > 19 && !string.IsNullOrWhiteSpace(row[19]))
                {
                    unit.StrategyNotes = row[19].Trim();
                }

                // Upgrades relationships
                if (!string.IsNullOrWhiteSpace(upTo))
                {
                    if (!unit.UpgradesTo.Any(u => u.Name.Equals(upTo, StringComparison.OrdinalIgnoreCase)))
                    {
                        unit.UpgradesTo.Add(new UnitUpgradeRef { Name = upTo });
                    }
                }
                if (!string.IsNullOrWhiteSpace(upFrom))
                {
                    if (!unit.UpgradesFrom.Any(u => u.Name.Equals(upFrom, StringComparison.OrdinalIgnoreCase)))
                    {
                        unit.UpgradesFrom.Add(new UnitUpgradeRef { Name = upFrom });
                    }
                }

                // Infer default icon if empty
                if (string.IsNullOrWhiteSpace(unit.Icon))
                {
                    var iconKey = HellhaltProphetUnitRecognizer.KnownIconUnitNames.FirstOrDefault(kv => kv.Value.Equals(unit.Name, StringComparison.OrdinalIgnoreCase)).Key;
                    if (!string.IsNullOrWhiteSpace(iconKey))
                    {
                        unit.Icon = iconKey.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? iconKey : (iconKey + ".png");
                    }
                    else
                    {
                        unit.Icon = $"{unit.Name}.png";
                    }
                }

                // Tier defaults if 0
                if (unit.Tier == 0)
                {
                    int cost = unit.GoldCost > 0 ? unit.GoldCost : (unit.TotalGoldCost ?? 50);
                    if (cost <= 25) unit.Tier = 1;
                    else if (cost <= 60) unit.Tier = 2;
                    else if (cost <= 120) unit.Tier = 3;
                    else if (cost <= 180) unit.Tier = 4;
                    else if (cost <= 260) unit.Tier = 5;
                    else unit.Tier = 6;
                }

                // Race defaults
                if (string.IsNullOrWhiteSpace(unit.Race))
                {
                    string n = unit.Name;
                    if (n.Contains("Orc") || n.Contains("Troll") || n.Contains("Tauren") || n.Contains("Ogre") || n.Contains("Gnoll"))
                        unit.Race = "Orc";
                    else if (n.Contains("Elf") || n.Contains("Priestess") || n.Contains("Moon"))
                        unit.Race = "Night Elf";
                    else if (n.Contains("Gravekeeper") || n.Contains("Necromancer") || n.Contains("Ghoul") || n.Contains("Skeleton") || n.Contains("Death"))
                        unit.Race = "Undead";
                    else
                        unit.Race = "Human";
                }

                AddOrUpdateUnit(unit, autoSave: false);
                imported++;
            }

            if (autoSave && !string.IsNullOrWhiteSpace(_activeFilePath))
            {
                Save(_activeFilePath);
            }

            return imported;
        }

        public int ImportFromTsvFile(string filePath, bool autoSave = true)
        {
            if (!File.Exists(filePath)) return 0;
            var text = File.ReadAllText(filePath);
            return ImportFromTsv(text, autoSave);
        }
    }
}
