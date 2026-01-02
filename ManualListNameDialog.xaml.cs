using System.Windows;

namespace SKYEmulator
{
    public partial class ManualListNameDialog : Window
    {
        public string ListName { get; private set; } = "";

        public ManualListNameDialog()
        {
            InitializeComponent();
        }

        private void TxtListName_GotFocus(object sender, RoutedEventArgs e)
        {
            if (TxtListName.Text == "La Mia Lista IPTV")
            {
                TxtListName.SelectAll();
            }
        }

        private void TxtListName_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtListName.Text))
            {
                TxtListName.Text = "La Mia Lista IPTV";
            }
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            string name = TxtListName.Text.Trim();
            
            if (string.IsNullOrWhiteSpace(name) || name == "La Mia Lista IPTV")
            {
                MessageBox.Show(
                    "Inserisci un nome valido per la lista",
                    "Nome Mancante",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            ListName = name;
            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
