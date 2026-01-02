using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
namespace SKYEmulator
{
    public partial class IPTVPage : UserControl
    {
        private IPTVManager? _iptvManager;
        private List<IPTVChannelDisplayItem> _allChannels = new List<IPTVChannelDisplayItem>();
        private List<IPTVChannelDisplayItem> _filteredChannels = new List<IPTVChannelDisplayItem>();
        private IPTVChannelDisplayItem? _currentChannel;
        private string? _lastSelectedGroup; // Memorizza l'ultima categoria selezionata
        private bool _isSearchFocused = false;

        public event EventHandler<string>? NavigateRequested;

        public IPTVPage()
        {
            InitializeComponent();
            Loaded += IPTVPage_Loaded;
            
            // Sottoscrivi al cambio lingua
            LocalizationManager.Instance.LanguageChanged += OnLanguageChanged;
            
            // Scroll automatico con StackPanel (come le categorie)
            // Scroll gestito direttamente sui ScrollViewer specifici
        }

        private void IPTVPage_Loaded(object sender, RoutedEventArgs e)
        {
            // Ottieni riferimento all'IPTVManager dal MainWindow
            MainWindow? mainWindow = null;
            if (Application.Current.MainWindow is MainWindow mw)
            {
                mainWindow = mw;
            }
            
            ApplyTranslations();
            
            if (mainWindow != null)
            {
                _iptvManager = mainWindow.GetIPTVManager();
                LoadChannels();
                InitializePlayer();
            }
        }

        public async void RefreshWithIPTVManager(IPTVManager? iptvManager)
        {
            try
            {
                // Metodo pubblico per forzare l'aggiornamento con un IPTVManager specifico
                _iptvManager = iptvManager;
                LoadChannels();
                
                // CONTINUITÀ VIDEO: NON toccare il WebView2 se è già quello condiviso
                var sharedPlayer = SharedPlayerManager.Instance;
                var webView = await sharedPlayer.GetSharedWebView();
                
                // Verifica se il WebView2 condiviso è già collegato
                bool isSharedWebViewAlreadyAttached = false;
                if (VideoPlayer.Parent is System.Windows.Controls.Panel parent)
                {
                    // Controlla se il WebView2 condiviso è già nel container
                    foreach (var child in parent.Children)
                    {
                        if (child == webView)
                        {
                            isSharedWebViewAlreadyAttached = true;
                            DebugWindow.AddDebugMessage("✅ [IPTVPage] WebView2 condiviso già collegato, skip rimozione/reinserimento");
                            break;
                        }
                    }
                    
                    // Solo se non è già collegato, sostituisci il WebView2 statico
                    if (!isSharedWebViewAlreadyAttached)
                    {
                        DebugWindow.AddDebugMessage("🔄 [IPTVPage] Sostituzione WebView2 statico con condiviso");
                        var index = parent.Children.IndexOf(VideoPlayer);
                        parent.Children.RemoveAt(index);
                        parent.Children.Insert(index, webView);
                    }
                }
                
                // Se c'è un canale corrente nel SharedPlayer, sincronizza l'UI
                if (sharedPlayer.CurrentChannel != null)
                {
                    var currentChannel = _allChannels.FirstOrDefault(c => c.Name == sharedPlayer.CurrentChannel.Name);
                    if (currentChannel != null)
                    {
                        DebugWindow.AddDebugMessage($"🔄 [IPTVPage] Sincronizzazione con player condiviso: {currentChannel.Name}");
                        
                        ChannelsList.SelectedItem = currentChannel;
                        UpdateChannelInfo(currentChannel);
                        
                        // Mostra player e nascondi placeholder
                        PlaceholderPanel.Visibility = Visibility.Collapsed;
                        webView.Visibility = Visibility.Visible;
                        VideoControls.Visibility = Visibility.Visible;
                    }
                }
                
                DebugWindow.AddDebugMessage("🔄 [IPTVPage] Refresh con player condiviso completato");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore refresh: {ex.Message}");
            }
        }


        private async void InitializePlayer()
        {
            try
            {
                await VideoPlayer.EnsureCoreWebView2Async();
                VideoPlayer.CoreWebView2.DocumentTitleChanged += CoreWebView2_DocumentTitleChanged;
                VideoPlayer.CoreWebView2.NavigationCompleted += CoreWebView2_NavigationCompleted;
                
                // Nasconde i controlli del browser
                VideoPlayer.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                VideoPlayer.CoreWebView2.Settings.AreDevToolsEnabled = false;
                VideoPlayer.CoreWebView2.Settings.AreHostObjectsAllowed = false;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Errore inizializzazione player: {ex.Message}");
            }
        }

        private void LoadChannels()
        {
            // FORZA SINCRONIZZAZIONE: Ottieni sempre l'IPTVManager fresco dal MainWindow
            if (Application.Current.MainWindow is MainWindow mainWindow)
            {
                _iptvManager = mainWindow.GetIPTVManager();
                DebugWindow.AddDebugMessage($"🔄 [IPTVPage] LoadChannels - IPTVManager sincronizzato: {_iptvManager?.AllChannels.Count ?? 0} canali");
            }
            
            if (_iptvManager == null) 
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] LoadChannels - IPTVManager è null!");
                return;
            }

            _allChannels = _iptvManager.AllChannels
                .Select(c => new IPTVChannelDisplayItem(c))
                .ToList();

            _filteredChannels = new List<IPTVChannelDisplayItem>(_allChannels);
            
            DebugWindow.AddDebugMessage($"🔄 [IPTVPage] LoadChannels - Caricati {_allChannels.Count} canali nell'interfaccia");
            
