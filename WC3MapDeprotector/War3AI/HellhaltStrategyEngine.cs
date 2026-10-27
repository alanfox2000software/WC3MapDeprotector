using System.Text;

namespace WC3MapDeprotector.War3AI
{
    /// <summary>
    /// Advice and stats for a single unit in a Prophet roll slot (Q, W, E, R, A, S).
    /// </summary>
    public class ProphetSlotAdvice
    {
        public string Slot { get; set; } = "";
        public string UnitName { get; set; } = "";
        public double Confidence { get; set; }
        public HellhaltUnitStats Stats { get; set; }
        public bool CanHoldLevel1 { get; set; }
        public string HoldLevel1Status { get; set; } = "no"; // "yes", "maybe", "no"
        public string BuildNotes { get; set; } = "";
        public UnitWaveMatchup Wave1Matchup { get; set; }
        public List<int> HardCounterWaves { get; set; } = new();
        public List<int> VulnerableWaves { get; set; } = new();

        public string AttackAndArmorSummary => Stats != null
            ? $"{Stats.DamageType} Dmg / {Stats.ArmorType} Armor"
            : "";
        public string CostSummary => Stats != null
            ? $"{Stats.GoldCost}g" + (Stats.UpgradeCost.HasValue ? $" (+{Stats.UpgradeCost}g up)" : "")
            : "";
        public bool IsRecommendedOpener { get; set; }
        public string OpenerRole => IsRecommendedOpener ? "★ BEST OPENER" : (CanHoldLevel1 ? "✔ Holds L1" : "Late Game");
    }

    /// <summary>
    /// Comprehensive tactical evaluation of a Prophet builder roll in Hellhalt TD.
    /// Analyzes the 6 rolled units, ranks potential Level 1 openers, and provides
    /// an automated "-reroll" recommendation if the roll lacks early hold capacity.
    /// </summary>
    public class ProphetRollRecommendation
    {
        public List<ProphetSlotAdvice> Slots { get; set; } = new();
        public bool RecommendReroll { get; set; }
        public string RerollVerdict { get; set; } = "";
        public ProphetSlotAdvice BestOpener { get; set; }
        public List<ProphetSlotAdvice> ViableOpeners { get; set; } = new();
        public string WaveCountersSummary { get; set; } = "";
        public string SummaryText { get; set; } = "";
    }

    /// <summary>
    /// Strategy engine that computes Prophet build advice, opener rankings,
    /// and wave counter guidance using the Hellhalt TD unit database and wave matrix.
    /// </summary>
    public static class HellhaltStrategyEngine
    {
        public const int MaxStartingGold = 500; // Standard Hellhalt starting gold is 465-500

        /// <summary>
        /// Evaluates a collection of detected buildable units and computes strategic advice.
        /// </summary>
        public static ProphetRollRecommendation EvaluateRoll(IEnumerable<ProphetBuildableUnit> buildableUnits, HellhaltUnitDatabase db = null)
        {
            var database = db ?? HellhaltUnitDatabase.Instance;
            var recommendation = new ProphetRollRecommendation();

            if (buildableUnits == null)
            {
                recommendation.RecommendReroll = false;
                recommendation.SummaryText = "No units provided for evaluation.";
                return recommendation;
            }

            var slotList = new List<ProphetSlotAdvice>();

            foreach (var bUnit in buildableUnits)
            {
                var stats = database.GetUnit(bUnit.UnitName);
                var holdStatus = (stats?.CanHoldLevel1 ?? "no").Trim().ToLowerInvariant();
                var canHold = holdStatus is "yes" or "maybe";

                var advice = new ProphetSlotAdvice
                {
                    Slot = bUnit.Slot,
                    UnitName = bUnit.UnitName,
                    Confidence = bUnit.Confidence,
                    Stats = stats,
                    CanHoldLevel1 = canHold,
                    HoldLevel1Status = holdStatus,
                    BuildNotes = stats?.StrategyNotes ?? "",
                    Wave1Matchup = HellhaltWaveMatrix.EvaluateMatchup(stats, 1)
                };

                if (stats != null)
                {
                    for (var w = 1; w <= 20; w++)
                    {
                        var m = HellhaltWaveMatrix.EvaluateMatchup(stats, w);
                        if (m.Rating == "Hard Counter")
                        {
                            advice.HardCounterWaves.Add(w);
                        }
                        else if (m.Rating == "Vulnerable")
                        {
                            advice.VulnerableWaves.Add(w);
                        }
                    }
                }

                slotList.Add(advice);
            }

            recommendation.Slots = slotList;

            // Filter units that can serve as viable starters: cost within starting gold and can hold
            var viableStarters = slotList
                .Where(s => s.Stats != null && s.Stats.GoldCost <= MaxStartingGold && s.CanHoldLevel1)
                .OrderByDescending(s => s.HoldLevel1Status == "yes")
                .ThenBy(s => s.Stats.GoldCost)
                .ToList();

            recommendation.ViableOpeners = viableStarters;

            if (viableStarters.Count > 0)
            {
                recommendation.BestOpener = viableStarters[0];
                recommendation.BestOpener.IsRecommendedOpener = true;
                recommendation.RecommendReroll = false;
                recommendation.RerollVerdict = $"★ KEEP ROLL: Recommended Level 1 opener is [{recommendation.BestOpener.Slot}] {recommendation.BestOpener.UnitName}.";
            }
            else
            {
                var cheapUnits = slotList.Where(s => s.Stats != null && s.Stats.GoldCost <= MaxStartingGold).ToList();
                if (cheapUnits.Count == 0)
                {
                    recommendation.RecommendReroll = true;
                    recommendation.RerollVerdict = "⚠️ CRITICAL: All rolled units exceed starting gold! Type -reroll immediately!";
                }
                else
                {
                    recommendation.RecommendReroll = true;
                    recommendation.RerollVerdict = "⚠️ REROLL RECOMMENDED: No reliable Level 1 hold detected in this roll. Type -reroll!";
                }
            }

            recommendation.WaveCountersSummary = ComputeKeyWaveCounters(slotList);
            recommendation.SummaryText = FormatSummary(recommendation);
            return recommendation;
        }

