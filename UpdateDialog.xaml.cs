using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace SKYEmulator
{
    public partial class UpdateDialog : Window
    {
        private readonly UpdateInfo _updateInfo;
        private string? _downloadedInstallerPath = null;
        private bool _isDownloading = false;

        public UpdateDialog(UpdateInfo updateInfo)
        {
            InitializeComponent();
            _updateInfo = updateInfo;
            LoadUpdateInfo();
            
            // Avvia download automatico in background
            _ = StartAutoDownloadAsync();
        }

        private void LoadUpdateInfo()
        {
            // Versione corrente → nuova versione
            var currentVersion = UpdateChecker.GetCurrentVersion();
            VersionText.Text = $"Versione {currentVersion} → {_updateInfo.Version}";

            // Titolo
            TitleText.Text = _updateInfo.Title;

            // Descrizione
            DescriptionText.Text = _updateInfo.Description;

            // Data rilascio
            ReleaseDateText.Text = $"📅 Rilasciato il: {_updateInfo.ReleaseDate}";

            // Changelog
            ChangeLogList.ItemsSource = _updateInfo.ChangeLog;

            // Tipo aggiornamento
            if (_updateInfo.Type == UpdateType.Mandatory)
            {
                // Aggiornamento OBBLIGATORIO
                UpdateTypeBadge.Background = new SolidColorBrush(Color.FromRgb(244, 67, 54)); // Rosso
                UpdateTypeText.Text = "⚠️ AGGIORNAMENTO OBBLIGATORIO";
                CancelButton.Content = "Esci dall'app";
                CancelButton.ToolTip = "L'applicazione verrà chiusa. Devi aggiornare per continuare.";
            }
            else
            {
                // Aggiornamento FACOLTATIVO
                UpdateTypeBadge.Background = new SolidColorBrush(Color.FromRgb(76, 175, 80)); // Verde
                UpdateTypeText.Text = "✅ AGGIORNAMENTO FACOLTATIVO";
                CancelButton.Content = "Più tardi";
                CancelButton.ToolTip = "Puoi aggiornare in seguito";
            }
        }

        private async Task StartAutoDownloadAsync()
        {
            try
            {
                _isDownloading = true;
                
                // Aggiorna UI: Mostra che sta scaricando
                Dispatcher.Invoke(() =>
                {
                    DownloadButton.Content = "⏳ Download in corso...";
                    DownloadButton.IsEnabled = false;
                });
                
                DebugWindow.AddDebugMessage($"📥 [UpdateDialog] Avvio download automatico: {_updateInfo.DownloadUrl}");
                
                // Progress callback per aggiornare la UI
                var progress = new Progress<int>(percentage =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        DownloadButton.Content = $"⏳ Download: {percentage}%";
                    });
                });
                
                // Scarica l'installer in background
                _downloadedInstallerPath = await AutoUpdateManager.DownloadUpdateAsync(_updateInfo.DownloadUrl, progress);
                
                _isDownloading = false;
                
                if (_downloadedInstallerPath != null)
                {
                    // Download completato!
                    DebugWindow.AddDebugMessage($"✅ [UpdateDialog] Download completato: {_downloadedInstallerPath}");
                    
                    Dispatcher.Invoke(() =>
                    {
                        DownloadButton.Content = "✅ Installa Ora";
                        DownloadButton.IsEnabled = true;
                        DownloadButton.Background = new SolidColorBrush(Color.FromRgb(76, 175, 80)); // Verde
                        
                        // Cambia tooltip
                        DownloadButton.ToolTip = "Chiudi l'app e installa l'aggiornamento";
                    });
                }
                else
                {
                    // Download fallito
                    DebugWindow.AddDebugMessage($"❌ [UpdateDialog] Download fallito");
                    
                    Dispatcher.Invoke(() =>
                    {
                        DownloadButton.Content = "❌ Download fallito - Riprova";
                        DownloadButton.IsEnabled = true;
                        DownloadButton.Background = new SolidColorBrush(Color.FromRgb(244, 67, 54)); // Rosso
                    });
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [UpdateDialog] Errore download: {ex.Message}");
                
                Dispatcher.Invoke(() =>
                {
                    DownloadButton.Content = "❌ Errore - Riprova";
                    DownloadButton.IsEnabled = true;
                });
            }
        }
        
        private async void DownloadButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_downloadedInstallerPath != null)
                {
                    // Installer già scaricato → INSTALLA ORA
                    DebugWindow.AddDebugMessage($"🚀 [UpdateDialog] Avvio installazione...");
                    
                    // Conferma installazione
                    var result = MessageBox.Show(
                        "L'aggiornamento è pronto per essere installato.\n\n" +
                        "SKY Emulator verrà chiuso, l'aggiornamento verrà installato automaticamente " +
                        "e l'applicazione si riaprirà con la nuova versione.\n\n" +
                        "Vuoi procedere ora?",
                        "Installa Aggiornamento",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question
                    );
                    
                    if (result == MessageBoxResult.Yes)
                    {
                        // Chiudi dialog e avvia installazione
                        DialogResult = true;
                        Close();
                        
                        // Installa e riavvia
                        AutoUpdateManager.InstallUpdateAndRestart(_downloadedInstallerPath);
                    }
                }
                else if (_isDownloading)
                {
                    // Ancora in download
                    MessageBox.Show(
                        "Download in corso... Attendi il completamento.",
                        "Download in corso",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
                else
                {
                    // Download fallito → Riprova
                    DebugWindow.AddDebugMessage($"🔄 [UpdateDialog] Riprovo download...");
                    await StartAutoDownloadAsync();
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [UpdateDialog] Errore click download: {ex.Message}");
                MessageBox.Show(
                    $"Errore durante l'installazione:\n{ex.Message}",
                    "Errore",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            if (_updateInfo.Type == UpdateType.Mandatory)
            {
                // Se obbligatorio, chiedi conferma prima di chiudere l'app
                var result = MessageBox.Show(
                    "Questo aggiornamento è obbligatorio per il corretto funzionamento.\n\n" +
                    "Sei sicuro di voler uscire dall'applicazione?",
                    "Aggiornamento Obbligatorio",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (result == MessageBoxResult.Yes)
                {
                    Application.Current.Shutdown();
                }
            }
            else
            {
                // Se facoltativo, chiudi solo il dialog ("Ricordamelo dopo")
                DebugWindow.AddDebugMessage($"⏰ [UpdateDialog] Utente ha scelto 'Ricordamelo dopo'");
                DialogResult = false;
                Close();
            }
        }
    }
}
