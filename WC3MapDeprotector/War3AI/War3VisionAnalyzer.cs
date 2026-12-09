using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Text.RegularExpressions;
using OpenCvSharp;
using OpenCvSharp.Extensions;

namespace WC3MapDeprotector.War3AI
{
    /// <summary>
    /// Computer vision analysis on captured screenshots. C# port of War3AI's vision_analyzer.py.
    /// OCR is performed by shelling out to an installed Tesseract-OCR executable (same approach as pytesseract).
    /// </summary>
    public class War3VisionAnalyzer : IDisposable
    {
        public bool TesseractFound { get; private set; }
        public string TesseractCmd { get; private set; }
        public string ShapesDir { get; }

        public War3VisionAnalyzer(string tesseractPath = null, string shapesDir = "shapes")
        {
            if (!string.IsNullOrEmpty(tesseractPath))
            {
                // an explicit path always wins - no fallback auto-detection when the caller specified one
                TesseractCmd = tesseractPath;
                TesseractFound = File.Exists(tesseractPath);
            }
            else
            {
                var envPath = Environment.GetEnvironmentVariable("TESSERACT_CMD");
                if (!string.IsNullOrEmpty(envPath) && File.Exists(envPath))
                {
                    TesseractCmd = envPath;
                    TesseractFound = true;
                }
                else
                {
                    var commonPaths = new[]
                    {
                        @"C:\Program Files\Tesseract-OCR\tesseract.exe",
                        @"C:\Program Files (x86)\Tesseract-OCR\tesseract.exe",
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tesseract-OCR", "tesseract.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Tesseract-OCR", "tesseract.exe"),
                    };

                    foreach (var path in commonPaths)
                    {
                        if (File.Exists(path))
                        {
                            TesseractCmd = path;
                            TesseractFound = true;
                            break;
                        }
                    }
                }
            }

            ShapesDir = shapesDir;
            Directory.CreateDirectory(ShapesDir);
        }

        // HUD regions below are tuned against 2560x1440 captures of the HELLHALT map and expressed
        // as fractions of the image size so they scale to other resolutions with the same aspect ratio.
        private static readonly (double X, double Y, double W, double H) ResourceBarRegion = (0.56640625, 0.0, 0.2734375, 0.03819444);
        private static readonly (double X, double Y, double W, double H) GoldRegion = (0.58448753, 0.00295858, 0.06094183, 0.02761341);
        private static readonly (double X, double Y, double W, double H) WoodRegion = (0.65650970, 0.00295858, 0.06094183, 0.02761341);
        private static readonly (double X, double Y, double W, double H) FoodRegion = (0.718, 0.002, 0.085, 0.030);
        private static readonly (double X, double Y, double W, double H) VersionRegion = (0.8125, 0.00347222, 0.1015625, 0.02430556);
        private static readonly (double X, double Y, double W, double H) LevelIndicatorRegion = (0.810546875, 0.06944444, 0.1796875, 0.03125);
        private static readonly (double X, double Y, double W, double H) ScoreboardRegion = (0.7421875, 0.09722222, 0.2578125, 0.50694444);
        private static readonly (double X, double Y, double W, double H) ScoreboardRegionLowRes = (0.715, 0.095, 0.285, 0.515);

        private static (double X, double Y, double W, double H) GetScoreboardRegion(Bitmap image) =>
            image.Width < 1600 ? ScoreboardRegionLowRes : ScoreboardRegion;

        public static Rectangle GetPixelRegion(Bitmap image, (double X, double Y, double W, double H) region)
        {
            if (image == null) return Rectangle.Empty;
            int x = Math.Max(0, (int)(image.Width * region.X));
            int y = Math.Max(0, (int)(image.Height * region.Y));
            int w = Math.Min(image.Width - x, (int)(image.Width * region.W));
            int h = Math.Min(image.Height - y, (int)(image.Height * region.H));
            return new Rectangle(x, y, Math.Max(0, w), Math.Max(0, h));
        }

        /// <summary>
        /// Upscales a small HUD text crop so glyphs are large enough for reliable OCR regardless of the
        /// source screenshot's resolution. Cheap no-op when the crop is already tall enough.
        /// </summary>
        private static Bitmap NormalizeForOcr(Bitmap crop, int targetHeight = 90)
        {
            if (crop.Height >= targetHeight)
            {
                return (Bitmap)crop.Clone();
            }

            var scale = (double)targetHeight / crop.Height;
            using var mat = BitmapConverter.ToMat(crop);
            using var resized = new Mat();
            Cv2.Resize(mat, resized, new OpenCvSharp.Size((int)(crop.Width * scale), targetHeight), interpolation: InterpolationFlags.Cubic);
            return BitmapConverter.ToBitmap(resized);
        }

        /// <summary>
        /// Reads a single integer from a tight numeric crop using an ensemble of thresholds plus a
        /// horizontal-erosion pass. This game's HUD font can render a lone "1" so close to the next
        /// digit that they touch at one row and get fused into a single OCR-recognized character;
        /// eroding breaks that thin bridge so the "1" is segmented out as its own glyph again.
        /// Falls back to the plain (non-eroded) reading when erosion does not produce more digits.
        /// </summary>
        private string ReadResourceNumberRobust(Bitmap crop)
        {
            var candidates = DebugReadResourceCandidates(crop);
            if (candidates.Count == 0)
            {
                return "";
            }
            var grouped = candidates.GroupBy(c => c).OrderByDescending(g => g.Count()).ToList();
            var consensus = grouped.First().Key;
            var fusedRecovery = candidates
                .Where(c => c.Length == consensus.Length + 1 && c.StartsWith("1") && c.EndsWith(consensus))
                .OrderByDescending(c => candidates.Count(x => x == c))
                .FirstOrDefault();
            return fusedRecovery ?? consensus;
        }

