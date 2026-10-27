using System.Drawing;
using OpenCvSharp;
using OpenCvSharp.Extensions;

namespace WC3MapDeprotector.War3AI
{
    public class ProphetBuildableUnit
    {
        public string Slot { get; set; } = "";
        public int Row { get; set; }
        public int Column { get; set; }
        public string UnitName { get; set; } = "";
        public double Confidence { get; set; }

        public override string ToString() => $"[{Slot}] {UnitName} ({Confidence:P0})";
    }

    /// <summary>
    /// Recognizes Hellhalt TD buildable unit icons on the Prophet builder's 3x4 command card grid.
    /// Prophet randomly rolls 6 buildable units placed at hotkeys Q, W, E, R, A, S:
    ///   Row 0: Q (col 0), W (col 1), E (col 2), R (col 3)
    ///   Row 1: A (col 0), S (col 1)
    /// </summary>
    public class HellhaltProphetUnitRecognizer : IDisposable
    {
        public static readonly Dictionary<(int Row, int Col), string> BuildableSlots = new()
        {
            { (0, 0), "Q" },
            { (0, 1), "W" },
            { (0, 2), "E" },
            { (0, 3), "R" },
            { (1, 0), "A" },
            { (1, 1), "S" }
        };

        public static readonly Dictionary<string, string> KnownIconUnitNames = new(StringComparer.OrdinalIgnoreCase)
        {
            { "aqua_spirit", "Aqua Spirit" },
            { "BTNAcolyte", "Acolyte" },
            { "BTNArcher", "Ranger" },
            { "BTNArmorGolem", "Cyborg" },
            { "BTNAssassin", "Moon Guard" },
            { "BTNBanditMage", "Disciple" },
            { "BTNBanshee", "Specter" },
            { "BTNBloodElfPeasant", "Novice" },
            { "BTNBlueDragonSpawn", "Spawn of Dragon" },
            { "BTNCentaur", "Centaur" },
            { "BTNChaosWarlockGreen", "Orc Warlock" },
            { "BTNChaosWarlord", "Orc Warchief" },
            { "BTNCryptFiend", "Carrion Spitter" },
            { "BTNDeepLordRevenant", "Outcast" },
            { "BTNDemoness", "Harlot" },
            { "BTNDragonHawk", "Dragon Hawk" },
            { "BTNGryphonAviary", "Dragon Hawk" },
            { "BTNGryphonAviary-Reforged", "Dragon Hawk" },
            { "BTNDruidOfTheClaw", "Halfbreed" },
            { "BTNDruidOfTheTalon", "Druid" },
            { "BTNEnt", "Ent" },
            { "BTNEredarWarlockPurple", "Lord of Death" },
            { "BTNFacelessOne", "Nightmare" },
            { "BTNFaerieDragon", "Sprite" },
            { "BTNFelGuard", "Gateguard" },
            { "BTNFlyingMachine", "Flying Machine" },
            { "BTNFootman", "Footman" },
            { "BTNForestTroll", "Tribesman" },
            { "BTNFrostBear", "Polar Bear" },
            { "BTNFurbolg", "Furbolg" },
            { "BTNGhoul", "Ghoul" },
            { "BTNGnoll", "Gnoll Warrior" },
            { "BTNGoblinBruiser", "Goblin Mechanic" },
            { "BTNGoblinSapper", "Goblin Scientist" },
            { "BTNGoblinSteamroller", "Steamroller" },
            { "BTNGoblinZeppelin", "Tempest" },
            { "BTNGreedisGood2", "Goblin Brawler" },
            { "BTNGrizzlyBear", "Grizzly" },
            { "BTNGrunt", "Blood Orc" },
            { "BTNHarpy", "Harpy" },
            { "BTNHighElvenArcher", "Archer" },
            { "BTNHippogriff", "Colt" },
            { "BTNHuntress", "Sentry" },
            { "BTNIceTrollShadowPriest", "Ice Troll" },
            { "BTNKnight", "Knight" },
            { "BTNLobstrokkRed", "Bottom Feeder" },
            { "BTNMeatWagon", "Meat Wagon" },
            { "BTNNecromancer", "Necromancer" },
            { "BTNNetherDragon", "Seer of Darkness" },
            { "BTNObsidianStatue", "Overseer" },
            { "BTNOgre", "Ogre Basher" },
            { "BTNOrcWarlockRed", "Young Witch Doctor" },
            { "BTNPeasant", "Peasant" },
            { "BTNPeon", "Servant" },
            { "BTNPig", "Boar" },
            { "BTNPriest", "Dark Priest" },
            { "BTNRaider", "Raider" },
            { "BTNRazorback", "Hedgehog" },
            { "BTNRifleman", "Infantry" },
            { "BTNRockGolem", "Mudman" },
            { "BTNScout", "Watcher" },
            { "BTNSeaGiantGreen", "Sea Giant" },
            { "BTNSeaWitch", "Mermaid" },
            { "BTNShade", "Wanderer" },
            { "BTNSkeletonWarrior", "Bone Warrior" },
            { "BTNSnapDragon", "Komodo" },
            { "BTNSpellBreaker", "Captain" },
            { "BTNSpiderBlack", "Giant Spider" },
            { "BTNSpiritWyvern", "Apparition" },
            { "BTNSteamTank", "Neotank" },
            { "BTNTauren", "Minotaur" },
            { "BTNTimberWolf", "Frost Wolf" },
            { "BTNTrollworker", "Troll Fighter" },
            { "BTNTurret", "Machine Turret" },
            { "BTNTuskaarBrown", "Tuskarr" },
            { "BTNVoidWalker", "Phantom" },
            { "BTNWarEagle", "Hawk" },
            { "BTNWendigo", "Wandigoo" },
            { "BTNWitchDoctor", "Medicine Man" },
            { "BTNWyvern", "Wyvern" },
            { "BTNZombie", "Zombie" },
            { "constrained_spirit", "Constrained Spirit" },
            { "egg_sack", "Egg Sack" },
            { "guardian_of_death", "Guardian of Death" },
            { "hatchling", "Hatchling" },
            { "proton", "Proton" },
            { "small_land_mine", "Small Land Mine" },
            { "tree_of_travel", "Tree of Travel" },
            { "yggdrasil", "Yggdrasil" },
            { "young_frost_dragon", "Young Frost Dragon" }
        };

