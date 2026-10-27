using NLua;
using SpanJson;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using System.Collections.Concurrent;

namespace WC3MapDeprotector;

public partial class frmMain : Window
{
    private string _windowTitle;
    protected bool _deprotectRunning = false;
    protected volatile bool _cancel = false;
    private bool _restoringPaths;
    private CancellationTokenSource _bruteForceCancellationToken;
    private readonly Stopwatch _rebuildStopwatch = new();
    private readonly DispatcherTimer _rebuildTimer;
    private readonly DispatcherTimer _debugLogTimer;
    private readonly ConcurrentQueue<string> _pendingDebugLogs = new();

    public frmMain()
    {
        //todo: add gear icon for advanced settings?
        InitializeComponent();
        _rebuildTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _rebuildTimer.Tick += (_, _) => tbElapsed.Text = $"Elapsed: {_rebuildStopwatch.Elapsed:hh\\:mm\\:ss}";
        _debugLogTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _debugLogTimer.Tick += (_, _) => FlushDebugLog();
        _debugLogTimer.Start();
        WindowUITracker.Tracker.Track(this);
        _windowTitle = $"WC3MapDeprotector {Assembly.GetEntryAssembly().GetName().Version} by http://www.youtube.com/@ai-gamer";
        this.Title = _windowTitle;

        if (!typeof(Lua).Assembly.FullName.Contains("Version=1.4.32.0"))
        {
            throw new Exception("Missing or wrong version of NLua dll. WC3 requires Lua 5.3 which matches NLua dll 1.4.32.0");
        }
    }

    private void BulkDeprotect()
    {
        string logFilePath = @"c:\temp\WC3MapDeprotector_bulkDeprotectLog.txt";
        string directory = null;
        Debugger.Break();
        foreach (var fileName in Directory.GetFiles(directory, "*.*", SearchOption.TopDirectoryOnly))
        {
            try
            {
                //todo: copy debug/output logs to file
                tbInputFile.Text = fileName;
                tbInputFile_TextChanged(this, null);

                if (File.Exists(tbOutputFile.Text))
                {
                    continue;
                }

                try
                {
                    File.AppendAllText(logFilePath, "\r\rMapFileName: " + fileName + "\r");
                }
                catch { }

                btnRebuildMap_Click(this, null);
                var task = Task.Run(async () =>
                {
                    while (_deprotectRunning)
                    {
                        Thread.Sleep((int)TimeSpan.FromMinutes(1).TotalMilliseconds);
                    }
                });
                task.Wait();

                try
                {
                    File.AppendAllText(logFilePath, tbDebugLog.Text);
                    File.AppendAllText(logFilePath, tbWarningMessages.Text);
                }
                catch { }
            }
            catch (Exception)
            {
                //todo: log to file
                //swallow exception
            }
        }
    }

    protected class GitHubReleaseInfo
    {
        public string name { get; set; }
    }

    protected async Task<GitHubReleaseInfo> DownloadGitHubReleaseInfo()
    {
        using (var client = new HttpClient())
        {
            client.DefaultRequestHeaders.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
            client.DefaultRequestHeaders.UserAgent.TryParseAdd("request");
            var json = await client.GetStringAsync("https://api.github.com/repos/speige/WC3MapDeprotector/releases/latest");
            return JsonSerializer.Generic.Utf16.Deserialize<GitHubReleaseInfo>(json);
        }
    }

    protected async void CheckForUpdates()
    {
        try
        {
            var entryAssembly = Assembly.GetEntryAssembly();
            var currentVersionStr = entryAssembly?.GetName().Version?.ToString() ?? "0.0.0.0";
            var githubVersion = await DownloadGitHubReleaseInfo();

            if (githubVersion != null && !string.IsNullOrWhiteSpace(githubVersion.name))
            {
                var releaseTag = githubVersion.name.Trim().TrimStart('v', 'V');
                var currentVerClean = currentVersionStr.Trim().TrimStart('v', 'V');

                bool hasUpdate = false;
                if (Version.TryParse(releaseTag, out var remoteVer) && Version.TryParse(currentVerClean, out var localVer))
                {
                    hasUpdate = remoteVer > localVer;
                }
                else
                {
                    hasUpdate = !string.Equals(releaseTag, currentVerClean, StringComparison.InvariantCultureIgnoreCase);
                }

                if (hasUpdate)
                {
                    var updateText = $"Update available ({githubVersion.name.Trim()})";
                    tbUpdateStatus.Text = updateText;
                    tbUpdateStatus.Visibility = Visibility.Visible;
                    Title = $"{_windowTitle} — {updateText}";
                }
            }
        }
        catch { }
    }