        private string ReadResourceNumberFast(Bitmap crop)
        {
            using var normalized = NormalizeForOcr(crop);
            var text = ExtractText(normalized, "--psm 7");
            return Regex.Match(text, @"\d+").Value;
        }

        public List<string> DebugReadResourceCandidates(Bitmap crop)
        {
            using var src = BitmapConverter.ToMat(crop);
            using var gray = new Mat();
            Cv2.CvtColor(src, gray, ColorConversionCodes.BGRA2GRAY);

            var candidates = new List<string>();

            void TryRead(Mat mat)
            {
                using var bmp = BitmapConverter.ToBitmap(mat);
                var text = ExtractText(bmp, "--psm 7");
                var match = Regex.Match(text, @"\d+");
                if (match.Success)
                {
                    candidates.Add(match.Value);
                }
            }

            using var kernelH = Cv2.GetStructuringElement(MorphShapes.Rect, new OpenCvSharp.Size(3, 1));
            using var kernelH2 = Cv2.GetStructuringElement(MorphShapes.Rect, new OpenCvSharp.Size(2, 1));

            // Threshold at native resolution first (before upscaling blurs edges), then upscale with
            // nearest-neighbor to keep hard binary edges - this is what reliably recovers a touching
            // "1" digit for this HUD font, unlike thresholding an already-blurred cubic upscale.
            foreach (var threshold in new[] { 30, 45, 60, 75, 90, 105, 120, 135, 150, 165, 180, 195, 210 })
            {
                using var thresholded = new Mat();
                Cv2.Threshold(gray, thresholded, threshold, 255, ThresholdTypes.Binary);

                using var upscaled = new Mat();
                Cv2.Resize(thresholded, upscaled, new OpenCvSharp.Size(gray.Cols * 8, gray.Rows * 8), interpolation: InterpolationFlags.Nearest);
                TryRead(upscaled);

                // Horizontal erosion breaks thin bridges between glyphs that touch at only one row.
                using var eroded = new Mat();
                Cv2.Erode(upscaled, eroded, kernelH);
                TryRead(eroded);

                using var eroded2 = new Mat();
                Cv2.Erode(upscaled, eroded2, kernelH2);
                TryRead(eroded2);
            }

            return candidates;
        }

        /// <summary>
        /// Reads a "current/max" fraction from a tight numeric crop using an ensemble of thresholds,
        /// since this game's HUD font makes a lone "1" prone to disappearing at any single fixed
        /// threshold. When <paramref name="expectedNumerator"/> is given (read separately from a wider,
        /// more reliable crop) it is used as a safety check against misreads, and the candidate with the
        /// longest (most digits) denominator is preferred since under-reading - not hallucinating extra
        /// digits - was the observed failure mode for this field. Without a baseline, simply prefers the
        /// longest denominator seen across the ensemble.
        /// </summary>
        private (int Current, int Max)? ReadFoodFractionRobust(Bitmap crop, int? expectedNumerator = null)
        {
            var candidates = new List<(int Current, int Max)>();
            using var src = BitmapConverter.ToMat(crop);
            using var gray = new Mat();
            Cv2.CvtColor(src, gray, ColorConversionCodes.BGRA2GRAY);

            void TryRead(Mat mat)
            {
                using var bmp = BitmapConverter.ToBitmap(mat);
                var text = ExtractText(bmp, "--psm 7");
                var match = Regex.Match(text, @"(\d+)\s*/\s*(\d+)");
                if (match.Success)
                {
                    candidates.Add((int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value)));
                }
            }

            using var kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new OpenCvSharp.Size(3, 1));

            // Threshold at native resolution first (before upscaling blurs edges), then upscale with
            // nearest-neighbor to keep hard binary edges - mirrors ReadResourceNumberRobust's approach.
            foreach (var threshold in new[] { 30, 45, 60, 75, 90, 105, 120, 135, 150, 165, 180, 195, 210 })
            {
                using var thresholded = new Mat();
                Cv2.Threshold(gray, thresholded, threshold, 255, ThresholdTypes.Binary);

                using var upscaled = new Mat();
                Cv2.Resize(thresholded, upscaled, new OpenCvSharp.Size(gray.Cols * 8, gray.Rows * 8), interpolation: InterpolationFlags.Nearest);
                TryRead(upscaled);

                using var eroded = new Mat();
                Cv2.Erode(upscaled, eroded, kernel);
                TryRead(eroded);
            }

            // Also try a cubic-upscale-then-threshold pass, which works better for crisp, high-res captures.
            using (var cubicUpscaled = new Mat())
            {
                Cv2.Resize(gray, cubicUpscaled, new OpenCvSharp.Size(gray.Cols * 6, gray.Rows * 6), interpolation: InterpolationFlags.Cubic);
                using var otsu = new Mat();
                Cv2.Threshold(cubicUpscaled, otsu, 0, 255, ThresholdTypes.Binary | ThresholdTypes.Otsu);
                TryRead(otsu);

                foreach (var threshold in new[] { 60, 90, 120, 150, 180 })
                {
                    using var fixedThreshold = new Mat();
                    Cv2.Threshold(cubicUpscaled, fixedThreshold, threshold, 255, ThresholdTypes.Binary);
                    TryRead(fixedThreshold);
                }
            }

            if (candidates.Count == 0)
            {
                return null;
            }

