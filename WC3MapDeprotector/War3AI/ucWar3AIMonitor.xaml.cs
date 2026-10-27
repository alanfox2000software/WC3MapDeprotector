using Microsoft.Win32;
using OpenCvSharp;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WC3MapDeprotector.War3AI.Network;

namespace WC3MapDeprotector.War3AI
{
    /// <summary>
    /// Tab UI for the ported War3AI monitor: process detection, screenshot capture, vision analysis,
    /// and network packet sniffing/analysis for Warcraft III.
    /// </summary>
    public partial class ucWar3AIMonitor : UserControl, IDisposable
    {
        private readonly War3Monitor _monitor = new();
        private readonly DispatcherTimer _monitorTimer = new();
        private readonly DispatcherTimer _networkUiRefreshTimer = new();
        private readonly ObservableCollection<W3GSPacket> _displayedPackets = new();
        private readonly ObservableCollection<PlayerProfile> _displayedPlayers = new();
        private readonly ObservableCollection<ProphetSlotAdvice> _displayedProphetSlots = new();
        private ProphetRollRecommendation _latestProphetRecommendation;
        private bool _isMonitoring;
        private bool _isSniffing;
        private bool _isInitialized;
        private bool _isAnalyzing;
        private War3OverlayWindow _overlayWindow;

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private const int HOTKEY_ID_F9 = 9001;
        private const uint MOD_NONE = 0x0000;
        private const uint VK_F9 = 0x78;
        private const int WM_HOTKEY = 0x0312;

        private HwndSource _hwndSource;
        private IntPtr _windowHandle = IntPtr.Zero;

        public ucWar3AIMonitor()
        {
            InitializeComponent();
            _monitorTimer.Tick += MonitorTimer_Tick;

            lvPackets.ItemsSource = _displayedPackets;
            lvPlayers.ItemsSource = _displayedPlayers;

            _networkUiRefreshTimer.Interval = TimeSpan.FromMilliseconds(250);
            _networkUiRefreshTimer.Tick += NetworkUiRefreshTimer_Tick;

            _monitor.NetworkMonitor.StatusChanged += OnNetworkStatusChanged;
            Loaded += ucWar3AIMonitor_Loaded;
            Unloaded += ucWar3AIMonitor_Unloaded;

            _isInitialized = true;
            RefreshPacketList();
            InitializeProphetAdvisorUi();
        }

        private void OnNetworkStatusChanged(string message)
        {
            Dispatcher.InvokeAsync(() =>
            {
                AppendOutput($"[Network] {message}");
            });
        }

