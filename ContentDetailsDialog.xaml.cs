using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SKYEmulator
{
    public partial class ContentDetailsDialog : Window
    {
        private HybridContent content;
        private Action<HybridContent> onPlayCallback;
        private Dictionary<int, List<DialogEpisode>> episodesBySeason = new();

        public ContentDetailsDialog(HybridContent content, Action<HybridContent> onPlay)
        {
            InitializeComponent();
            this.content = content;
            this.onPlayCallback = onPlay;
            
            // CENTRAGGIO MANUALE PERFETTO
            this.Loaded += (s, e) =>
            {
                CenterDialogOnOwner();
            };
            
            // Ricentra anche quando la finestra owner cambia dimensioni
            if (this.Owner != null)
            {
                this.Owner.LocationChanged += (s, e) => CenterDialogOnOwner();
                this.Owner.SizeChanged += (s, e) => CenterDialogOnOwner();
            }
            
            LoadContentDetails();
        }

        private async void LoadContentDetails()
        {
            try
            {
                // Titolo
                TxtTitle.Text = System.Net.WebUtility.HtmlDecode(content.Title);
                
                // Backdrop
                if (!string.IsNullOrEmpty(content.BackdropUrl))
                {
                    ImgBackdrop.Source = new BitmapImage(new Uri(content.BackdropUrl));
                }
                
                // Anno (usa Year da HybridContent)
                TxtYear.Text = !string.IsNullOrEmpty(content.Year) ? content.Year : "N/D";
                
                // Rating
                if (content.Rating > 0)
                {
                    TxtRating.Text = $"★ {content.Rating:F1}";
                }
                else
                {
                    TxtRating.Visibility = Visibility.Collapsed;
                }
                
                // Tipo
                TxtType.Text = content.ContentType == "tv" ? "Serie TV" : "Film";
                
                // Descrizione
                if (!string.IsNullOrEmpty(content.Description))
                {
                    TxtDescription.Text = System.Net.WebUtility.HtmlDecode(content.Description);
                }
                else
                {
                    TxtDescription.Text = "Nessuna descrizione disponibile.";
                    TxtDescription.FontStyle = FontStyles.Italic;
                    TxtDescription.Foreground = new SolidColorBrush(Color.FromRgb(150, 150, 150));
                }
                
                // Se è una serie TV, carica episodi
                if (content.ContentType == "tv")
                {
                    await LoadSeriesEpisodes();
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Dialog] Errore caricamento dettagli: {ex.Message}");
            }
        }

        private async System.Threading.Tasks.Task LoadSeriesEpisodes()
        {
            try
            {
                DebugWindow.AddDebugMessage($"📺 [Dialog] Caricamento episodi per: {content.Title}");
                DebugWindow.AddDebugMessage($"🔗 [Dialog] URL CB01: {content.CB01Url}");
                
                // Prova CB01
                var cb01Scraper = new CB01Scraper();
                var seasons = await cb01Scraper.GetSeriesEpisodes(content.CB01Url);
                
                if (seasons != null && seasons.Count > 0)
                {
                    DebugWindow.AddDebugMessage($"✅ [Dialog] CB01: {seasons.Count} stagioni, {seasons.Sum(s => s.Episodes.Count)} episodi");
                    
                    // Organizza episodi per stagione
                    foreach (var season in seasons)
                    {
                        var episodes = season.Episodes.Select(ep => new DialogEpisode
                        {
                            Number = ep.EpisodeNumber == 0 ? "★" : ep.EpisodeNumber.ToString(),
                            Title = ep.EpisodeNumber == 0 ? "Serie Completa" : $"Episodio {ep.EpisodeNumber}",
                            Description = $"{ep.Links.Count} link disponibili",
                            Duration = "",
                            Thumbnail = content.PosterUrl,
                            Url = ep.Links.FirstOrDefault()?.Url ?? "",
                            Season = season.SeasonNumber,
                            Episode = ep.EpisodeNumber
                        }).ToList();
                        
                        episodesBySeason[season.SeasonNumber] = episodes;
                    }
                    
                    // 🎯 CARICA STATO TRACKING EPISODI
                    LoadEpisodeTrackingState();
                    
                    // Popola ComboBox stagioni
                    CmbSeason.Items.Clear();
                    foreach (var seasonNum in episodesBySeason.Keys.OrderBy(k => k))
                    {
                        CmbSeason.Items.Add($"Stagione {seasonNum}");
                    }
                    
                    if (CmbSeason.Items.Count > 0)
                    {
                        CmbSeason.SelectedIndex = 0;
                    }
                    
                    PanelEpisodes.Visibility = Visibility.Visible;
                }
                else
                {
                    // Prova AltaDefinizione
                    DebugWindow.AddDebugMessage($"⚠️ [Dialog] CB01 senza episodi, tentativo AltaDefinizione...");
                    
                    var altaDefScraper = new AltaDefinizioneScraper();
                    var cleanTitle = System.Text.RegularExpressions.Regex.Replace(content.Title, @"\s*[–-]\s*\d+[×x]\d+.*$", "").Trim();
                    cleanTitle = System.Net.WebUtility.HtmlDecode(cleanTitle);
                    
                    DebugWindow.AddDebugMessage($"🔍 [Dialog] Ricerca AltaDef: {cleanTitle}");
                    
                    // Cerca direttamente la serie TV
                    var seriesUrl = await altaDefScraper.SearchSeries(cleanTitle);
                    
                    if (!string.IsNullOrEmpty(seriesUrl))
                    {
                        DebugWindow.AddDebugMessage($"✅ [Dialog] Serie trovata: {seriesUrl}");
                        var altaSeasons = await altaDefScraper.GetSeriesEpisodes(seriesUrl);
                        
                        if (altaSeasons != null && altaSeasons.Count > 0)
                        {
                            DebugWindow.AddDebugMessage($"✅ [Dialog] AltaDef: {altaSeasons.Count} stagioni");
                            
                            // Organizza episodi AltaDef
                            foreach (var season in altaSeasons)
                            {
                                var episodes = season.Episodes.Select(ep => new DialogEpisode
                                {
                                    Number = ep.EpisodeNumber == 0 ? "★" : ep.EpisodeNumber.ToString(),
                                    Title = ep.EpisodeNumber == 0 ? "Serie Completa" : $"Episodio {ep.EpisodeNumber}",
                                    Description = $"{ep.Links.Count} link disponibili",
                                    Duration = "",
                                    Thumbnail = content.PosterUrl,
                                    Url = ep.Links.FirstOrDefault()?.Url ?? "",
                                    Season = season.SeasonNumber,
                                    Episode = ep.EpisodeNumber
                                }).ToList();
                                
                                episodesBySeason[season.SeasonNumber] = episodes;
                            }
                            
                            // 🎯 CARICA STATO TRACKING EPISODI
                            LoadEpisodeTrackingState();
                            
                            // Popola ComboBox stagioni
                            CmbSeason.Items.Clear();
                            foreach (var seasonNum in episodesBySeason.Keys.OrderBy(k => k))
                            {
                                CmbSeason.Items.Add($"Stagione {seasonNum}");
                            }
                            
                            if (CmbSeason.Items.Count > 0)
                            {
                                CmbSeason.SelectedIndex = 0;
                            }
                            
                            PanelEpisodes.Visibility = Visibility.Visible;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Dialog] Errore caricamento episodi: {ex.Message}");
            }
        }

        private void CmbSeason_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbSeason.SelectedIndex >= 0)
            {
                var seasonNum = CmbSeason.SelectedIndex + 1;
                
                if (episodesBySeason.ContainsKey(seasonNum))
                {
                    EpisodesList.ItemsSource = episodesBySeason[seasonNum];
                }
            }
        }

        private void Episode_MouseEnter(object sender, MouseEventArgs e)
        {
            if (sender is Border border)
            {
                border.Background = new SolidColorBrush(Color.FromRgb(40, 40, 40));
            }
        }

        private void Episode_MouseLeave(object sender, MouseEventArgs e)
        {
            if (sender is Border border)
            {
                border.Background = new SolidColorBrush(Color.FromRgb(26, 26, 26));
            }
        }

        private void BtnPlay_Click(object sender, RoutedEventArgs e)
        {
            DebugWindow.AddDebugMessage($"▶️ [Dialog] Play: {content.Title}");
            
            // Se è una serie TV con episodi, riproduci il primo episodio
            if (content.ContentType == "tv" && episodesBySeason.Any())
            {
                var firstSeason = episodesBySeason.Keys.OrderBy(k => k).First();
                var firstEpisode = episodesBySeason[firstSeason].OrderBy(ep => ep.Episode).First();
                
                DebugWindow.AddDebugMessage($"▶️ [Dialog] Serie TV: Play primo episodio S{firstEpisode.Season}E{firstEpisode.Episode}");
                
                // Apri direttamente il primo episodio
                var mainWindow = Application.Current.MainWindow as MainWindow;
                if (mainWindow != null && !string.IsNullOrEmpty(firstEpisode.Url))
                {
                    var urlLower = firstEpisode.Url.ToLowerInvariant();
                    if (urlLower.Contains("mixdrop") || urlLower.Contains("stayonline"))
                    {
                        SharedPlayerManager.Instance.SetWebPlaybackProvider("Mixdrop");
                    }
                    else if (urlLower.Contains("maxstream") || urlLower.Contains("uprot") || urlLower.Contains("maxmon") || urlLower.Contains("mz2v"))
                    {
                        SharedPlayerManager.Instance.SetWebPlaybackProvider("Maxstream");
                    }
                    else
                    {
                        SharedPlayerManager.Instance.ClearWebPlaybackProvider();
                    }

                    mainWindow.ShowTweestFullscreen(firstEpisode.Url, $"{content.Title} - S{firstEpisode.Season}E{firstEpisode.Episode}");
                    this.Close();
                    return;
                }
            }
            
            // Altrimenti usa callback normale (film o serie senza episodi)
            onPlayCallback?.Invoke(content);
            this.Close();
        }

        private void Episode_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is Border border && border.DataContext is DialogEpisode episode)
            {
                DebugWindow.AddDebugMessage($"▶️ [Dialog] Play episodio: S{episode.Season}E{episode.Episode} - {episode.Title}");
                DebugWindow.AddDebugMessage($"🔗 [Dialog] Link diretto: {episode.Url}");
                
                // APRI DIRETTAMENTE IL LINK STREAMING (non passare per PlayContent)
                var mainWindow = Application.Current.MainWindow as MainWindow;
                if (mainWindow != null)
                {
                    var urlLower = (episode.Url ?? "").ToLowerInvariant();
                    if (urlLower.Contains("mixdrop") || urlLower.Contains("stayonline"))
                    {
                        SharedPlayerManager.Instance.SetWebPlaybackProvider("Mixdrop");
                    }
                    else if (urlLower.Contains("maxstream") || urlLower.Contains("uprot") || urlLower.Contains("maxmon") || urlLower.Contains("mz2v"))
                    {
                        SharedPlayerManager.Instance.SetWebPlaybackProvider("Maxstream");
                    }
                    else
                    {
                        SharedPlayerManager.Instance.ClearWebPlaybackProvider();
                    }

                    // Apri fullscreen con link diretto usando ShowTweestFullscreen
                    mainWindow.ShowTweestFullscreen(episode.Url, $"{content.Title} - {episode.Title}");
                }
                
                this.Close();
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }

    // Classe per episodi dialog (rinominata per evitare conflitto con SeriesDialog)
    public class DialogEpisode
    {
        public string Number { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string Duration { get; set; } = "";
        public string Thumbnail { get; set; } = "";
        public string Url { get; set; } = "";
        public int Season { get; set; }
        public int Episode { get; set; }
        
        // 🎯 TRACKING VISIVO
        public bool IsCompleted { get; set; } = false;  // ✓ Spunta rossa se completato
        public bool IsLastWatched { get; set; } = false; // 🔵 Evidenziazione blu se ultimo guardato
    }
    
    // 🎯 METODO PER CARICARE STATO TRACKING EPISODI
    public partial class ContentDetailsDialog
    {
        private void LoadEpisodeTrackingState()
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎯 [Dialog] Caricamento tracking per: {content.Title}");
                DebugWindow.AddDebugMessage($"🔗 [Dialog] URL contenuto: {content.CB01Url}");
                
                // Carica progresso da file
                var progressList = WatchProgressManager.LoadProgress();
                DebugWindow.AddDebugMessage($"📊 [Dialog] Trovati {progressList.Count} contenuti con progresso");
                
                // Trova progresso per questa serie (matching flessibile per titolo)
                var seriesProgress = progressList.FirstOrDefault(p => 
                    p.ContentType == "tv" && 
                    (p.CB01Url == content.CB01Url || 
                     p.Title.Contains(content.Title.Split('-')[0].Trim()) ||
                     content.Title.Contains(p.Title.Split('-')[0].Trim())));
                
                if (seriesProgress == null)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [Dialog] Nessun progresso trovato per: {content.Title}");
                    return;
                }
                
                DebugWindow.AddDebugMessage($"✅ [Dialog] Progresso trovato: {seriesProgress.Title} - S{seriesProgress.CurrentSeason}E{seriesProgress.CurrentEpisode}");
                
                // Aggiorna stato episodi
                int completedCount = 0;
                foreach (var seasonKvp in episodesBySeason)
                {
                    int seasonNum = seasonKvp.Key;
                    var episodes = seasonKvp.Value;
                    
                    foreach (var episode in episodes)
                    {
                        // Episodio completato se:
                        // - Stagione precedente all'ultima guardato
                        // - Stessa stagione ma episodio precedente all'ultimo guardato
                        if (seasonNum < seriesProgress.CurrentSeason ||
                            (seasonNum == seriesProgress.CurrentSeason && episode.Episode < seriesProgress.CurrentEpisode))
                        {
                            episode.IsCompleted = true;
                            completedCount++;
                        }
                        
                        // Ultimo episodio guardato
                        if (seasonNum == seriesProgress.CurrentSeason && 
                            episode.Episode == seriesProgress.CurrentEpisode)
                        {
                            episode.IsLastWatched = true;
                            DebugWindow.AddDebugMessage($"🔵 [Dialog] Ultimo guardato evidenziato: S{seasonNum}E{episode.Episode}");
                        }
                    }
                }
                
                DebugWindow.AddDebugMessage($"✅ [Dialog] Marcati {completedCount} episodi completati");
                
                // 🔄 FORZA REFRESH UI - Ricarica stagione corrente per mostrare evidenziazioni
                if (CmbSeason.SelectedItem != null)
                {
                    int currentSeason = (int)CmbSeason.SelectedItem;
                    if (episodesBySeason.ContainsKey(currentSeason))
                    {
                        EpisodesList.ItemsSource = null; // Reset
                        EpisodesList.ItemsSource = episodesBySeason[currentSeason]; // Ricarica
                        DebugWindow.AddDebugMessage($"🔄 [Dialog] UI aggiornata per stagione {currentSeason}");
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Dialog] Errore caricamento tracking: {ex.Message}");
            }
        }
    }
    
    // METODO HELPER PER CENTRARE IL DIALOG
    public partial class ContentDetailsDialog
    {
        private void CenterDialogOnOwner()
        {
            if (this.Owner == null) return;
            
            try
            {
                // Dimensioni ottimali (max 750x600)
                double targetWidth = Math.Min(750, this.Owner.ActualWidth * 0.8);
                double targetHeight = Math.Min(600, this.Owner.ActualHeight * 0.8);
                
                // Imposta dimensioni
                this.Width = targetWidth;
                this.Height = targetHeight;
                
                // CENTRA PERFETTAMENTE
                this.Left = this.Owner.Left + (this.Owner.ActualWidth - this.Width) / 2;
                this.Top = this.Owner.Top + (this.Owner.ActualHeight - this.Height) / 2;
                
                // Assicurati che non esca dallo schermo
                if (this.Left < 0) this.Left = 0;
                if (this.Top < 0) this.Top = 0;
                
                DebugWindow.AddDebugMessage($"📐 [Dialog] Centrato: {this.Width:F0}x{this.Height:F0} @ ({this.Left:F0}, {this.Top:F0})");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Dialog] Errore centraggio: {ex.Message}");
            }
        }
    }
}
