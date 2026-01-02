using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;

namespace SKYEmulator
{
    public partial class IPTVPlayer : Window
    {
        private IPTVManager? _iptvManager;
        private List<IPTVChannelDisplayItem> _allChannels = new();
        private List<IPTVChannelDisplayItem> _filteredChannels = new();
        private IPTVChannelDisplayItem? _currentChannel;
        private bool _isFullscreen = false;
        private WindowState _previousWindowState;
        private WindowStyle _previousWindowStyle;

        public IPTVPlayer()
        {
            InitializeComponent();
            InitializePlayer();
        }

        public IPTVPlayer(IPTVManager iptvManager) : this()
        {
            _iptvManager = iptvManager;
            LoadChannels();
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
                MessageBox.Show($"Errore inizializzazione player: {ex.Message}", "Errore", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LoadChannels()
        {
            if (_iptvManager == null) return;

            _allChannels = _iptvManager.AllChannels
                .Select(c => new IPTVChannelDisplayItem(c))
                .ToList();

            _filteredChannels = new List<IPTVChannelDisplayItem>(_allChannels);
            
            UpdateChannelsList();
            UpdateGroupFilter();
            UpdateStats();
            UpdateIPTVGroups();
            UpdateCurrentListInfo();
        }

        private void UpdateChannelsList()
        {
            ChannelsList.ItemsSource = _filteredChannels;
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
            
            ChannelStats.Text = filteredCount == totalChannels 
                ? $"{totalChannels} canali disponibili"
                : $"{filteredCount} di {totalChannels} canali";

            // Aggiorna anche le stats nella sidebar
            IPTVStatsChannels.Text = $"{totalChannels} canali disponibili";
            
            var groupsCount = _iptvManager?.GetGroups().Count ?? 0;
            IPTVStatsGroups.Text = $"{groupsCount} categorie";

            var playlistCount = _iptvManager?.Playlists.Count ?? 0;
            PlaylistInfo.Text = playlistCount > 0 
                ? $"{playlistCount} playlist caricate"
                : "Nessuna lista caricata";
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
            DebugWindow.AddDebugMessage($"📁 [Player] Gruppi trovati: {groups.Count}");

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

                groupButton.Click += (s, e) => {
                    DebugWindow.AddDebugMessage($"📁 [Player] Gruppo selezionato: {group} ({channelsInGroup.Count} canali)");
                    FilterByGroup(group);
                };

                IPTVGroupsPanel.Children.Add(groupButton);
            }
        }

        private void FilterByGroup(string groupName)
        {
            _filteredChannels = _allChannels.Where(c => c.Group == groupName).ToList();
            ChannelsList.ItemsSource = _filteredChannels;
            UpdateStats();
            DebugWindow.AddDebugMessage($"🔍 [Player] Filtro applicato: {groupName} → {_filteredChannels.Count} canali");
        }

        private void UpdateCurrentListInfo()
        {
            if (_iptvManager != null && _iptvManager.Playlists.Any())
            {
                var currentPlaylist = _iptvManager.Playlists.First();
                IPTVCurrentList.Text = $"📡 {currentPlaylist.Name}";
            }
            else
            {
                IPTVCurrentList.Text = "Nessuna lista caricata";
            }
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (SearchBox.Text == "Scrivi per cercare...") return;

            FilterChannels();
        }

        // Metodo GroupFilter_SelectionChanged rimosso - ora usiamo i bottoni categoria

        private void FilterChannels()
        {
            var searchText = SearchBox.Text?.ToLower() ?? "";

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
                await PlayChannel(selectedChannel);
            }
        }

