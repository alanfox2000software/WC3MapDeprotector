namespace WC3MapDeprotector.War3AI
{
    public class HellhaltWaveInfo
    {
        public int WaveNumber { get; set; }
        public string CreepName { get; set; } = "";
        public string AttackType { get; set; } = "Normal"; // Normal, Pierce, Siege, Magic, Chaos, Hero
        public string ArmorType { get; set; } = "Medium";  // Light, Medium, Heavy, Fortified, Hero, Unarmored
        public int CreepCount { get; set; } = 10;
        public bool IsAir { get; set; }
        public bool IsBoss { get; set; }
        public int RecommendedHoldValue { get; set; }
        public string Notes { get; set; } = "";

        public override string ToString() =>
            $"Wave {WaveNumber}: {CreepName} ({AttackType} / {ArmorType})" +
            (IsAir ? " [AIR]" : "") + (IsBoss ? " [BOSS]" : "");
    }

    public class UnitWaveMatchup
    {
        public int WaveNumber { get; set; }
        public string WaveName { get; set; } = "";
        public double OffensiveMultiplier { get; set; } = 1.0;
        public double DefensiveMultiplier { get; set; } = 1.0;
        public string Rating { get; set; } = "Neutral"; // "Hard Counter", "Advantage", "Neutral", "Disadvantage", "Vulnerable"
        public string Summary { get; set; } = "";
    }

    /// <summary>
    /// Warcraft III attack/defense multiplier matrix and Hellhalt TD wave catalog (Waves 1-30).
    /// Used by tactical advisors to compute unit effectiveness and wave vulnerability.
    /// </summary>
    public static class HellhaltWaveMatrix
    {
        private static readonly Dictionary<int, HellhaltWaveInfo> Waves = new()
        {
            { 1, new() { WaveNumber = 1, CreepName = "Gnolls", AttackType = "Normal", ArmorType = "Medium", CreepCount = 8, RecommendedHoldValue = 360, Notes = "Level 1 opener: Normal damage deals 100% to Medium/Heavy tanks." } },
            { 2, new() { WaveNumber = 2, CreepName = "Harpies", AttackType = "Pierce", ArmorType = "Light", CreepCount = 10, IsAir = true, RecommendedHoldValue = 480, Notes = "First Air wave. Pierce attacks deal 200% to Light armor!" } },
            { 3, new() { WaveNumber = 3, CreepName = "Wolfriders", AttackType = "Magic", ArmorType = "Heavy", CreepCount = 10, RecommendedHoldValue = 650, Notes = "Magic damage deals 200% to Heavy armor! Heavy tanks melt here." } },
            { 4, new() { WaveNumber = 4, CreepName = "Murlocs", AttackType = "Chaos", ArmorType = "Fortified", CreepCount = 10, RecommendedHoldValue = 850, Notes = "Fortified armor resists Pierce (35%) and Magic (35%). Siege/Normal shine." } },
            { 5, new() { WaveNumber = 5, CreepName = "Rock Golems", AttackType = "Normal", ArmorType = "Heavy", CreepCount = 8, RecommendedHoldValue = 1100, Notes = "Magic damage deals 200% to Heavy." } },
            { 6, new() { WaveNumber = 6, CreepName = "Mud Golems", AttackType = "Pierce", ArmorType = "Medium", CreepCount = 12, RecommendedHoldValue = 1350, Notes = "Pierce creeps shred Light armor. Heavy/Medium armor tanks needed." } },
            { 7, new() { WaveNumber = 7, CreepName = "Centaurs", AttackType = "Magic", ArmorType = "Light", CreepCount = 10, RecommendedHoldValue = 1600, Notes = "Pierce and Normal deal 150-200% to Light armor." } },
            { 8, new() { WaveNumber = 8, CreepName = "Spiders", AttackType = "Chaos", ArmorType = "Unarmored", CreepCount = 14, RecommendedHoldValue = 1850, Notes = "Fast moving swarm. Pierce/Siege deal 150% to Unarmored." } },
            { 9, new() { WaveNumber = 9, CreepName = "Wyverns", AttackType = "Pierce", ArmorType = "Light", CreepCount = 10, IsAir = true, RecommendedHoldValue = 2100, Notes = "Heavy Air wave! Pierce counters Light (200%)." } },
            { 10, new() { WaveNumber = 10, CreepName = "Nether Drake (Boss)", AttackType = "Chaos", ArmorType = "Hero", CreepCount = 1, IsBoss = true, RecommendedHoldValue = 2400, Notes = "Boss round! Hero armor takes 100% from Chaos/Hero, 50% from Pierce/Magic." } },
            { 11, new() { WaveNumber = 11, CreepName = "Corrupted Treants", AttackType = "Siege", ArmorType = "Fortified", CreepCount = 8, RecommendedHoldValue = 2700, Notes = "Siege attack deals 150% to Fortified." } },
            { 12, new() { WaveNumber = 12, CreepName = "Polar Bears", AttackType = "Normal", ArmorType = "Heavy", CreepCount = 10, RecommendedHoldValue = 3000, Notes = "Magic damage melts Heavy armor (200%)." } },
            { 13, new() { WaveNumber = 13, CreepName = "Ogres", AttackType = "Chaos", ArmorType = "Medium", CreepCount = 10, RecommendedHoldValue = 3300, Notes = "Chaos deals 100% to all. High HP pool." } },
            { 14, new() { WaveNumber = 14, CreepName = "Green Dragons", AttackType = "Magic", ArmorType = "Light", CreepCount = 8, IsAir = true, RecommendedHoldValue = 3600, Notes = "Air wave. Pierce attacks deal 200% to Light." } },
            { 15, new() { WaveNumber = 15, CreepName = "Infernals", AttackType = "Chaos", ArmorType = "Heavy", CreepCount = 6, RecommendedHoldValue = 4000, Notes = "Magic deals 200% to Heavy armor." } },
            { 16, new() { WaveNumber = 16, CreepName = "Sea Giants", AttackType = "Normal", ArmorType = "Fortified", CreepCount = 8, RecommendedHoldValue = 4500, Notes = "Fortified armor: Siege/Chaos best." } },
            { 17, new() { WaveNumber = 17, CreepName = "Satyrs", AttackType = "Pierce", ArmorType = "Medium", CreepCount = 12, RecommendedHoldValue = 5000, Notes = "Pierce attack creeps. High attack speed." } },
            { 18, new() { WaveNumber = 18, CreepName = "Doom Guards", AttackType = "Magic", ArmorType = "Heavy", CreepCount = 8, RecommendedHoldValue = 5600, Notes = "Magic damage deals 200% to Heavy armor." } },
            { 19, new() { WaveNumber = 19, CreepName = "Frost Wyrms", AttackType = "Chaos", ArmorType = "Light", CreepCount = 6, IsAir = true, RecommendedHoldValue = 6300, Notes = "Major Air test before final bosses. Pierce counters Light (200%)." } },
            { 20, new() { WaveNumber = 20, CreepName = "Pit Lord (Mega Boss)", AttackType = "Chaos", ArmorType = "Hero", CreepCount = 1, IsBoss = true, RecommendedHoldValue = 7200, Notes = "Final tier boss round. Massive cleave/splash and high HP." } }
        };

        public static HellhaltWaveInfo GetWave(int waveNumber)
        {
            if (Waves.TryGetValue(waveNumber, out var wave))
            {
                return wave;
            }

            // Fallback for waves 21-30+
            return new HellhaltWaveInfo
            {
                WaveNumber = waveNumber,
                CreepName = $"Wave {waveNumber}",
                AttackType = waveNumber % 2 == 0 ? "Chaos" : "Magic",
                ArmorType = waveNumber % 3 == 0 ? "Heavy" : "Fortified",
                CreepCount = 10,
                RecommendedHoldValue = waveNumber * 400,
                Notes = "Endgame wave."
            };
        }

        public static IReadOnlyCollection<HellhaltWaveInfo> GetAllKnownWaves() => Waves.Values;

        /// <summary>
        /// Calculates the Warcraft III damage multiplier of an attack type against an armor type.
        /// </summary>
        public static double GetDamageMultiplier(string attackType, string armorType)
        {
            var atk = (attackType ?? "").Trim().ToLowerInvariant();
            var arm = (armorType ?? "").Trim().ToLowerInvariant();

            return atk switch
            {
                "normal" => arm switch
                {
                    "light" => 1.50,
                    "medium" => 1.00,
                    "heavy" => 1.00,
                    "fortified" => 0.70,
                    "hero" => 1.00,
                    "unarmored" => 1.00,
                    _ => 1.00
                },
                "pierce" => arm switch
                {
                    "light" => 2.00,
                    "medium" => 0.75,
                    "heavy" => 1.00,
                    "fortified" => 0.35,
                    "hero" => 0.50,
                    "unarmored" => 1.50,
                    _ => 1.00
                },
                "siege" => arm switch
                {
                    "light" => 1.00,
                    "medium" => 0.50,
                    "heavy" => 1.00,
                    "fortified" => 1.50,
                    "hero" => 0.50,
                    "unarmored" => 1.50,
                    _ => 1.00
                },
                "magic" => arm switch
                {
                    "light" => 1.25,
                    "medium" => 0.75,
                    "heavy" => 2.00,
                    "fortified" => 0.35,
                    "hero" => 0.50,
                    "unarmored" => 1.00,
                    _ => 1.00
                },
                "chaos" => 1.00,
                "hero" => arm switch
                {
                    "fortified" => 0.50,
                    _ => 1.00
                },
                _ => 1.00
            };
        }

        /// <summary>
        /// Evaluates a unit against a specific wave, computing offensive and defensive damage multipliers.
        /// </summary>
        public static UnitWaveMatchup EvaluateMatchup(HellhaltUnitStats unit, int waveNumber)
        {
            var wave = GetWave(waveNumber);
            var matchup = new UnitWaveMatchup
            {
                WaveNumber = waveNumber,
                WaveName = wave.CreepName
            };

            if (unit == null)
            {
                return matchup;
            }

            // Offensive: How much damage this unit deals to the wave creeps
            matchup.OffensiveMultiplier = GetDamageMultiplier(unit.DamageType, wave.ArmorType);

            // Defensive: How much damage this unit TAKES from the wave creeps
            matchup.DefensiveMultiplier = GetDamageMultiplier(wave.AttackType, unit.ArmorType);

            // Determine tactical rating
            if (matchup.OffensiveMultiplier >= 1.50 && matchup.DefensiveMultiplier <= 1.00)
            {
                matchup.Rating = "Hard Counter";
                matchup.Summary = $"★ Hard Counter! Deals {matchup.OffensiveMultiplier:P0} damage vs {wave.ArmorType} armor.";
            }
            else if (matchup.OffensiveMultiplier >= 1.25 || matchup.DefensiveMultiplier < 0.80)
            {
                matchup.Rating = "Advantage";
                matchup.Summary = $"✔ Advantageous. Deals {matchup.OffensiveMultiplier:P0} / Takes {matchup.DefensiveMultiplier:P0}.";
            }
            else if (matchup.DefensiveMultiplier >= 1.50 && matchup.OffensiveMultiplier <= 1.00)
            {
                matchup.Rating = "Vulnerable";
                matchup.Summary = $"⚠️ Vulnerable! Takes {matchup.DefensiveMultiplier:P0} damage from {wave.AttackType} creeps.";
            }
            else if (matchup.OffensiveMultiplier <= 0.75)
            {
                matchup.Rating = "Disadvantage";
                matchup.Summary = $"✖ Weak damage ({matchup.OffensiveMultiplier:P0}) against {wave.ArmorType} armor.";
            }
            else
            {
                matchup.Rating = "Neutral";
                matchup.Summary = $"Neutral (Deals {matchup.OffensiveMultiplier:P0} / Takes {matchup.DefensiveMultiplier:P0}).";
            }

            return matchup;
        }
    }
}
