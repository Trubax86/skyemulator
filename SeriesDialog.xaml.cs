using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SKYEmulator
{
    /// <summary>
    /// 📺 DIALOG SERIE TV - Mostra stagioni ed episodi
    /// </summary>
    public partial class SeriesDialog : Window
    {
        private MainWindow? mainWindow;
        private CB01Scraper cb01Scraper;
        private string seriesUrl;

        public SeriesDialog(string url, string title, MainWindow? window = null)
        {
            InitializeComponent();
            
            mainWindow = window;
            cb01Scraper = new CB01Scraper();
            seriesUrl = url;
            
            TxtSeriesTitle.Text = title;
            
            Loaded += SeriesDialog_Loaded;
        }

        private async void SeriesDialog_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                LoadingOverlay.Visibility = Visibility.Visible;
                LoadingText.Text = "Caricamento episodi...";
                
                DebugWindow.AddDebugMessage($"📺 [SeriesDialog] Caricamento serie: {seriesUrl}");
                
                // Carica episodi da CB01
                var seasons = await cb01Scraper.GetSeriesEpisodes(seriesUrl);
                
                if (seasons.Any())
                {
                    DebugWindow.AddDebugMessage($"✅ [SeriesDialog] Trovate {seasons.Count} stagioni");
                    TxtSeriesInfo.Text = $"{seasons.Count} stagioni disponibili";
                    
                    // Crea UI per ogni stagione
                    foreach (var season in seasons.OrderBy(s => s.SeasonNumber))
                    {
                        CreateSeasonExpander(season);
                    }
                }
                else
                {
                    DebugWindow.AddDebugMessage("⚠️ [SeriesDialog] Nessun episodio trovato");
                    TxtSeriesInfo.Text = "Nessun episodio disponibile";
                    
                    var noDataText = new TextBlock
                    {
                        Text = "❌ Nessun episodio trovato per questa serie",
                        Foreground = Brushes.White,
                        FontSize = 16,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(0, 50, 0, 0)
                    };
                    SeasonsContainer.Children.Add(noDataText);
                }
                
                LoadingOverlay.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SeriesDialog] Errore: {ex.Message}");
                LoadingOverlay.Visibility = Visibility.Collapsed;
                
                var errorText = new TextBlock
                {
                    Text = $"❌ Errore caricamento: {ex.Message}",
                    Foreground = Brushes.Red,
                    FontSize = 14,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(20)
                };
                SeasonsContainer.Children.Add(errorText);
            }
        }

        /// <summary>
        /// 🎬 CREA EXPANDER PER STAGIONE
        /// </summary>
        private void CreateSeasonExpander(SeriesSeason season)
        {
            var expander = new Expander
            {
                Style = (Style)FindResource("NetflixExpanderStyle"),
                IsExpanded = season.SeasonNumber == 1 // Prima stagione aperta di default
            };

            // Header stagione
            var headerPanel = new StackPanel { Orientation = Orientation.Horizontal };
            
            var seasonIcon = new TextBlock
            {
                Text = "📺",
                FontSize = 20,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            
            var seasonTitle = new TextBlock
            {
                Text = $"STAGIONE {season.SeasonNumber}",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center
            };
            
            var episodeCount = new TextBlock
            {
                Text = $" ({season.Episodes.Count} episodi)",
                FontSize = 14,
                Foreground = new SolidColorBrush(Color.FromRgb(204, 204, 204)),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            
            headerPanel.Children.Add(seasonIcon);
            headerPanel.Children.Add(seasonTitle);
            headerPanel.Children.Add(episodeCount);
            
            expander.Header = headerPanel;

            // Contenuto episodi
            var episodesPanel = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(10)
            };

            foreach (var episode in season.Episodes.OrderBy(e => e.EpisodeNumber))
            {
                var episodeButton = new Button
                {
                    Style = (Style)FindResource("EpisodeButtonStyle"),
                    Content = $"{season.SeasonNumber}×{episode.EpisodeNumber:D2}",
                    Tag = episode,
                    ToolTip = $"Episodio {episode.EpisodeNumber}\n{episode.Links.Count} link disponibili"
                };
                
                episodeButton.Click += EpisodeButton_Click;
                episodesPanel.Children.Add(episodeButton);
            }

            expander.Content = episodesPanel;
            SeasonsContainer.Children.Add(expander);
        }

        /// <summary>
        /// 🎮 CLICK SU EPISODIO
        /// </summary>
        private async void EpisodeButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is SeriesEpisode episode)
            {
                try
                {
                    DebugWindow.AddDebugMessage($"🎬 [SeriesDialog] Click episodio {episode.SeasonNumber}×{episode.EpisodeNumber:D2}");
                    
                    if (episode.Links.Any())
                    {
                        // Usa il primo link disponibile (Maxstream priorità)
                        var bestLink = episode.Links.FirstOrDefault(l => l.Provider.Contains("Maxstream")) 
                                       ?? episode.Links.First();
                        
                        DebugWindow.AddDebugMessage($"✅ [SeriesDialog] Apertura link: {bestLink.Url}");
                        
                        // Chiudi dialog e apri player
                        this.Close();
                        
                        if (!string.IsNullOrWhiteSpace(bestLink.Provider))
                        {
                            SharedPlayerManager.Instance.SetWebPlaybackProvider(bestLink.Provider);
                        }
                        mainWindow?.ShowTweestFullscreen(bestLink.Url, $"{TxtSeriesTitle.Text} - {episode.SeasonNumber}×{episode.EpisodeNumber:D2}");
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage("⚠️ [SeriesDialog] Nessun link disponibile");
                        MessageBox.Show("Nessun link disponibile per questo episodio", "TWEEST 3", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"❌ [SeriesDialog] Errore riproduzione: {ex.Message}");
                    MessageBox.Show($"Errore: {ex.Message}", "TWEEST 3", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }

    /// <summary>
    /// 📺 STAGIONE SERIE TV
    /// </summary>
    public class SeriesSeason
    {
        public int SeasonNumber { get; set; }
        public List<SeriesEpisode> Episodes { get; set; } = new();
    }

    /// <summary>
    /// 🎬 EPISODIO SERIE TV
    /// </summary>
    public class SeriesEpisode
    {
        public int SeasonNumber { get; set; }
        public int EpisodeNumber { get; set; }
        public List<EpisodeLink> Links { get; set; } = new();
    }

    /// <summary>
    /// 🔗 LINK EPISODIO
    /// </summary>
    public class EpisodeLink
    {
        public string Provider { get; set; } = "";
        public string Url { get; set; } = "";
        public string Quality { get; set; } = "HD";
    }
}