        private async System.Threading.Tasks.Task PlayChannel(IPTVChannelDisplayItem channel)
        {
            try
            {
                _currentChannel = channel;
                
                // Aggiorna UI
                CurrentChannelName.Text = channel.Name;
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
                MessageBox.Show($"Errore riproduzione canale: {ex.Message}", "Errore", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async System.Threading.Tasks.Task LoadStream(string streamUrl)
        {
            try
            {
                // Crea HTML player per stream IPTV
                var htmlContent = $@"
<!DOCTYPE html>
<html>
<head>
    <style>
        body {{ margin: 0; padding: 0; background: black; }}
        video {{ width: 100%; height: 100vh; object-fit: contain; }}
    </style>
</head>
<body>
    <video id='player' controls autoplay>
        <source src='{streamUrl}' type='application/x-mpegURL'>
        <source src='{streamUrl}' type='video/mp4'>
        Il tuo browser non supporta la riproduzione video.
    </video>
    <script>
        const video = document.getElementById('player');
        video.addEventListener('error', function(e) {{
            console.error('Errore video:', e);
        }});
    </script>
</body>
</html>";

                VideoPlayer.NavigateToString(htmlContent);
            }
            catch (Exception ex)
            {
                throw new Exception($"Impossibile caricare stream: {ex.Message}");
            }
        }

        private void SaveLastWatchedChannel(IPTVChannelDisplayItem channel)
        {
            try
            {
                // Salva nelle impostazioni per l'anteprima sidebar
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

        private void BtnAddList_Click(object sender, RoutedEventArgs e)
        {
            // TODO: Apri finestra aggiunta lista
            MessageBox.Show("Funzionalità in sviluppo", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnAutoList_Click(object sender, RoutedEventArgs e)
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
                    // Ottieni IPTVManager dal MainWindow per sincronizzazione
                    if (Application.Current.MainWindow is MainWindow mainWindow)
                    {
                        _iptvManager = mainWindow.GetIPTVManager();
                        
                        // SISTEMA UNA LISTA ALLA VOLTA: Svuota prima di caricare la nuova
                        if (_iptvManager != null && _iptvManager.AllChannels.Count > 0)
                        {
                            DebugWindow.AddDebugMessage($"🔄 [Player] Rimozione lista precedente ({_iptvManager.AllChannels.Count} canali)...");
                            _iptvManager.AllChannels.Clear();
                            _iptvManager.Playlists.Clear();
                        }
                        
                        // Ricarica canali dopo aggiunta lista
                        LoadChannels();
                        DebugWindow.AddDebugMessage($"✅ [Player] Lista caricata con {_allChannels.Count} canali");
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Errore apertura selettore: {ex.Message}", "Errore", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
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
                DebugWindow.AddDebugMessage("🗑️ [Player] Tutte le liste IPTV sono state rimosse");
            }
        }

        private void ClearAllIPTVLists()
        {
            if (_iptvManager != null)
            {
                // Svuota tutte le liste
                _iptvManager.AllChannels.Clear();
                _iptvManager.Playlists.Clear();
                
                // Svuota anche le liste locali del player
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
            }
        }

        private void BtnFullscreen_Click(object sender, RoutedEventArgs e)
        {
            ToggleFullscreen();
        }

        private void ToggleFullscreen()
        {
            if (_isFullscreen)
            {
                // Esci da fullscreen
                WindowState = _previousWindowState;
                WindowStyle = _previousWindowStyle;
                _isFullscreen = false;
                BtnFullscreen.Content = "⛶";
                BtnFullscreenVideo.Content = "⛶";
            }
            else
            {
                // Entra in fullscreen
                _previousWindowState = WindowState;
                _previousWindowStyle = WindowStyle;
                WindowStyle = WindowStyle.None;
                WindowState = WindowState.Maximized;
                _isFullscreen = true;
                BtnFullscreen.Content = "🗗";
                BtnFullscreenVideo.Content = "🗗";
            }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.F11:
                case Key.F:
                    ToggleFullscreen();
                    break;
                case Key.Escape:
                    if (_isFullscreen)
                        ToggleFullscreen();
                    break;
                case Key.Space:
                    BtnPlayPause_Click(sender, e);
                    break;
            }
        }

        private void BtnPlayPause_Click(object sender, RoutedEventArgs e)
        {
            // TODO: Implementa play/pause
            BtnPlayPause.Content = BtnPlayPause.Content.ToString() == "⏸️" ? "▶️" : "⏸️";
        }

        private void BtnStop_Click(object sender, RoutedEventArgs e)
        {
            VideoPlayer.Visibility = Visibility.Collapsed;
            PlaceholderPanel.Visibility = Visibility.Visible;
            VideoControls.Visibility = Visibility.Collapsed;
            CurrentChannelName.Text = "Nessun canale selezionato";
        }

        private void BtnVolume_Click(object sender, RoutedEventArgs e)
        {
            // TODO: Implementa controllo volume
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
    }

    public class IPTVChannelDisplayItem
    {
        public IPTVChannel OriginalChannel { get; }

        public IPTVChannelDisplayItem(IPTVChannel channel)
        {
            OriginalChannel = channel;
        }

        public string Name => OriginalChannel.Name;
        public string Url => OriginalChannel.Url;
        public string? Group => OriginalChannel.Group;
        public Visibility HasGroup => string.IsNullOrEmpty(Group) ? Visibility.Collapsed : Visibility.Visible;
    }
}
