using System.Drawing;
using WC3MapDeprotector.War3AI.Network;

namespace WC3MapDeprotector.War3AI
{
    /// <summary>
    /// Main monitoring orchestrator for Warcraft III. C# port of War3AI's war3_monitor.py.
    /// </summary>
    public class War3Monitor : IDisposable
    {
        public War3ProcessDetector Detector { get; private set; }
        public War3ScreenshotCapture Screenshot { get; }
        public War3VisionAnalyzer Analyzer { get; }
        public War3NetworkMonitor NetworkMonitor { get; }
        public bool IsRunning { get; private set; }
        public Bitmap LastScreenshot { get; private set; }

        private readonly string _targetProcessName;

        public War3Monitor(string screenshotDir = "screenshots", string tesseractPath = null, string processName = null)
        {
            _targetProcessName = processName;
            Screenshot = new War3ScreenshotCapture(screenshotDir);
            Analyzer = new War3VisionAnalyzer(tesseractPath);
            NetworkMonitor = new War3NetworkMonitor();
        }

        public string FindWarcraft3()
        {
            if (!string.IsNullOrWhiteSpace(_targetProcessName))
            {
                var detector = new War3ProcessDetector(_targetProcessName);
                return detector.IsRunning() ? _targetProcessName : null;
            }

            foreach (var processName in War3ProcessDetector.WarcraftProcessNames)
            {
                var detector = new War3ProcessDetector(processName);
                if (detector.IsRunning())
                {
                    return processName;
                }
            }
            return null;
        }

        public bool Initialize()
        {
            var processName = FindWarcraft3();
            if (processName != null)
            {
                Detector = new War3ProcessDetector(processName);
                IsRunning = true;
                return true;
            }
            IsRunning = false;
            return false;
        }

        public bool CheckStatus()
        {
            if (Detector == null)
            {
                return Initialize();
            }
            IsRunning = Detector.IsRunning();
            return IsRunning;
        }

        public (Bitmap Image, string FilePath) CaptureScreenshot(bool save = true)
        {
            if (Detector == null)
            {
                return (null, null);
            }

            var windowHandle = Detector.GetWindowHandle();
            var result = Screenshot.CaptureWindow(windowHandle, save: save);
            if (result.Image != null)
            {
                LastScreenshot?.Dispose();
                LastScreenshot = result.Image;
            }
            return result;
        }

        public War3ProcessDetector.ProcessInfo GetProcessInfo()
        {
            return Detector?.GetProcessInfo();
        }

        public class AnalysisResult
        {
            public War3VisionAnalyzer.BrightnessStats Brightness;
            public string Text;
            public List<string> Numbers;
            public List<War3VisionAnalyzer.DetectedShape> Shapes;
        }

        public AnalysisResult AnalyzeCurrentScreenshot(double minArea = 500)
        {
            if (LastScreenshot == null)
            {
                return null;
            }

            return new AnalysisResult
            {
                Brightness = Analyzer.AnalyzeBrightness(LastScreenshot),
                Text = Analyzer.ExtractTextMultiPass(LastScreenshot),
                Numbers = Analyzer.ExtractNumbers(LastScreenshot),
                Shapes = Analyzer.FindShapes(LastScreenshot, saveShapes: true, minArea: minArea)
            };
        }

        public War3VisionAnalyzer.GameStats ExtractGameStats()
        {
            return LastScreenshot == null ? null : Analyzer.ExtractWarcraft3Stats(LastScreenshot);
        }

        public List<War3VisionAnalyzer.DetectedObject> DetectColorObjects(OpenCvSharp.Scalar lowerHsv, OpenCvSharp.Scalar upperHsv)
        {
            return LastScreenshot == null ? new List<War3VisionAnalyzer.DetectedObject>() : Analyzer.DetectObjects(LastScreenshot, lowerHsv, upperHsv);
        }

        public void Dispose()
        {
            LastScreenshot?.Dispose();
            LastScreenshot = null;
            Analyzer?.Dispose();
            NetworkMonitor?.Dispose();
        }
    }
}
