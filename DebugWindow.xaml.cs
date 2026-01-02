using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace SKYEmulator
{
    public partial class DebugWindow : Window
    {
        private static DebugWindow? _instance;

        public DebugWindow()
        {
            InitializeComponent();
            _instance = this;
            AddMessage("🔍 Debug Console avviata");
            AddMessage("📋 Pronta per monitorare il caricamento liste IPTV");
        }

        public static void ShowDebugWindow()
        {
            if (_instance == null || !_instance.IsLoaded)
            {
                _instance = new DebugWindow();
            }
            _instance.Show();
            _instance.Activate();
        }

        public static void AddDebugMessage(string message)
        {
            if (_instance != null)
            {
                _instance.AddMessage(message);
            }
        }

        public void AddMessage(string message)
        {
            Dispatcher.Invoke(() =>
            {
                var timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
                var formattedMessage = $"[{timestamp}] {message}";
                
                if (DebugTextBox.Text.Length > 0)
                    DebugTextBox.Text += "\n";
                
                DebugTextBox.Text += formattedMessage;
                
                // Auto-scroll to bottom
                DebugScrollViewer.ScrollToEnd();
            });
        }
        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            DebugTextBox.Text = "";
            AddMessage("🗑️ Console pulita");
        }

        private async void BtnTest_Click(object sender, RoutedEventArgs e)
        {
            AddMessage("🧪 Test Lista Demo avviato...");
            
            try
            {
                // Test download
                var content = await IPTVListProvider.DownloadPlaylist("test://demo");
                AddMessage($"✅ Download riuscito: {content.Length} caratteri");
                AddMessage($"📄 Contenuto: {content.Substring(0, Math.Min(100, content.Length))}...");
                
                // Test parsing
                if (Application.Current.MainWindow is MainWindow mainWindow)
                {
                    var iptvManager = mainWindow.GetIPTVManager();
                    if (iptvManager != null)
                    {
                        AddMessage("✅ IPTVManager ottenuto dal MainWindow");
                        
                        var initialCount = iptvManager.AllChannels.Count;
                        AddMessage($"📊 Canali prima del caricamento: {initialCount}");
                        
                        iptvManager.LoadFromContent(content, "Test Lista Demo");
                        
                        var finalCount = iptvManager.AllChannels.Count;
                        AddMessage($"📊 Canali dopo il caricamento: {finalCount}");
                        AddMessage($"📈 Canali aggiunti: {finalCount - initialCount}");
                        
                        if (finalCount > initialCount)
                        {
                            AddMessage("✅ Canali caricati correttamente!");
                            AddMessage("🔄 Aggiornamento sidebar...");
                            mainWindow.HomePageControl.UpdateIPTVSidebar();
                            AddMessage("✅ Sidebar aggiornata");
                        }
                        else
                        {
                            AddMessage("❌ Nessun canale è stato aggiunto!");
                        }
                    }
                    else
                    {
                        AddMessage("❌ IPTVManager è null nel MainWindow!");
                    }
                }
                else
                {
                    AddMessage("❌ MainWindow non trovato!");
                }
            }
            catch (Exception ex)
            {
                AddMessage($"❌ Errore nel test: {ex.Message}");
            }
        }

        private void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            AddMessage("🔄 Forzatura aggiornamento sidebar...");
            
            if (Application.Current.MainWindow is MainWindow mainWindow)
            {
                var iptvManager = mainWindow.GetIPTVManager();
                if (iptvManager != null)
                {
                    AddMessage($"📊 Canali attuali: {iptvManager.AllChannels.Count}");
                    AddMessage($"📁 Gruppi attuali: {iptvManager.GetGroups().Count}");
                    
                    mainWindow.HomePageControl.UpdateIPTVSidebar();
                    AddMessage("✅ UpdateIPTVSidebar chiamato");
                }
                else
                {
                    AddMessage("❌ IPTVManager è null!");
                }
            }
            else
            {
                AddMessage("❌ MainWindow non trovato!");
            }
        }

        private void BtnCopy_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var debugContent = DebugTextBox.Text;
                if (!string.IsNullOrEmpty(debugContent))
                {
                    Clipboard.SetText(debugContent);
                    AddMessage("📋 [Debug] Tutto il contenuto copiato negli appunti!");
                }
                else
                {
                    AddMessage("⚠️ [Debug] Nessun contenuto da copiare");
                }
            }
            catch (Exception ex)
            {
                AddMessage($"❌ [Debug] Errore copia: {ex.Message}");
            }
        }

        private void BtnCopyLast_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var debugContent = DebugTextBox.Text;
                if (!string.IsNullOrEmpty(debugContent))
                {
                    var lines = debugContent.Split('\n');
                    var lastLines = lines.TakeLast(20).ToArray();
                    var lastContent = string.Join("\n", lastLines);
                    
                    Clipboard.SetText(lastContent);
                    AddMessage($"📄 [Debug] Ultimi {lastLines.Length} messaggi copiati negli appunti!");
                }
                else
                {
                    AddMessage("⚠️ [Debug] Nessun contenuto da copiare");
                }
            }
            catch (Exception ex)
            {
                AddMessage($"❌ [Debug] Errore copia ultimi: {ex.Message}");
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Hide();
        }

        protected override void OnClosed(EventArgs e)
        {
            _instance = null;
            base.OnClosed(e);
        }
    }
}
