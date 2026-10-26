using System.Text.Json;
using System.Text.Json.Serialization;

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
                        if (!string.IsNullOrWhiteSpace(u.Name)) _unitsByName[u.Name] = u;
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
                if (!string.IsNullOrWhiteSpace(unit.Name)) _unitsByName[unit.Name] = unit;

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
    }
}
