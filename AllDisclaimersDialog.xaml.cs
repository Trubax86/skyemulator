using System.Windows;

namespace SKYEmulator
{
    public partial class AllDisclaimersDialog : Window
    {
        public AllDisclaimersDialog()
        {
            InitializeComponent();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
