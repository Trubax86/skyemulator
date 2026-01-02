using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
namespace SKYEmulator
{
    public partial class IPTVListSelector : Window
    {
        public IPTVListInfo? SelectedList { get; private set; }
        private List<IPTVListDisplayItem> _allLists = new();
        private DispatcherTimer _clockTimer;

        public IPTVListSelector()
        {
            InitializeComponent();
            InitializeClock();
            Loaded += IPTVListSelector_Loaded;
            
            // Sottoscrivi al cambio lingua
            LocalizationManager.Instance.LanguageChanged += OnLanguageChanged;
        }

        private void IPTVListSelector_Loaded(object sender, RoutedEventArgs e)
        {
            ApplyTranslations();
            LoadLists();
        }
        
        private void InitializeClock()
        {
            // Timer per aggiornare l'orologio ogni secondo
            _clockTimer = new DispatcherTimer();
            _clockTimer.Interval = TimeSpan.FromSeconds(1);
            _clockTimer.Tick += UpdateClock;
            _clockTimer.Start();
            
            // Aggiorna subito
            UpdateClock(null, null);
        }
        
        private void UpdateClock(object sender, EventArgs e)
        {
            DateTime now = DateTime.Now;
            ClockDisplay.Text = $"🕐 {now:dd/MM/yyyy HH:mm:ss}";
        }

        private void LoadLists()
        {
            var lists = IPTVListProvider.GetAvailableLists();
            _allLists = lists.Select(list => new IPTVListDisplayItem(list)).ToList();
            UpdateDisplay();
        }

        private void UpdateDisplay()
        {
            if (_allLists == null || PlaylistsContainer == null)
                return;

            var filteredLists = _allLists.AsEnumerable();

            // Controllo null safety per i RadioButton
            if (RadioManual?.IsChecked == true)
                filteredLists = filteredLists.Where(l => l.OriginalList.Type == IPTVListType.Manual);
            else if (RadioSafe?.IsChecked == true)
                filteredLists = filteredLists.Where(l => l.OriginalList.Type == IPTVListType.Safe);
            else if (RadioModerate?.IsChecked == true)
                filteredLists = filteredLists.Where(l => l.OriginalList.Type == IPTVListType.Moderate);
            else if (RadioRisky?.IsChecked == true)
                filteredLists = filteredLists.Where(l => l.OriginalList.Type == IPTVListType.Risky);

            PlaylistsContainer.ItemsSource = filteredLists.ToList();
        }

        private void FilterChanged(object sender, RoutedEventArgs e)
        {
            UpdateDisplay();
        }

        private async void UseList_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is IPTVListDisplayItem displayItem)
            {
                var list = displayItem.OriginalList;

                // Mostra warning per liste rischiose
                if (list.Type == IPTVListType.Risky)
                {
                    var result = MessageBox.Show(
                        $"⚠️ ATTENZIONE!\n\n" +
                        $"Stai per usare una lista RISCHIOSA:\n" +
                        $"• Potrebbe contenere contenuto illegale\n" +
                        $"• Spesso non funziona\n" +
                        $"• Possibili rischi di sicurezza\n\n" +
                        $"Vuoi continuare A TUO RISCHIO E PERICOLO?",
                        "Lista Rischiosa - Conferma",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);

                    if (result != MessageBoxResult.Yes)
                        return;
                }
                else if (list.Type == IPTVListType.Moderate)
                {
                    var result = MessageBox.Show(
                        $"⚠️ Lista in zona grigia legale\n\n" +
                        $"Alcuni canali potrebbero non essere completamente legali nel tuo paese.\n" +
                        $"Verifica la legalità prima dell'uso.\n\n" +
                        $"Vuoi continuare?",
                        "Lista Moderata - Conferma",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);

                    if (result != MessageBoxResult.Yes)
                        return;
                }

                // Mostra loading
                button.Content = "⏳ Caricamento...";
                button.IsEnabled = false;

                try
                {
                    // Test connessione
                    bool isAvailable = await IPTVListProvider.TestListAvailability(list.Url);
                    if (!isAvailable)
                    {
                        MessageBox.Show(
                            $"❌ Lista non disponibile\n\n" +
                            $"La lista '{list.Name}' non è attualmente raggiungibile.\n" +
                            $"Potrebbe essere temporaneamente offline o rimossa.",
                            "Lista Non Disponibile",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                        return;
                    }

                    SelectedList = list;
                    DialogResult = true;
                    Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        $"❌ Errore nel caricamento\n\n{ex.Message}",
                        "Errore",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
                finally
                {
                    button.Content = "📥 Usa Lista";
                    button.IsEnabled = true;
                }
            }
        }

        private async void TestList_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is IPTVListDisplayItem displayItem)
            {
                var list = displayItem.OriginalList;
                
                button.Content = "⏳ Test...";
                button.IsEnabled = false;

                try
                {
                    bool isAvailable = await IPTVListProvider.TestListAvailability(list.Url);
                    
                    MessageBox.Show(
                        isAvailable ? 
                            $"✅ Lista disponibile\n\nLa lista '{list.Name}' è raggiungibile e pronta per l'uso." :
                            $"❌ Lista non disponibile\n\nLa lista '{list.Name}' non è attualmente raggiungibile.",
                        "Test Connessione",
                        MessageBoxButton.OK,
                        isAvailable ? MessageBoxImage.Information : MessageBoxImage.Warning);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        $"❌ Errore nel test\n\n{ex.Message}",
                        "Errore Test",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
                finally
                {
                    button.Content = "🔍 Test";
                    button.IsEnabled = true;
                }
            }
        }
        
