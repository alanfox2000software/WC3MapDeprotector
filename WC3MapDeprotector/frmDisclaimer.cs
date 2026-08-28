using System.Diagnostics;
using System.Windows;
using System.Windows.Documents;

namespace WC3MapDeprotector
{
    public partial class frmDisclaimer : Window
    {
        public frmDisclaimer()
        {
            InitializeComponent();
            WindowUITracker.Tracker.Track(this);
        }

        protected void frmDisclaimer_Load(object sender, RoutedEventArgs e)
        {
            using var stream = File.OpenRead(Path.Combine(Utils.ExeFolderPath, "RuntimeDependencies", "Disclaimer.rtf"));
            new TextRange(rtbDisclaimer.Document.ContentStart, rtbDisclaimer.Document.ContentEnd).Load(stream, System.Windows.DataFormats.Rtf);
        }

        protected void btnEasterEgg_Click(object sender, EventArgs e)
        {
            Process.Start(new ProcessStartInfo("https://www.imdb.com/title/tt0113957") { UseShellExecute = true });
        }

        private void btnOkay_Click(object sender, RoutedEventArgs e) => DialogResult = true;

        private void btnCancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
    }
}