        private static string ComputeKeyWaveCounters(List<ProphetSlotAdvice> slots)
        {
            var sb = new StringBuilder();
            var keyWaves = new[] { 2, 3, 4, 7, 9, 10, 14, 19, 20 };

            foreach (var waveNum in keyWaves)
            {
                var wave = HellhaltWaveMatrix.GetWave(waveNum);
                var counters = slots
                    .Where(s => s.Stats != null && HellhaltWaveMatrix.GetDamageMultiplier(s.Stats.DamageType, wave.ArmorType) >= 1.25)
                    .Select(s => $"[{s.Slot}] {s.UnitName} ({HellhaltWaveMatrix.GetDamageMultiplier(s.Stats.DamageType, wave.ArmorType):P0})")
                    .ToList();

                if (counters.Count > 0)
                {
                    sb.AppendLine($"  • Wave {waveNum} ({wave.CreepName} - {wave.ArmorType}): {string.Join(", ", counters)}");
                }
            }

            return sb.ToString().TrimEnd();
        }

        private static string FormatSummary(ProphetRollRecommendation rec)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== Prophet Tactical Evaluation ===");
            sb.AppendLine(rec.RerollVerdict);
            sb.AppendLine();

            sb.AppendLine("Rolled Units Breakdown:");
            foreach (var slot in rec.Slots)
            {
                var marker = slot.IsRecommendedOpener ? "★ [BEST OPENER] " : (slot.CanHoldLevel1 ? "✔ [HOLDS L1]   " : "✖             ");
                var cost = slot.Stats != null ? $"{slot.Stats.GoldCost}g" : "??g";
                var dmgArmor = slot.Stats != null ? $"({slot.Stats.DamageType}/{slot.Stats.ArmorType})" : "";
                var dpsGold = !string.IsNullOrWhiteSpace(slot.Stats?.DpsPerGold) ? $" | DPS/g: {slot.Stats.DpsPerGold}" : "";
                var notes = !string.IsNullOrWhiteSpace(slot.BuildNotes) ? $" — Tip: {slot.BuildNotes}" : "";

                sb.AppendLine($"  {marker}[{slot.Slot}] {slot.UnitName,-18} {cost,4} {dmgArmor,-18}{dpsGold}{notes}");
            }

            if (rec.ViableOpeners.Count > 1)
            {
                sb.AppendLine();
                sb.AppendLine($"Alternative Starters: {string.Join(", ", rec.ViableOpeners.Skip(1).Select(v => $"[{v.Slot}] {v.UnitName} ({v.CostSummary})"))}");
            }

            if (!string.IsNullOrWhiteSpace(rec.WaveCountersSummary))
            {
                sb.AppendLine();
                sb.AppendLine("Key Wave Counter Defenses:");
                sb.AppendLine(rec.WaveCountersSummary);
            }

            return sb.ToString().TrimEnd();
        }
    }
}