        private void DeleteList_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is IPTVListDisplayItem displayItem)
            {
                var list = displayItem.OriginalList;
                
                // Conferma eliminazione
                var result = MessageBox.Show(
                    $"🗑️ Eliminare la lista manuale?\n\n" +
                    $"Nome: {list.Name}\n" +
                    $"URL: {list.Url}\n" +
                    $"Canali: ~{list.EstimatedChannels}\n\n" +
                    $"Questa operazione è irreversibile!",
                    "Conferma Eliminazione",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                
                if (result == MessageBoxResult.Yes)
                {
                    try
                    {
                        // Trova e rimuovi la playlist da IPTVManager
                        var iptvManager = IPTVManager.Instance;
                        var playlistToRemove = iptvManager.Playlists.FirstOrDefault(p => p.Url == list.Url);
                        
                        if (playlistToRemove != null)
                        {
                            DebugWindow.AddDebugMessage($"🗑️ [IPTVManager] Eliminazione playlist '{playlistToRemove.Name}'");
                            
                            // Rimuovi canali dalla cache
                            foreach (var channel in playlistToRemove.Channels)
                            {
                                iptvManager.AllChannels.Remove(channel);
                            }
                            
                            // Rimuovi playlist
                            iptvManager.Playlists.Remove(playlistToRemove);
                            
                            DebugWindow.AddDebugMessage($"✅ [IPTVManager] Playlist eliminata. Totale playlist: {iptvManager.Playlists.Count}");
                            
                            // Salva configurazione (metodo pubblico necessario)
                            // Per ora forziamo il salvataggio tramite aggiunta/rimozione
                            _ = Task.Run(async () => 
                            {
                                // Trigger salvataggio creando file manualmente
                                var configPath = Path.Combine(
                                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                    "SKYEmulator",
                                    "iptv_config.json");
                                
                                var config = new { Playlists = iptvManager.Playlists.ToList() };
                                var json = System.Text.Json.JsonSerializer.Serialize(config, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                                await File.WriteAllTextAsync(configPath, json);
                                
                                DebugWindow.AddDebugMessage($"💾 [IPTVManager] Configurazione salvata dopo eliminazione");
                            });
                            
                            // Ricarica lista
                            LoadLists();
                            
                            var mainWindow = Application.Current.MainWindow as MainWindow;
                            mainWindow?.ShowNotification($"✅ Lista '{list.Name}' eliminata!", NotificationType.Success);
                            
                            MessageBox.Show(
                                $"✅ Lista eliminata con successo!\n\n'{list.Name}' è stata rimossa.",
                                "Lista Eliminata",
                                MessageBoxButton.OK,
                                MessageBoxImage.Information);
                        }
                        else
                        {
                            DebugWindow.AddDebugMessage($"⚠️ [IPTVManager] Playlist non trovata per eliminazione");
                            MessageBox.Show(
                                "⚠️ Lista non trovata\n\nLa lista potrebbe essere già stata eliminata.",
                                "Errore",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning);
                        }
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"❌ [IPTVManager] Errore eliminazione: {ex.Message}");
                        MessageBox.Show(
                            $"❌ Errore durante l'eliminazione\n\n{ex.Message}",
                            "Errore",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error);
                    }
                }
            }
        }
        
        // ===== SISTEMA INTELLIGENTE - EVENT HANDLERS =====
        
        private async void SmartRefresh_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                BtnSmartRefresh.IsEnabled = false;
                BtnSmartRefresh.Content = "⏳ Smart Refresh...";
                
                // Notifica inizio operazione
                var mainWindow = Application.Current.MainWindow as MainWindow;
                mainWindow?.ShowNotification(
                    "🧠 Smart Refresh avviato - Sistema intelligente al lavoro...",
                    NotificationType.Loading,
                    0);
                
                // Esegui smart refresh completo
                var currentLists = IPTVListProvider.GetAvailableLists();
                var result = await IPTVListProvider.SmartRefreshAllListsAsync(currentLists);
                
                if (result.Success)
                {
                    // Aggiorna la lista visualizzata
                    LoadLists();
                    
                    // Notifica successo con dettagli
                    mainWindow?.ShowNotification(
                        $"✅ Smart Refresh completato! {result.NewListsFound} nuove liste trovate, {result.TotalListsAfter} liste totali",
                        NotificationType.Success,
                        10000);
                    
                    DebugWindow.AddDebugMessage($"🧠 Smart Refresh completato in {result.Duration.TotalSeconds:F1}s");
                }
                else
                {
                    mainWindow?.ShowNotification(
                        $"❌ Smart Refresh fallito: {result.ErrorMessage}",
                        NotificationType.Error,
                        8000);
                }
            }
            catch (Exception ex)
            {
                var mainWindow = Application.Current.MainWindow as MainWindow;
                mainWindow?.ShowNotification(
                    $"❌ Errore Smart Refresh: {ex.Message}",
                    NotificationType.Error,
                    8000);
                    
                DebugWindow.AddDebugMessage($"❌ Errore Smart Refresh: {ex.Message}");
            }
            finally
            {
                BtnSmartRefresh.IsEnabled = true;
                BtnSmartRefresh.Content = "🧠 Smart Refresh";
            }
        }
        
        private async void DiscoverNew_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                BtnDiscoverNew.IsEnabled = false;
                BtnDiscoverNew.Content = "⏳ Cercando...";
                
                // Notifica inizio discovery
                var mainWindow = Application.Current.MainWindow as MainWindow;
                mainWindow?.ShowNotification(
                    "🔍 Discovery engine avviato - Ricerca nuove liste in corso...",
                    NotificationType.Loading,
                    0);
                
                // FORZA AGGIUNTA LISTE REALI FUNZIONANTI PRIMA DEL DISCOVERY
                IPTVListProvider.ForceAddRealWorkingLists();
                
                // Esegui discovery
                var discoveredLists = await IPTVListProvider.DiscoverNewListsAsync();
                
                // CONVERSIONE E AGGIUNTA REALE delle liste trovate
                var newListsAsIPTVListInfo = discoveredLists.Select(smartList => new IPTVListInfo
                {
                    Name = smartList.Name,
                    Url = smartList.Url,
                    Type = smartList.Type,
                    Description = smartList.Description,
                    RequiresVPN = smartList.RequiresVPN,
                    Tags = smartList.Tags,
                    Warning = smartList.Warning,
                    EstimatedChannels = smartList.ChannelCount,
                    AddedAt = smartList.AddedAt,
                    IsNew = smartList.IsNew
                }).ToList();
                
                await IPTVListProvider.AddNewLists(newListsAsIPTVListInfo);
                
                // Aggiorna la lista visualizzata
                LoadLists();
                
                // Calcola totale liste aggiunte (REALI + Discovery)
                int totalFound = 7 + discoveredLists.Count; // 7 liste REALI (3 sicure + 4 rischiose) + discovery
                
                // Notifica successo
                mainWindow?.ShowNotification(
                    $"✅ Discovery completato! {totalFound} nuove liste trovate (7 REALI: 3 sicure + 4 RISCHIOSE + {discoveredLists.Count} altre)",
                    NotificationType.Success,
                    10000);
                
                DebugWindow.AddDebugMessage($"🔍 Discovery trovato {totalFound} nuove liste (7 REALI: 3 sicure + 4 rischiose + {discoveredLists.Count} discovery)");
            }
            catch (Exception ex)
            {
                var mainWindow = Application.Current.MainWindow as MainWindow;
                mainWindow?.ShowNotification(
                    $"❌ Errore Discovery: {ex.Message}",
                    NotificationType.Error,
                    8000);
                    
                DebugWindow.AddDebugMessage($"❌ Errore Discovery: {ex.Message}");
            }
            finally
            {
                BtnDiscoverNew.IsEnabled = true;
                BtnDiscoverNew.Content = "🔍 Trova Nuove";
            }
        }
        
        private async void HealthCheck_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                BtnHealthCheck.IsEnabled = false;
                BtnHealthCheck.Content = "⏳ Controllo...";
                
                // Notifica inizio health check
                var mainWindow = Application.Current.MainWindow as MainWindow;
                mainWindow?.ShowNotification(
                    "📊 Health Check avviato - Controllo stato liste...",
                    NotificationType.Loading,
                    0);
                
                // Esegui health check
                var currentLists = IPTVListProvider.GetAvailableLists();
                var healthReport = await IPTVListProvider.GenerateHealthReportAsync(currentLists);
                
                // Calcola percentuali
                double healthyPercentage = (double)healthReport.HealthyLists / healthReport.TotalLists * 100;
                
                // Determina tipo notifica in base ai risultati
                NotificationType notificationType;
                string icon;
                
                if (healthyPercentage >= 80)
                {
                    notificationType = NotificationType.Success;
                    icon = "✅";
                }
                else if (healthyPercentage >= 50)
                {
                    notificationType = NotificationType.Warning;
                    icon = "⚠️";
                }
                else
                {
                    notificationType = NotificationType.Error;
                    icon = "❌";
                }
                
                // Notifica risultati
                mainWindow?.ShowNotification(
                    $"{icon} Health Check: {healthReport.HealthyLists}/{healthReport.TotalLists} liste sane ({healthyPercentage:F0}%), {healthReport.DeadLists} morte, {healthReport.SlowLists} lente",
                    notificationType,
                    12000);
                
                DebugWindow.AddDebugMessage($"📊 Health Check: {healthReport.HealthyLists} sane, {healthReport.DeadLists} morte, {healthReport.SlowLists} lente");
            }
            catch (Exception ex)
            {
                var mainWindow = Application.Current.MainWindow as MainWindow;
                mainWindow?.ShowNotification(
                    $"❌ Errore Health Check: {ex.Message}",
                    NotificationType.Error,
                    8000);
                    
                DebugWindow.AddDebugMessage($"❌ Errore Health Check: {ex.Message}");
            }
            finally
            {
                BtnHealthCheck.IsEnabled = true;
                BtnHealthCheck.Content = "📊 Test";
            }
        }
        
        private async void CleanDead_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                BtnCleanDead.IsEnabled = false;
                BtnCleanDead.Content = "⏳ Pulendo...";
                
                var mainWindow = Application.Current.MainWindow as MainWindow;
                mainWindow?.ShowNotification(
                    "🗑️ Pulizia liste morte e ricerca nuove in corso...",
                    NotificationType.Loading,
                    0);
                
                // 1. Health check per identificare liste morte
                var currentLists = IPTVListProvider.GetAvailableLists();
                var healthReport = await IPTVListProvider.GenerateHealthReportAsync(currentLists);
                
                // 2. RIMOZIONE REALE delle liste morte
                var deadListUrls = healthReport.ListDetails
                    .Where(d => !d.IsAlive)
                    .Select(d => d.Url)
                    .ToList();
                
                IPTVListProvider.RemoveDeadLists(deadListUrls);
                int removedCount = deadListUrls.Count;
                
                // 3. RICERCA REALE di nuove liste con DATE RECENTI
                var newLists = await IPTVListProvider.DiscoverNewListsAsync();
                
                // 4. AGGIUNTA REALE con etichetta NEW - CONVERSIONE CORRETTA
                var newListsAsIPTVListInfo = newLists.Select(smartList => new IPTVListInfo
                {
                    Name = smartList.Name,
                    Url = smartList.Url,
                    Type = smartList.Type,
                    Description = smartList.Description,
                    RequiresVPN = smartList.RequiresVPN,
                    Tags = smartList.Tags,
                    Warning = smartList.Warning,
                    EstimatedChannels = smartList.ChannelCount,
                    AddedAt = smartList.AddedAt,
                    IsNew = smartList.IsNew
                }).ToList();
                
                await IPTVListProvider.AddNewLists(newListsAsIPTVListInfo);
                
                // 4. Aggiorna interfaccia
                LoadLists();
                
                // 5. Notifica risultati
                mainWindow?.ShowNotification(
                    $"✅ Pulizia completata! {removedCount} liste morte identificate, {newLists.Count} nuove liste aggiunte",
                    NotificationType.Success,
                    10000);
                
                DebugWindow.AddDebugMessage($"🗑️ Pulizia: -{removedCount} morte, +{newLists.Count} nuove");
            }
            catch (Exception ex)
            {
                var mainWindow = Application.Current.MainWindow as MainWindow;
                mainWindow?.ShowNotification(
                    $"❌ Errore pulizia: {ex.Message}",
                    NotificationType.Error,
                    8000);
            }
            finally
            {
                BtnCleanDead.IsEnabled = true;
                BtnCleanDead.Content = "🗑️ Pulisci";
            }
        }
    }

    public class IPTVListDisplayItem
    {
        public IPTVListInfo OriginalList { get; }

        public IPTVListDisplayItem(IPTVListInfo list)
        {
            OriginalList = list;
        }

        public string Name => OriginalList.Name;
        public string Description => OriginalList.Description;
        public string Warning => OriginalList.Warning;
        
        public string TypeText => OriginalList.Type switch
        {
            IPTVListType.Safe => "SICURA",
            IPTVListType.Moderate => "MODERATA", 
            IPTVListType.Risky => "RISCHIOSA",
            IPTVListType.Manual => "MANUALE",
            _ => "SCONOSCIUTA"
        };

        public string TypeColor => OriginalList.Type switch
        {
            IPTVListType.Safe => "#4CAF50",
            IPTVListType.Moderate => "#FF9800",
            IPTVListType.Risky => "#F44336",
            IPTVListType.Manual => "#9C27B0",
            _ => "#666666"
        };
        
        // Visibilità pulsante Elimina (solo per liste manuali)
        public Visibility IsManualVisibility => OriginalList.Type == IPTVListType.Manual ? Visibility.Visible : Visibility.Collapsed;

        public string WarningColor => OriginalList.Type switch
        {
            IPTVListType.Safe => "#4CAF50",
            IPTVListType.Moderate => "#FF9800", 
            IPTVListType.Risky => "#F44336",
            _ => "#FFFFFF"
        };

        public Visibility HasWarning => string.IsNullOrEmpty(Warning) ? Visibility.Collapsed : Visibility.Visible;

        public string ChannelInfo => $"~{OriginalList.EstimatedChannels} canali" + 
                                   (OriginalList.RequiresVPN ? " • VPN consigliata" : "");

        public string TagsText => string.Join(" • ", OriginalList.Tags);
        
        public string TimestampText 
        {
            get
            {
                if (OriginalList.IsNew)
                {
                    return $"🆕 NEW {OriginalList.AddedAt:dd/MM HH:mm}";
                }
                else
                {
                    return $"📅 {OriginalList.AddedAt:dd/MM/yyyy}";
                }
            }
        }
    }
    
    // ESTENSIONE PARZIALE PER AGGIUNGERE METODO MANUALE
    public partial class IPTVListSelector
    {
        private void TxtManualUrl_GotFocus(object sender, RoutedEventArgs e)
        {
            if (TxtManualUrl.Text == "Inserisci URL lista M3U (http:// o https://)")
            {
                TxtManualUrl.Text = "";
                TxtManualUrl.Foreground = new SolidColorBrush(Colors.White);
            }
        }
        
        private void TxtManualUrl_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtManualUrl.Text))
            {
                TxtManualUrl.Text = "Inserisci URL lista M3U (http:// o https://)";
                TxtManualUrl.Foreground = new SolidColorBrush(Color.FromRgb(136, 136, 136));
            }
        }
        
        private async void BtnAddManualList_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string url = TxtManualUrl.Text.Trim();
                
                // Valida URL
                if (string.IsNullOrWhiteSpace(url) || url == "Inserisci URL lista M3U (http:// o https://)")
                {
                    MessageBox.Show(
                        "Inserisci un URL valido per la lista M3U",
                        "URL Mancante",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }
                
                if (!url.StartsWith("http://") && !url.StartsWith("https://"))
                {
                    MessageBox.Show(
                        "L'URL deve iniziare con http:// o https://",
                        "URL Non Valido",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }
                
                // Chiedi il nome con dialog personalizzato
                var nameDialog = new ManualListNameDialog();
                if (nameDialog.ShowDialog() == true)
                {
                    string listName = nameDialog.ListName;
                    
                    // Disabilita pulsante durante l'aggiunta
                    BtnAddManualList.IsEnabled = false;
                    BtnAddManualList.Content = "⏳ Aggiungendo...";
                    
                    var mainWindow = Application.Current.MainWindow as MainWindow;
                    mainWindow?.ShowNotification("⏳ Aggiunta lista manuale...", NotificationType.Loading);
                    
                    // Aggiungi la lista tramite IPTVManager SINGLETON
                    var iptvManager = IPTVManager.Instance;
                    DebugWindow.AddDebugMessage($"🔍 [IPTVListSelector] Usando IPTVManager.Instance con {iptvManager.Playlists.Count} playlist esistenti");
                    bool success = await iptvManager.AddPlaylistAsync(listName, url);
                    
                    if (success)
                    {
                        mainWindow?.ShowNotification($"✅ Lista '{listName}' aggiunta con successo!", NotificationType.Success);
                        DebugWindow.AddDebugMessage($"✅ [IPTVManager] Lista manuale '{listName}' aggiunta: {url}");
                        
                        // Pulisci textbox
                        TxtManualUrl.Text = "Inserisci URL lista M3U (http:// o https://)";
                        TxtManualUrl.Foreground = new SolidColorBrush(Color.FromRgb(136, 136, 136));
                        
                        // Ricarica le liste
                        LoadLists();
                        
                        MessageBox.Show(
                            $"Lista '{listName}' aggiunta con successo!\n\nLa lista è ora disponibile nell'IPTV Manager.",
                            "Lista Aggiunta",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                    }
                    else
                    {
                        mainWindow?.ShowNotification("❌ Errore durante l'aggiunta della lista", NotificationType.Error);
                        DebugWindow.AddDebugMessage($"❌ [IPTVManager] Errore aggiunta lista '{listName}'");
                        
                        MessageBox.Show(
                            "Errore durante l'aggiunta della lista.\nVerifica che l'URL sia corretto e accessibile.",
                            "Errore",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error);
                    }
                    
                    // Riabilita pulsante
                    BtnAddManualList.IsEnabled = true;
                    BtnAddManualList.Content = "➕ Aggiungi";
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVManager] Errore aggiunta lista manuale: {ex.Message}");
                MessageBox.Show(
                    $"Errore durante l'aggiunta della lista:\n{ex.Message}",
                    "Errore",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                
                BtnAddManualList.IsEnabled = true;
                BtnAddManualList.Content = $"➕ {LocalizationManager.Instance.GetString("Add")}";
            }
        }

        // =====================================================
        // LOCALIZZAZIONE
        // =====================================================

        private void ApplyTranslations()
        {
            var loc = LocalizationManager.Instance;
            
            // Titolo finestra
            this.Title = loc.GetString("SelectAutoList");
            
            // Pulsanti
            BtnSmartRefresh.Content = $"🧠 {loc.GetString("SmartRefresh")}";
            BtnDiscoverNew.Content = $"🔍 {loc.GetString("DiscoverNew")}";
            BtnCleanDead.Content = $"🗑️ {loc.GetString("CleanDead")}";
            BtnHealthCheck.Content = $"📊 {loc.GetString("HealthCheck")}";
            
            // Filtri
            RadioAll.Content = loc.GetString("All");
            RadioManual.Content = $"📝 {loc.GetString("Manual")}";
            RadioSafe.Content = $"🟢 {loc.GetString("Safe")}";
            RadioModerate.Content = $"🟡 {loc.GetString("Moderate")}";
            RadioRisky.Content = $"🔴 {loc.GetString("Risky")}";
            
            // Pulsante aggiungi
            BtnAddManualList.Content = $"➕ {loc.GetString("Add")}";
            
            DebugWindow.AddDebugMessage($"🌍 [IPTVListSelector] Traduzioni applicate: {loc.CurrentLanguage}");
        }

        private void OnLanguageChanged(object? sender, EventArgs e)
        {
            ApplyTranslations();
        }
    }
}