    protected void EnableControls()
    {
        btnRebuildMap.Content = _deprotectRunning ? "Cancel" : "Rebuild Map";
        btnRebuildMap.IsEnabled = _deprotectRunning || File.Exists(tbInputFile.Text) && !string.IsNullOrWhiteSpace(tbOutputFile.Text);
        btnLaunchGame.IsEnabled = !_deprotectRunning && File.Exists(tbInputFile.Text) && File.Exists(tbWC3ExePath.Text);

        btnInputFileBrowse.IsEnabled = !_deprotectRunning;
        btnOutputFileBrowse.IsEnabled = !_deprotectRunning;
        tbInputFile.IsEnabled = !_deprotectRunning;
        tbOutputFile.IsEnabled = !_deprotectRunning;
        cbExportUnitExcel.IsEnabled = !_deprotectRunning;
        cbExportOnlyMapUnits.IsEnabled = !_deprotectRunning;
        cbAutoLaunchGame.IsEnabled = !_deprotectRunning;
        btnExploreOutputFolder.IsEnabled = !_deprotectRunning;
        tbWC3ExePath.IsEnabled = !_deprotectRunning;
        btnWC3ExePathBrowse.IsEnabled = !_deprotectRunning;

        if (_deprotectRunning)
        {
            btnHelp.Focus();
        }
    }