        private void NetworkUiRefreshTimer_Tick(object sender, EventArgs e)
        {
            UpdatePacketStatsBanner();
            RefreshPacketList();
            RefreshPlayerRoster();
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

        private async void btnAnalyze_Click(object sender, RoutedEventArgs e)
        {
            var screenshot = _monitor.LastScreenshot;
            if (screenshot == null)
            {
                AppendOutput("No screenshot available. Capture one first.");
                return;
            }

            btnAnalyze.IsEnabled = false;
            try
            {
                await ExecuteVisionAnalysisAsync(screenshot);
            }
            finally
            {
                btnAnalyze.IsEnabled = true;
            }
        }

        public async Task<ProphetRollRecommendation> ExecuteVisionAnalysisAsync(Bitmap screenshot)
        {
            if (screenshot == null)
            {
                return null;
            }

            var totalStopwatch = Stopwatch.StartNew();
            try
            {
                using var resourcesImage = new Bitmap(screenshot);
                using var levelImage = _monitor.Analyzer.GetCloneLevelIndicator(screenshot);
                using var scoreboardImage = _monitor.Analyzer.GetCloneScoreboard(screenshot);
                using var prophetImage = new Bitmap(screenshot);

                var resourcesTask = Task.Run(() => Measure(() =>
                    _monitor.Analyzer.ExtractHudResourceStats(resourcesImage)));
                var levelTask = Task.Run(() => Measure(() =>
                    _monitor.Analyzer.ExtractLevelIndicator(levelImage, shouldClone: false)));
                var scoreboardTask = Task.Run(() => Measure(() =>
                    _monitor.Analyzer.ExtractScoreboardText(scoreboardImage, shouldClone: false)));
                var prophetTask = Task.Run(() => Measure(() =>
                    _monitor.Analyzer.DetectProphetBuildableUnits(prophetImage)));

                await Task.WhenAll(resourcesTask, levelTask, scoreboardTask, prophetTask);

                totalStopwatch.Stop();
                var resources = resourcesTask.Result;
                var level = levelTask.Result;
                var scoreboard = scoreboardTask.Result;
                var prophet = prophetTask.Result;

                var sb = new StringBuilder();
                sb.AppendLine("=== Analysis Results ===");
                sb.AppendLine($"Gold: {resources.Result.Gold}");
                sb.AppendLine($"WoodOrCrystal: {resources.Result.WoodOrCrystal}");
                sb.AppendLine($"Food: {resources.Result.FoodCurrent}/{resources.Result.FoodMax}");
                sb.AppendLine($"Level: {level.Result}");

                var detectedWave = War3VisionAnalyzer.ParseWaveNumber(level.Result);
                if (detectedWave.HasValue && detectedWave.Value >= 1 && detectedWave.Value <= 20)
                {
                    cbWaveSelector.SelectedIndex = detectedWave.Value - 1;
                }

                ProphetRollRecommendation strategy = null;
                if (prophet.Result.Count > 0)
                {
                    sb.AppendLine("Prophet Commander Detected:");
                    sb.AppendLine("Buildable Units:");
                    foreach (var u in prophet.Result)
                    {
                        sb.AppendLine($"  [{u.Slot}] {u.UnitName} (Match: {u.Confidence:P0})");
                    }
                    sb.AppendLine();
                    strategy = HellhaltStrategyEngine.EvaluateRoll(prophet.Result);
                    _latestProphetRecommendation = strategy;
                    sb.AppendLine(strategy.SummaryText);

                    _displayedProphetSlots.Clear();
                    foreach (var s in strategy.Slots)
                    {
                        _displayedProphetSlots.Add(s);
                    }
                    tbProphetVerdict.Text = strategy.RerollVerdict;
                    UpdateWaveMatchupSummary(cbWaveSelector.SelectedIndex + 1);
                }
                sb.AppendLine("Scoreboard:");
                sb.AppendLine(scoreboard.Result);
                sb.AppendLine();
                sb.AppendLine("=== Timing ===");
                sb.AppendLine($"HudResourceStats: {resources.Elapsed.TotalMilliseconds:F0} ms");
                sb.AppendLine($"LevelIndicator: {level.Elapsed.TotalMilliseconds:F0} ms");
                sb.AppendLine($"ScoreboardText: {scoreboard.Elapsed.TotalMilliseconds:F0} ms");
                sb.AppendLine($"ProphetUnits: {prophet.Elapsed.TotalMilliseconds:F0} ms");
                sb.AppendLine($"Total: {totalStopwatch.Elapsed.TotalMilliseconds:F0} ms");
                AppendOutput(sb.ToString());

                // Feed live HUD OCR resources into Player 1 (local player) in the player roster
                if (resources.Result.Gold.HasValue || resources.Result.WoodOrCrystal.HasValue)
                {
                    _monitor.NetworkMonitor.PlayerRoster.UpdatePlayerResources(1, resources.Result.Gold, resources.Result.WoodOrCrystal, "HUD_VISION_OCR");
                }

                // Parse on-screen Hellhalt / LTD Multiboard rows for player metrics (Value, Income, Score, Leaks)
                if (!string.IsNullOrWhiteSpace(scoreboard.Result))
                {
                    var multiboardRows = War3VisionAnalyzer.ParseMultiboardRows(scoreboard.Result);
                    foreach (var (pName, val, inc, scr, lks) in multiboardRows)
                    {
                        var player = _monitor.NetworkMonitor.PlayerRoster.FindPlayerByName(pName);
                        if (player != null)
                        {
                            _monitor.NetworkMonitor.PlayerRoster.UpdateCustomStats(player.PlayerId, val, inc, scr, lks, "MULTIBOARD_OCR");
                        }
                    }
                }

                RefreshPlayerRoster();

                if (strategy != null && _overlayWindow != null && _overlayWindow.IsVisible)
                {
                    _overlayWindow.UpdateRecommendation(strategy, cbWaveSelector.SelectedIndex + 1);
                }

                return strategy;
            }
            catch (Exception ex)
            {
                AppendOutput($"Analysis failed: {ex.Message}");
                return null;
            }
        }

        public async Task<ProphetRollRecommendation> TriggerScanWorkflowAsync(bool playAudioCue = false, bool isHotkey = false)
        {
            if (_isAnalyzing)
            {
                return _latestProphetRecommendation;
            }

            _isAnalyzing = true;
            try
            {
                if (!_monitor.IsRunning && !_monitor.Initialize())
                {
                    AppendOutput(isHotkey ? "[Hotkey F9] Warcraft III is not running." : "Warcraft III is not running.");
                    return null;
                }

                var capture = _monitor.CaptureScreenshot(save: false);
                if (capture.Image == null)
                {
                    AppendOutput(isHotkey ? "[Hotkey F9] Failed to capture Warcraft III frame." : "Failed to capture screenshot.");
                    return null;
                }

                ShowPreview(capture.Image);
                if (isHotkey)
                {
                    AppendOutput("[Hotkey F9] Screen captured. Analyzing Prophet command card...");
                }

                var rec = await ExecuteVisionAnalysisAsync(capture.Image);

                if (playAudioCue)
                {
                    try
                    {
                        if (rec != null && rec.RecommendReroll)
                        {
                            System.Media.SystemSounds.Exclamation.Play();
                        }
                        else
                        {
                            System.Media.SystemSounds.Asterisk.Play();
                        }
                    }
                    catch { }
                }

                if (rec != null && _overlayWindow != null && _overlayWindow.IsVisible)
                {
                    _overlayWindow.SnapToWarcraftWindow(_monitor.Detector.GetWindowHandle());
                    _overlayWindow.UpdateRecommendation(rec, cbWaveSelector.SelectedIndex + 1);
                }

                return rec;
            }
            finally
            {
                _isAnalyzing = false;
            }
        }

        private static (T Result, TimeSpan Elapsed) Measure<T>(Func<T> operation)
        {
            var stopwatch = Stopwatch.StartNew();
            var result = operation();
            stopwatch.Stop();
            return (result, stopwatch.Elapsed);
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

            // Sync with Player Roster if Gold or Wood were identified
            int? extGold = (stats.IdentifiedStats.TryGetValue("Gold", out var gStr) || stats.IdentifiedStats.TryGetValue("gold", out gStr)) && int.TryParse(gStr, out var gVal) ? gVal : null;
            int? extWood = (stats.IdentifiedStats.TryGetValue("Wood", out var wStr) || stats.IdentifiedStats.TryGetValue("wood", out wStr)) && int.TryParse(wStr, out var wVal) ? wVal : null;
            if (extGold.HasValue || extWood.HasValue)
            {
                _monitor.NetworkMonitor.PlayerRoster.UpdatePlayerResources(1, extGold, extWood, "HUD_VISION_OCR");
                RefreshPlayerRoster();
            }

            if (stats.IdentifiedStats.TryGetValue("game_time", out var ocrTime))
            {
                AppendOutput($"In-Game Match Clock (OCR): {ocrTime}");
            }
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

            var result = _monitor.CaptureScreenshot(save: false);
            if (result.Image != null)
            {
                ShowPreview(result.Image);
                if (cbAutoAnalyze?.IsChecked == true && !_isAnalyzing)
                {
                    _ = TriggerScanWorkflowAsync(playAudioCue: false);
                }
            }
        }

        #region Network Sniffer UI

        private void btnToggleSniffer_Click(object sender, RoutedEventArgs e)
        {
            if (_isSniffing)
            {
                _monitor.NetworkMonitor.Stop();
                _networkUiRefreshTimer.Stop();
                _isSniffing = false;
                btnToggleSniffer.Content = "Start Sniffer";
                btnTabToggleSniffer.Content = "Start Sniffing";
                tbNetworkStatus.Text = "Status: Stopped";
                AppendOutput("Network packet sniffing stopped.");
                return;
            }

            var port = War3NetworkSniffer.DefaultWarcraftPort;
            if (int.TryParse(tbFilterPort.Text, out var customPort) && customPort > 0 && customPort <= 65535)
            {
                port = customPort;
            }

            _monitor.NetworkMonitor.Sniffer.FilterPortStart = port;
            _monitor.NetworkMonitor.Sniffer.FilterPortEnd = port + 7;

            int? targetPid = null;
            if (_monitor.CheckStatus())
            {
                targetPid = _monitor.Detector.GetProcess()?.Id;
            }

            var started = _monitor.NetworkMonitor.Start(targetPid);
            if (started)
            {
                _isSniffing = true;
                _networkUiRefreshTimer.Start();
                btnToggleSniffer.Content = "Stop Sniffer";
                btnTabToggleSniffer.Content = "Stop Sniffing";
                tbNetworkStatus.Text = $"Status: Running (Port {port})";
                AppendOutput($"Network packet sniffer started on port {port}.");
            }
            else
            {
                AppendOutput("Failed to start network sniffer. Ensure administrator privileges if using raw sockets.");
            }
        }

        private void UpdatePacketStatsBanner()
        {
            if (!_isInitialized || tbPacketStats == null)
            {
                return;
            }
            var stats = _monitor.NetworkMonitor.Stats;
            var kb = stats.TotalBytes / 1024.0;
            var gameDesc = !string.IsNullOrWhiteSpace(stats.DetectedGameName)
                ? $"'{stats.DetectedGameName}'"
                : "None";

            var recEvents = _monitor.NetworkMonitor.SessionRecorder.RecordedEvents.Count;
            var recDesc = _monitor.NetworkMonitor.SessionRecorder.IsRecording
                ? $"Active ({recEvents} AI events)"
                : (recEvents > 0 ? $"Saved ({recEvents} events)" : "Idle");

            var playersCount = _monitor.NetworkMonitor.PlayerRoster?.Players.Count ?? 0;
            var clockDesc = stats.IsInGame ? $"Game Clock: {stats.FormattedInGameTime} | " : "";
            tbPacketStats.Text = $"{clockDesc}Captured: {stats.TotalPackets:N0} pkts ({kb:F1} KB) | Players: {playersCount} | Chats: {stats.ChatMessagesCount} | Actions: {stats.ActionPacketsCount} | Game: {gameDesc} | AI Log: {recDesc}";
        }

        private void RefreshPlayerRoster()
        {
            if (!_isInitialized || lvPlayers == null)
            {
                return;
            }

            var roster = _monitor.NetworkMonitor.PlayerRoster;
            if (roster == null)
            {
                return;
            }

            var players = roster.Players;
            if (_displayedPlayers.Count != players.Count)
            {
                _displayedPlayers.Clear();
                foreach (var p in players)
                {
                    _displayedPlayers.Add(p);
                }
            }
            else
            {
                var needsReset = false;
                for (var i = 0; i < players.Count; i++)
                {
                    if (_displayedPlayers[i].PlayerId != players.ElementAt(i).PlayerId)
                    {
                        needsReset = true;
                        break;
                    }
                }
                if (needsReset)
                {
                    _displayedPlayers.Clear();
                    foreach (var p in players)
                    {
                        _displayedPlayers.Add(p);
                    }
                }
            }

            if (_displayedPlayers.Count > 0)
            {
                lvPlayers.Items.Refresh();
            }
        }

        private void RefreshPacketList()
        {
            if (!_isInitialized || tbSearchFilter == null || lvPackets == null || cbPacketFilter == null)
            {
                return;
            }

            var filterType = GetSelectedFilterType();
            var search = tbSearchFilter.Text?.Trim();

            var packets = _monitor.NetworkMonitor.GetPackets(500, filterType, search);

            // Update collection smoothly
            if (packets.Count != _displayedPackets.Count ||
                (packets.Count > 0 && _displayedPackets.Count > 0 && packets[^1] != _displayedPackets[^1]))
            {
                var selectedItem = lvPackets.SelectedItem as W3GSPacket;

                _displayedPackets.Clear();
                foreach (var packet in packets)
                {
                    _displayedPackets.Add(packet);
                }

                if (selectedItem != null && _displayedPackets.Contains(selectedItem))
                {
                    lvPackets.SelectedItem = selectedItem;
                }
                else if (lvPackets.SelectedItem == null && _displayedPackets.Count > 0)
                {
                    lvPackets.SelectedIndex = _displayedPackets.Count - 1;
                    lvPackets.ScrollIntoView(lvPackets.SelectedItem);
                }
            }
        }

        private W3GSPacketType? GetSelectedFilterType()
        {
            if (cbPacketFilter?.SelectedItem is not ComboBoxItem item)
            {
                return null;
            }

            var text = item.Content?.ToString();
            return text switch
            {
                "Chat Messages" => W3GSPacketType.ChatMessage,
                "Game Info" => W3GSPacketType.GameInfo,
                "Player Info" => W3GSPacketType.PlayerInfo,
                "Player Left" => W3GSPacketType.PlayerLeft,
                "Turn Actions" => W3GSPacketType.Action,
                "Ping / Pong" => W3GSPacketType.Ping,
                _ => null
            };
        }

        private void cbPacketFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized)
            {
                return;
            }

