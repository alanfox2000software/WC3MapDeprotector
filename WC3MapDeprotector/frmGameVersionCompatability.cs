using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Documents;

namespace WC3MapDeprotector
{
    public partial class frmGameVersionCompatability : Window
    {
        public frmGameVersionCompatability()
        {
            InitializeComponent();
            WindowUITracker.Tracker.Track(this);
        }

        protected void frmDisclaimer_Load(object sender, RoutedEventArgs e)
        {
            using var stream = File.OpenRead(Path.Combine(Utils.ExeFolderPath, "RuntimeDependencies", "GameVersionCompatability.rtf"));
            new TextRange(rtbExplanation.Document.ContentStart, rtbExplanation.Document.ContentEnd).Load(stream, System.Windows.DataFormats.Rtf);
        }

        private void rtbExplanation_MouseUp(object sender, MouseButtonEventArgs e)
        {
            var position = rtbExplanation.GetPositionFromPoint(e.GetPosition(rtbExplanation), true);
            if (position == null) return;
            var range = new TextRange(rtbExplanation.Document.ContentStart, position);
            var text = range.Text;
            var match = System.Text.RegularExpressions.Regex.Match(text, @"https?://[^\s\r\n]+$");
            if (match.Success)
                Process.Start(new ProcessStartInfo(match.Value) { UseShellExecute = true });
        }
    }
}
