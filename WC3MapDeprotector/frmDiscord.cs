using System.Windows;

namespace WC3MapDeprotector
{
    public partial class frmDiscord : Window
    {
        public frmDiscord()
        {
            InitializeComponent();
        }

        private void frmDiscord_Load(object sender, RoutedEventArgs e)
        {
            tbUserName.SelectAll();
        }
    }
}
