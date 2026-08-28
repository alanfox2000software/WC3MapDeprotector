using System.Windows;

namespace WC3MapDeprotector;

public partial class frmLiveGameScanner : Window
{
    public delegate void Delegate();
    public event Delegate RestartGameRequested;

    public string WC3ExePath
    {
        get
        {
            return tbWC3ExePath.Text;
        }
        set
        {
            tbWC3ExePath.Text = value;
            UpdateLaunchCommand();
        }
    }

    public string MapFilePath
    {
        get => tbMapFilePath.Text;
        set
        {
            tbMapFilePath.Text = value;
            UpdateLaunchCommand();
        }
    }

    public frmLiveGameScanner()
    {
        InitializeComponent();
    }

    private void UpdateLaunchCommand()
    {
        tbLaunchCommand.Text = $"\"{WC3ExePath}\" -loadfile \"{MapFilePath}\"";
    }

    public void UpdateLabels(StormMPQArchive archive)
    {
        tbUnknownFileCount.Text = archive.UnknownFileCount.ToString();
        tbDiscoveredFileCount.Text = archive.GetDiscoveredFileNames().Count.ToString();
    }

    public void RequestGameRestart()
    {
        if (RestartGameRequested != null)
        {
            try
            {
                RestartGameRequested();
            }
            catch (Exception e)
            {
                System.Windows.MessageBox.Show("Unable to start WC3 process: " + e.Message);
            }
        }
    }

    private void btnQuit_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void btnRestartGame_Click(object sender, RoutedEventArgs e)
    {
        RequestGameRestart();
    }

    private void btnWC3ExePathBrowse_Click(object sender, RoutedEventArgs e)
    {
        var fdOpen = new Microsoft.Win32.OpenFileDialog { FileName = WC3ExePath, Filter = "Executable files (*.exe)|*.exe" };
        if (fdOpen.ShowDialog() == true && File.Exists(fdOpen.FileName))
        {
            WC3ExePath = fdOpen.FileName;
            UserSettings.WC3ExePath = fdOpen.FileName;
        }
    }

    private void tbWC3ExePath_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        UpdateLaunchCommand();
        if (File.Exists(tbWC3ExePath.Text))
        {
            UserSettings.WC3ExePath = tbWC3ExePath.Text;
        }
    }
}