            UpdateChannelsList();
            UpdateGroupFilter();
            UpdateStats();
            UpdateIPTVGroups();
            UpdateCurrentListInfo();
            LoadLastWatchedChannel();
        }

        private void LoadLastWatchedChannel()
        {
            try
            {
                var lastChannelName = Properties.Settings.Default.LastChannelName;
                
                if (!string.IsNullOrEmpty(lastChannelName))
                {
                    var channel = _allChannels.FirstOrDefault(c => c.Name == lastChannelName);
                    if (channel != null)
                    {
                        ChannelsList.SelectedItem = channel;
                        CurrentChannelName.Text = channel.Name;
                        CurrentChannelGroup.Text = channel.Group ?? "Senza categoria";
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Errore caricamento ultimo canale: {ex.Message}");
            }
        }

        private void UpdateChannelsList()
        {
            // Popola il StackPanel (come le categorie) per scroll funzionante
            ChannelsStackPanel.Children.Clear();
            
            if (_filteredChannels.Count == 0)
            {
                var emptyText = new TextBlock
                {
                    Text = "Nessun canale disponibile",
                    FontSize = 12,
                    Foreground = new SolidColorBrush(Color.FromRgb(102, 102, 102)),
                    FontStyle = FontStyles.Italic,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 20, 0, 0)
                };
                ChannelsStackPanel.Children.Add(emptyText);
                return;
            }
            
            foreach (var channel in _filteredChannels)
            {
                var channelBorder = CreateChannelBorder(channel);
                ChannelsStackPanel.Children.Add(channelBorder);
            }
            
            // Mantieni compatibilità con ListBox nascosta
            ChannelsList.ItemsSource = _filteredChannels;
        }
        
        private Border CreateChannelBorder(IPTVChannelDisplayItem channel)
        {
            var border = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(26, 35, 50)),
                CornerRadius = new CornerRadius(4),
                Margin = new Thickness(0, 0, 0, 3),
                Padding = new Thickness(8),
                Cursor = Cursors.Hand
            };
            
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            
            // Logo placeholder
            var logoBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(14, 165, 255)),
                CornerRadius = new CornerRadius(3),
                Width = 30,
                Height = 22,
                Margin = new Thickness(0, 0, 8, 0)
            };
            
            var logoText = new TextBlock
            {
                Text = "📺",
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = Brushes.White
            };
            
            logoBorder.Child = logoText;
            Grid.SetColumn(logoBorder, 0);
            grid.Children.Add(logoBorder);
            
            // Info canale
            var infoPanel = new StackPanel();
            
            var nameText = new TextBlock
            {
                Text = channel.Name,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            
            var groupText = new TextBlock
            {
                Text = channel.Group ?? "",
                FontSize = 9,
                Foreground = new SolidColorBrush(Color.FromRgb(136, 136, 136)),
                Visibility = string.IsNullOrEmpty(channel.Group) ? Visibility.Collapsed : Visibility.Visible
            };
            
            infoPanel.Children.Add(nameText);
            infoPanel.Children.Add(groupText);
            
            Grid.SetColumn(infoPanel, 1);
            grid.Children.Add(infoPanel);
            
            border.Child = grid;
            
            // Eventi hover (molto più scuro)
            border.MouseEnter += (s, e) => {
                border.Background = new SolidColorBrush(Color.FromRgb(20, 20, 20)); // Grigio molto scuro
            };
            
            border.MouseLeave += (s, e) => {
                border.Background = new SolidColorBrush(Color.FromRgb(26, 35, 50));
            };
            
            // Click per selezionare canale
            border.MouseLeftButtonUp += async (s, e) => {
                await PlayChannelShared(channel);
            };
            
            return border;
        }

        private void UpdateGroupFilter()
        {
            // Metodo rimosso - ora usiamo i bottoni categoria nella sidebar
            // Il filtro per gruppo è gestito tramite i bottoni nella sezione "📁 Categorie"
        }

        private void UpdateStats()
        {
            var totalChannels = _allChannels.Count;
            var filteredCount = _filteredChannels.Count;
            
            // Aggiorna anche le stats nella sidebar
            IPTVStatsChannels.Text = $"{totalChannels} canali disponibili";
            
            var groupsCount = _iptvManager?.GetGroups().Count ?? 0;
            IPTVStatsGroups.Text = $"{groupsCount} categorie";

            var playlistCount = _iptvManager?.Playlists.Count ?? 0;
            PlaylistInfo.Text = playlistCount > 0 
                ? $"{playlistCount} playlist caricate"
                : "Nessuna lista caricata";
        }

        private void SearchBox_GotFocus(object sender, RoutedEventArgs e)
        {
            _isSearchFocused = true;
            if (SearchBox.Text == "Scrivi per cercare...")
            {
                SearchBox.Text = "";
                SearchBox.Foreground = Brushes.White;
            }
        }

        private void SearchBox_LostFocus(object sender, RoutedEventArgs e)
        {
            _isSearchFocused = false;
            if (string.IsNullOrWhiteSpace(SearchBox.Text))
            {
                SearchBox.Text = "Scrivi per cercare...";
                SearchBox.Foreground = Brushes.Gray;
            }
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!_isSearchFocused && SearchBox.Text == "Scrivi per cercare...") return;
            FilterChannels();
        }
        // Metodo GroupFilter_SelectionChanged rimosso - ora usiamo i bottoni categoria

        private void FilterChannels()
        {
            var searchText = _isSearchFocused ? SearchBox.Text?.ToLower() ?? "" : "";

            _filteredChannels = _allChannels.Where(channel =>
            {
                // Filtro solo per testo di ricerca
                var matchesSearch = string.IsNullOrEmpty(searchText) || 
                    searchText == "scrivi per cercare..." ||
                    channel.Name.ToLower().Contains(searchText);

                return matchesSearch;
            }).ToList();

            UpdateChannelsList();
            UpdateStats();
        }

        private async void ChannelsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ChannelsList.SelectedItem is IPTVChannelDisplayItem selectedChannel)
            {
                await PlayChannelShared(selectedChannel);
            }
        }

        private void UpdateChannelInfo(IPTVChannelDisplayItem channel)
        {
            CurrentChannelName.Text = channel.Name;
            CurrentChannelGroup.Text = channel.Group ?? "Senza categoria";
            VideoChannelName.Text = channel.Name;
            VideoChannelGroup.Text = channel.Group ?? "";
        }

        private async System.Threading.Tasks.Task PlayChannelShared(IPTVChannelDisplayItem channel)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [IPTVPage] Riproduzione canale condiviso: {channel.Name}");
                
                _currentChannel = channel;
                UpdateChannelInfo(channel);
                
                // Usa SharedPlayerManager per riproduzione unificata
                var sharedPlayer = SharedPlayerManager.Instance;
                
                // CONTINUITÀ VIDEO: Verifica se è già il canale corrente E in riproduzione attiva
                if (sharedPlayer.CurrentChannel != null && 
                    sharedPlayer.CurrentChannel.Name == channel.Name && 
                    sharedPlayer.IsPlaying)
                {
                    DebugWindow.AddDebugMessage($"✅ [IPTVPage] Canale già in riproduzione attiva, skip ricarica per continuità: {channel.Name}");
                    
                    // Solo sincronizza l'UI, non ricaricare lo stream
                    PlaceholderPanel.Visibility = Visibility.Collapsed;
                    VideoPlayer.Visibility = Visibility.Visible;
                    
                    return; // IMPORTANTE: Esce senza ricaricare il canale
                }
                
                // Carica il canale (nuovo o non in riproduzione)
                DebugWindow.AddDebugMessage($"🔄 [IPTVPage] Caricamento canale con autoplay: {channel.Name}");
                var iptvChannel = new IPTVChannel { Name = channel.Name, Url = channel.Url, Group = channel.Group };
                await sharedPlayer.LoadChannel(iptvChannel, autoplay: true);
                
                // Collega il WebView al container del Player
                if (VideoPlayer.Parent is Panel parentPanel)
                {
                    sharedPlayer.AttachToContainer(parentPanel);
                }
                
                // FORZA AUTOPLAY dopo cambio canale
                var webView = await sharedPlayer.GetSharedWebView();
                await ForceAutoplayAfterAttach(webView);
                
                // Aggiorna UI
                PlaceholderPanel.Visibility = Visibility.Collapsed;
                VideoControls.Visibility = Visibility.Visible;
                
                // Salva ultimo canale guardato
                SaveLastWatchedChannel(channel);
                
                DebugWindow.AddDebugMessage($"✅ [IPTVPage] Canale condiviso caricato con autoplay: {channel.Name}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore riproduzione condivisa: {ex.Message}");
                // Non mostrare MessageBox per evitare blocchi
            }
        }

        private async System.Threading.Tasks.Task PlayChannel(IPTVChannelDisplayItem channel)
        {
            try
            {
                _currentChannel = channel;
                
                // Aggiorna UI
                CurrentChannelName.Text = channel.Name;
                CurrentChannelGroup.Text = channel.Group ?? "Senza categoria";
                VideoChannelName.Text = channel.Name;
                VideoChannelGroup.Text = channel.Group ?? "";
                
                // Nasconde placeholder e mostra player
                PlaceholderPanel.Visibility = Visibility.Collapsed;
                VideoPlayer.Visibility = Visibility.Visible;
                VideoControls.Visibility = Visibility.Visible;

                // Carica stream nel player
                await LoadStream(channel.Url);
                
                // Salva ultimo canale guardato
                SaveLastWatchedChannel(channel);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore PlayChannel: {ex.Message}");
                MessageBox.Show($"Errore riproduzione canale: {ex.Message}", "Errore", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async System.Threading.Tasks.Task PlayChannelSafe(IPTVChannelDisplayItem channel)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [IPTVPage] PlayChannelSafe avviato per: {channel.Name}");
                
                // Delay breve per assicurarsi che l'UI sia pronta
                await Task.Delay(100);
                
                // Verifica che il WebView sia inizializzato
                if (VideoPlayer.CoreWebView2 == null)
                {
                    DebugWindow.AddDebugMessage("🔧 [IPTVPage] Inizializzazione WebView...");
                    await VideoPlayer.EnsureCoreWebView2Async();
                }
                
                // Chiama PlayChannel normale
                await PlayChannel(channel);
                
                DebugWindow.AddDebugMessage($"✅ [IPTVPage] PlayChannelSafe completato per: {channel.Name}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore PlayChannelSafe: {ex.Message}");
            }
        }

        private async System.Threading.Tasks.Task LoadStream(string streamUrl)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [IPTVPage] Caricamento stream: {streamUrl}");
                
                // Usa HTML semplificato come l'anteprima per evitare problemi
                var htmlContent = $@"
<!DOCTYPE html>
<html>
<head>
    <style>
        body {{ margin: 0; padding: 0; background: black; overflow: hidden; }}
        video {{ width: 100%; height: 100%; object-fit: contain; }}
    </style>
    <script src='https://cdn.jsdelivr.net/npm/hls.js@latest'></script>
</head>
<body>
    <video id='video' controls autoplay style='width:100%; height:100%;'></video>
    <script>
        const video = document.getElementById('video');
        const videoSrc = '{streamUrl}';
        
        if (Hls.isSupported()) {{
            const hls = new Hls();
            hls.loadSource(videoSrc);
            hls.attachMedia(video);
            hls.on(Hls.Events.MANIFEST_PARSED, function() {{
                video.play().catch(e => console.log('Autoplay prevented:', e));
            }});
            hls.on(Hls.Events.ERROR, function(event, data) {{
                console.error('HLS Error:', data);
            }});
        }} else if (video.canPlayType('application/vnd.apple.mpegurl')) {{
            video.src = videoSrc;
            video.addEventListener('loadedmetadata', function() {{
                video.play().catch(e => console.log('Autoplay prevented:', e));
            }});
        }}
    </script>
</body>
</html>";
                
                DebugWindow.AddDebugMessage($"🎬 [IPTVPage] Caricamento HTML Player per: {streamUrl}");
                VideoPlayer.NavigateToString(htmlContent);
                
                DebugWindow.AddDebugMessage($"✅ [IPTVPage] Stream avviato con HLS.js");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore caricamento stream: {ex.Message}");
                throw new Exception($"Impossibile caricare stream: {ex.Message}");
            }
        }

        private void SaveLastWatchedChannel(IPTVChannelDisplayItem channel)
        {
            try
            {
                Properties.Settings.Default.LastChannelName = channel.Name;
                Properties.Settings.Default.LastChannelUrl = channel.Url;
                Properties.Settings.Default.LastChannelGroup = channel.Group ?? "";
                Properties.Settings.Default.Save();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Errore salvataggio ultimo canale: {ex.Message}");
            }
        }

        private void BtnBack_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke(this, "home");
        }

        private async void BtnAutoList_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var selector = new IPTVListSelector();
                if (Application.Current?.MainWindow != null)
                {
                    selector.Owner = Application.Current.MainWindow;
                }

                if (selector.ShowDialog() == true && selector.SelectedList != null)
                {
                    var selectedList = selector.SelectedList;
                    
                    // DOWNLOAD E CARICAMENTO REALE DELLA PLAYLIST (come nella HomePage)
                    if (Application.Current.MainWindow is MainWindow mainWindow)
                    {
                        try
                        {
                            DebugWindow.AddDebugMessage($"📥 [IPTVPage] Inizio download lista: {selectedList.Name}");
                            
                            // Notifica inizio caricamento
                            mainWindow.ShowNotification(
                                $"📡 Caricamento lista '{selectedList.Name}' da IPTVPage...",
                                NotificationType.Loading,
                                0);
                            
                            // DOWNLOAD REALE della playlist (come nella HomePage)
                            string playlistContent = await IPTVListProvider.DownloadPlaylist(selectedList.Url);
                            
                            DebugWindow.AddDebugMessage($"📥 [IPTVPage] Contenuto scaricato: {playlistContent.Length} caratteri");
                            
                            // Ottieni IPTVManager dal MainWindow per sincronizzazione
                            _iptvManager = mainWindow.GetIPTVManager();
                            
                            if (_iptvManager != null)
                            {
                                // SISTEMA UNA LISTA ALLA VOLTA: Svuota prima di caricare la nuova
                                if (_iptvManager.AllChannels.Count > 0)
                                {
                                    DebugWindow.AddDebugMessage($"🔄 [IPTVPage] Rimozione lista precedente ({_iptvManager.AllChannels.Count} canali)...");
                                    _iptvManager.AllChannels.Clear();
                                    _iptvManager.Playlists.Clear();
                                }
                                
                                // PARSING E CARICAMENTO REALE (usando IPTVManager)
                                var channels = _iptvManager.ParseM3UContent(playlistContent);
                                
                                foreach (var channel in channels)
                                {
                                    _iptvManager.AllChannels.Add(channel);
                                }
                                
                                // Crea IPTVPlaylist per la lista delle playlist caricate
                                var playlist = new IPTVPlaylist
                                {
                                    Name = selectedList.Name,
                                    Url = selectedList.Url,
                                    Channels = channels,
                                    AddedDate = DateTime.Now
                                };
                                _iptvManager.Playlists.Add(playlist);
                                
                                DebugWindow.AddDebugMessage($"✅ [IPTVPage] Lista caricata REALMENTE con {channels?.Count ?? 0} canali");
                                
                                // FORZA AGGIORNAMENTO COMPLETO DELL'INTERFACCIA
                                // 1. Ricarica canali nell'interfaccia IPTVPage
                                LoadChannels();
                                DebugWindow.AddDebugMessage($"🔄 [IPTVPage] LoadChannels() completato - Interfaccia aggiornata");
                                
                                // 2. Aggiorna la sidebar della homepage
                                mainWindow.HomePageControl.UpdateIPTVSidebar();
                                
                                // 3. Forza refresh delle categorie nella Home
                                mainWindow.HomePageControl.UpdateIPTVGroups();
                                
                                // Notifica successo
                                mainWindow.ShowNotification(
                                    $"✅ Lista '{selectedList.Name}' caricata con {channels?.Count ?? 0} canali",
                                    NotificationType.Success,
                                    5000);
                            }
                        }
                        catch (Exception downloadEx)
                        {
                            DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore download: {downloadEx.Message}");
                            
                            mainWindow.ShowNotification(
                                $"❌ Errore caricamento lista: {downloadEx.Message}",
                                NotificationType.Error,
                                8000);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Errore apertura selettore: {ex.Message}", "Errore", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnAddList_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("Funzionalità in sviluppo", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnSidebar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                DebugWindow.AddDebugMessage("📺 [IPTVPage] Pulsante sidebar premuto");
                
                // Attiva la sidebar tramite SidebarManager
                SidebarManager.Instance.EmergencyActivateSidebar();
                
                DebugWindow.AddDebugMessage("✅ [IPTVPage] Sidebar attivata da interfaccia principale");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore pulsante sidebar: {ex.Message}");
            }
        }

        private void BtnFullscreen_Click(object sender, RoutedEventArgs e)
        {
            if (Application.Current.MainWindow != null)
            {
                var mainWindow = Application.Current.MainWindow;
                if (mainWindow.WindowState == WindowState.Maximized)
                {
                    mainWindow.WindowState = WindowState.Normal;
                    mainWindow.WindowStyle = WindowStyle.SingleBorderWindow;
                }
                else
                {
                    mainWindow.WindowStyle = WindowStyle.None;
                    mainWindow.WindowState = WindowState.Maximized;
                }
            }
        }

        private void BtnPlayPause_Click(object sender, RoutedEventArgs e)
        {
            BtnPlayPause.Content = BtnPlayPause.Content.ToString() == "⏸️" ? "▶️" : "⏸️";
        }

        private void BtnStop_Click(object sender, RoutedEventArgs e)
        {
            VideoPlayer.Visibility = Visibility.Collapsed;
            PlaceholderPanel.Visibility = Visibility.Visible;
            VideoControls.Visibility = Visibility.Collapsed;
            CurrentChannelName.Text = "Nessun canale selezionato";
            CurrentChannelGroup.Text = "";
        }

        private void BtnVolume_Click(object sender, RoutedEventArgs e)
        {
            BtnVolume.Content = BtnVolume.Content.ToString() == "🔊" ? "🔇" : "🔊";
        }

        private void ChannelItem_MouseEnter(object sender, MouseEventArgs e)
        {
            if (sender is Border border)
                border.Background = new SolidColorBrush(Color.FromRgb(30, 58, 95));
        }

        private void ChannelItem_MouseLeave(object sender, MouseEventArgs e)
        {
            if (sender is Border border)
                border.Background = new SolidColorBrush(Color.FromRgb(26, 35, 50));
        }

        private void VideoControls_MouseEnter(object sender, MouseEventArgs e)
        {
            // Mantiene i controlli visibili quando il mouse è sopra
        }

        private void CoreWebView2_DocumentTitleChanged(object? sender, object e)
        {
            // Gestisce cambio titolo del player
        }

        private void CoreWebView2_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            if (!e.IsSuccess)
            {
                MessageBox.Show("Errore nel caricamento dello stream", "Errore", 
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void UpdateIPTVGroups()
        {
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
            DebugWindow.AddDebugMessage($"📁 [IPTVPage] Gruppi trovati: {groups.Count}");

            // Pulsante "Tutti i canali"
            var allChannelsButton = new Button
            {
                Content = $"📺 Tutti i canali ({_allChannels.Count})",
                Background = Brushes.Transparent,
                Foreground = new SolidColorBrush(Color.FromRgb(255, 165, 0)), // Arancione per distinguerlo
                BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(5, 3, 5, 3),
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 1, 0, 3),
                Cursor = Cursors.Hand
            };
            
            // Template con hover scuro
            var allTemplate = new ControlTemplate(typeof(Button));
            var allFactory = new FrameworkElementFactory(typeof(Border));
            allFactory.Name = "border";
            allFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            allFactory.SetValue(Border.PaddingProperty, new Thickness(5, 3, 5, 3));
            allFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
            var allContent = new FrameworkElementFactory(typeof(ContentPresenter));
            allContent.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            allContent.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            allFactory.AppendChild(allContent);
            allTemplate.VisualTree = allFactory;
            
            var allHoverTrigger = new System.Windows.Trigger { Property = Button.IsMouseOverProperty, Value = true };
            allHoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(40, 40, 40)), "border"));
            allTemplate.Triggers.Add(allHoverTrigger);
            
            allChannelsButton.Template = allTemplate;

            allChannelsButton.Click += (s, e) => {
                DebugWindow.AddDebugMessage($"📺 [IPTVPage] Mostrando tutti i canali: {_allChannels.Count}");
                _lastSelectedGroup = null; // Reset categoria selezionata
                Properties.Settings.Default.LastSelectedGroup = ""; // Pulisci impostazioni
                Properties.Settings.Default.Save();
                ShowAllChannels();
            };

            IPTVGroupsPanel.Children.Add(allChannelsButton);
            
            foreach (var group in groups)
            {
                var channelsInGroup = _iptvManager.GetChannelsByGroup(group);
                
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
                    Cursor = Cursors.Hand
                };
                
                // Template con hover scuro
                var groupTemplate = new ControlTemplate(typeof(Button));
                var groupFactory = new FrameworkElementFactory(typeof(Border));
                groupFactory.Name = "border";
                groupFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
                groupFactory.SetValue(Border.PaddingProperty, new Thickness(5, 3, 5, 3));
                groupFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
                var groupContent = new FrameworkElementFactory(typeof(ContentPresenter));
                groupContent.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Left);
                groupContent.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
                groupFactory.AppendChild(groupContent);
                groupTemplate.VisualTree = groupFactory;
                
                var groupHoverTrigger = new System.Windows.Trigger { Property = Button.IsMouseOverProperty, Value = true };
                groupHoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(40, 40, 40)), "border"));
                groupTemplate.Triggers.Add(groupHoverTrigger);
                
                groupButton.Template = groupTemplate;

                groupButton.Click += (s, e) => {
                    DebugWindow.AddDebugMessage($"📁 [IPTVPage] Gruppo selezionato: {group} ({channelsInGroup.Count} canali)");
                    _lastSelectedGroup = group; // Memorizza categoria selezionata
                    SaveLastSelectedGroup(group); // Salva nelle impostazioni
                    FilterByGroup(group);
                };

                IPTVGroupsPanel.Children.Add(groupButton);
            }
            
            // Ripristina l'ultima categoria selezionata se disponibile, altrimenti mostra tutti
            if (!RestoreLastSelectedGroup())
            {
                // Se non c'è categoria salvata, mostra tutti i canali
                ShowAllChannels();
            }
        }

        private void FilterByGroup(string groupName)
        {
            _filteredChannels = _allChannels.Where(c => c.Group == groupName).ToList();
            UpdateChannelsList(); // Usa il nuovo sistema StackPanel
            UpdateStats();
            
            // Evidenzia la categoria selezionata
            HighlightSelectedGroup(groupName);
            
            DebugWindow.AddDebugMessage($"🔍 [IPTVPage] Filtro applicato: {groupName} → {_filteredChannels.Count} canali");
        }

        private void UpdateCurrentListInfo()
        {
            if (_iptvManager != null && _iptvManager.Playlists.Any())
            {
                var currentPlaylist = _iptvManager.Playlists.First();
                IPTVCurrentList.Text = $"📡 {currentPlaylist.Name}";
                PlaylistInfo.Text = $"📡 {currentPlaylist.Name} - {_iptvManager.AllChannels.Count} canali";
            }
            else
            {
                IPTVCurrentList.Text = "Nessuna lista caricata";
                PlaylistInfo.Text = "Nessuna lista caricata";
            }
        }

        private void BtnClearLists_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "Sei sicuro di voler rimuovere tutte le liste IPTV caricate?\n\nQuesta azione non può essere annullata.",
                "Conferma Rimozione",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                ClearAllIPTVLists();
                DebugWindow.AddDebugMessage("🗑️ [IPTVPage] Tutte le liste IPTV sono state rimosse");
            }
        }

        private void ClearAllIPTVLists()
        {
            if (_iptvManager != null)
            {
                // Svuota tutte le liste
                _iptvManager.AllChannels.Clear();
                _iptvManager.Playlists.Clear();
                
                // Svuota anche le liste locali
                _allChannels.Clear();
                _filteredChannels.Clear();
                
                // Aggiorna l'interfaccia
                UpdateChannelsList();
                UpdateIPTVGroups();
                UpdateStats();
                UpdateCurrentListInfo();
                
                // Reset player
                VideoPlayer.Visibility = Visibility.Collapsed;
                PlaceholderPanel.Visibility = Visibility.Visible;
                _currentChannel = null;
                CurrentChannelName.Text = "Nessun canale selezionato";
                CurrentChannelGroup.Text = "";
            }
        }
        
        // CONTINUITÀ VIDEO: Collega il WebView2 condiviso al player principale
        public async Task AttachSharedPlayer(Microsoft.Web.WebView2.Wpf.WebView2 sharedWebView)
        {
            try
            {
                // Trova il grid principale del player (Grid.Column="1")
                var mainGrid = this.Content as Grid;
                if (mainGrid != null && mainGrid.Children.Count > 1)
                {
                    var playerGrid = mainGrid.Children[1] as Grid; // Grid.Column="1"
                    if (playerGrid != null)
                    {
                        // Rimuovi il WebView2 statico esistente (VideoPlayer)
                        for (int i = playerGrid.Children.Count - 1; i >= 0; i--)
                        {
                            if (playerGrid.Children[i] is Microsoft.Web.WebView2.Wpf.WebView2)
                            {
                                playerGrid.Children.RemoveAt(i);
                                DebugWindow.AddDebugMessage("🗑️ [IPTVPage] WebView2 statico rimosso dal player");
                            }
                        }
                        
                        // Rimuovi il WebView2 condiviso da qualsiasi parent precedente
                        if (sharedWebView.Parent is Panel previousParent)
                        {
                            previousParent.Children.Remove(sharedWebView);
                        }
                        
                        // Aggiungi il WebView2 condiviso come primo elemento (sotto placeholder e controlli)
                        playerGrid.Children.Insert(0, sharedWebView);
                        
                        // Assicurati che il WebView2 riempia tutto lo spazio
                        Grid.SetRow(sharedWebView, 0);
                        Grid.SetColumn(sharedWebView, 0);
                        sharedWebView.HorizontalAlignment = HorizontalAlignment.Stretch;
                        sharedWebView.VerticalAlignment = VerticalAlignment.Stretch;
                        sharedWebView.Visibility = Visibility.Visible;
                        
                        // Nascondi il placeholder se c'è un canale attivo
                        var currentChannel = SharedPlayerManager.Instance.CurrentChannel;
                        if (currentChannel != null)
                        {
                            PlaceholderPanel.Visibility = Visibility.Collapsed;
                            DebugWindow.AddDebugMessage($"📺 [IPTVPage] Player attivo per canale: {currentChannel.Name}");
                            
                            // FORZA AUTOPLAY dopo collegamento a IPTVPage
                            await ForceAutoplayAfterAttach(sharedWebView);
                        }
                        
                        DebugWindow.AddDebugMessage("🔄 [IPTVPage] WebView2 condiviso collegato al player principale con VIDEO");
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage("❌ [IPTVPage] Player grid non trovato");
                    }
                }
                else
                {
                    DebugWindow.AddDebugMessage("❌ [IPTVPage] Main grid non trovato");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore collegamento WebView2 condiviso: {ex.Message}");
            }
        }
        
        // CONTINUITÀ VIDEO: Rimuovi il WebView2 condiviso dal player principale
        public void DetachSharedPlayer()
        {
            try
            {
                // Trova il grid principale del player (Grid.Column="1")
                var mainGrid = this.Content as Grid;
                if (mainGrid != null && mainGrid.Children.Count > 1)
                {
                    var playerGrid = mainGrid.Children[1] as Grid; // Grid.Column="1"
                    if (playerGrid != null)
                    {
                        // Rimuovi tutti i WebView2 condivisi dal container
                        for (int i = playerGrid.Children.Count - 1; i >= 0; i--)
                        {
                            if (playerGrid.Children[i] is Microsoft.Web.WebView2.Wpf.WebView2)
                            {
                                playerGrid.Children.RemoveAt(i);
                            }
                        }
                        
                        // Mostra il placeholder
                        PlaceholderPanel.Visibility = Visibility.Visible;
                        
                        DebugWindow.AddDebugMessage("🔄 [IPTVPage] WebView2 condiviso rimosso dal player principale");
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore detach WebView2 condiviso: {ex.Message}");
            }
        }
        
        // FORZA AUTOPLAY dopo collegamento WebView2 all'IPTVPage
        private async Task ForceAutoplayAfterAttach(Microsoft.Web.WebView2.Wpf.WebView2 webView)
        {
            try
            {
                if (webView?.CoreWebView2 != null)
                {
                    DebugWindow.AddDebugMessage("🎬 [IPTVPage] Forzando autoplay dopo collegamento...");
                    
                    // JavaScript per forzare autoplay dopo collegamento a IPTVPage
                    var script = @"
                        (function() {
                            const video = document.querySelector('video');
                            if (video) {
                                console.log('🎬 [IPTVPage] Forzando autoplay dopo attach...');
                                
                                // Se il video è in pausa, forzalo a partire
                                if (video.paused) {
                                    video.muted = true; // Necessario per autoplay
                                    video.play().then(() => {
                                        console.log('✅ [IPTVPage] Autoplay forzato riuscito');
                                        
                                        // Riattiva audio dopo 1 secondo
                                        setTimeout(() => {
                                            if (!video.paused) {
                                                video.muted = false;
                                                console.log('🔊 [IPTVPage] Audio riattivato');
                                            }
                                        }, 1000);
                                    }).catch(e => {
                                        console.log('❌ [IPTVPage] Autoplay forzato fallito:', e);
                                        
                                        // Retry con click automatico
                                        setTimeout(() => {
                                            video.click();
                                            setTimeout(() => {
                                                video.play().catch(err => console.log('Retry fallito:', err));
                                            }, 100);
                                        }, 500);
                                    });
                                } else {
                                    console.log('✅ [IPTVPage] Video già in riproduzione');
                                }
                            }
                        })();
                    ";
                    
                    await webView.CoreWebView2.ExecuteScriptAsync(script);
                    DebugWindow.AddDebugMessage("🎬 [IPTVPage] Script autoplay forzato eseguito");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore autoplay forzato: {ex.Message}");
            }
        }
        
        // MEMORIZZAZIONE CATEGORIA SELEZIONATA
        private void SaveLastSelectedGroup(string groupName)
        {
            try
            {
                Properties.Settings.Default.LastSelectedGroup = groupName;
                Properties.Settings.Default.Save();
                DebugWindow.AddDebugMessage($"💾 [IPTVPage] Categoria salvata: {groupName}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore salvataggio categoria: {ex.Message}");
            }
        }
        
        private bool RestoreLastSelectedGroup()
        {
            try
            {
                var lastGroup = Properties.Settings.Default.LastSelectedGroup;
                if (!string.IsNullOrEmpty(lastGroup) && _iptvManager != null)
                {
                    var groups = _iptvManager.GetGroups();
                    if (groups.Contains(lastGroup))
                    {
                        DebugWindow.AddDebugMessage($"🔄 [IPTVPage] Ripristino categoria: {lastGroup}");
                        _lastSelectedGroup = lastGroup;
                        FilterByGroup(lastGroup);
                        
                        // Evidenzia il pulsante della categoria ripristinata
                        HighlightSelectedGroup(lastGroup);
                        return true;
                    }
                }
                return false;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore ripristino categoria: {ex.Message}");
                return false;
            }
        }
        
        private void ShowAllChannels()
        {
            try
            {
                DebugWindow.AddDebugMessage($"📺 [IPTVPage] Mostrando tutti i canali: {_allChannels.Count}");
                _filteredChannels = new List<IPTVChannelDisplayItem>(_allChannels);
                UpdateChannelsList();
                UpdateStats();
                
                // Resetta evidenziazione categorie
                ResetCategoryHighlight();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore mostra tutti canali: {ex.Message}");
            }
        }
        
        private void ResetCategoryHighlight()
        {
            try
            {
                // Resetta tutti i pulsanti categoria
                foreach (var child in IPTVGroupsPanel.Children)
                {
                    if (child is Button btn)
                    {
                        btn.Background = Brushes.Transparent;
                        btn.Foreground = new SolidColorBrush(Color.FromRgb(14, 165, 255));
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore reset evidenziazione: {ex.Message}");
            }
        }
        
        
        private void HighlightSelectedGroup(string selectedGroup)
        {
            try
            {
                // Resetta tutti i pulsanti categoria
                foreach (var child in IPTVGroupsPanel.Children)
                {
                    if (child is Button btn)
                    {
                        btn.Background = Brushes.Transparent;
                        btn.Foreground = new SolidColorBrush(Color.FromRgb(14, 165, 255));
                    }
                }
                
                // Evidenzia la categoria selezionata
                foreach (var child in IPTVGroupsPanel.Children)
                {
                    if (child is Button btn && btn.Content.ToString().Contains(selectedGroup))
                    {
                        btn.Background = new SolidColorBrush(Color.FromRgb(30, 136, 229));
                        btn.Foreground = Brushes.White;
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore evidenziazione categoria: {ex.Message}");
            }
        }
        
        // INDICATORI SCROLL MODERNI
        private System.Windows.Threading.DispatcherTimer? _scrollIndicatorTimer;
        private System.Windows.Threading.DispatcherTimer? _categoriesScrollIndicatorTimer;
        
        private void ChannelsScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            // Scrollbar moderna gestita automaticamente
        }
        
        private void GroupsScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            // Scrollbar moderna gestita automaticamente
        }
        
        private void GroupsScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            try
            {
                var scrollViewer = sender as ScrollViewer;
                if (scrollViewer != null)
                {
                    // Scroll lento per categorie
                    double scrollAmount = e.Delta > 0 ? -15 : 15;
                    double newOffset = Math.Max(0, Math.Min(scrollViewer.ScrollableHeight, 
                                                           scrollViewer.VerticalOffset + scrollAmount));
                    scrollViewer.ScrollToVerticalOffset(newOffset);
                    e.Handled = true;
                    
                    DebugWindow.AddDebugMessage($"📁 [IPTVPage] Scroll categorie: {scrollAmount}px");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore scroll categorie: {ex.Message}");
            }
        }
        
        private void ChannelsScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            try
            {
                var scrollViewer = sender as ScrollViewer;
                if (scrollViewer != null)
                {
                    // Scroll SUPER-lento per canali - controllo totale
                    double superSlowScrollAmount = 4; // Scroll super-lento 4px
                    double scrollAmount = e.Delta > 0 ? -superSlowScrollAmount : superSlowScrollAmount;
                    
                    double newOffset = Math.Max(0, Math.Min(scrollViewer.ScrollableHeight, 
                                                           scrollViewer.VerticalOffset + scrollAmount));
                    scrollViewer.ScrollToVerticalOffset(newOffset);
                    e.Handled = true;
                    
                    DebugWindow.AddDebugMessage($"📺 [IPTVPage] Scroll canali: {scrollAmount}px (offset: {newOffset:F0})");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore scroll canali: {ex.Message}");
            }
        }
        
        private void UpdateModernScrollIndicator()
        {
            // Scrollbar moderna gestita automaticamente dal template
            // Metodo mantenuto per compatibilità ma non più utilizzato
        }
        
        private void UpdateCategoriesScrollIndicator()
        {
            // Scrollbar moderna gestita automaticamente dal template
            // Metodo mantenuto per compatibilità ma non più utilizzato
        }
        
        private System.Windows.Media.Animation.DoubleAnimation CreateFadeAnimation(double toValue, int durationMs)
        {
            return new System.Windows.Media.Animation.DoubleAnimation
            {
                To = toValue,
                Duration = TimeSpan.FromMilliseconds(durationMs),
                EasingFunction = new System.Windows.Media.Animation.QuadraticEase()
            };
        }

        public void UpdateCurrentChannelDisplay(string channelName)
        {
            try
            {
                // Trova il canale nella lista e aggiorna la visualizzazione
                var channelItem = _allChannels.FirstOrDefault(c => c.OriginalChannel.Name == channelName);
                if (channelItem != null)
                {
                    _currentChannel = channelItem;
                    
                    // Aggiorna l'interfaccia per evidenziare il canale corrente
                    Dispatcher.Invoke(() =>
                    {
                        // Forza refresh della lista canali per aggiornare la visualizzazione
                        UpdateChannelsList();
                        
                        // Scroll al canale corrente se possibile
                        ScrollToCurrentChannel();
                    });
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Errore aggiornamento display canale IPTVPage: {ex.Message}");
            }
        }

        private void ScrollToCurrentChannel()
        {
            try
            {
                if (_currentChannel != null && ChannelsList.Items.Contains(_currentChannel))
                {
                    ChannelsList.ScrollIntoView(_currentChannel);
                    ChannelsList.SelectedItem = _currentChannel;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Errore scroll al canale corrente: {ex.Message}");
            }
        }

        // 📺 SIMULA CLICK PULSANTE FULLSCREEN DA TELECOMANDO
        public void SimulateFullscreenButtonClick()
        {
            try
            {
                Dispatcher.Invoke(() =>
                {
                    // Simula click sul pulsante fullscreen (rimosso dalla UI ma funzione mantenuta per telecomando)
                    BtnFullscreen_Click(null, new RoutedEventArgs());
                    System.Diagnostics.Debug.WriteLine("✅ Click fullscreen simulato da telecomando");
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ Errore simulazione click fullscreen: {ex.Message}");
            }
        }
        
        // ✅ METODO PUBBLICO PER AGGIORNARE CANALE SELEZIONATO DALLA SIDEBAR
        public void SetSelectedChannel(IPTVChannel channel)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🔄 [IPTVPage] Aggiornamento canale selezionato: {channel.Name}");
                
                // Trova il canale nella lista
                var channelItem = _allChannels.FirstOrDefault(c => c.OriginalChannel.Name == channel.Name);
                if (channelItem != null)
                {
                    _currentChannel = channelItem;
                    
                    // Aggiorna l'interfaccia
                    Dispatcher.Invoke(() =>
                    {
                        // Aggiorna info canale
                        CurrentChannelName.Text = channel.Name;
                        CurrentChannelGroup.Text = channel.Group ?? "";
                        
                        // ✅ FORZA DESELEZIONA E RISELEZIONA PER AGGIORNARE VISIVAMENTE
                        ChannelsList.SelectedItem = null;
                        ChannelsList.UpdateLayout();
                        
                        // Evidenzia nella lista
                        if (ChannelsList.Items.Contains(channelItem))
                        {
                            ChannelsList.SelectedItem = channelItem;
                            ChannelsList.ScrollIntoView(channelItem);
                            ChannelsList.UpdateLayout();
                            
                            // ✅ FORZA FOCUS SUL CANALE SELEZIONATO
                            var container = ChannelsList.ItemContainerGenerator.ContainerFromItem(channelItem) as ListBoxItem;
                            if (container != null)
                            {
                                container.IsSelected = true;
                                container.BringIntoView();
                            }
                        }
                        
                        DebugWindow.AddDebugMessage($"✅ [IPTVPage] Canale selezionato aggiornato: {channel.Name}");
                    });
                }
                else
                {
                    DebugWindow.AddDebugMessage($"⚠️ [IPTVPage] Canale non trovato nella lista: {channel.Name}");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVPage] Errore aggiornamento canale: {ex.Message}");
            }
        }

        // =====================================================
        // LOCALIZZAZIONE
        // =====================================================

        private void ApplyTranslations()
        {
            var loc = LocalizationManager.Instance;
            
            // Aggiorna i testi principali
            TxtSearchChannels.Text = $"🔍 {loc.GetString("Search")} {loc.GetString("Channels").ToLower()}";
            
            // Aggiorna placeholder search box se non è in focus
            if (!_isSearchFocused && string.IsNullOrEmpty(SearchBox.Text))
            {
                SearchBox.Text = loc.GetString("SearchChannels");
            }
            
            DebugWindow.AddDebugMessage($"🌍 [IPTVPage] Traduzioni applicate: {loc.CurrentLanguage}");
        }

        private void OnLanguageChanged(object? sender, EventArgs e)
        {
            ApplyTranslations();
        }
    }
}