            RefreshPacketList();
        }

        private void tbSearchFilter_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!_isInitialized)
            {
                return;
            }

            RefreshPacketList();
        }

        private void lvPackets_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lvPackets.SelectedItem is not W3GSPacket packet)
            {
                tbHexDump.Text = string.Empty;
                tbParsedFields.Text = string.Empty;
                return;
            }

            tbHexDump.Text = packet.GetHexDump();

            var sb = new StringBuilder();
            sb.AppendLine($"Packet: {packet.PacketName} (0x{packet.PacketId:X2})");
            sb.AppendLine($"Wall-Clock Time: {packet.Timestamp:yyyy-MM-dd HH:mm:ss.fff}");
            if (packet.InGameTime.HasValue)
            {
                sb.AppendLine($"In-Game Time: {packet.FormattedInGameTime} ({packet.InGameMilliseconds:N0} ms)");
            }
            sb.AppendLine($"Protocol: {packet.Protocol}");
            sb.AppendLine($"Source: {packet.SourceEndPoint}");
            sb.AppendLine($"Destination: {packet.DestinationEndPoint}");
            sb.AppendLine($"Length: {packet.Length} bytes");
            sb.AppendLine($"Summary: {packet.Summary}");
            sb.AppendLine();
            sb.AppendLine("=== Decoded Fields ===");
            if (packet.Fields.Count > 0)
            {
                foreach (var (k, v) in packet.Fields)
                {
                    sb.AppendLine($"  {k}: {v}");
                }
            }
            else
            {
                sb.AppendLine("  (No extra fields decoded)");
            }

            tbParsedFields.Text = sb.ToString();
        }

        private void btnClearPackets_Click(object sender, RoutedEventArgs e)
        {
            _monitor.NetworkMonitor.Clear();
            _displayedPackets.Clear();
            tbHexDump.Text = string.Empty;
            tbParsedFields.Text = string.Empty;
            UpdatePacketStatsBanner();
            AppendOutput("Packet capture buffer cleared.");
        }

        private void btnExportPackets_Click(object sender, RoutedEventArgs e)
        {
            var sfd = new SaveFileDialog
            {
                Filter = "Text Files (*.txt)|*.txt|All Files (*.*)|*.*",
                FileName = $"w3_packets_{DateTime.Now:yyyyMMdd_HHmmss}.txt"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    _monitor.NetworkMonitor.ExportToText(sfd.FileName);
                    AppendOutput($"Exported packets to: {sfd.FileName}");
                }
                catch (Exception ex)
                {
                    AppendOutput($"Failed to export packets: {ex.Message}");
                }
            }
        }

        private void btnExportJson_Click(object sender, RoutedEventArgs e)
        {
            var sfd = new SaveFileDialog
            {
                Filter = "JSON Files (*.json)|*.json|All Files (*.*)|*.*",
                FileName = $"w3_packets_{DateTime.Now:yyyyMMdd_HHmmss}.json"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    _monitor.NetworkMonitor.ExportToJson(sfd.FileName);
                    AppendOutput($"Exported packets JSON to: {sfd.FileName}");
                }
                catch (Exception ex)
                {
                    AppendOutput($"Failed to export JSON: {ex.Message}");
                }
            }
        }

        private void cbAutoRecord_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized)
            {
                return;
            }

            _monitor.NetworkMonitor.AutoRecordSession = (sender as CheckBox)?.IsChecked == true || cbAutoRecord?.IsChecked == true;
        }

        private void btnOpenRecordings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dir = _monitor.NetworkMonitor.SessionRecorder.CurrentSessionFolder;
                if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                {
                    dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, _monitor.NetworkMonitor.SessionRecorder.OutputDirectory);
                    Directory.CreateDirectory(dir);
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = dir,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                AppendOutput($"Could not open recordings folder: {ex.Message}");
            }
        }

        private void btnExportAiReport_Click(object sender, RoutedEventArgs e)
        {
            var recorder = _monitor.NetworkMonitor.SessionRecorder;
            var sfd = new SaveFileDialog
            {
                Filter = "Markdown Strategy Report (*.md)|*.md|All Files (*.*)|*.*",
                FileName = $"ai_strategy_report_{DateTime.Now:yyyyMMdd_HHmmss}.md"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    var sourcePath = recorder.CurrentMarkdownPath;
                    recorder.GenerateMarkdownStrategyReport();

                    if (!string.IsNullOrWhiteSpace(sourcePath) && File.Exists(sourcePath))
                    {
                        File.Copy(sourcePath, sfd.FileName, true);
                    }
                    else
                    {
                        File.WriteAllText(sfd.FileName, "# Warcraft III Match Strategy Dossier\n\nNo strategic events recorded yet.", Encoding.UTF8);
                    }

                    AppendOutput($"AI Strategy Report saved to: {sfd.FileName}");
                }
                catch (Exception ex)
                {
                    AppendOutput($"Failed to export AI report: {ex.Message}");
                }
            }
        }

        #endregion

        private void InitializeProphetAdvisorUi()
        {
            lvProphetSlots.ItemsSource = _displayedProphetSlots;
            cbWaveSelector.Items.Clear();
            for (var w = 1; w <= 20; w++)
            {
                var wave = HellhaltWaveMatrix.GetWave(w);
                cbWaveSelector.Items.Add($"Wave {w}: {wave.CreepName} ({wave.AttackType}/{wave.ArmorType})" + (wave.IsAir ? " [AIR]" : ""));
            }
            cbWaveSelector.SelectedIndex = 0;
        }

        private void cbWaveSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var waveNum = cbWaveSelector.SelectedIndex + 1;
            if (waveNum <= 0) waveNum = 1;
            UpdateWaveMatchupSummary(waveNum);
        }

        private void UpdateWaveMatchupSummary(int waveNum)
        {
            var wave = HellhaltWaveMatrix.GetWave(waveNum);
            tbWaveCreepDetails.Text = $"Creeps: {wave.CreepCount}x {wave.CreepName} | Atk: {wave.AttackType} | Def: {wave.ArmorType} | Rec. Value: ~{wave.RecommendedHoldValue}g" + (wave.IsAir ? " [AIR]" : "");

            var sb = new StringBuilder();
            sb.AppendLine($"=== Tactical Breakdown for Wave {waveNum}: {wave.CreepName} ({wave.AttackType} Attack / {wave.ArmorType} Armor) ===");
            sb.AppendLine(wave.Notes);
            sb.AppendLine();

            if (_displayedProphetSlots.Count == 0)
            {
                sb.AppendLine("Analyze a screenshot to see how your rolled Prophet units match up against this wave.");
            }
            else
            {
                sb.AppendLine("Your Rolled Units vs This Wave:");
                foreach (var slot in _displayedProphetSlots)
                {
                    if (slot.Stats == null)
                    {
                        sb.AppendLine($"  [{slot.Slot}] {slot.UnitName}: Stats unavailable");
                        continue;
                    }

                    var matchup = HellhaltWaveMatrix.EvaluateMatchup(slot.Stats, waveNum);
                    sb.AppendLine($"  [{slot.Slot}] {slot.UnitName,-18} (Atk: {slot.Stats.DamageType}, Def: {slot.Stats.ArmorType}) => {matchup.Summary}");
                }
            }

            tbWaveMatchupSummary.Text = sb.ToString();
        }

        private void btnCopyAdvice_Click(object sender, RoutedEventArgs e)
        {
            if (_latestProphetRecommendation == null || _latestProphetRecommendation.Slots.Count == 0)
            {
                AppendOutput("No Prophet roll available to copy. Run analysis first.");
                return;
            }

            try
            {
                Clipboard.SetText(_latestProphetRecommendation.SummaryText);
                AppendOutput("Prophet tactical evaluation copied to clipboard!");
            }
            catch (Exception ex)
            {
                AppendOutput($"Failed to copy to clipboard: {ex.Message}");
            }
        }

        private void ucWar3AIMonitor_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                var window = System.Windows.Window.GetWindow(this);
                if (window != null)
                {
                    var helper = new WindowInteropHelper(window);
                    _windowHandle = helper.Handle;
                    if (_windowHandle != IntPtr.Zero)
                    {
                        _hwndSource = HwndSource.FromHwnd(_windowHandle);
                        _hwndSource?.AddHook(HwndHook);
                        RegisterHotKey(_windowHandle, HOTKEY_ID_F9, MOD_NONE, VK_F9);
                    }
                }
            }
            catch
            {
                // Hotkey registration can be ignored in unit test harnesses or restricted environments
            }
        }

        private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID_F9)
            {
                handled = true;
                _ = TriggerScanWorkflowAsync(playAudioCue: true, isHotkey: true);
            }
            return IntPtr.Zero;
        }

        private async void btnQuickProphetAnalyze_Click(object sender, RoutedEventArgs e)
        {
            btnQuickProphetAnalyze.IsEnabled = false;
            try
            {
                await TriggerScanWorkflowAsync(playAudioCue: true);
            }
            finally
            {
                btnQuickProphetAnalyze.IsEnabled = true;
            }
        }

        private void btnToggleOverlay_Click(object sender, RoutedEventArgs e)
        {
            if (_overlayWindow == null || !_overlayWindow.IsLoaded)
            {
                _overlayWindow = new War3OverlayWindow();
                _overlayWindow.OnScanRequested = () => _ = TriggerScanWorkflowAsync(playAudioCue: true);
                _overlayWindow.Closed += (s, ev) => _overlayWindow = null;
            }

            if (_overlayWindow.IsVisible)
            {
                _overlayWindow.Hide();
                btnToggleOverlay.Content = "🖥️ In-Game Overlay";
            }
            else
            {
                if (_monitor.IsRunning)
                {
                    _overlayWindow.SnapToWarcraftWindow(_monitor.Detector.GetWindowHandle());
                }
                _overlayWindow.Show();
                _overlayWindow.UpdateRecommendation(_latestProphetRecommendation, cbWaveSelector.SelectedIndex + 1);
                btnToggleOverlay.Content = "🖥️ Hide Overlay";
            }
        }

        private void ucWar3AIMonitor_Unloaded(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_windowHandle != IntPtr.Zero)
                {
                    UnregisterHotKey(_windowHandle, HOTKEY_ID_F9);
                    _windowHandle = IntPtr.Zero;
                }
                _hwndSource?.RemoveHook(HwndHook);
                _hwndSource = null;
            }
            catch
            {
            }

            if (_overlayWindow != null)
            {
                try { _overlayWindow.Close(); } catch { }
                _overlayWindow = null;
            }

            Dispose();
        }

        public void Dispose()
        {
            _monitorTimer.Stop();
            _networkUiRefreshTimer.Stop();
            _monitor.NetworkMonitor.StatusChanged -= OnNetworkStatusChanged;
            _monitor.Dispose();
        }
    }
}