    private void AppendDebugLog(string message)
    {
        var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture);
        var timestampedMessage = string.Join(
            Environment.NewLine,
            (message ?? "").Split(Environment.NewLine, StringSplitOptions.None)
                .Select(line => $"[{timestamp}] {line}"));
        tbDebugLog.AppendText(timestampedMessage + Environment.NewLine);
    }

    private void QueueDebugLog(string message) => _pendingDebugLogs.Enqueue(message ?? "");

    private void FlushDebugLog()
    {
        if (_pendingDebugLogs.IsEmpty) return;
        var messages = new List<string>();
        while (_pendingDebugLogs.TryDequeue(out var message)) messages.Add(message);
        foreach (var message in messages) AppendDebugLog(message);
    }

    protected string PromptUserForFileInstallPath(string fileName, string defaultPath)
    {
        var result = defaultPath;
        while (!File.Exists(result))
        {
            var fileDialog = new Microsoft.Win32.OpenFileDialog { Title = $"{fileName} not found. Please select install location.", Filter = "Exe Files (*.exe)|*.exe", InitialDirectory = Path.GetDirectoryName(defaultPath), FileName = fileName, CheckFileExists = true };
            if (fileDialog.ShowDialog() == true) result = fileDialog.FileName;
        }

        return result;
    }

    protected void MainForm_Load(object sender, RoutedEventArgs e)
    {
        EnableControls();
        CheckForUpdates();

        UserSettings.WC3ExePath = PromptUserForFileInstallPath("Warcraft III.exe", UserSettings.WC3ExePath);
        UserSettings.WorldEditExePath = PromptUserForFileInstallPath("World Editor.exe", UserSettings.WorldEditExePath);
        _restoringPaths = true;
        tbInputFile.Text = UserSettings.LastInputMapPath;
        tbOutputFile.Text = UserSettings.LastOutputMapPath;
        tbWC3ExePath.Text = UserSettings.WC3ExePath;
        cbAutoLaunchGame.IsChecked = UserSettings.AutoLaunchGame;
        _restoringPaths = false;
        if (string.IsNullOrWhiteSpace(tbOutputFile.Text) && File.Exists(tbInputFile.Text))
        {
            tbOutputFile.Text = GetDefaultOutputPath(tbInputFile.Text);
            UserSettings.LastOutputMapPath = tbOutputFile.Text;
        }
        EnableControls();
        cbOutputFormat.SelectedIndex = 0;

        if (DebugSettings.BulkDeprotect)
        {
            Dispatcher.BeginInvoke(() =>
            {
                BulkDeprotect();
            });
        }
    }

    protected void tbInputFile_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        EnableControls();
        try
        {
            if (!_restoringPaths)
            {
                if (string.IsNullOrWhiteSpace(tbOutputFile.Text) && File.Exists(tbInputFile.Text))
                {
                    tbOutputFile.Text = GetDefaultOutputPath(tbInputFile.Text);
                    UserSettings.LastOutputMapPath = tbOutputFile.Text;
                }
            }
        }
        catch
        {
            // Keep the existing output path when the input path is invalid or incomplete.
        }
    }

    private static string GetDefaultOutputPath(string inputPath)
    {
        return Path.Combine(Path.GetDirectoryName(inputPath), "deprotected", Path.GetFileNameWithoutExtension(inputPath) + "_deprotected" + Path.GetExtension(inputPath));
    }

    protected void tbOutputFile_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        EnableControls();
    }

    private void tbWC3ExePath_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        EnableControls();
    }

    private void btnWC3ExePathBrowse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            FileName = UserSettings.WC3ExePath,
            Filter = "Warcraft III game client|Warcraft III.exe|Executable files (*.exe)|*.exe"
        };

        if (dialog.ShowDialog() == true && File.Exists(dialog.FileName))
        {
            tbWC3ExePath.Text = dialog.FileName;
            UserSettings.WC3ExePath = dialog.FileName;
        }
    }

    protected void btnInputFileBrowse_Click(object sender, RoutedEventArgs e)
    {
        var lastInputPath = UserSettings.LastInputMapPath;
        var fdInputFile = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Warcraft 3 Maps|*.w3m;*.w3x;*.w3n",
            InitialDirectory = Directory.Exists(Path.GetDirectoryName(lastInputPath))
                ? Path.GetDirectoryName(lastInputPath)
                : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            FileName = File.Exists(lastInputPath) ? lastInputPath : ""
        };
        if (fdInputFile.ShowDialog() == true)
        {
            if (fdInputFile.FileName.EndsWith(".w3n", StringComparison.InvariantCultureIgnoreCase))
            {
                tbInputFile.Text = "";
                System.Windows.MessageBox.Show("w3n file format is a custom campaign file with a separate embedded map file for each mission. You must split the files into separate w3x files first before running this tool. Please see \"Campaigns\" in Help document");
                btnHelp_Click(sender, e);
                return;
            }

            tbInputFile.Text = fdInputFile.FileName;
            UserSettings.LastInputMapPath = fdInputFile.FileName;
            EnableControls();
        }
    }

    protected void btnOutputFileBrowse_Click(object sender, RoutedEventArgs e)
    {
        var lastOutputPath = UserSettings.LastOutputMapPath;
        var fdOutputFile = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Warcraft 3 Maps|*.w3m;*.w3x",
            InitialDirectory = Directory.Exists(Path.GetDirectoryName(lastOutputPath))
                ? Path.GetDirectoryName(lastOutputPath)
                : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            FileName = File.Exists(lastOutputPath) ? lastOutputPath : ""
        };
        if (fdOutputFile.ShowDialog() == true)
        {
            tbOutputFile.Text = fdOutputFile.FileName;
            UserSettings.LastOutputMapPath = fdOutputFile.FileName;
            EnableControls();
        }
    }

    private void btnExploreOutputFolder_Click(object sender, RoutedEventArgs e)
    {
        var folder = Path.GetDirectoryName(tbOutputFile.Text);
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            System.Windows.MessageBox.Show("The output folder does not exist yet.", "Output Folder");
            return;
        }

        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
    }

    private void btnLaunchGame_Click(object sender, RoutedEventArgs e)
    {
        var mapFilePath = tbInputFile.Text;
        var executablePath = tbWC3ExePath.Text;
        if (!File.Exists(mapFilePath) || !File.Exists(executablePath))
        {
            System.Windows.MessageBox.Show("Select an existing input map and Warcraft III.exe first.", "Launch Game");
            EnableControls();
            return;
        }

        try
        {
            UserSettings.WC3ExePath = executablePath;
            Utils.ExecuteCommand(executablePath, $"-loadfile \"{mapFilePath}\"", ProcessWindowStyle.Maximized);
        }
        catch (Exception ex)
        {
            System.Media.SystemSounds.Exclamation.Play();
            System.Windows.MessageBox.Show(ex.Message, "Unable to launch Warcraft III");
        }
    }

    private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        UserSettings.LastInputMapPath = tbInputFile.Text;
        UserSettings.LastOutputMapPath = tbOutputFile.Text;
        if (File.Exists(tbWC3ExePath.Text))
        {
            UserSettings.WC3ExePath = tbWC3ExePath.Text;
        }
        UserSettings.AutoLaunchGame = cbAutoLaunchGame.IsChecked == true;
    }

    protected async void btnRebuildMap_Click(object sender, RoutedEventArgs e)
    {
        if (_deprotectRunning)
        {
            _cancel = true;
            btnRebuildMap.IsEnabled = false;
            if (_bruteForceCancellationToken != null)
            {
                _bruteForceCancellationToken.Cancel();
            }
            return;
        }

        tbDebugLog.Clear();
        while (_pendingDebugLogs.TryDequeue(out _)) { }
        tbWarningMessages.Clear();
        tcLog.SelectedIndex = 1;

        try
        {
            _cancel = false;
            _deprotectRunning = true;
            _rebuildStopwatch.Restart();
            _rebuildTimer.Start();
            pbRebuildProgress.Value = 0;
            tbProgress.Text = "0% — Starting";
            EnableControls();
            UserSettings.AutoLaunchGame = cbAutoLaunchGame.IsChecked == true;
            using (var deprotector = new Deprotector(tbInputFile.Text, tbOutputFile.Text, new DeprotectionSettings { ExportUnitExcel = cbExportUnitExcel.IsChecked == true, ExportOnlyMapUnits = cbExportOnlyMapUnits.IsChecked == true, AutoLaunchGame = cbAutoLaunchGame.IsChecked == true }, log =>
            {
                QueueDebugLog(log);

                if (_cancel)
                {
                    throw new Exception("User Cancelled");
                }
            }, (percentage, stage) =>
            {
                Dispatcher.BeginInvoke(() =>
                {
                    pbRebuildProgress.Value = percentage;
                    tbProgress.Text = $"{percentage}% — {stage}";
                });
            }))
            {
                _bruteForceCancellationToken = deprotector.Settings.BruteForceCancellationToken;
                var deprotectionResult = await Task.Run(() => deprotector.Deprotect());

                if (deprotectionResult.WarningMessages.Count > 0)
                {
                    tbWarningMessages.Text = string.Join(Environment.NewLine, deprotectionResult.WarningMessages);
                }
                else
                {
                    tbWarningMessages.Text = "None";
                }
                tcLog.SelectedIndex = 0;

                var statusMessage = "";
                if (deprotectionResult.CriticalWarningCount == 0 && deprotectionResult.UnknownFileCount == 0)
                {
                    statusMessage = "Success!";

                    if (deprotectionResult.CountOfProtectionsFound == 0)
                    {
                        statusMessage += " (Original file may not have been protected)";
                    }
                }
                else
                {
                    statusMessage = "Partial Success: Please read warnings log.";
                }

                if (DebugSettings.BenchmarkUnknownRecovery)
                {
                    statusMessage = "Benchmark-only mode. No output map created.";
                }

                ForceWindowToFront();
                System.Media.SystemSounds.Asterisk.Play();
                if (!DebugSettings.BulkDeprotect)
                {
                    System.Windows.MessageBox.Show(statusMessage);
                }
            }
        }
        catch (Exception ex)
        {
            _ = Dispatcher.BeginInvoke(() =>
            {
                tbProgress.Text = _cancel ? "Canceled" : "Error";
            });
            ForceWindowToFront();
            System.Media.SystemSounds.Exclamation.Play();
            if (!DebugSettings.BulkDeprotect)
            {
                System.Windows.MessageBox.Show(ex.Message, "ERROR");
            }
            AppendDebugLog(ex.Message);
            tbWarningMessages.AppendText(ex.Message);
        }
        finally
        {
            _rebuildTimer.Stop();
            _deprotectRunning = false;
            EnableControls();
        }
    }

    protected void btnBugReport_Click(object sender, RoutedEventArgs e)
    {
        Process.Start("explorer", "https://github.com/speige/WC3MapDeprotector/issues");
    }

    protected void ForceWindowToFront()
    {
        if (this.WindowState == WindowState.Minimized)
        {
            this.WindowState = WindowState.Normal;
        }

        Activate();
    }

    private void cbOutputFormat_SelectedValueChanged(object sender, RoutedEventArgs e)
    {
        if ((cbOutputFormat.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content?.ToString() != "Reforged")
        {
            var form = new frmGameVersionCompatability { Owner = this };
            form.ShowDialog();
            cbOutputFormat.SelectedIndex = 0;
        }
    }

    private void btnHelp_Click(object sender, RoutedEventArgs e)
    { // Open online help documentation
        Process.Start("explorer", "https://github.com/speige/WC3MapDeprotector#depanare");
    }

    private void tcMain_SelectedIndexChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_deprotectRunning)
        {
            tcMain.SelectedIndex = 0;
        }
    }

    private void btnJassToLua_Click(object sender, RoutedEventArgs e)
    {
        var fd = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Warcraft 3 Maps|*.w3m;*.w3x"
        };
            if (fd.ShowDialog() == true)
            {
                var path = Path.GetDirectoryName(fd.FileName);
                var extension = Path.GetExtension(fd.FileName);
                var newFilePrefix = Path.GetFileNameWithoutExtension(fd.FileName) + "_lua";
                var index = 1;

                var newFileName = Path.Combine(path, newFilePrefix + extension);
                while(File.Exists(newFileName))
                {
                    newFileName = Path.Combine(path, newFilePrefix + "_" + index + extension);
                    index++;
                }

                try
                {
                    MapUtils.ConvertJassToLua(fd.FileName, newFileName);
                    System.Windows.MessageBox.Show("Done. Converted file at: " + newFileName);
                }
                catch (Exception ex)
                {
                    System.Media.SystemSounds.Exclamation.Play();
                    System.Windows.MessageBox.Show(ex.Message, "ERROR");
                }
        }
    }
}
