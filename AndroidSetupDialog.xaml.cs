using System;
using System.Threading.Tasks;
using System.Windows;

namespace SKYEmulator
{
    public partial class AndroidSetupDialog : Window
    {
        private AndroidSDKInstaller installer;
        private bool installationCompleted = false;

        public bool InstallationSuccessful { get; private set; } = false;

        public AndroidSetupDialog()
        {
            InitializeComponent();
            
            installer = new AndroidSDKInstaller(
                onProgress: UpdateStatus,
                onPercent: UpdatePercent
            );

            // Mostra spazio disponibile
            TxtSpaceRequired.Text = $"• {installer.GetRequiredSpace()} spazio disco richiesto";
            TxtSpaceAvailable.Text = $"• Spazio disponibile: {installer.GetAvailableSpace()}";
        }

        // 🚀 AVVIA INSTALLAZIONE
        private async void BtnInstall_Click(object sender, RoutedEventArgs e)
        {
            // Nascondi welcome, mostra install
            WelcomePanel.Visibility = Visibility.Collapsed;
            InstallPanel.Visibility = Visibility.Visible;
            
            // Disabilita pulsanti
            BtnInstall.IsEnabled = false;
            BtnSkip.IsEnabled = false;

            // Avvia installazione Android SDK
            var success = await installer.InstallAndroidSDK();

            if (success)
            {
                // Mostra schermata completato
                InstallPanel.Visibility = Visibility.Collapsed;
                CompletedPanel.Visibility = Visibility.Visible;
                
                BtnClose.Visibility = Visibility.Visible;
                BtnSkip.Visibility = Visibility.Collapsed;
                
                installationCompleted = true;
                InstallationSuccessful = true;
            }
            else
            {
                // Mostra schermata errore
                InstallPanel.Visibility = Visibility.Collapsed;
                ErrorPanel.Visibility = Visibility.Visible;
                
                BtnRetry.Visibility = Visibility.Visible;
                BtnSkip.Visibility = Visibility.Visible;
                BtnSkip.Content = "❌ Chiudi";
            }
        }

        // ⏭️ SALTA INSTALLAZIONE
        private void BtnSkip_Click(object sender, RoutedEventArgs e)
        {
            // Se il pulsante dice "Chiudi", chiudi direttamente
            if (BtnSkip.Content.ToString().Contains("Chiudi"))
            {
                InstallationSuccessful = false;
                DialogResult = false;
                Close();
                return;
            }
            
            // Altrimenti mostra conferma per saltare
            var result = MessageBox.Show(
                "Saltando l'installazione, le funzionalità Android non saranno disponibili.\n\n" +
                "Potrai installare Android SDK in seguito dalle impostazioni.\n\n" +
                "Vuoi continuare senza Android?",
                "Conferma",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question
            );

            if (result == MessageBoxResult.Yes)
            {
                InstallationSuccessful = false;
                DialogResult = false;
                Close();
            }
        }

        // ✅ CHIUDI DIALOG
        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }

        // 🔄 RIPROVA INSTALLAZIONE
        private async void BtnRetry_Click(object sender, RoutedEventArgs e)
        {
            // Torna a schermata installazione
            ErrorPanel.Visibility = Visibility.Collapsed;
            InstallPanel.Visibility = Visibility.Visible;
            
            BtnRetry.Visibility = Visibility.Collapsed;
            BtnSkip.Content = "⏭️ Salta";

            // Reset progress
            ProgressBar.Value = 0;
            TxtInstallPercent.Text = "0%";
            TxtInstallStatus.Text = "Preparazione...";

            // Riprova installazione
            var success = await installer.InstallAndroidSDK();

            if (success)
            {
                InstallPanel.Visibility = Visibility.Collapsed;
                CompletedPanel.Visibility = Visibility.Visible;
                BtnClose.Visibility = Visibility.Visible;
                BtnSkip.Visibility = Visibility.Collapsed;
                installationCompleted = true;
                InstallationSuccessful = true;
            }
            else
            {
                InstallPanel.Visibility = Visibility.Collapsed;
                ErrorPanel.Visibility = Visibility.Visible;
                BtnRetry.Visibility = Visibility.Visible;
                BtnSkip.Content = "❌ Chiudi";
            }
        }

        // 📊 AGGIORNA STATUS
        private void UpdateStatus(string message)
        {
            Dispatcher.Invoke(() =>
            {
                TxtInstallStatus.Text = message;
                
                if (message.Contains("❌"))
                {
                    TxtErrorMessage.Text = message;
                }
            });
        }

        // 📊 AGGIORNA PERCENTUALE
        private void UpdatePercent(int percent)
        {
            Dispatcher.Invoke(() =>
            {
                ProgressBar.Value = percent;
                TxtInstallPercent.Text = $"{percent}%";
            });
        }

        // ❌ PREVIENI CHIUSURA DURANTE INSTALLAZIONE
        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (InstallPanel.Visibility == Visibility.Visible && !installationCompleted)
            {
                var result = MessageBox.Show(
                    "L'installazione è in corso. Chiudere ora potrebbe corrompere i file.\n\n" +
                    "Sei sicuro di voler interrompere?",
                    "Attenzione",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (result == MessageBoxResult.No)
                {
                    e.Cancel = true;
                }
            }

            base.OnClosing(e);
        }
    }
}
