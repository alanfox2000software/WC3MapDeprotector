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

        private readonly Dictionary<string, Mat> _templates = new(StringComparer.OrdinalIgnoreCase);
        private readonly object _lock = new();
        private bool _disposed;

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
            candidateDirs.Add(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "WC3MapDeprotector", "War3AI", "Icons", "Hellhalt"));

            string validDir = null;
            foreach (var dir in candidateDirs)
            {
                if (Directory.Exists(dir) && Directory.GetFiles(dir, "*.png").Length > 0)
                {
                    validDir = Path.GetFullPath(dir);
                    break;
                }
            }

            if (validDir == null) return;

            foreach (var file in Directory.GetFiles(validDir, "*.png"))
            {
                var unitName = Path.GetFileNameWithoutExtension(file);
                try
                {
                    using var bmp = new Bitmap(file);
                    using var mat = BitmapConverter.ToMat(bmp);
                    using var bgr = new Mat();
                    Cv2.CvtColor(mat, bgr, ColorConversionCodes.BGRA2BGR);
                    var resized = new Mat();
                    Cv2.Resize(bgr, resized, new OpenCvSharp.Size(48, 48), interpolation: InterpolationFlags.Area);
                    _templates[unitName] = resized;
                }
                catch
                {
                    // Ignore unreadable icon file
                }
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
                Cv2.CvtColor(mat, bgr, ColorConversionCodes.BGRA2BGR);
                var resized = new Mat();
                Cv2.Resize(bgr, resized, new OpenCvSharp.Size(48, 48), interpolation: InterpolationFlags.Area);
                _templates[unitName] = resized;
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

            // Check if slot is empty (near black)
            Cv2.MeanStdDev(gray, out Scalar mean, out Scalar stddev);
            if (mean.Val0 < 18.0 || stddev.Val0 < 8.0)
            {
                return null;
            }

            // Inset 8% from borders to remove button bevel/outer frame
            var insetX = (int)Math.Round(cellBitmap.Width * 0.08);
            var insetY = (int)Math.Round(cellBitmap.Height * 0.08);
            var innerW = cellBitmap.Width - 2 * insetX;
            var innerH = cellBitmap.Height - 2 * insetY;
            if (innerW <= 0 || innerH <= 0) return null;

            using var innerMat = new Mat(cellMat, new OpenCvSharp.Rect(insetX, insetY, innerW, innerH));
            using var bgr = new Mat();
            Cv2.CvtColor(innerMat, bgr, ColorConversionCodes.BGRA2BGR);
            using var candidate = new Mat();
            Cv2.Resize(bgr, candidate, new OpenCvSharp.Size(48, 48), interpolation: InterpolationFlags.Area);

            string bestMatch = null;
            double bestConfidence = -1.0;

            lock (_lock)
            {
                foreach (var (name, template) in _templates)
                {
                    using var tSub = new Mat(template, new OpenCvSharp.Rect(6, 6, 36, 36));
                    using var result = new Mat();
                    Cv2.MatchTemplate(candidate, tSub, result, TemplateMatchModes.CCoeffNormed);
                    Cv2.MinMaxLoc(result, out _, out double maxVal, out _, out _);

                    if (maxVal > bestConfidence)
                    {
                        bestConfidence = maxVal;
                        bestMatch = name;
                    }
                }
            }

            if (bestMatch != null && bestConfidence >= minConfidence)
            {
                return new ProphetBuildableUnit
                {
                    Slot = slot,
                    Row = row,
                    Column = col,
                    UnitName = bestMatch,
                    Confidence = bestConfidence
                };
            }

            return null;
        }

        public List<ProphetBuildableUnit> RecognizeCommandCardGrid(List<(int Row, int Col, Bitmap Bitmap)> cells, double minConfidence = 0.50)
        {
            var results = new List<ProphetBuildableUnit>();
            foreach (var (r, c, bmp) in cells)
            {
                var recognized = RecognizeCell(bmp, r, c, minConfidence);
                if (recognized != null)
                {
                    results.Add(recognized);
                }
            }
            return results.OrderBy(u => u.Row).ThenBy(u => u.Column).ToList();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            lock (_lock)
            {
                foreach (var mat in _templates.Values)
                {
                    mat.Dispose();
                }
                _templates.Clear();
            }
        }
    }
}