        public static string ResolveUnitName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return "";
            if (KnownIconUnitNames.TryGetValue(rawName, out var mapped))
            {
                return mapped;
            }
            return rawName;
        }

        private readonly Dictionary<string, Mat> _templates = new(StringComparer.OrdinalIgnoreCase);
        private KeyValuePair<string, Mat>[] _templateArray = Array.Empty<KeyValuePair<string, Mat>>();
        private readonly Mat _hotkeyCornerMask = CreateHotkeyCornerMask();
        private readonly object _lock = new();
        private bool _disposed;

        private static Mat CreateHotkeyCornerMask()
        {
            var mask = new Mat(new OpenCvSharp.Size(48, 48), MatType.CV_8UC1, Scalar.All(255));
            mask.SubMat(new OpenCvSharp.Rect(0, 0, 16, 16)).SetTo(Scalar.All(0));
            return mask;
        }

        public int TemplateCount
        {
            get
            {
                lock (_lock)
                {
                    return _templates.Count;
                }
            }
        }

        public HellhaltProphetUnitRecognizer(string iconsDirectory = null)
        {
            LoadTemplates(iconsDirectory);
        }

        private void LoadTemplates(string customDir)
        {
            var candidateDirs = new List<string>();
            if (!string.IsNullOrWhiteSpace(customDir) && Directory.Exists(customDir))
            {
                candidateDirs.Add(customDir);
            }

            candidateDirs.Add(Path.Combine(AppContext.BaseDirectory, "War3AI", "Icons", "Hellhalt"));
            candidateDirs.Add(Path.Combine(AppContext.BaseDirectory, "Icons", "Hellhalt"));
            candidateDirs.Add(Path.Combine(AppContext.BaseDirectory, "hh_unit_icons"));
            candidateDirs.Add(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "hh_unit_icons"));
            candidateDirs.Add(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "WC3MapDeprotector", "hh_unit_icons"));
            candidateDirs.Add(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "WC3MapDeprotector", "War3AI", "Icons", "Hellhalt"));

            var processedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var dir in candidateDirs)
            {
                if (!Directory.Exists(dir)) continue;

                foreach (var file in Directory.GetFiles(dir, "*.png"))
                {
                    var unitName = Path.GetFileNameWithoutExtension(file);
                    var fullPath = Path.GetFullPath(file);
                    if (!processedFiles.Add(fullPath)) continue;
                    if (_templates.ContainsKey(unitName)) continue;

                    try
                    {
                        using var bmp = new Bitmap(file);
                        using var mat = BitmapConverter.ToMat(bmp);
                        using var bgr = new Mat();
                        if (mat.Channels() == 4)
                        {
                            Cv2.CvtColor(mat, bgr, ColorConversionCodes.BGRA2BGR);
                        }
                        else if (mat.Channels() == 1)
                        {
                            Cv2.CvtColor(mat, bgr, ColorConversionCodes.GRAY2BGR);
                        }
                        else
                        {
                            mat.CopyTo(bgr);
                        }

                        var resized = new Mat();
                        Cv2.Resize(bgr, resized, new OpenCvSharp.Size(64, 64), interpolation: InterpolationFlags.Area);
                        var subMat = new Mat(resized, new OpenCvSharp.Rect(8, 8, 48, 48)).Clone();
                        resized.Dispose();
                        _templates[unitName] = subMat;
                    }
                    catch
                    {
                        // Ignore unreadable icon file
                    }
                }
            }
            lock (_lock)
            {
                _templateArray = _templates.ToArray();
            }
        }

        /// <summary>
        /// Registers or overrides an in-memory template for a unit icon.
        /// </summary>
        public void RegisterTemplate(string unitName, Bitmap templateBitmap)
        {
            lock (_lock)
            {
                if (_templates.TryGetValue(unitName, out var oldMat))
                {
                    oldMat.Dispose();
                }

                using var mat = BitmapConverter.ToMat(templateBitmap);
                using var bgr = new Mat();
                if (mat.Channels() == 4)
                {
                    Cv2.CvtColor(mat, bgr, ColorConversionCodes.BGRA2BGR);
                }
                else if (mat.Channels() == 1)
                {
                    Cv2.CvtColor(mat, bgr, ColorConversionCodes.GRAY2BGR);
                }
                else
                {
                    mat.CopyTo(bgr);
                }

                var resized = new Mat();
                Cv2.Resize(bgr, resized, new OpenCvSharp.Size(64, 64), interpolation: InterpolationFlags.Area);
                var subMat = new Mat(resized, new OpenCvSharp.Rect(8, 8, 48, 48)).Clone();
                resized.Dispose();
                _templates[unitName] = subMat;
                _templateArray = _templates.ToArray();
            }
        }

        /// <summary>
        /// Recognizes a single cell from the 3x4 command card. Returns null if the slot is not a
        /// build slot, is empty/black, or cannot be matched with confidence >= minConfidence.
        /// </summary>
        public ProphetBuildableUnit RecognizeCell(Bitmap cellBitmap, int row, int col, double minConfidence = 0.50)
        {
            if (!BuildableSlots.TryGetValue((row, col), out var slot))
            {
                return null;
            }

            if (cellBitmap == null || cellBitmap.Width < 8 || cellBitmap.Height < 8)
            {
                return null;
            }

            using var cellMat = BitmapConverter.ToMat(cellBitmap);
            using var gray = new Mat();
            Cv2.CvtColor(cellMat, gray, ColorConversionCodes.BGRA2GRAY);

            // Check if slot is empty (near black / unpopulated stone background)
            Cv2.MeanStdDev(gray, out Scalar mean, out Scalar stddev);
            if (mean.Val0 < 8.0 || stddev.Val0 < 10.0)
            {
                return null;
            }

            using var bgr = new Mat();
            if (cellMat.Channels() == 4)
            {
                Cv2.CvtColor(cellMat, bgr, ColorConversionCodes.BGRA2BGR);
            }
            else if (cellMat.Channels() == 1)
            {
                Cv2.CvtColor(cellMat, bgr, ColorConversionCodes.GRAY2BGR);
            }
            else
            {
                cellMat.CopyTo(bgr);
            }

            using var candidate = new Mat();
            Cv2.Resize(bgr, candidate, new OpenCvSharp.Size(64, 64), interpolation: InterpolationFlags.Area);

            string bestMatch = null;
            double bestConfidence = -1.0;

            var templates = _templateArray;
            using var matchResult = new Mat();

            foreach (var kvp in templates)
            {
                Cv2.MatchTemplate(candidate, kvp.Value, matchResult, TemplateMatchModes.CCoeffNormed, _hotkeyCornerMask);
                Cv2.MinMaxLoc(matchResult, out _, out double maxVal, out _, out _);

                if (maxVal > bestConfidence)
                {
                    bestConfidence = maxVal;
                    bestMatch = kvp.Key;
                }
            }

            if (bestMatch != null && bestConfidence >= minConfidence)
            {
                return new ProphetBuildableUnit
                {
                    Slot = slot,
                    Row = row,
                    Column = col,
                    UnitName = ResolveUnitName(bestMatch),
                    Confidence = bestConfidence
                };
            }

            return null;
        }

        public List<ProphetBuildableUnit> RecognizeCommandCardGrid(List<(int Row, int Col, Bitmap Bitmap)> cells, double minConfidence = 0.50)
        {
            var results = new System.Collections.Concurrent.ConcurrentBag<ProphetBuildableUnit>();
            Parallel.ForEach(cells, item =>
            {
                var recognized = RecognizeCell(item.Bitmap, item.Row, item.Col, minConfidence);
                if (recognized != null)
                {
                    results.Add(recognized);
                }
            });
            return results.OrderBy(u => u.Row).ThenBy(u => u.Column).ToList();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _hotkeyCornerMask?.Dispose();
            lock (_lock)
            {
                foreach (var mat in _templates.Values)
                {
                    mat.Dispose();
                }
                _templates.Clear();
                _templateArray = Array.Empty<KeyValuePair<string, Mat>>();
            }
        }
    }
}
