using System.Diagnostics;
using System.Drawing;
using System.Text.RegularExpressions;
using OpenCvSharp;
using OpenCvSharp.Extensions;

namespace WC3MapDeprotector.War3AI
{
    /// <summary>
    /// Computer vision analysis on captured screenshots. C# port of War3AI's vision_analyzer.py.
    /// OCR is performed by shelling out to an installed Tesseract-OCR executable (same approach as pytesseract).
    /// </summary>
    public class War3VisionAnalyzer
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
        /// </summary>
        public string ExtractText(Bitmap image, string psmConfig = "--psm 6")
        {
            if (!TesseractFound)
            {
                return "";
            }

            string tempImage = null;
            string tempOutputBase = null;
            try
            {
                tempImage = Path.Combine(Path.GetTempPath(), $"war3ai_ocr_{Guid.NewGuid():N}.png");
                image.Save(tempImage);
                tempOutputBase = Path.Combine(Path.GetTempPath(), $"war3ai_ocr_{Guid.NewGuid():N}");

                var psmArgs = psmConfig.Replace("--psm ", "").Replace("--oem 3", "").Trim();

                var psi = new ProcessStartInfo
                {
                    FileName = TesseractCmd,
                    Arguments = $"\"{tempImage}\" \"{tempOutputBase}\" {psmConfig}",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using var process = Process.Start(psi);
                process.WaitForExit(15000);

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
                ["supply"] = @"(?:Supply|supply)[\s:]*(\d+)"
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
