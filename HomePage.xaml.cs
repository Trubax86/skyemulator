using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace SKYEmulator
{
    public partial class HomePage : UserControl
    {
        private IPTVManager? _iptvManager;
        private WebView2? _attachedSharedPlayer;
        private CinemaChatWindow? _cinemaChatWindow;
        private MainWindow? _mainWindow;
        
        public event EventHandler<string>? NavigateRequested;

        public HomePage()
        {
            InitializeComponent();
            Loaded += HomePage_Loaded;
            
            // Carica e mostra il nome utente
            UpdateUserNameDisplay();
            LoadApps(); // Carica app dinamicamente
            
            // Sottoscrivi al cambio lingua
            LocalizationManager.Instance.LanguageChanged += OnLanguageChanged;
        }
        
        /// <summary>
        /// Aggiorna la visualizzazione del nome utente
        /// </summary>
        public void UpdateUserNameDisplay(string? newUserName = null)
        {
            try
            {
                var userName = newUserName ?? WelcomeDialog.LoadUserName();
                if (string.IsNullOrWhiteSpace(userName) || userName == "Utente")
                {
                    userName = "Clicca per impostare nome";
                }
                
                // Trova il TextBlock nel template del pulsante
                BtnUserName.ApplyTemplate();
                if (BtnUserName.Template?.FindName("TxtUserNameDisplay", BtnUserName) is TextBlock txtDisplay)
                {
                    txtDisplay.Text = userName;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [HomePage] Errore aggiornamento nome utente: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Gestisce il click sul nome utente
        /// </summary>
        private void BtnUserName_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Usa il tema SkyEmulator per HomePage (cambio nome)
                var welcomeDialog = new WelcomeDialog(DialogTheme.SkyEmulator, false);
                welcomeDialog.Owner = Application.Current.MainWindow;
                
                if (welcomeDialog.ShowDialog() == true)
                {
                    var newUserName = welcomeDialog.UserName;
                    if (!string.IsNullOrWhiteSpace(newUserName) && newUserName != "Utente")
                    {
                        var mainWindow = Application.Current.MainWindow as MainWindow;
                        mainWindow?.UpdateUserNameEverywhere(newUserName);
                    }
                }
                
                // Aggiorna la visualizzazione dopo il cambio
                UpdateUserNameDisplay();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [HomePage] Errore click nome utente: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Gestisce il click su "Cambia Nome Utente" nel menu opzioni
        /// </summary>
        private void BtnChangeUserName_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Nascondi il menu
                OptionsMenuPopup.Visibility = Visibility.Collapsed;
                
                // Usa il tema SkyEmulator per HomePage (cambio nome)
                var welcomeDialog = new WelcomeDialog(DialogTheme.SkyEmulator, false);
                welcomeDialog.Owner = Application.Current.MainWindow;
                
                if (welcomeDialog.ShowDialog() == true)
                {
                    var newUserName = welcomeDialog.UserName;
                    if (!string.IsNullOrWhiteSpace(newUserName) && newUserName != "Utente")
                    {
                        var mainWindow = Application.Current.MainWindow as MainWindow;
                        mainWindow?.UpdateUserNameEverywhere(newUserName);
                    }
                }
                
                // Aggiorna la visualizzazione dopo il cambio
                UpdateUserNameDisplay();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [HomePage] Errore cambio nome dal menu: {ex.Message}");
            }
        }

        private void HomePage_Loaded(object sender, RoutedEventArgs e)
        {
            ApplyTranslations();
            // Ottieni riferimento all'IPTVManager dal MainWindow
            if (Application.Current.MainWindow is MainWindow mainWindow)
            {
                _iptvManager = mainWindow.GetIPTVManager();
                System.Diagnostics.Debug.WriteLine($"HomePage: IPTVManager ottenuto: {_iptvManager != null}");
                if (_iptvManager != null)
                {
                    System.Diagnostics.Debug.WriteLine($"HomePage: Canali attuali: {_iptvManager.AllChannels.Count}");
                }
            }
            else
            {
                System.Diagnostics.Debug.WriteLine("HomePage: MainWindow non trovato!");
            }
        }

        public void UpdateIPTVSidebar()
        {
            // FORZA SINCRONIZZAZIONE: Ottieni sempre l'IPTVManager fresco dal MainWindow
            if (Application.Current.MainWindow is MainWindow mainWindow)
            {
                _iptvManager = mainWindow.GetIPTVManager();
                DebugWindow.AddDebugMessage($"🔄 [HomePage] IPTVManager sincronizzato: {_iptvManager?.AllChannels.Count ?? 0} canali");
            }
            
            System.Diagnostics.Debug.WriteLine($"UpdateIPTVSidebar chiamato, IPTVManager: {_iptvManager != null}");
            if (_iptvManager != null)
            {
                var channelCount = _iptvManager.AllChannels.Count;
                var groupCount = _iptvManager.GetGroups().Count;
                System.Diagnostics.Debug.WriteLine($"UpdateIPTVSidebar: {channelCount} canali, {groupCount} gruppi");
                
                IPTVStatsChannels.Text = $"{channelCount} canali disponibili";
                IPTVStatsGroups.Text = $"{groupCount} categorie";
                
                // Aggiorna nome lista corrente
                if (_iptvManager.Playlists.Count > 0)
                {
                    var lastPlaylist = _iptvManager.Playlists.Last();
                    IPTVCurrentList.Text = $"📡 {lastPlaylist.Name}";
                    DebugWindow.AddDebugMessage($"🔄 [HomePage] Lista corrente aggiornata: {lastPlaylist.Name}");
                }
                else
                {
                    IPTVCurrentList.Text = "Nessuna lista caricata";
                }
                
                // Mostra ultimo canale guardato se disponibile
                ShowLastWatchedChannel();
            }
            else
            {
                HideIPTVPreview();
            }
        }

        private void ShowLastWatchedChannel()
        {
            try
            {
                var lastChannelName = Properties.Settings.Default.LastChannelName;
                
                if (!string.IsNullOrEmpty(lastChannelName))
                {
                    // Cerca il canale nelle liste caricate
                    var channel = _iptvManager?.AllChannels.FirstOrDefault(c => c.Name == lastChannelName);
                    
                    if (channel != null)
                    {
                        ShowIPTVPreview(channel);
                    }
                    else
                    {
                        // Canale non più disponibile, mostra placeholder
                        HideIPTVPreview();
                    }
                }
                else
                {
                    HideIPTVPreview();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Errore caricamento ultimo canale: {ex.Message}");
                HideIPTVPreview();
            }
        }

        private void ShowIPTVPreview(IPTVChannel channel)
        {
            NoIPTVPlaceholder.Visibility = Visibility.Collapsed;
            IPTVPreviewActive.Visibility = Visibility.Visible;
            
            CurrentChannelName.Text = channel.Name;
            CurrentChannelGroup.Text = channel.Group ?? "Senza categoria";
        }

        private void HideIPTVPreview()
        {
            NoIPTVPlaceholder.Visibility = Visibility.Visible;
            IPTVPreviewActive.Visibility = Visibility.Collapsed;
        }

        // Eventi piattaforme streaming
        private void BtnNetflixHome_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke(this, "https://www.netflix.com/");
        }

        private void BtnPrimeHome_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke(this, "https://www.primevideo.com/");
        }

        private void BtnDisneyHome_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke(this, "https://www.disneyplus.com/");
        }

        private void BtnRaiPlayHome_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke(this, "https://www.raiplay.it/");
        }

        private void BtnMediasetHome_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke(this, "https://www.mediasetinfinity.mediaset.it/");
        }

        private void BtnDiscoveryHome_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke(this, "https://www.discoveryplus.com/");
        }

        private void BtnParamountHome_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke(this, "https://www.paramountplus.com/");
        }

        private void BtnNowHome_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke(this, "https://www.nowtv.it/");
        }

        private void BtnSkyGoHome_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke(this, "https://skygo.sky.it/");
        }

        private void BtnDAZNHome_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke(this, "https://www.dazn.com/");
        }

        private void BtnIPTVPlayerHome_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke(this, "iptv://player");
        }

        // TWEEST SPORT - Tile in Home (apre la pagina sportiva interna)
        private void BtnTweestSportHome_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke(this, "TWEESTSPORT");
        }

        private void BtnDocumentaryHome_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke(this, "DOCUMENTARY");
        }

        private void BtnDebug_Click(object sender, RoutedEventArgs e)
        {
            DebugWindow.ShowDebugWindow();
        }

        private void BtnClearIPTV_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "Sei sicuro di voler rimuovere tutte le liste IPTV caricate?\n\nQuesta azione non può essere annullata.",
                "Conferma Rimozione",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                ClearAllIPTVLists();
                DebugWindow.AddDebugMessage("🗑️ Tutte le liste IPTV sono state rimosse");
            }
        }

        private void ClearAllIPTVLists()
        {
            if (_iptvManager != null)
            {
                // Svuota tutte le liste
                _iptvManager.AllChannels.Clear();
                _iptvManager.Playlists.Clear();
                
                // Aggiorna l'interfaccia
                UpdateIPTVSidebar();
                UpdateIPTVGroups();
                
                // Aggiorna stats
                IPTVCurrentList.Text = "Nessuna lista caricata";
            }
        }

        public void UpdateIPTVGroups()
        {
            // FORZA SINCRONIZZAZIONE: Ottieni sempre l'IPTVManager fresco dal MainWindow
            if (Application.Current.MainWindow is MainWindow mainWindow)
            {
                _iptvManager = mainWindow.GetIPTVManager();
                DebugWindow.AddDebugMessage($"🔄 [HomePage] UpdateIPTVGroups sincronizzato: {_iptvManager?.AllChannels.Count ?? 0} canali");
            }
            
            IPTVGroupsPanel.Children.Clear();
            
            if (_iptvManager == null || _iptvManager.AllChannels.Count == 0)
            {
                var emptyText = new TextBlock
                {
                    Text = "Carica una lista per vedere le categorie",
                    FontSize = 10,
                    Foreground = new SolidColorBrush(Color.FromRgb(102, 102, 102)),
                    FontStyle = FontStyles.Italic
                };
                IPTVGroupsPanel.Children.Add(emptyText);
                return;
            }

            var groups = _iptvManager.GetGroups();
            DebugWindow.AddDebugMessage($"📁 [Home] Gruppi trovati: {groups.Count}");

            foreach (var group in groups)
            {
                var channelsInGroup = _iptvManager.GetChannelsByGroup(group);
                
                // Container per gruppo + sottomenu
                var groupContainer = new StackPanel();
                
                // Bottone gruppo principale (espandibile)
                var groupButton = new Button
                {
                    Content = $"📁 {group} ({channelsInGroup.Count})",
                    Background = Brushes.Transparent,
                    Foreground = new SolidColorBrush(Color.FromRgb(14, 165, 255)),
                    BorderThickness = new Thickness(0),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(5, 3, 5, 3),
                    FontSize = 10,
                    Margin = new Thickness(0, 1, 0, 1),
                    Cursor = Cursors.Hand,
                    Tag = group // Salva il nome del gruppo
                };

                // Sottomenu canali (inizialmente nascosto)
                var channelsPanel = new StackPanel
                {
                    Margin = new Thickness(15, 0, 0, 5),
                    Visibility = Visibility.Collapsed,
                    Tag = $"channels_{group}"
                };

                // ScrollViewer per i canali del gruppo
                var channelsScrollViewer = new ScrollViewer
                {
                    MaxHeight = 150,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
                };

                var channelsStack = new StackPanel();

                // Aggiungi canali del gruppo
                foreach (var channel in channelsInGroup.Take(20)) // Limita a 20 per performance
                {
                    var channelButton = new Button
                    {
                        Content = $"📺 {channel.Name}",
                        Background = Brushes.Transparent,
                        Foreground = new SolidColorBrush(Color.FromRgb(180, 180, 180)),
                        BorderThickness = new Thickness(0),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Padding = new Thickness(3, 2, 3, 2),
                        FontSize = 9,
                        Margin = new Thickness(0, 1, 0, 0),
                        Cursor = Cursors.Hand,
                        Tag = channel // Salva il canale nel Tag per evitare problemi di closure
                    };

                    channelButton.Click += ChannelButton_Click;
                    channelsStack.Children.Add(channelButton);
                }

                if (channelsInGroup.Count > 20)
                {
                    var moreButton = new TextBlock
                    {
                        Text = $"... e altri {channelsInGroup.Count - 20} canali",
                        FontSize = 8,
                        Foreground = new SolidColorBrush(Color.FromRgb(120, 120, 120)),
                        FontStyle = FontStyles.Italic,
                        Margin = new Thickness(3, 2, 3, 2)
                    };
                    channelsStack.Children.Add(moreButton);
                }

                channelsScrollViewer.Content = channelsStack;
                channelsPanel.Children.Add(channelsScrollViewer);

                // Click handler per espandere/contrarre
                groupButton.Click += (s, e) => {
                    var isExpanded = channelsPanel.Visibility == Visibility.Visible;
                    channelsPanel.Visibility = isExpanded ? Visibility.Collapsed : Visibility.Visible;
                    
                    // Aggiorna icona del bottone
                    var icon = isExpanded ? "📁" : "📂";
                    groupButton.Content = $"{icon} {group} ({channelsInGroup.Count})";
                    
                    DebugWindow.AddDebugMessage($"📁 [Home] Gruppo {(isExpanded ? "contratto" : "espanso")}: {group}");
                };

                // Aggiungi al container
                groupContainer.Children.Add(groupButton);
                groupContainer.Children.Add(channelsPanel);
                
                // Aggiungi al panel principale
                IPTVGroupsPanel.Children.Add(groupContainer);
            }
        }

        private void ChannelButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (sender is Button button && button.Tag is IPTVChannel channel)
                {
                    DebugWindow.AddDebugMessage($"📺 [Home] Canale selezionato per anteprima: {channel.Name}");
                    
                    // Carica il canale nell'anteprima della Home
                    LoadChannelPreview(channel);
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Home] Errore selezione canale: {ex.Message}");
                MessageBox.Show($"Errore nel caricamento del canale: {ex.Message}", "Errore", 
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private async void LoadChannelPreview(IPTVChannel channel)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [Home] Caricamento anteprima condivisa: {channel.Name}");
                
                // Aggiorna info canale
                CurrentChannelName.Text = channel.Name;
                CurrentChannelGroup.Text = channel.Group ?? "Senza categoria";
                
                // Mostra anteprima e nascondi placeholder
                NoIPTVPlaceholder.Visibility = Visibility.Collapsed;
                IPTVPreviewActive.Visibility = Visibility.Visible;
                
                // Usa SharedPlayerManager per player unificato
                var sharedPlayer = SharedPlayerManager.Instance;
                
                // Carica canale nel player condiviso (con autoplay automatico)
                await sharedPlayer.LoadChannel(channel, autoplay: true);
                
                // Collega il WebView all'anteprima con overlay
                sharedPlayer.AttachToPreview(IPTVPreviewContainer, channel);
                
                DebugWindow.AddDebugMessage($"✅ [Home] Anteprima condivisa caricata con autoplay: {channel.Name}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Home] Errore caricamento anteprima: {ex.Message}");
                // Non mostrare MessageBox per evitare blocchi, solo debug
            }
        }

        private void BtnOpenPlayer_Click(object sender, RoutedEventArgs e)
        {
            // Apri il Player con il canale già caricato nell'anteprima
            DebugWindow.AddDebugMessage("📺 [Home] Apertura Player da anteprima");
            NavigateRequested?.Invoke(this, "iptv://player");
        }

        private void IPTVPreviewPlayer_NavigationCompleted(object? sender, Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs e)
        {
            if (!e.IsSuccess)
            {
                DebugWindow.AddDebugMessage("❌ [Home] Errore caricamento stream anteprima");
            }
            else
            {
                DebugWindow.AddDebugMessage("✅ [Home] Stream anteprima caricato correttamente");
            }
        }

        // IPTV - Ora gestito tramite navigazione integrata

        private void BtnAddIPTV_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke(this, "iptv://add");
        }

        private async void BtnAutoIPTV_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var selector = new IPTVListSelector();
                
                // Controllo sicurezza per Owner
                if (Application.Current?.MainWindow != null)
                {
                    selector.Owner = Application.Current.MainWindow;
                }
                
                if (selector.ShowDialog() == true && selector.SelectedList != null)
                {
                    var selectedList = selector.SelectedList;
                    
                    // Mostra loading nella UI
                    var loadingWindow = new Window
                    {
                        Title = "Caricamento Lista IPTV",
                        Width = 400,
                        Height = 200,
                        WindowStartupLocation = WindowStartupLocation.CenterOwner,
                        Owner = Application.Current.MainWindow,
                        Background = new SolidColorBrush(Color.FromRgb(10, 26, 46)),
                        Content = new StackPanel
                        {
                            VerticalAlignment = VerticalAlignment.Center,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            Children =
                            {
                                new TextBlock
                                {
                                    Text = "📡 Caricamento lista IPTV...",
                                    FontSize = 16,
                                    Foreground = Brushes.White,
                                    HorizontalAlignment = HorizontalAlignment.Center,
                                    Margin = new Thickness(0, 0, 0, 10)
                                },
                                new TextBlock
                                {
                                    Text = selectedList.Name,
                                    FontSize = 12,
                                    Foreground = Brushes.Gray,
                                    HorizontalAlignment = HorizontalAlignment.Center,
                                    Margin = new Thickness(0, 0, 0, 20)
                                },
                                new ProgressBar
                                {
                                    Width = 200,
                                    Height = 6,
                                    IsIndeterminate = true
                                }
                            }
                        }
                    };

                    loadingWindow.Show();

                    try
                    {
                        // NOTIFICA INTEGRATA: Inizio download
                        var mainWinRef = Application.Current.MainWindow as MainWindow;
                        mainWinRef?.ShowNotification(
                            $"Scaricamento lista '{selectedList.Name}' in corso...",
                            NotificationType.Loading,
                            0); // Nessun timeout, verrà sostituita
                        
                        // Download della playlist
                        string playlistContent = await IPTVListProvider.DownloadPlaylist(selectedList.Url);
                        
                        // Debug: mostra info sul contenuto scaricato
                        DebugWindow.AddDebugMessage($"📥 Contenuto scaricato: {playlistContent.Length} caratteri");
                        DebugWindow.AddDebugMessage($"📄 Prime 100 caratteri: {playlistContent.Substring(0, Math.Min(100, playlistContent.Length))}...");
                        
                        // Ottieni IPTVManager fresco dal MainWindow
                        if (Application.Current.MainWindow is MainWindow mainWindow)
                        {
                            var iptvManager = mainWindow.GetIPTVManager();
                            if (iptvManager != null)
                            {
                                DebugWindow.AddDebugMessage($"✅ IPTVManager fresco ottenuto, caricamento in corso...");
                                
                                // SISTEMA UNA LISTA ALLA VOLTA: Svuota prima di caricare la nuova
                                if (iptvManager.AllChannels.Count > 0)
                                {
                                    DebugWindow.AddDebugMessage($"🔄 Rimozione lista precedente ({iptvManager.AllChannels.Count} canali)...");
                                    iptvManager.AllChannels.Clear();
                                    iptvManager.Playlists.Clear();
                                }
                                
                                iptvManager.LoadFromContent(playlistContent, selectedList.Name);
                                DebugWindow.AddDebugMessage($"📊 Dopo LoadFromContent: {iptvManager.AllChannels.Count} canali");
                                
                                // Aggiorna il riferimento locale
                                _iptvManager = iptvManager;
                                
                                // Aggiorna interfaccia completa
                                UpdateIPTVSidebar();
                                UpdateIPTVGroups();
                                IPTVCurrentList.Text = $"📡 {selectedList.Name}";
                                
                                // Mostra messaggio di successo
                                var channelCount = iptvManager.AllChannels.Count;
                                var groupCount = iptvManager.AllChannels.Select(c => c.Group).Distinct().Count();
                                
                                if (channelCount > 0)
                                {
                                    // NOTIFICA INTEGRATA: Lista caricata con successo
                                    var mainWin = Application.Current.MainWindow as MainWindow;
                                    mainWin?.ShowNotification(
                                        $"Lista '{selectedList.Name}' caricata: {channelCount} canali, {groupCount} categorie",
                                        NotificationType.Success,
                                        8000); // 8 secondi per leggere
                                }
                                else
                                {
                                    // NOTIFICA INTEGRATA: Nessun canale trovato
                                    var mainWin = Application.Current.MainWindow as MainWindow;
                                    mainWin?.ShowNotification(
                                        $"Lista '{selectedList.Name}' scaricata ma nessun canale trovato - Verificare formato",
                                        NotificationType.Warning,
                                        10000); // 10 secondi per leggere
                                }
                            }
                            else
                            {
                                DebugWindow.AddDebugMessage("❌ IPTVManager è null nel MainWindow!");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        // NOTIFICA INTEGRATA: Errore caricamento
                        var mainWin = Application.Current.MainWindow as MainWindow;
                        mainWin?.ShowNotification(
                            $"Errore caricamento lista: {ex.Message}",
                            NotificationType.Error,
                            8000);
                    }
                    finally
                    {
                        loadingWindow.Close();
                    }
                }
            }
            catch (Exception ex)
            {
                // NOTIFICA INTEGRATA: Errore apertura selettore
                var mainWin = Application.Current.MainWindow as MainWindow;
                mainWin?.ShowNotification(
                    $"Errore apertura selettore liste: {ex.Message}",
                    NotificationType.Error,
                    6000);
            }
        }

        public void OnNavigatedTo()
        {
            // Chiamato quando si torna alla Home dal Player IPTV
            // NON deve avviare il player se si torna da altre pagine (TWEEST, Android, etc.)
            try
            {
                DebugWindow.AddDebugMessage("🔙 [Home] OnNavigatedTo chiamato");
                
                var sharedPlayer = SharedPlayerManager.Instance;
                
                // VERIFICA: Avvia player SOLO se c'è un canale E il player è effettivamente in uso
                // NON avviare se si torna da TWEEST o altre pagine
                if (sharedPlayer.CurrentChannel != null && sharedPlayer.IsPlayerActive())
                {
                    var currentChannel = sharedPlayer.CurrentChannel;
                    DebugWindow.AddDebugMessage($"🔄 [Home] Ripristino anteprima per: {currentChannel.Name}");
                    
                    // Aggiorna info canale
                    CurrentChannelName.Text = currentChannel.Name;
                    CurrentChannelGroup.Text = currentChannel.Group ?? "Senza categoria";
                    
                    // Mostra anteprima
                    NoIPTVPlaceholder.Visibility = Visibility.Collapsed;
                    IPTVPreviewActive.Visibility = Visibility.Visible;
                    
                    // Collega il WebView all'anteprima (senza ricaricare)
                    sharedPlayer.AttachToPreview(IPTVPreviewContainer, currentChannel);
                    
                    DebugWindow.AddDebugMessage($"✅ [Home] Anteprima ripristinata senza interruzioni: {currentChannel.Name}");
                }
                else
                {
                    DebugWindow.AddDebugMessage("ℹ️ [Home] Nessun player attivo, skip anteprima");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Home] Errore ripristino anteprima: {ex.Message}");
            }
        }
        
        // CONTINUITÀ VIDEO: Collega il WebView2 condiviso per l'anteprima
        public async Task AttachSharedPlayerPreview(WebView2 sharedWebView)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🔄 [HomePage] AttachSharedPlayerPreview chiamato, WebView2: {sharedWebView != null}");
                
                if (sharedWebView == null)
                {
                    DebugWindow.AddDebugMessage("❌ [HomePage] WebView2 condiviso è null!");
                    return;
                }
                
                _attachedSharedPlayer = sharedWebView;
                
                // IMPORTANTE: Rimuovi il WebView2 statico dell'anteprima e sostituiscilo con quello condiviso
                var previewGrid = IPTVPreviewActive;
                if (previewGrid != null)
                {
                    DebugWindow.AddDebugMessage($"📺 [HomePage] PreviewGrid trovato, children attuali: {previewGrid.Children.Count}");
                    
                    // Rimuovi il WebView2 statico esistente
                    int removedCount = 0;
                    for (int i = previewGrid.Children.Count - 1; i >= 0; i--)
                    {
                        if (previewGrid.Children[i] is WebView2)
                        {
                            previewGrid.Children.RemoveAt(i);
                            removedCount++;
                            DebugWindow.AddDebugMessage("🗑️ [HomePage] WebView2 statico rimosso dall'anteprima");
                        }
                    }
                    
                    DebugWindow.AddDebugMessage($"🗑️ [HomePage] Rimossi {removedCount} WebView2 statici");
                    
                    // Rimuovi il WebView2 condiviso da qualsiasi parent precedente
                    if (sharedWebView.Parent is Panel previousParent)
                    {
                        DebugWindow.AddDebugMessage($"🔄 [HomePage] Rimozione da parent precedente: {previousParent.GetType().Name}");
                        previousParent.Children.Remove(sharedWebView);
                    }
                    
                    // Aggiungi il WebView2 condiviso come primo elemento (sotto gli overlay)
                    previewGrid.Children.Insert(0, sharedWebView);
                    DebugWindow.AddDebugMessage($"✅ [HomePage] WebView2 aggiunto a PreviewGrid, children ora: {previewGrid.Children.Count}");
                    
                    // Assicurati che il WebView2 riempia tutto lo spazio
                    Grid.SetRow(sharedWebView, 0);
                    Grid.SetColumn(sharedWebView, 0);
                    sharedWebView.HorizontalAlignment = HorizontalAlignment.Stretch;
                    sharedWebView.VerticalAlignment = VerticalAlignment.Stretch;
                    sharedWebView.Visibility = Visibility.Visible;
                    
                    // NASCONDE I CONTROLLI VIDEO nell'anteprima per un look più pulito
                    await HideVideoControlsInPreview(sharedWebView);
                    
                    DebugWindow.AddDebugMessage("🎯 [HomePage] WebView2 configurato: Stretch, Visible, controlli nascosti");
                }
                else
                {
                    DebugWindow.AddDebugMessage("❌ [HomePage] IPTVPreviewActive è null!");
                }
                
                // ANTEPRIMA UNIVERSALE: Mostra qualsiasi contenuto nel WebView2
                await ShowUniversalPreview(sharedWebView);
                
                DebugWindow.AddDebugMessage("🔄 [HomePage] WebView2 condiviso collegato per anteprima continua con VIDEO");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [HomePage] Errore collegamento WebView2 condiviso: {ex.Message}");
                DebugWindow.AddDebugMessage($"❌ [HomePage] Stack trace: {ex.StackTrace}");
            }
        }
        
        // ANTEPRIMA UNIVERSALE: Mostra qualsiasi contenuto (IPTV + app esterne)
        private async Task ShowUniversalPreview(WebView2 sharedWebView)
        {
            try
            {
                DebugWindow.AddDebugMessage("🌐 [HomePage] ShowUniversalPreview - Rilevamento contenuto...");
                
                // PRIORITÀ 1: Canale IPTV attivo
                var currentChannel = SharedPlayerManager.Instance.CurrentChannel;
                if (currentChannel != null)
                {
                    DebugWindow.AddDebugMessage($"📺 [HomePage] IPTV attivo: {currentChannel.Name}");
                    CurrentChannelName.Text = currentChannel.Name;
                    CurrentChannelGroup.Text = currentChannel.Group ?? "Senza categoria";
                    
                    NoIPTVPlaceholder.Visibility = Visibility.Collapsed;
                    IPTVPreviewActive.Visibility = Visibility.Visible;
                    
                    DebugWindow.AddDebugMessage($"✅ [HomePage] Anteprima IPTV attivata: {currentChannel.Name}");
                    return;
                }
                
                // PRIORITÀ 2: App esterna (Netflix, Prime, ecc.)
                if (sharedWebView?.CoreWebView2 != null)
                {
                    try
                    {
                        string currentUrl = sharedWebView.CoreWebView2.Source;
                        string pageTitle = sharedWebView.CoreWebView2.DocumentTitle;
                        
                        DebugWindow.AddDebugMessage($"🌐 [HomePage] App esterna rilevata - URL: {currentUrl}");
                        DebugWindow.AddDebugMessage($"📄 [HomePage] Titolo pagina: {pageTitle}");
                        
                        // Rileva il tipo di app dal URL
                        string appName = DetectAppFromUrl(currentUrl);
                        string displayTitle = !string.IsNullOrEmpty(pageTitle) ? pageTitle : appName;
                        
                        if (!string.IsNullOrEmpty(appName))
                        {
                            DebugWindow.AddDebugMessage($"🎬 [HomePage] App riconosciuta: {appName}");
                            
                            // Mostra anteprima per app esterna
                            CurrentChannelName.Text = displayTitle;
                            CurrentChannelGroup.Text = $"📱 {appName}";
                            
                            NoIPTVPlaceholder.Visibility = Visibility.Collapsed;
                            IPTVPreviewActive.Visibility = Visibility.Visible;
                            
                            DebugWindow.AddDebugMessage($"✅ [HomePage] Anteprima app esterna attivata: {appName}");
                            return;
                        }
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [HomePage] Errore rilevamento app esterna: {ex.Message}");
                    }
                }
                
                // FALLBACK: Nessun contenuto rilevato
                DebugWindow.AddDebugMessage("❌ [HomePage] Nessun contenuto rilevato per anteprima");
                NoIPTVPlaceholder.Visibility = Visibility.Visible;
                IPTVPreviewActive.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [HomePage] Errore ShowUniversalPreview: {ex.Message}");
            }
        }
        
        // Rileva il tipo di app dal URL
        private string DetectAppFromUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return "";
            
            url = url.ToLower();
            
            if (url.Contains("netflix.com")) return "Netflix";
            if (url.Contains("primevideo.com") || url.Contains("amazon.com/prime")) return "Prime Video";
            if (url.Contains("disneyplus.com")) return "Disney+";
            if (url.Contains("raiplay.it")) return "RaiPlay";
            if (url.Contains("mediasetinfinity.mediaset.it")) return "Mediaset Infinity";
            if (url.Contains("nowtv.com")) return "NOW TV";
            if (url.Contains("discoveryplus.com")) return "Discovery+";
            if (url.Contains("paramountplus.com")) return "Paramount+";
            if (url.Contains("youtube.com")) return "YouTube";
            
            // Fallback: estrai dominio
            try
            {
                var uri = new Uri(url);
                return uri.Host.Replace("www.", "");
            }
            catch
            {
                return "App Esterna";
            }
        }
        
        // CONTINUITÀ VIDEO: Rimuovi il WebView2 condiviso dall'anteprima
        public void RemoveSharedPlayer()
        {
            try
            {
                if (_attachedSharedPlayer != null)
                {
                    // Rimuovi il WebView2 condiviso dal grid dell'anteprima
                    var previewGrid = IPTVPreviewActive;
                    if (previewGrid != null && previewGrid.Children.Contains(_attachedSharedPlayer))
                    {
                        previewGrid.Children.Remove(_attachedSharedPlayer);
                    }
                    
                    _attachedSharedPlayer = null;
                    
                    // Ripristina il placeholder
                    NoIPTVPlaceholder.Visibility = Visibility.Visible;
                    IPTVPreviewActive.Visibility = Visibility.Collapsed;
                    
                    DebugWindow.AddDebugMessage("🔄 [HomePage] WebView2 condiviso rimosso dall'anteprima");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [HomePage] Errore rimozione WebView2 condiviso: {ex.Message}");
            }
        }
        
        // NASCONDE I CONTROLLI VIDEO nell'anteprima per un look più pulito
        private async Task HideVideoControlsInPreview(Microsoft.Web.WebView2.Wpf.WebView2 webView)
        {
            try
            {
                if (webView?.CoreWebView2 != null)
                {
                    // JavaScript per nascondere i controlli video E il pulsante fullscreen nell'anteprima
                    var script = @"
                        (function() {
                            const video = document.querySelector('video');
                            const fullscreenBtn = document.querySelector('.fullscreen-btn');
                            
                            if (video) {
                                video.controls = false;
                                video.style.pointerEvents = 'none';
                                console.log('🎬 [HomePage] Controlli video nascosti per anteprima');
                            }
                            
                            if (fullscreenBtn) {
                                fullscreenBtn.style.display = 'none';
                                console.log('🎬 [HomePage] Pulsante fullscreen nascosto per anteprima');
                            }
                        })();
                    ";
                    
                    await webView.CoreWebView2.ExecuteScriptAsync(script);
                    DebugWindow.AddDebugMessage("🎬 [HomePage] Controlli video nascosti nell'anteprima");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [HomePage] Errore nascondere controlli: {ex.Message}");
            }
        }
        
        // RIPRISTINA I CONTROLLI VIDEO quando torna al player principale
        public async Task ShowVideoControlsInPlayer(Microsoft.Web.WebView2.Wpf.WebView2 webView)
        {
            try
            {
                if (webView?.CoreWebView2 != null)
                {
                    // JavaScript per ripristinare i controlli video E il pulsante fullscreen nel player
                    var script = @"
                        (function() {
                            const video = document.querySelector('video');
                            const fullscreenBtn = document.querySelector('.fullscreen-btn');
                            
                            if (video) {
                                video.controls = true;
                                video.style.pointerEvents = 'auto';
                                console.log('🎬 [HomePage] Controlli video ripristinati per player');
                            }
                            
                            if (fullscreenBtn) {
                                fullscreenBtn.style.display = 'block';
                                console.log('🎬 [HomePage] Pulsante fullscreen ripristinato per player');
                            }
                        })();
                    ";
                    
                    await webView.CoreWebView2.ExecuteScriptAsync(script);
                    DebugWindow.AddDebugMessage("🎬 [HomePage] Controlli video ripristinati per player");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [HomePage] Errore ripristino controlli: {ex.Message}");
            }
        }
        
        // TWEEST - App di streaming con contenuti legali e scraping
        private void BtnTweestHome_Click(object sender, RoutedEventArgs e)
        {
            DebugWindow.AddDebugMessage("🎬 [HomePage] Apertura TWEEST - App streaming");
            NavigateRequested?.Invoke(this, "TWEEST");
        }

        // TWEEST 3 - CB01 Streaming Netflix-Style
        private void BtnTweest3Home_Click(object sender, RoutedEventArgs e)
        {
            DebugWindow.AddDebugMessage("🎬 [HomePage] Apertura TWEEST 3 - CB01 Streaming");
            NavigateRequested?.Invoke(this, "TWEEST3");
        }

        // ANDROID APPS - App Android Native con WSA
        private void BtnAndroidHome_Click(object sender, RoutedEventArgs e)
        {
            DebugWindow.AddDebugMessage("🤖 [HomePage] Apertura Android Apps - App Native");
            NavigateRequested?.Invoke(this, "ANDROID");
        }

        // =====================================================
        // GESTIONE APP DINAMICA
        // =====================================================

        public void LoadApps()
        {
            AppsGrid.Children.Clear();
            AppsGrid.RowDefinitions.Clear();

            var visibleApps = AppManager.Instance.GetVisibleApps();
            
            // Controlla se IPTV Player è visibile e mostra/nascondi controlli sidebar
            var iptvApp = visibleApps.FirstOrDefault(a => a.Id == "iptv");
            UpdateIPTVSidebarVisibility(iptvApp != null);
            
            int columns = 4;
            int rows = (int)Math.Ceiling((double)visibleApps.Count / columns);

            // Crea righe necessarie
            for (int i = 0; i < rows; i++)
            {
                AppsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            // Aggiungi app alla griglia
            for (int i = 0; i < visibleApps.Count; i++)
            {
                var app = visibleApps[i];
                int row = i / columns;
                int col = i % columns;

                var appButton = CreateAppButton(app);
                Grid.SetRow(appButton, row);
                Grid.SetColumn(appButton, col);
                AppsGrid.Children.Add(appButton);
            }

            DebugWindow.AddDebugMessage($"📱 [HomePage] Caricate {visibleApps.Count} app visibili");
        }

        private Button CreateAppButton(AppInfo app)
        {
            var button = new Button
            {
                Style = (Style)FindResource("AppTileButton"),
                Margin = new Thickness(0, 0, 15, 15)
            };

            var stackPanel = new StackPanel();

            // Icona app
            if (!string.IsNullOrEmpty(app.ImagePath))
            {
                var rectangle = new Rectangle
                {
                    Width = 80,
                    Height = 80,
                    RadiusX = 12,
                    RadiusY = 12,
                    Margin = new Thickness(0, 0, 0, 12),
                    Fill = new ImageBrush
                    {
                        ImageSource = new BitmapImage(new Uri($"pack://application:,,,/{app.ImagePath}")),
                        Stretch = Stretch.UniformToFill
                    }
                };
                stackPanel.Children.Add(rectangle);
            }
            else
            {
                var border = new Border
                {
                    Width = 80,
                    Height = 80,
                    CornerRadius = new CornerRadius(12),
                    Margin = new Thickness(0, 0, 0, 12)
                };
                
                // TWEEST SPORT → Gradiente VERDE sportivo
                if (app.Id == "tweestsport")
                {
                    border.Background = new LinearGradientBrush
                    {
                        StartPoint = new Point(0, 0),
                        EndPoint = new Point(1, 1),
                        GradientStops = new GradientStopCollection
                        {
                            new GradientStop(Color.FromRgb(0, 135, 63), 0),      // #00873F - Verde scuro
                            new GradientStop(Color.FromRgb(0, 200, 83), 1)       // #00C853 - Verde chiaro
                        }
                    };
                }
                // TWEEST DOCUMENTARY → Gradiente ARANCIONE
                else if (app.Id == "documentary")
                {
                    border.Background = new LinearGradientBrush
                    {
                        StartPoint = new Point(0, 0),
                        EndPoint = new Point(1, 1),
                        GradientStops = new GradientStopCollection
                        {
                            new GradientStop(Color.FromRgb(255, 152, 0), 0),     // #FF9800 - Arancione scuro
                            new GradientStop(Color.FromRgb(255, 183, 77), 1)     // #FFB74D - Arancione chiaro
                        }
                    };
                }
                else
                {
                    // Altre app → Blu SKY
                    border.Background = new SolidColorBrush(Color.FromRgb(30, 136, 229));
                }
                
                border.Child = new TextBlock
                {
                    Text = app.Icon,
                    FontSize = 40,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                stackPanel.Children.Add(border);
            }

            // Nome app
            var nameText = new TextBlock
            {
                Text = app.Name,
                FontSize = 14,
                FontWeight = app.Id == "tweest" ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = (SolidColorBrush)FindResource("BrushWhite"),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            stackPanel.Children.Add(nameText);

            // Descrizione
            if (app.Id == "tweest")
            {
                var descText = new TextBlock
                {
                    Text = "Streaming",
                    FontSize = 10,
                    Foreground = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                stackPanel.Children.Add(descText);
            }
            else if (app.Id == "tweestsport")
            {
                var descText = new TextBlock
                {
                    Text = "Sport Live",
                    FontSize = 10,
                    Foreground = new SolidColorBrush(Color.FromRgb(0, 230, 118)), // Verde #00E676
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                stackPanel.Children.Add(descText);
            }
            else if (app.Id == "documentary")
            {
                var descText = new TextBlock
                {
                    Text = "YouTube",
                    FontSize = 10,
                    Foreground = new SolidColorBrush(Color.FromRgb(255, 152, 0)), // Arancione #FF9800
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                stackPanel.Children.Add(descText);
            }

            button.Content = stackPanel;

            // Click handler
            button.Click += (s, e) => OnAppClick(app.Id);

            return button;
        }

        private void OnAppClick(string appId)
        {
            // ✅ DISCLAIMER per TWEEST, TWEESTSPORT e IPTV (controlla "Non mostrare più")
            if (appId == "tweest" || appId == "tweestsport" || appId == "iptv")
            {
                // ✅ CONTROLLA SE L'UTENTE HA SCELTO "NON MOSTRARE PIÙ"
                if (!Properties.Settings.Default.DontShowDisclaimerAgain)
                {
                    var disclaimerDialog = new DisclaimerDialog();
                    if (disclaimerDialog.ShowDialog() != true)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [HomePage] Disclaimer non accettato per {appId}");
                        return;
                    }
                    DebugWindow.AddDebugMessage($"✅ [HomePage] Disclaimer accettato per {appId}");
                }
                else
                {
                    DebugWindow.AddDebugMessage($"ℹ️ [HomePage] Disclaimer saltato (Non mostrare più attivo) per {appId}");
                }
            }
            
            switch (appId)
            {
                case "tweest":
                    BtnTweest3Home_Click(this, new RoutedEventArgs());
                    break;
                case "netflix":
                    BtnNetflixHome_Click(this, new RoutedEventArgs());
                    break;
                case "prime":
                    BtnPrimeHome_Click(this, new RoutedEventArgs());
                    break;
                case "disney":
                    BtnDisneyHome_Click(this, new RoutedEventArgs());
                    break;
                case "mediaset":
                    BtnMediasetHome_Click(this, new RoutedEventArgs());
                    break;
                case "raiplay":
                    BtnRaiPlayHome_Click(this, new RoutedEventArgs());
                    break;
                case "discovery":
                    BtnDiscoveryHome_Click(this, new RoutedEventArgs());
                    break;
                case "paramount":
                    BtnParamountHome_Click(this, new RoutedEventArgs());
                    break;
                case "now":
                    BtnNowHome_Click(this, new RoutedEventArgs());
                    break;
                case "skygo":
                    BtnSkyGoHome_Click(this, new RoutedEventArgs());
                    break;
                case "dazn":
                    BtnDAZNHome_Click(this, new RoutedEventArgs());
                    break;
                case "iptv":
                    BtnIPTVPlayerHome_Click(this, new RoutedEventArgs());
                    break;
                case "tweestsport":
                    NavigateRequested?.Invoke(this, "TWEESTSPORT");
                    break;
                case "documentary":
                    BtnDocumentaryHome_Click(this, new RoutedEventArgs());
                    break;
            }
        }

        // =====================================================
        // IPTV SIDEBAR VISIBILITY
        // =====================================================

        private void UpdateIPTVSidebarVisibility(bool isIPTVVisible)
        {
            // Trova il StackPanel dei controlli IPTV nella sidebar
            var iptvControls = this.FindName("IPTVControlsStack") as StackPanel;
            
            if (iptvControls != null)
            {
                iptvControls.Visibility = isIPTVVisible ? Visibility.Visible : Visibility.Collapsed;
                DebugWindow.AddDebugMessage($"📺 [HomePage] Controlli IPTV sidebar: {(isIPTVVisible ? "Visibili" : "Nascosti")}");
            }
        }

        // =====================================================
        // DISCLAIMER
        // =====================================================

        private void ShowDisclaimerDialog(string appId)
        {
            var dialog = new DisclaimerDialog();
            if (Application.Current.MainWindow is MainWindow mainWindow)
            {
                dialog.Owner = mainWindow;
            }

            dialog.ShowDialog();

            if (dialog.Accepted)
            {
                // Abilita TWEEST e IPTV
                AppManager.Instance.EnableDisclaimerApps();
                LoadApps(); // Ricarica griglia

                // Procedi con l'apertura dell'app
                OnAppClick(appId);
            }
        }

        // =====================================================
        // MENU OPZIONI
        // =====================================================

        private void BtnOptionsMenu_Click(object sender, RoutedEventArgs e)
        {
            // Apri direttamente le Impostazioni
            var dialog = new SettingsDialog();
            if (Application.Current.MainWindow is MainWindow mainWindow)
            {
                dialog.Owner = mainWindow;
            }
            dialog.ShowDialog();
        }

        private void BtnManageApps_Click(object sender, RoutedEventArgs e)
        {
            OptionsMenuPopup.Visibility = Visibility.Collapsed;
            
            var dialog = new AppManagerDialog(() => LoadApps());
            if (Application.Current.MainWindow is MainWindow mainWindow)
            {
                dialog.Owner = mainWindow;
            }
            dialog.ShowDialog();
        }

        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            OptionsMenuPopup.Visibility = Visibility.Collapsed;
            
            var dialog = new SettingsDialog();
            if (Application.Current.MainWindow is MainWindow mainWindow)
            {
                dialog.Owner = mainWindow;
            }
            dialog.ShowDialog();
        }

        private void BtnDisclaimer_Click(object sender, RoutedEventArgs e)
        {
            OptionsMenuPopup.Visibility = Visibility.Collapsed;
            
            var dialog = new AllDisclaimersDialog();
            if (Application.Current.MainWindow is MainWindow mainWindow)
            {
                dialog.Owner = mainWindow;
            }
            dialog.ShowDialog();
        }

        private void BtnInfo_Click(object sender, RoutedEventArgs e)
        {
            OptionsMenuPopup.Visibility = Visibility.Collapsed;
            
            var dialog = new InfoDialog();
            if (Application.Current.MainWindow is MainWindow mainWindow)
            {
                dialog.Owner = mainWindow;
            }
            dialog.ShowDialog();
        }

        private void BtnApiSettings_Click(object sender, RoutedEventArgs e)
        {
            // Chiudi il menu opzioni
            OptionsMenuPopup.Visibility = Visibility.Collapsed;

            try
            {
                var dialog = new ApiSettingsDialog(isSkyTheme: true);
                if (Application.Current.MainWindow is MainWindow mainWindow)
                {
                    dialog.Owner = mainWindow;
                }
                dialog.ShowDialog();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [HomePage] Errore apertura ApiSettingsDialog: {ex.Message}");
                MessageBox.Show("Errore nell'aprire le impostazioni API.", "Impostazioni API", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // =====================================================
        // CINEMA AI CHATBOT
        // =====================================================
        
        /// <summary>
        /// Imposta il riferimento alla MainWindow per Cinema AI
        /// </summary>
        public void SetMainWindowReference(MainWindow mainWindow)
        {
            _mainWindow = mainWindow;
            DebugWindow.AddDebugMessage("🎬 [HomePage] Riferimento MainWindow impostato per Cinema AI");
        }
        
        /// <summary>
        /// Gestisce click su FAB Cinema AI
        /// </summary>
        private void BtnCinemaAI_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var userName = WelcomeDialog.LoadUserName();
                if (string.IsNullOrWhiteSpace(userName) || userName == "Utente")
                {
                    userName = "Ospite";
                }
                
                // Se la finestra non esiste o è chiusa, creala
                if (_cinemaChatWindow == null || !_cinemaChatWindow.IsLoaded)
                {
                    _cinemaChatWindow = new CinemaChatWindow(userName, "home", _mainWindow);
                    
                    // Posiziona la finestra a destra della home
                    if (_mainWindow != null)
                    {
                        var workArea = SystemParameters.WorkArea;
                        var margin = 20;
                        var targetLeft = _mainWindow.Left + _mainWindow.Width - _cinemaChatWindow.Width - margin;
                        var targetTop = _mainWindow.Top + 100;

                        _cinemaChatWindow.Left = Math.Min(
                            Math.Max(targetLeft, workArea.Left + margin),
                            workArea.Right - _cinemaChatWindow.Width - margin);

                        _cinemaChatWindow.Top = Math.Min(
                            Math.Max(targetTop, workArea.Top + margin),
                            workArea.Bottom - _cinemaChatWindow.Height - margin);
                    }
                    
                    DebugWindow.AddDebugMessage($"🎬 [HomePage] Cinema AI creato per utente: {userName}");
                }
                
                // Mostra la finestra
                _cinemaChatWindow.ShowChat();
                
                DebugWindow.AddDebugMessage("🎬 [HomePage] Cinema AI attivato dalla HOME");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [HomePage] Errore apertura Cinema AI: {ex.Message}");
                
                // Fallback: mostra messaggio di errore
                MessageBox.Show("❌ Errore nell'apertura di Cinema AI. Riprova!", 
                               "Cinema AI", 
                               MessageBoxButton.OK, 
                               MessageBoxImage.Warning);
            }
        }
        
        /// <summary>
        /// Aggiorna contesto Cinema AI quando si cambia pagina
        /// </summary>
        public void UpdateCinemaAIContext(string newContext)
        {
            if (_cinemaChatWindow != null && _cinemaChatWindow.IsLoaded)
            {
                _cinemaChatWindow.ChangeContext(newContext, _mainWindow);
                DebugWindow.AddDebugMessage($"🔄 [HomePage] Cinema AI contesto aggiornato: {newContext}");
            }
        }

        // =====================================================
        // LOCALIZZAZIONE
        // =====================================================

        private void ApplyTranslations()
        {
            var loc = LocalizationManager.Instance;
            
            TxtMyApps.Text = loc.GetString("MyApps");
            TxtChoosePlatform.Text = loc.GetString("ChoosePlatform");
            TxtSettings.Text = loc.GetString("Settings");
            
            DebugWindow.AddDebugMessage($"🌍 [HomePage] Traduzioni applicate: {loc.CurrentLanguage}");
        }

        private void OnLanguageChanged(object? sender, EventArgs e)
        {
            ApplyTranslations();
        }
    }
}
