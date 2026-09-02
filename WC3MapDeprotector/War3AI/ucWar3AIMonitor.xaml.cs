using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using OpenCvSharp;

namespace WC3MapDeprotector.War3AI
{
    /// <summary>
    /// Tab UI for the ported War3AI monitor: process detection, screenshot capture, and vision analysis.
    /// </summary>
    public partial class ucWar3AIMonitor : UserControl
    {
        private readonly War3Monitor _monitor = new();
        private readonly DispatcherTimer _monitorTimer = new();
        private bool _isMonitoring;

        public ucWar3AIMonitor()
        {
            InitializeComponent();
            _monitorTimer.Tick += MonitorTimer_Tick;
        }

        private void AppendOutput(string text)
        {
            tbOutput.AppendText(text + Environment.NewLine);
            tbOutput.ScrollToEnd();
        }

        private void ShowPreview(Bitmap bitmap)
        {
            if (bitmap == null)
            {
                return;
            }

            using var stream = new MemoryStream();
            bitmap.Save(stream, ImageFormat.Png);
            stream.Position = 0;

            var bitmapImage = new BitmapImage();
            bitmapImage.BeginInit();
            bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
            bitmapImage.StreamSource = stream;
            bitmapImage.EndInit();
            bitmapImage.Freeze();

            imgPreview.Source = bitmapImage;
        }

        private void btnRefreshStatus_Click(object sender, RoutedEventArgs e)
        {
            var running = _monitor.CheckStatus();
            tbProcessStatus.Text = running ? $"Status: RUNNING ({_monitor.Detector.ProcessName})" : "Status: NOT RUNNING";
            AppendOutput(running ? $"Warcraft III is running as '{_monitor.Detector.ProcessName}'." : "Warcraft III is not running.");
        }

        private void btnCaptureScreenshot_Click(object sender, RoutedEventArgs e)
        {
            if (!_monitor.IsRunning && !_monitor.Initialize())
            {
                AppendOutput("Could not initialize monitor: Warcraft III is not running.");
                return;
            }

            var result = _monitor.CaptureScreenshot();
            if (result.Image != null)
            {
                ShowPreview(result.Image);
                AppendOutput($"Screenshot captured: {result.FilePath}");
            }
            else
            {
                AppendOutput("Failed to capture screenshot.");
            }
        }

        private void btnAnalyze_Click(object sender, RoutedEventArgs e)
        {
            var analysis = _monitor.AnalyzeCurrentScreenshot();
            if (analysis == null)
            {
                AppendOutput("No screenshot available. Capture one first.");
                return;
            }

            var sb = new StringBuilder();
            sb.AppendLine("=== Analysis Results ===");
            sb.AppendLine($"Brightness: mean={analysis.Brightness.Mean:F2}, median={analysis.Brightness.Median:F2}, std={analysis.Brightness.Std:F2}, min={analysis.Brightness.Min:F0}, max={analysis.Brightness.Max:F0}");
            sb.AppendLine($"Extracted Text: {Truncate(analysis.Text, 200)}");
            sb.AppendLine($"Extracted Numbers: {string.Join(", ", analysis.Numbers)}");
            sb.AppendLine($"Detected Shapes: {analysis.Shapes.Count}");
            foreach (var shape in analysis.Shapes.Take(5))
            {
                sb.AppendLine($"  {shape.Type} - Area: {shape.Area:F0} - Solidity: {shape.Solidity:F2}");
            }
            AppendOutput(sb.ToString());
        }

        private void btnExtractStats_Click(object sender, RoutedEventArgs e)
        {
            var stats = _monitor.ExtractGameStats();
            if (stats == null)
            {
                AppendOutput("No screenshot available. Capture one first.");
                return;
            }

            var sb = new StringBuilder();
            sb.AppendLine("=== Warcraft III Game Stats ===");
            sb.AppendLine($"Top bar text: {stats.TopBarText}");
            sb.AppendLine($"Left panel text: {stats.LeftPanelText}");
            sb.AppendLine($"All numbers: {string.Join(", ", stats.AllNumbers)}");
            foreach (var (key, value) in stats.IdentifiedStats)
            {
                sb.AppendLine($"  {key}: {value}");
            }
            AppendOutput(sb.ToString());
        }

        private void btnListProcesses_Click(object sender, RoutedEventArgs e)
        {
            var processes = War3ProcessDetector.GetAllRunningProcesses();
            AppendOutput($"=== Running Processes ({processes.Count}) ===");
            AppendOutput(string.Join(", ", processes.Take(50)));
        }

        private void btnDetectColor_Click(object sender, RoutedEventArgs e)
        {
            if (!TryParseHsv(out var lower, out var upper))
            {
                AppendOutput("Invalid HSV values.");
                return;
            }

            var objects = _monitor.DetectColorObjects(lower, upper);
            if (objects.Count == 0 && _monitor.LastScreenshot == null)
            {
                AppendOutput("No screenshot available. Capture one first.");
                return;
            }

            AppendOutput($"=== Detected {objects.Count} objects ===");
            foreach (var obj in objects.Take(10))
            {
                AppendOutput($"  Center: ({obj.Center.X}, {obj.Center.Y}), Size: {obj.Width}x{obj.Height}, Area: {obj.Area:F0}");
            }
        }

        private bool TryParseHsv(out Scalar lower, out Scalar upper)
        {
            lower = default;
            upper = default;
            if (double.TryParse(tbLowerH.Text, out var lh) && double.TryParse(tbLowerS.Text, out var ls) && double.TryParse(tbLowerV.Text, out var lv) &&
                double.TryParse(tbUpperH.Text, out var uh) && double.TryParse(tbUpperS.Text, out var us) && double.TryParse(tbUpperV.Text, out var uv))
            {
                lower = new Scalar(lh, ls, lv);
                upper = new Scalar(uh, us, uv);
                return true;
            }
            return false;
        }

        private void btnToggleMonitoring_Click(object sender, RoutedEventArgs e)
        {
            if (_isMonitoring)
            {
                _monitorTimer.Stop();
                _isMonitoring = false;
                btnToggleMonitoring.Content = "Start Monitoring";
                AppendOutput("Continuous monitoring stopped.");
                return;
            }

            if (!int.TryParse(tbMonitorInterval.Text, out var interval) || interval <= 0)
            {
                interval = 5;
            }

            if (!_monitor.Initialize())
            {
                AppendOutput("Could not start monitoring: Warcraft III is not running.");
                return;
            }

            _monitorTimer.Interval = TimeSpan.FromSeconds(interval);
            _monitorTimer.Start();
            _isMonitoring = true;
            btnToggleMonitoring.Content = "Stop Monitoring";
            AppendOutput($"Continuous monitoring started (every {interval}s).");
        }

        private void MonitorTimer_Tick(object sender, EventArgs e)
        {
            if (!_monitor.CheckStatus())
            {
                AppendOutput("Warcraft III stopped. Monitoring paused.");
                return;
            }

            var result = _monitor.CaptureScreenshot();
            if (result.Image != null)
            {
                ShowPreview(result.Image);
                AppendOutput($"[Monitor] Screenshot captured: {result.FilePath}");
            }
        }

        private static string Truncate(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }
            return text.Length <= maxLength ? text : text[..maxLength] + "...";
        }
    }
}
