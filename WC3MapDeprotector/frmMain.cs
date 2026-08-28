using NLua;
using SpanJson;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;

namespace WC3MapDeprotector
{
    public partial class frmMain : Window
    {
        protected bool _deprotectRunning = false;
        protected bool _cancel = false;
        protected bool _disclaimerApproved = false;
        private CancellationTokenSource _bruteForceCancellationToken;

        public frmMain()
        {
            //todo: add gear icon for advanced settings?
            InitializeComponent();
            WindowUITracker.Tracker.Track(this);
            this.Title = $"WC3MapDeprotector {Assembly.GetEntryAssembly().GetName().Version} by http://www.youtube.com/@ai-gamer";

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
                catch (Exception e)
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
                var currentVersion = Assembly.GetEntryAssembly().GetName().Version.ToString();
                var githubVersion = await DownloadGitHubReleaseInfo();

                if (!string.Equals(githubVersion.name.Trim(), currentVersion.Trim(), StringComparison.InvariantCultureIgnoreCase))
                {
                    if (System.Windows.MessageBox.Show("There is a new version of the app available. Would you like to download it?", "Update Available", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                    {
                        Process.Start("explorer", "https://github.com/speige/WC3MapDeprotector/releases/latest/download/WC3MapDeprotector.zip");
                    }
                }
            }
            catch { }
        }

        protected void EnableControls()
        {
            btnRebuildMap.Content = _deprotectRunning ? "Cancel" : "Rebuild Map";
            btnRebuildMap.IsEnabled = _deprotectRunning || File.Exists(tbInputFile.Text) && !string.IsNullOrWhiteSpace(tbOutputFile.Text);

            btnInputFileBrowse.IsEnabled = !_deprotectRunning;
            btnOutputFileBrowse.IsEnabled = !_deprotectRunning;
            tbInputFile.IsEnabled = !_deprotectRunning;
            tbOutputFile.IsEnabled = !_deprotectRunning;

            if (_deprotectRunning)
            {
                btnDonate.Focus();
            }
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
                tbOutputFile.Text = File.Exists(tbInputFile.Text) ? Path.Combine(Path.GetDirectoryName(tbInputFile.Text), "deprotected", Path.GetFileNameWithoutExtension(tbInputFile.Text) + "_deprotected" + Path.GetExtension(tbInputFile.Text)) : "";
            }
            catch
            {
                tbOutputFile.Text = "";
            }
        }

        protected void tbOutputFile_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            EnableControls();
        }

        protected void btnInputFileBrowse_Click(object sender, RoutedEventArgs e)
        {
            var fdInputFile = new Microsoft.Win32.OpenFileDialog { Filter = "Warcraft 3 Maps|*.w3m;*.w3x;*.w3n" };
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
                EnableControls();
            }
        }

        protected void btnOutputFileBrowse_Click(object sender, RoutedEventArgs e)
        {
            var fdOutputFile = new Microsoft.Win32.SaveFileDialog { Filter = "Warcraft 3 Maps|*.w3m;*.w3x" };
            if (fdOutputFile.ShowDialog() == true)
            {
                tbOutputFile.Text = fdOutputFile.FileName;
                EnableControls();
            }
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
            tbWarningMessages.Clear();
            tcLog.SelectedIndex = 1;

            var form = new frmDisclaimer { Owner = this };
            if (!_disclaimerApproved && form.ShowDialog() != true)
            {
                System.Windows.MessageBox.Show("Sorry, you can only deprotect a map if you promise not to be toxic to the community");
                return;
            }

            _disclaimerApproved = true;

            try
            {
                _cancel = false;
                _deprotectRunning = true;
                EnableControls();
                using (var deprotector = new Deprotector(tbInputFile.Text, tbOutputFile.Text, new DeprotectionSettings() { }, log =>
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        tbDebugLog.AppendText(log + Environment.NewLine);
                    });

                    if (_cancel)
                    {
                        throw new Exception("User Cancelled");
                    }
                }))
                {
                    _bruteForceCancellationToken = deprotector.Settings.BruteForceCancellationToken;
                    var deprotectionResult = await deprotector.Deprotect();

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
                    System.Media.SystemSounds.Hand.Play();
                    if (!DebugSettings.BulkDeprotect)
                    {
                        System.Windows.MessageBox.Show(statusMessage);
                    }
                }
            }
            catch (Exception ex)
            {
                ForceWindowToFront();
                System.Media.SystemSounds.Exclamation.Play();
                if (!DebugSettings.BulkDeprotect)
                {
                    System.Windows.MessageBox.Show(ex.Message, "ERROR");
                }
                tbDebugLog.AppendText(ex.Message);
                tbWarningMessages.AppendText(ex.Message);
            }
            finally
            {
                _deprotectRunning = false;
                EnableControls();
            }
        }

        protected void btnDonate_Click(object sender, RoutedEventArgs e)
        {
            Process.Start("explorer", "https://github.com/sponsors/speige");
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

        private void btnYoutube_Click(object sender, RoutedEventArgs e)
        {
            Process.Start("explorer", "http://www.youtube.com/@ai-gamer");
        }

        private void btnDiscord_Click(object sender, RoutedEventArgs e)
        {
            var discord = new frmDiscord { Owner = this };
            discord.ShowDialog();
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
}