            var matching = expectedNumerator.HasValue ? candidates.Where(c => c.Current == expectedNumerator.Value).ToList() : candidates;
            if (matching.Count == 0)
            {
                matching = candidates;
            }

            // Prefer the most frequently agreed-upon reading (robust to occasional noisy misreads from
            // the broad threshold sweep); break ties by preferring more digits (under-reading a leading
            // digit, not hallucinating one, was the observed failure mode).
            return matching
                .GroupBy(c => c)
                .OrderByDescending(g => g.Count())
                .ThenByDescending(g => g.Key.Max.ToString().Length)
                .ThenByDescending(g => g.Key.Max)
                .First().Key;
        }

        public class HudResourceStats
        {
            public int? Gold;
            public int? WoodOrCrystal;
            public int? FoodCurrent;
            public int? FoodMax;
        }

        public Bitmap GetCloneHudResourceStats(Bitmap image) => image.Clone(GetPixelRegion(image, ResourceBarRegion), image.PixelFormat);

        /// <summary>
        /// Reads the top resource bar (Gold, Wood/Crystal, Food) from a HELLHALT-style screenshot.
        /// </summary>
        public HudResourceStats ExtractHudResourceStats(Bitmap image, bool shouldClone = true)
        {
            using var barCrop = shouldClone ? GetCloneHudResourceStats(image) : new Bitmap(image);           
            
            // All Bitmap clones are completed before starting workers. Each task owns its crop,
            // so GDI+ is never accessed concurrently through the same Bitmap instance.
            var wideBar = ReadWideResourceBar(barCrop);
            var stats = new HudResourceStats
            {
                Gold = wideBar.Gold,
                WoodOrCrystal = wideBar.Wood,
                FoodCurrent = wideBar.Food?.Item1,
                FoodMax = wideBar.Food?.Item2
            };

            // The wide crop is normally sufficient. The expensive threshold/erosion ensemble is
            // only needed when OCR missed a value or returned a short value where a leading '1'
            // may have fused with the next digit (the known 175 -> 75 failure mode).
            Bitmap goldCrop = null;
            Bitmap woodCrop = null;
            Bitmap foodCrop = null;
            Task<string> goldTask = null;
            Task<string> woodTask = null;
            Task<(int Current, int Max)?> foodTask = null;

            try
            {
                if (!stats.Gold.HasValue || stats.Gold.Value.ToString().Length < 3)
                {
                    goldCrop = image.Clone(GetPixelRegion(image, GoldRegion), image.PixelFormat);
                    goldTask = Task.Run(() => ReadResourceNumberRobust(goldCrop));
                }

                if (!stats.WoodOrCrystal.HasValue || stats.WoodOrCrystal.Value.ToString().Length < 3)
                {
                    woodCrop = image.Clone(GetPixelRegion(image, WoodRegion), image.PixelFormat);
                    // Wood does not suffer from the documented fused-leading-1 issue. A single
                    // OCR pass is enough and avoids the 39-process threshold/erosion ensemble.
                    woodTask = Task.Run(() =>
                    {
                        var fast = ReadResourceNumberFast(woodCrop);
                        return !string.IsNullOrEmpty(fast) ? fast : ReadResourceNumberRobust(woodCrop);
                    });
                }

                if (!wideBar.Food.HasValue || (wideBar.Food.Value.Item2 < 10 && wideBar.Food.Value.Item2 > 0))
                {
                    foodCrop = image.Clone(GetPixelRegion(image, FoodRegion), image.PixelFormat);
                    var expectedFoodCurrent = wideBar.Food?.Item1;
                    foodTask = Task.Run(() => ReadFoodFractionRobust(foodCrop, expectedFoodCurrent));
                }

                // All fallback crops are cloned before starting any worker. The expensive OCR
                // fallbacks now run concurrently, while good screenshots launch no fallbacks.
                var fallbackTasks = new List<Task>();
                if (goldTask != null)
                {
                    fallbackTasks.Add(goldTask);
                }
                if (woodTask != null)
                {
                    fallbackTasks.Add(woodTask);
                }
                if (foodTask != null)
                {
                    fallbackTasks.Add(foodTask);
                }
                if (fallbackTasks.Count > 0)
                {
                    Task.WaitAll(fallbackTasks.ToArray());
                }

                if (goldTask != null)
                {
                    var refinedGoldText = goldTask.Result;
                    var originalGold = stats.Gold?.ToString() ?? "";
                    if (int.TryParse(refinedGoldText, out var refinedGold) &&
                        (!stats.Gold.HasValue || refinedGoldText.Length > originalGold.Length && refinedGoldText.EndsWith(originalGold)))
                    {
                        stats.Gold = refinedGold;
                    }
                }

                if (woodTask != null)
                {
                    var refinedWoodText = woodTask.Result;
                    var originalWood = stats.WoodOrCrystal?.ToString() ?? "";
                    if (int.TryParse(refinedWoodText, out var refinedWood) &&
                        (!stats.WoodOrCrystal.HasValue || refinedWoodText.Length > originalWood.Length || (stats.WoodOrCrystal.HasValue && stats.WoodOrCrystal.Value.ToString().Length < 3 && refinedWoodText != originalWood)))
                    {
                        stats.WoodOrCrystal = refinedWood;
                    }
                }

                if (foodTask?.Result is { } refinedFood)
                {
                    stats.FoodCurrent = refinedFood.Current;
                    stats.FoodMax = refinedFood.Max;
                }
            }
            finally
            {
                goldCrop?.Dispose();
                woodCrop?.Dispose();
                foodCrop?.Dispose();
            }

            return stats;
        }

        private (int? Gold, int? Wood, (int, int)? Food) ReadWideResourceBar(Bitmap barCrop)
        {
            using var normalized = NormalizeForOcr(barCrop);
            var text = ExtractText(normalized, "--psm 6");
            return ParseHudResourceText(text);
        }

        /// <summary>
        /// Parses the OCR text from the resource bar without starting Tesseract.
        /// Kept separate so the fast, deterministic part can be unit-tested cheaply.
        /// </summary>
        public static (int? Gold, int? Wood, (int, int)? Food) ParseHudResourceText(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return (null, null, null);
            }

            var foodMatch = Regex.Match(text, @"(\d+)\s*/\s*(\d+)");
            var withoutFood = foodMatch.Success ? text.Remove(foodMatch.Index, foodMatch.Length) : text;
            var numbers = Regex.Matches(withoutFood, @"\b\d+\b").Select(m => m.Value).ToList();
            return (
                numbers.Count > 0 && int.TryParse(numbers[0], out var gold) ? gold : null,
                numbers.Count > 1 && int.TryParse(numbers[1], out var wood) ? wood : null,
                foodMatch.Success ? (int.Parse(foodMatch.Groups[1].Value), int.Parse(foodMatch.Groups[2].Value)) : null);
        }

        /// <summary>Reads the map version label shown in the top-right of the HUD (e.g. "v5.0.80").</summary>
        public string ExtractMapVersion(Bitmap image)
        {
            using var raw = image.Clone(GetPixelRegion(image, VersionRegion), image.PixelFormat);
            using var cropped = NormalizeForOcr(raw);
            var text = ExtractText(cropped, "--psm 7");
            var match = Regex.Match(text, @"v\s*[\d.]+", RegexOptions.IgnoreCase);
            return match.Success ? match.Value.Replace(" ", "") : text.Trim();
        }

        public Bitmap GetCloneLevelIndicator(Bitmap image) => image.Clone(GetPixelRegion(image, LevelIndicatorRegion), image.PixelFormat);

        /// <summary>Reads the "Level N in HH:MM:SS" indicator shown near the top of the HUD.</summary>
        public string ExtractLevelIndicator(Bitmap image, bool shouldClone = true)
        {
            using var raw = shouldClone ? GetCloneLevelIndicator(image) : null;
            using var cropped = NormalizeForOcr(raw ?? image);
            var text = ExtractText(cropped, "--psm 7").Trim();
            return Regex.Replace(text, @"\bLevel[!|]", "Level 1", RegexOptions.IgnoreCase);

        }

        /// <summary>
        /// Parses the wave/level number from HUD level indicator text (e.g. "Level 3 in 00:00:20" -> 3).
        /// </summary>
        public static int? ParseWaveNumber(string levelText)
        {
            if (string.IsNullOrWhiteSpace(levelText)) return null;
            var match = Regex.Match(levelText, @"\bLevel\s*(\d+)", RegexOptions.IgnoreCase);
            if (match.Success && int.TryParse(match.Groups[1].Value, out var wave) && wave >= 1 && wave <= 35)
            {
                return wave;
            }
            return null;
        }

        public Bitmap GetCloneScoreboard(Bitmap image) => image.Clone(GetPixelRegion(image, GetScoreboardRegion(image)), image.PixelFormat);
        /// <summary>Raw OCR text of the player/Seraphim/realm scoreboard panel on the right side of the HUD.</summary>
        public string ExtractScoreboardText(Bitmap image, bool shouldClone = true)
        {
            using var raw = shouldClone ? GetCloneScoreboard(image) : null;
            using var cropped = NormalizeForOcr(raw ?? image, targetHeight: 600);
            var text = ExtractText(cropped, "--psm 6");
            text = Regex.Replace(text, @"[¥]+#", "#");
            text = Regex.Replace(text, @"#(\d+)[¥]", "#$1");
            text = Regex.Replace(text, @"\b(?:ie|te|fe|\(e\)|\(0\))\)?", "0");
            text = Regex.Replace(text, @"(?<=\s)[Oo](?=\s|$)", "0");
            text = Regex.Replace(text, @"(?<=\s)°(?=\s)", "0");
            text = Regex.Replace(text, @"\b1[/\\|]70\b|\b1[7/l|]0\b", "1/0");
            text = Regex.Replace(text, @"(?<=\b0\s+)[Fr]\b", "");
            text = Regex.Replace(text, @"\bWestem\b|\bWester(?=\s+Alive\b)", "Western");
            text = Regex.Replace(text, @"\bEastem\b", "Eastern");
            return text;
        }

        /// <summary>
        /// Parses multiboard text from Hellhalt, Legion TD, or Castle Fight into per-player metrics:
        /// PlayerName, Value, Income, Score, Leaks.
        /// </summary>
        public static List<(string PlayerName, int? Value, int? Income, int? Score, int? Leaks)> ParseMultiboardRows(string multiboardText)
        {
            var rows = new List<(string PlayerName, int? Value, int? Income, int? Score, int? Leaks)>();
            if (string.IsNullOrWhiteSpace(multiboardText))
            {
                return rows;
            }

            var lines = multiboardText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var rawLine in lines)
            {
                var line = rawLine.Trim();
                if (line.Length < 3 || line.StartsWith("===") || line.StartsWith("---"))
                {
                    continue;
                }

                // Match player line: e.g. "Arthas 1450 85 0 3400" or with separators "|", tabs, spaces
                var parts = line.Split(new[] { '|', '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2)
                {
                    var nameCandidate = parts[0];
                    var numStartIndex = 1;
                    if (Regex.IsMatch(nameCandidate, @"^[\[\(\{@][^a-zA-Z0-9]*[\]\)\}@]?$|^[\[\(\{@\W]+$|^Bi$|^\(?\d+\)$") && parts.Length >= 3)
                    {
                        nameCandidate = parts[1];
                        numStartIndex = 2;
                    }
                    if (nameCandidate.Equals("Player", StringComparison.OrdinalIgnoreCase) ||
                        nameCandidate.Equals("Name", StringComparison.OrdinalIgnoreCase) ||
                        nameCandidate.Equals("Team", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    int? val = null, inc = null, score = null, leaks = null;
                    var numbers = parts.Skip(numStartIndex)
                        .Select(p => int.TryParse(p, out var n) ? n : (Regex.Match(p, @"^(\d+)/\d+$") is { Success: true } m ? int.Parse(m.Groups[1].Value) : (int?)null))
                        .Where(n => n.HasValue)
                        .Select(n => n.Value)
                        .ToList();

                    if (numbers.Count >= 4)
                    {
                        val = numbers[0];
                        inc = numbers[1];
                        // Disambiguate Score vs Leaks: Score is typically large (hundreds/thousands), Leaks is a small integer (usually 0..50)
                        if (numbers[2] > 100 && numbers[3] <= 100)
                        {
                            score = numbers[2];
                            leaks = numbers[3];
                        }
                        else
                        {
                            leaks = numbers[2];
                            score = numbers[3];
                        }
                    }
                    else if (numbers.Count == 3)
                    {
                        val = numbers[0];
                        inc = numbers[1];
                        leaks = numbers[2];
                    }
                    else if (numbers.Count == 2)
                    {
                        val = numbers[0];
                        inc = numbers[1];
                    }
                    else if (numbers.Count == 1)
                    {
                        val = numbers[0];
                    }

                    if (val.HasValue || inc.HasValue || score.HasValue || leaks.HasValue)
                    {
                        rows.Add((nameCandidate, val, inc, score, leaks));
                    }
                }
            }

            return rows;
        }

        public static readonly (double X, double Y, double W, double H) CommandCard3x4Region = (0.691, 0.768, 0.172, 0.224);
        private static readonly (double X, double Y, double W, double H) SelectedUnitNameRegion = (0.41551247, 0.80374753, 0.13850416, 0.02958580);
        private static readonly (double X, double Y, double W, double H) UnitCommandCardRegion = (0.72022161, 0.76923077, 0.16066482, 0.13806706);

        /// <summary>Reads the name of the currently selected unit/hero (e.g. "Prophet") from the bottom command panel.</summary>
        public string ExtractSelectedUnitName(Bitmap image)
        {
            using var raw = image.Clone(GetPixelRegion(image, SelectedUnitNameRegion), image.PixelFormat);
            using var cropped = NormalizeForOcr(raw);
            return ExtractText(cropped, "--psm 7").Trim();
        }

        /// <summary>
        /// Checks whether the currently selected unit in the bottom panel is the Prophet / Commander hero.
        /// </summary>
        public bool IsProphetSelected(Bitmap image)
        {
            var unitName = ExtractSelectedUnitName(image);
            if (string.IsNullOrWhiteSpace(unitName))
            {
                return false;
            }
            return unitName.Contains("Prophet", StringComparison.OrdinalIgnoreCase) ||
                   unitName.Contains("Commander", StringComparison.OrdinalIgnoreCase) ||
                   Regex.IsMatch(unitName, @"\b(?:Pr[o0]ph|Comm?and)", RegexOptions.IgnoreCase);
        }

        /// <summary>
        /// Slices the 3x4 command card into 12 individual cell bitmaps (indexed by row 0..2 and col 0..3).
        /// Button coordinates are accurately aligned within the stone HUD command card frame.
        /// The caller is responsible for disposing each bitmap.
        /// </summary>
        public List<(int Row, int Col, Bitmap Bitmap)> ExtractCommandCard3x4Cells(Bitmap image)
        {
            var cells = new List<(int Row, int Col, Bitmap Bitmap)>();
            var gridRegion = GetPixelRegion(image, CommandCard3x4Region);

            // Normalized button placement relative to CommandCard3x4Region (calibrated on Warcraft 3 stone HUD)
            // Left border padding: 36/440, top border padding: 18/323, pitch: 104/440 and 104/323, button size: 90/440 and 90/323
            double padLeft = gridRegion.Width * (36.0 / 440.0);
            double padTop = gridRegion.Height * (18.0 / 323.0);
            double stepX = gridRegion.Width * (104.0 / 440.0);
            double stepY = gridRegion.Height * (104.0 / 323.0);
            double btnW = gridRegion.Width * (90.0 / 440.0);
            double btnH = gridRegion.Height * (90.0 / 323.0);

            for (var r = 0; r < 3; r++)
            {
                for (var c = 0; c < 4; c++)
                {
                    var bx = gridRegion.X + (int)Math.Round(padLeft + c * stepX);
                    var by = gridRegion.Y + (int)Math.Round(padTop + r * stepY);
                    var bw = (int)Math.Round(btnW);
                    var bh = (int)Math.Round(btnH);

                    var cellRect = new Rectangle(
                        Math.Max(0, Math.Min(bx, image.Width - 1)),
                        Math.Max(0, Math.Min(by, image.Height - 1)),
                        Math.Min(bw, image.Width - bx),
                        Math.Min(bh, image.Height - by));

                    if (cellRect.Width > 0 && cellRect.Height > 0)
                    {
                        var cellCrop = image.Clone(cellRect, image.PixelFormat);
                        cells.Add((r, c, cellCrop));
                    }
                }
            }

            return cells;
        }

        private HellhaltProphetUnitRecognizer _defaultProphetRecognizer;
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _defaultProphetRecognizer?.Dispose();
            _defaultProphetRecognizer = null;
        }

        /// <summary>
        /// Detects buildable units offered by the Prophet builder on the 3x4 command card.
        /// Returns empty list if Prophet is not selected.
        /// </summary>
        public List<ProphetBuildableUnit> DetectProphetBuildableUnits(Bitmap image, HellhaltProphetUnitRecognizer recognizer = null, double minConfidence = 0.50)
        {
            var isProphet = IsProphetSelected(image);
            var rec = recognizer ?? (_defaultProphetRecognizer ??= new HellhaltProphetUnitRecognizer());
            var cells = ExtractCommandCard3x4Cells(image);
            try
            {
                var recognized = rec.RecognizeCommandCardGrid(cells, minConfidence);

                // If OCR confirmed Prophet, or if at least 2 buildable unit icons match with solid confidence,
                // confirm as Prophet command card even if OCR was unavailable or failed.
                if (isProphet || recognized.Count(u => u.Confidence >= 0.55) >= 2)
                {
                    return recognized;
                }

                return new List<ProphetBuildableUnit>();
            }
            finally
            {
                foreach (var (_, _, bmp) in cells)
                {
                    bmp.Dispose();
                }
            }
        }

        public class PortraitSlot
        {
            public int Row;
            public int Column;
            public bool HasPortrait;
            public double Brightness;
        }

        /// <summary>
        /// Splits the unit command card (bottom-right grid of trained/controlled unit portraits) into a
        /// rows x columns grid and reports which slots are filled, based on mean brightness per cell -
        /// empty slots render as near-black, portraits are colorful/bright by comparison.
        /// </summary>
        public List<PortraitSlot> ExtractUnitPortraitSlots(Bitmap image, int rows = 2, int columns = 3, double filledBrightnessThreshold = 25.0)
        {
            var slots = new List<PortraitSlot>();
            var gridRegion = GetPixelRegion(image, UnitCommandCardRegion);
            using var gridCrop = image.Clone(gridRegion, image.PixelFormat);
            using var gridMat = BitmapConverter.ToMat(gridCrop);
            using var gray = new Mat();
            Cv2.CvtColor(gridMat, gray, ColorConversionCodes.BGRA2GRAY);

            var cellWidth = gray.Cols / columns;
            var cellHeight = gray.Rows / rows;

            for (var row = 0; row < rows; row++)
            {
                for (var col = 0; col < columns; col++)
                {
                    using var cell = new Mat(gray, new OpenCvSharp.Rect(col * cellWidth, row * cellHeight, cellWidth, cellHeight));
                    var brightness = Cv2.Mean(cell).Val0;
                    slots.Add(new PortraitSlot
                    {
                        Row = row,
                        Column = col,
                        Brightness = brightness,
                        HasPortrait = brightness > filledBrightnessThreshold
                    });
                }
            }

            return slots;
        }

        public class DetectedObject
        {
            public int X, Y, Width, Height;
            public double Area;
            public (int X, int Y) Center;
        }

        /// <summary>
        /// Detects objects by an HSV color range (equivalent to cv2.inRange + findContours in Python).
        /// </summary>
        public List<DetectedObject> DetectObjects(Bitmap image, Scalar lowerHsv, Scalar upperHsv)
        {
            var result = new List<DetectedObject>();
            try
            {
                using var src = BitmapConverter.ToMat(image);
                using var bgr = new Mat();
                Cv2.CvtColor(src, bgr, ColorConversionCodes.BGRA2BGR);
                using var hsv = new Mat();
                Cv2.CvtColor(bgr, hsv, ColorConversionCodes.BGR2HSV);
                using var mask = new Mat();
                Cv2.InRange(hsv, lowerHsv, upperHsv, mask);

                Cv2.FindContours(mask, out var contours, out _, RetrievalModes.Tree, ContourApproximationModes.ApproxSimple);
                foreach (var contour in contours)
                {
                    var area = Cv2.ContourArea(contour);
                    if (area > 100)
                    {
                        var rect = Cv2.BoundingRect(contour);
                        result.Add(new DetectedObject
                        {
                            X = rect.X,
                            Y = rect.Y,
                            Width = rect.Width,
                            Height = rect.Height,
                            Area = area,
                            Center = (rect.X + rect.Width / 2, rect.Y + rect.Height / 2)
                        });
                    }
                }
            }
            catch
            {
                // ignored - return whatever was gathered so far
            }
            return result;
        }

        public class BrightnessStats
        {
            public double Mean, Median, Std, Min, Max;
        }

        public BrightnessStats AnalyzeBrightness(Bitmap image)
        {
            try
            {
                using var src = BitmapConverter.ToMat(image);
                using var gray = new Mat();
                Cv2.CvtColor(src, gray, ColorConversionCodes.BGRA2GRAY);
                Cv2.MinMaxLoc(gray, out double min, out double max);
                var mean = Cv2.Mean(gray).Val0;

                gray.GetArray(out byte[] pixels);
                var sorted = pixels.OrderBy(x => x).ToArray();
                var median = sorted.Length % 2 == 0
                    ? (sorted[sorted.Length / 2 - 1] + sorted[sorted.Length / 2]) / 2.0
                    : sorted[sorted.Length / 2];

                double sumSq = pixels.Sum(p => (p - mean) * (p - mean));
                var std = Math.Sqrt(sumSq / pixels.Length);

                return new BrightnessStats { Mean = mean, Median = median, Std = std, Min = min, Max = max };
            }
            catch
            {
                return new BrightnessStats();
            }
        }

        public Bitmap DetectEdges(Bitmap image)
        {
            try
            {
                using var src = BitmapConverter.ToMat(image);
                using var gray = new Mat();
                Cv2.CvtColor(src, gray, ColorConversionCodes.BGRA2GRAY);
                using var edges = new Mat();
                Cv2.Canny(gray, edges, 100, 200);
                return BitmapConverter.ToBitmap(edges);
            }
            catch
            {
                return image;
            }
        }

        public class DetectedShape
        {
            public string Type;
            public double Area;
            public double Perimeter;
            public int Vertices;
            public (int X, int Y, int Width, int Height) BBox;
            public (int X, int Y) Center;
            public int ShapeId;
            public double Solidity;
            public double AspectRatio;
            public string SavedPath;
        }

        /// <summary>
        /// Finds geometric shapes using adaptive threshold + contour approximation (mirrors find_shapes in Python).
        /// </summary>
        public List<DetectedShape> FindShapes(Bitmap image, bool saveShapes = true, double minArea = 100)
        {
            var shapes = new List<DetectedShape>();
            try
            {
                using var src = BitmapConverter.ToMat(image);
                using var gray = new Mat();
                Cv2.CvtColor(src, gray, ColorConversionCodes.BGRA2GRAY);
                using var blurred = new Mat();
                Cv2.GaussianBlur(gray, blurred, new OpenCvSharp.Size(5, 5), 0);
                using var binary = new Mat();
                Cv2.AdaptiveThreshold(blurred, binary, 255, AdaptiveThresholdTypes.GaussianC, ThresholdTypes.Binary, 11, 2);
                using var kernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new OpenCvSharp.Size(5, 5));
                using var closed = new Mat();
                Cv2.MorphologyEx(binary, closed, MorphTypes.Close, kernel, iterations: 1);

                Cv2.FindContours(closed, out var contours, out _, RetrievalModes.List, ContourApproximationModes.ApproxSimple);

                var imgArea = gray.Rows * gray.Cols;
                var shapeCount = 0;

                foreach (var contour in contours)
                {
                    var area = Cv2.ContourArea(contour);
                    if (area < minArea)
                    {
                        continue;
                    }
                    if (area > imgArea * 0.8)
                    {
                        continue;
                    }

                    var perimeter = Cv2.ArcLength(contour, true);

                    double solidity = 0;
                    var hull = Cv2.ConvexHull(contour);
                    var hullArea = Cv2.ContourArea(hull);
                    if (hullArea > 0)
                    {
                        solidity = area / hullArea;
                    }

                    var approx = Cv2.ApproxPolyDP(contour, 0.02 * perimeter, true);

                    var shapeType = "Unknown";
                    if (approx.Length == 3)
                    {
                        shapeType = "Triangle";
                    }
                    else if (approx.Length == 4)
                    {
                        shapeType = "Rectangle/Square";
                    }
                    else if (approx.Length > 4)
                    {
                        shapeType = "Circle/Polygon";
                    }

                    var rect = Cv2.BoundingRect(contour);
                    var aspectRatio = Math.Min(rect.Width, rect.Height) > 0
                        ? Math.Max(rect.Width, rect.Height) / (double)Math.Min(rect.Width, rect.Height)
                        : 0;

                    if (aspectRatio > 10)
                    {
                        continue;
                    }

                    if (area < 500 && solidity < 0.2)
                    {
                        continue;
                    }
                    if (area is >= 500 and < 2000 && solidity < 0.3)
                    {
                        continue;
                    }
                    if (area >= 2000 && solidity < 0.4)
                    {
                        continue;
                    }

                    shapeCount++;

                    var shapeInfo = new DetectedShape
                    {
                        Type = shapeType,
                        Area = area,
                        Perimeter = perimeter,
                        Vertices = approx.Length,
                        BBox = (rect.X, rect.Y, rect.Width, rect.Height),
                        Center = (rect.X + rect.Width / 2, rect.Y + rect.Height / 2),
                        ShapeId = shapeCount,
                        Solidity = solidity,
                        AspectRatio = aspectRatio
                    };

                    if (saveShapes)
                    {
                        try
                        {
                            const int padding = 10;
                            var x1 = Math.Max(0, rect.X - padding);
                            var y1 = Math.Max(0, rect.Y - padding);
                            var x2 = Math.Min(image.Width, rect.X + rect.Width + padding);
                            var y2 = Math.Min(image.Height, rect.Y + rect.Height + padding);

                            using var cropped = image.Clone(new Rectangle(x1, y1, x2 - x1, y2 - y1), image.PixelFormat);
                            var filename = $"shape_{shapeCount:D3}_{shapeType.Replace("/", "_")}_{area:F0}_{DateTime.Now:yyyyMMdd_HHmmss}.png";
                            var filepath = Path.Combine(ShapesDir, filename);
                            cropped.Save(filepath);
                            shapeInfo.SavedPath = filepath;
                        }
                        catch
                        {
                            // ignore save failures, keep detection result
                        }
                    }

                    shapes.Add(shapeInfo);
                }
            }
            catch
            {
                // ignored - return whatever was gathered so far
            }
            return shapes;
        }

        /// <summary>
        /// Runs the installed Tesseract-OCR executable against the image and returns the extracted text.
        /// Streams image data through stdin/stdout to avoid disk I/O, with fallback to temporary files.
        /// </summary>
        public string ExtractText(Bitmap image, string psmConfig = "--psm 6")
        {
            if (!TesseractFound || image == null)
            {
                return "";
            }

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = TesseractCmd,
                    Arguments = $"stdin stdout {psmConfig}",
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                    CreateNoWindow = true
                };

                using var process = new Process { StartInfo = psi };
                if (process.Start())
                {
                    var writeTask = Task.Run(() =>
                    {
                        try
                        {
                            using var stdin = process.StandardInput.BaseStream;
                            image.Save(stdin, System.Drawing.Imaging.ImageFormat.Png);
                            stdin.Flush();
                        }
                        catch { }
                    });

                    var readTask = process.StandardOutput.ReadToEndAsync();
                    var errTask = process.StandardError.ReadToEndAsync();

                    if (process.WaitForExit(15000))
                    {
                        writeTask.Wait(1000);
                        var text = readTask.Result;
                        if (!string.IsNullOrEmpty(text))
                        {
                            return text;
                        }
                    }
                    else
                    {
                        try { process.Kill(); } catch { }
                    }
                }
            }
            catch
            {
                // Proceed to file fallback on stream failure
            }

            return ExtractTextFileFallback(image, psmConfig);
        }

        private string ExtractTextFileFallback(Bitmap image, string psmConfig)
        {
            string tempImage = null;
            string tempOutputBase = null;
            try
            {
                tempImage = Path.Combine(Path.GetTempPath(), $"war3ai_ocr_{Guid.NewGuid():N}.png");
                image.Save(tempImage);
                tempOutputBase = Path.Combine(Path.GetTempPath(), $"war3ai_ocr_{Guid.NewGuid():N}");

                var psi = new ProcessStartInfo
                {
                    FileName = TesseractCmd,
                    Arguments = $"\"{tempImage}\" \"{tempOutputBase}\" {psmConfig}",
                    UseShellExecute = false,
                    RedirectStandardOutput = false,
                    RedirectStandardError = false,
                    CreateNoWindow = true
                };

                using var process = Process.Start(psi);
                if (process != null)
                {
                    if (!process.WaitForExit(15000))
                    {
                        try
                        {
                            process.Kill();
                        }
                        catch
                        {
                        }
                    }
                }

                var outputFile = tempOutputBase + ".txt";
                return File.Exists(outputFile) ? File.ReadAllText(outputFile) : "";
            }
            catch
            {
                return "";
            }
            finally
            {
                TryDelete(tempImage);
                TryDelete(tempOutputBase + ".txt");
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // ignore
            }
        }

        public string ExtractTextMultiPass(Bitmap image)
        {
            var text = ExtractText(image, "--psm 6");
            if (string.IsNullOrWhiteSpace(text))
            {
                text = ExtractText(image, "--psm 3");
            }
            if (string.IsNullOrWhiteSpace(text))
            {
                text = ExtractText(image, "--psm 11");
            }
            return text;
        }

        public List<string> ExtractNumbers(Bitmap image)
        {
            return ParseNumbers(ExtractText(image));
        }

        /// <summary>Pure text-to-numbers parsing, split out so it is unit-testable without OCR.</summary>
        public static List<string> ParseNumbers(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return new List<string>();
            }
            return Regex.Matches(text, @"\d+\.?\d*").Select(m => m.Value).ToList();
        }

        public string ExtractTextFromRegion(Bitmap image, Rectangle region)
        {
            using var cropped = image.Clone(region, image.PixelFormat);
            return ExtractText(cropped);
        }

        public class GameStats
        {
            public string TopBarText;
            public string LeftPanelText;
            public string CenterText;
            public string FullText;
            public List<string> AllNumbers = new();
            public Dictionary<string, string> IdentifiedStats = new();
        }

        /// <summary>
        /// Extracts Warcraft III specific stats (Gold, Wood, Food, Population) from the screenshot.
        /// </summary>
        public GameStats ExtractWarcraft3Stats(Bitmap image)
        {
            var stats = new GameStats();
            if (!TesseractFound)
            {
                return stats;
            }

            var width = image.Width;
            var height = image.Height;

            stats.TopBarText = ExtractTextFromRegion(image, new Rectangle(0, 0, width, Math.Min(50, height)));
            stats.LeftPanelText = ExtractTextFromRegion(image, new Rectangle(0, 50, Math.Min(200, width), Math.Min(200, height - 50)));
            stats.CenterText = ExtractTextFromRegion(image, new Rectangle(width / 4, height / 4, width / 2, height / 2));

            stats.FullText = ExtractText(image);
            stats.AllNumbers = ParseNumbers(stats.FullText);
            stats.IdentifiedStats = ParseGameStats(stats.FullText);

            return stats;
        }

        /// <summary>Pure text-to-stats parsing, split out so it is unit-testable without OCR.</summary>
        public static Dictionary<string, string> ParseGameStats(string fullText)
        {
            var result = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(fullText))
            {
                return result;
            }

            var patterns = new Dictionary<string, string>
            {
                ["gold"] = @"(?:Gold|gold)[\s:]*(\d+)",
                ["wood"] = @"(?:Wood|wood|Lumber)[\s:]*(\d+)",
                ["food"] = @"(?:Food|food|Supply)[\s:]*(\d+)",
                ["population"] = @"(?:Pop|Population|pop)[\s:]*(\d+)",
                ["supply"] = @"(?:Supply|supply)[\s:]*(\d+)",
                ["game_time"] = @"(?:Time|Timer|Elapsed|Game Time)[\s:]*(\d{1,2}:\d{2}(?::\d{2})?)"
            };

            foreach (var (key, pattern) in patterns)
            {
                var match = Regex.Match(fullText, pattern, RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    result[key] = match.Groups[1].Value;
                }
            }

            return result;
        }
    }
}
