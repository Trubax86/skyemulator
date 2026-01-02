using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System.Text.Json;

namespace SKYEmulator
{
    public partial class TweestPage : UserControl
    {
        private MainWindow? mainWindow;
        private readonly HttpClient httpClient = new HttpClient();
        private readonly TMDbManager tmdbManager = new TMDbManager();
        private readonly CB01Scraper cb01Scraper = new CB01Scraper(); // 🎬 CB01 SCRAPER
        private CinemaChatWindow? _cinemaChatWindow;
        
        // 🎬 HERO SECTION VARIABLES
        private TMDbContent? currentHeroContent;
        private Timer? heroRotationTimer;
        private List<TMDbContent> featuredContent = new();
        private int currentHeroIndex = 0;

        public TweestPage()
        {
            InitializeComponent();
            InitializeTweest();
        }

        public void SetMainWindow(MainWindow window)
        {
            mainWindow = window;
        }

        private async void InitializeTweest()
        {
            try 
            {
                DebugWindow.AddDebugMessage("🚀 [TWEEST] InitializeTweest() AVVIATO");
                mainWindow?.ShowNotification("⏳ Inizializzazione TWEEST Netflix-Style...", NotificationType.Loading);
                
                // 🎬 Carica Hero Section con contenuto in evidenza
                DebugWindow.AddDebugMessage("🎬 [TWEEST] Caricamento Hero Section...");
                await LoadHeroSection();
                
                // 🎯 Carica contenuti iniziali (Film popolari)
                DebugWindow.AddDebugMessage("🎯 [TWEEST] Caricamento contenuti iniziali...");
                await LoadInitialContent();
                
                // 🔄 Avvia rotazione automatica hero
                DebugWindow.AddDebugMessage("🔄 [TWEEST] Avvio rotazione hero...");
                StartHeroRotation();
                
                DebugWindow.AddDebugMessage("✅ [TWEEST] InitializeTweest() COMPLETATO");
                mainWindow?.ShowNotification("✅ TWEEST Netflix-Style pronto!", NotificationType.Success);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST] Errore InitializeTweest(): {ex.Message}");
                DebugWindow.AddDebugMessage($"❌ [TWEEST] Stack trace: {ex.StackTrace}");
                mainWindow?.ShowNotification($"❌ Errore inizializzazione: {ex.Message}", NotificationType.Error);
            }
        }

        // 🔍 GESTORI EVENTI RICERCA TMDB
        private void TxtTMDbSearch_GotFocus(object sender, RoutedEventArgs e)
        {
            if (TxtTMDbSearch.Text == "Cerca film, serie TV, documentari...")
            {
                TxtTMDbSearch.Text = "";
                TxtTMDbSearch.Foreground = Brushes.White;
            }
        }

        private void TxtTMDbSearch_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtTMDbSearch.Text))
            {
                TxtTMDbSearch.Text = "Cerca film, serie TV, documentari...";
                TxtTMDbSearch.Foreground = Brushes.Gray;
            }
        }

        private async void TxtTMDbSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                await PerformTMDbSearch();
            }
        }

        private async void BtnTMDbSearch_Click(object sender, RoutedEventArgs e)
        {
            await PerformTMDbSearch();
        }

        private async Task PerformTMDbSearch()
        {
            var query = TxtTMDbSearch.Text?.Trim();
            if (string.IsNullOrWhiteSpace(query) || query == "Cerca film, serie TV, documentari...")
            {
                mainWindow?.ShowNotification("⚠️ Inserisci un termine di ricerca", NotificationType.Warning);
                return;
            }
            
            await SearchTMDbContent(query);
        }

        // 🔍 RICERCA TMDB
        public async Task SearchTMDbContent(string query)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(query)) return;
                
                mainWindow?.ShowNotification($"🔍 Ricerca TMDb: '{query}'...", NotificationType.Loading);
                
                // Ricerca in italiano
                var italianResults = await tmdbManager.SearchMultiContent(query, "it-IT");
                
                // Ricerca in inglese
                var englishResults = await tmdbManager.SearchMultiContent(query, "en-US");
                
                // Combina risultati
                var allResults = new List<TMDbContent>();
                allResults.AddRange(italianResults);
                allResults.AddRange(englishResults);
                
                // Rimuovi duplicati per titolo
                var uniqueResults = allResults
                    .GroupBy(c => c.Title.ToLower())
                    .Select(g => g.OrderByDescending(c => c.VoteAverage).First())
                    .OrderByDescending(c => c.VoteAverage)
                    .Take(20)
                    .ToList();
                
                // Pulisci contenuto esistente
                DynamicContentSections.Children.Clear();
                
                // Popola risultati ricerca
                await PopulateTMDbSection($"🔍 Risultati ricerca: '{query}'", uniqueResults);
                
                mainWindow?.ShowNotification($"✅ Trovati {uniqueResults.Count} risultati", NotificationType.Success);
            }
            catch (Exception ex)
            {
                mainWindow?.ShowNotification($"❌ Errore ricerca: {ex.Message}", NotificationType.Error);
            }
        }

        // 🎬 GESTORI PULSANTI NAVIGAZIONE
        private async void BtnFilmLegali_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                DebugWindow.AddDebugMessage("🎬 [TWEEST] BtnFilmLegali_Click chiamato");
                mainWindow?.ShowNotification("🎬 Caricamento film...", NotificationType.Loading);
                
                // Film italiani e inglesi
                var italianMovies = await tmdbManager.GetPopularItalianContent();
                var englishMovies = await tmdbManager.GetPopularEnglishContent();
                
                var italianFilms = italianMovies.Where(c => c.ContentType == "Film").Take(15).ToList();
                var englishFilms = englishMovies.Where(c => c.ContentType == "Film").Take(15).ToList();
                
                // Pulisci contenuto esistente
                DynamicContentSections.Children.Clear();
                
                // Popola sezioni film
                await PopulateTMDbSection("🇮🇹 Film Italiani Popolari", italianFilms);
                await PopulateTMDbSection("🇺🇸 Film Inglesi Popolari", englishFilms);
                
                // Forza visibilità
                DynamicContentSections.Visibility = Visibility.Visible;
                DynamicContentSections.UpdateLayout();
                
                mainWindow?.ShowNotification($"✅ Caricati {italianFilms.Count + englishFilms.Count} film", NotificationType.Success);
                
                // Aggiorna stile pulsanti
                UpdateNavigationButtonStyles("Film");
                
                DebugWindow.AddDebugMessage($"✅ [TWEEST] Film caricati: IT={italianFilms.Count}, EN={englishFilms.Count}");
            }
            catch (Exception ex)
            {
                mainWindow?.ShowNotification($"❌ Errore caricamento film: {ex.Message}", NotificationType.Error);
            }
        }

        private async void BtnSerieTV_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                DebugWindow.AddDebugMessage("📺 [TWEEST] BtnSerieTV_Click chiamato");
                mainWindow?.ShowNotification("📺 Caricamento serie TV...", NotificationType.Loading);
                
                // Serie TV italiane e inglesi
                var italianContent = await tmdbManager.GetPopularItalianContent();
                var englishContent = await tmdbManager.GetPopularEnglishContent();
                
                var italianTV = italianContent.Where(c => c.ContentType == "Serie TV").Take(15).ToList();
                var englishTV = englishContent.Where(c => c.ContentType == "Serie TV").Take(15).ToList();
                
                // Pulisci contenuto esistente
                DynamicContentSections.Children.Clear();
                
                // Popola sezioni serie TV
                await PopulateTMDbSection("🇮🇹 Serie TV Italiane Popolari", italianTV);
                await PopulateTMDbSection("🇺🇸 Serie TV Inglesi Popolari", englishTV);
                
                // Forza visibilità
                DynamicContentSections.Visibility = Visibility.Visible;
                DynamicContentSections.UpdateLayout();
                
                mainWindow?.ShowNotification($"✅ Caricate {italianTV.Count + englishTV.Count} serie TV", NotificationType.Success);
                
                // Aggiorna stile pulsanti
                UpdateNavigationButtonStyles("Serie TV");
                
                DebugWindow.AddDebugMessage($"✅ [TWEEST] Serie TV caricate: IT={italianTV.Count}, EN={englishTV.Count}");
            }
            catch (Exception ex)
            {
                mainWindow?.ShowNotification($"❌ Errore caricamento serie TV: {ex.Message}", NotificationType.Error);
            }
        }

        private async void BtnDocumentari_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                DebugWindow.AddDebugMessage("📚 [TWEEST] BtnDocumentari_Click chiamato");
                mainWindow?.ShowNotification("📚 Caricamento documentari...", NotificationType.Loading);
                
                // Documentari italiani e inglesi
                var italianDocs = await tmdbManager.GetPopularDocumentaries("it-IT");
                var englishDocs = await tmdbManager.GetPopularDocumentaries("en-US");
                
                // Pulisci contenuto esistente
                DynamicContentSections.Children.Clear();
                
                // Popola sezioni documentari
                await PopulateTMDbSection("🇮🇹 Documentari Italiani", italianDocs.Take(12).ToList());
                await PopulateTMDbSection("🇺🇸 Documentari Inglesi", englishDocs.Take(12).ToList());
                
                // Forza visibilità
                DynamicContentSections.Visibility = Visibility.Visible;
                DynamicContentSections.UpdateLayout();
                
                mainWindow?.ShowNotification($"✅ Caricati {italianDocs.Count + englishDocs.Count} documentari", NotificationType.Success);
                
                // Aggiorna stile pulsanti
                UpdateNavigationButtonStyles("Documentari");
                
                DebugWindow.AddDebugMessage($"✅ [TWEEST] Documentari caricati: IT={italianDocs.Count}, EN={englishDocs.Count}");
            }
            catch (Exception ex)
            {
                mainWindow?.ShowNotification($"❌ Errore caricamento documentari: {ex.Message}", NotificationType.Error);
            }
        }

        private void BtnRicerca_Click(object sender, RoutedEventArgs e)
        {
            // Focus sulla barra di ricerca
            TxtTMDbSearch.Focus();
        }


        // 🎬 GESTORI HERO SECTION
        private async void BtnHeroPlay_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                DebugWindow.AddDebugMessage("🎬 [TWEEST] BtnHeroPlay_Click chiamato");
                DebugWindow.AddDebugMessage($"🔍 [TWEEST] featuredContent null? {featuredContent == null}");
                DebugWindow.AddDebugMessage($"🔍 [TWEEST] featuredContent count: {featuredContent?.Count ?? 0}");
                DebugWindow.AddDebugMessage($"🔍 [TWEEST] currentHeroIndex: {currentHeroIndex}");
                
                if (featuredContent != null && featuredContent.Any())
                {
                    var currentContent = featuredContent[currentHeroIndex];
                    DebugWindow.AddDebugMessage($"🎬 [TWEEST] Contenuto hero: {currentContent.Title} (ID: {currentContent.Id})");
                    mainWindow?.ShowNotification($"🎬 Caricamento: {currentContent.Title}...", NotificationType.Loading);
                    
                    // Ottieni dettagli completi con trailer
                    var details = await tmdbManager.GetContentDetails(currentContent);
                    DebugWindow.AddDebugMessage($"🔍 [TWEEST] Details null? {details == null}");
                    DebugWindow.AddDebugMessage($"🔍 [TWEEST] TrailerUrl: {details?.TrailerUrl ?? "NULL"}");
                    
                    if (details != null && !string.IsNullOrEmpty(details.TrailerUrl))
                    {
                        // APRI PLAYER FULLSCREEN come Netflix
                        var embedUrl = details.TrailerUrl.Replace("watch?v=", "embed/");
                        
                        DebugWindow.AddDebugMessage($"🎬 [TWEEST] Apertura fullscreen: {currentContent.Title}");
                        DebugWindow.AddDebugMessage($"🔗 [TWEEST] URL embed: {embedUrl}");
                        
                        // Usa il metodo ShowTweestFullscreen di MainWindow
                        mainWindow?.ShowTweestFullscreen(embedUrl, currentContent.Title);
                        
                        mainWindow?.ShowNotification($"▶️ {currentContent.Title}", NotificationType.Success);
                        DebugWindow.AddDebugMessage("✅ [TWEEST] Player fullscreen aperto");
                    }
                    else
                    {
                        // FALLBACK: Usa PlayContent per cercare trailer
                        DebugWindow.AddDebugMessage($"⚠️ [TWEEST] Trailer non trovato, provo PlayContent...");
                        await PlayContent(currentContent);
                    }
                }
                else
                {
                    mainWindow?.ShowNotification("❌ Nessun contenuto disponibile", NotificationType.Warning);
                    DebugWindow.AddDebugMessage("❌ [TWEEST] featuredContent vuoto o null");
                }
            }
            catch (Exception ex)
            {
                mainWindow?.ShowNotification($"❌ Errore: {ex.Message}", NotificationType.Error);
                DebugWindow.AddDebugMessage($"❌ [TWEEST] Errore BtnHeroPlay_Click: {ex.Message}");
                DebugWindow.AddDebugMessage($"❌ [TWEEST] Stack trace: {ex.StackTrace}");
            }
        }

        private async void BtnHeroInfo_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (featuredContent != null && featuredContent.Any())
                {
                    var currentContent = featuredContent[currentHeroIndex];
                    await ShowTMDbDetails(currentContent);
                }
                else
                {
                    mainWindow?.ShowNotification("❌ Nessun contenuto in evidenza disponibile", NotificationType.Warning);
                }
            }
            catch (Exception ex)
            {
                mainWindow?.ShowNotification($"❌ Errore dettagli: {ex.Message}", NotificationType.Error);
            }
        }

        // 🎨 AGGIORNA STILE PULSANTI NAVIGAZIONE
        private void UpdateNavigationButtonStyles(string activeSection)
        {
            // Reset tutti i pulsanti
            BtnFilmLegali.Background = new SolidColorBrush(Color.FromArgb(128, 0, 0, 0));
            BtnSerieTV.Background = new SolidColorBrush(Color.FromArgb(128, 0, 0, 0));
            BtnDocumentari.Background = new SolidColorBrush(Color.FromArgb(128, 0, 0, 0));
            
            BtnFilmLegali.Foreground = Brushes.LightGray;
            BtnSerieTV.Foreground = Brushes.LightGray;
            BtnDocumentari.Foreground = Brushes.LightGray;
            
            // Evidenzia sezione attiva
            switch (activeSection)
            {
                case "Film":
                    BtnFilmLegali.Background = new SolidColorBrush(Color.FromArgb(255, 30, 136, 229));
                    BtnFilmLegali.Foreground = Brushes.White;
                    break;
                case "Serie TV":
                    BtnSerieTV.Background = new SolidColorBrush(Color.FromArgb(255, 30, 136, 229));
                    BtnSerieTV.Foreground = Brushes.White;
                    break;
                case "Documentari":
                    BtnDocumentari.Background = new SolidColorBrush(Color.FromArgb(255, 30, 136, 229));
                    BtnDocumentari.Foreground = Brushes.White;
                    break;
            }
        }

        // 🎯 POPOLA SEZIONE TMDB MIGLIORATA
        private async Task PopulateTMDbSection(string sectionTitle, List<TMDbContent> contents)
        {
            try
            {
                if (!contents.Any()) return;
                
                // Crea sezione
                var section = new StackPanel { Margin = new Thickness(0, 0, 0, 40) };
                
                // Titolo sezione
                var title = new TextBlock
                {
                    Text = sectionTitle,
                    FontSize = 24,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    Margin = new Thickness(0, 0, 0, 20)
                };
                section.Children.Add(title);
                
                // Scroll orizzontale per cards
                var scrollViewer = new ScrollViewer
                {
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                    Height = 300
                };
                
                var stackPanel = new StackPanel { Orientation = Orientation.Horizontal };
                
                // Aggiungi cards contenuti
                foreach (var content in contents)
                {
                    var card = CreateTMDbCard(content);
                    stackPanel.Children.Add(card);
                }
                
                scrollViewer.Content = stackPanel;
                section.Children.Add(scrollViewer);
                
                // Aggiungi sezione al contenitore principale
                DynamicContentSections.Children.Add(section);
            }
            catch (Exception ex)
            {
                mainWindow?.ShowNotification($"❌ Errore creazione sezione: {ex.Message}", NotificationType.Error);
            }
        }

        // 🎨 CREA CARD TMDB MODERNA CON POSTER HD
        private Border CreateTMDbCard(TMDbContent content)
        {
            var card = new Border
            {
                Width = 200,
                Height = 300,
                Margin = new Thickness(10, 0, 10, 0),
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(255, 20, 20, 20)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(255, 60, 60, 60)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };

            var grid = new Grid();
            
            // Immagine poster HD
            var image = new Image
            {
                Stretch = Stretch.UniformToFill,
                VerticalAlignment = VerticalAlignment.Top,
                Height = 220
            };
            
            // Carica poster HD da TMDb
            if (!string.IsNullOrEmpty(content.PosterPath))
            {
                try
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(content.PosterPath);
                    bitmap.EndInit();
                    image.Source = bitmap;
                }
                catch
                {
                    // Fallback: immagine placeholder
                    image.Source = null;
                }
            }
            
            grid.Children.Add(image);
            
            // Overlay hover con preview
            var hoverOverlay = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
                Opacity = 0,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            
            var hoverContent = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            
            var playButton = new Border
            {
                Width = 60,
                Height = 60,
                CornerRadius = new CornerRadius(30),
                Background = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)),
                Child = new TextBlock
                {
                    Text = "▶",
                    FontSize = 24,
                    Foreground = Brushes.Black,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            
            hoverContent.Children.Add(playButton);
            hoverOverlay.Child = hoverContent;
            grid.Children.Add(hoverOverlay);
            
            // Info overlay
            var infoPanel = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = new SolidColorBrush(Color.FromArgb(220, 0, 0, 0)),
                Margin = new Thickness(0, 0, 0, 0)
            };
            
            var titleText = new TextBlock
            {
                Text = content.Title,
                Foreground = Brushes.White,
                FontWeight = FontWeights.SemiBold,
                FontSize = 12,
                Margin = new Thickness(8, 8, 8, 4),
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = 40
            };
            infoPanel.Children.Add(titleText);
            
            var typeText = new TextBlock
            {
                Text = $"{content.ContentType} • ⭐ {content.VoteAverage:F1}",
                Foreground = Brushes.LightGray,
                FontSize = 10,
                Margin = new Thickness(8, 0, 8, 8)
            };
            infoPanel.Children.Add(typeText);
            
            grid.Children.Add(infoPanel);
            card.Child = grid;
            
            // Click event per streaming
            card.MouseLeftButtonUp += async (s, e) => await PlayContent(content);
            
            // Hover effects Netflix-style
            card.MouseEnter += (s, e) => {
                card.RenderTransform = new ScaleTransform(1.05, 1.05);
                card.RenderTransformOrigin = new Point(0.5, 0.5);
                hoverOverlay.Background = new SolidColorBrush(Color.FromArgb(100, 0, 0, 0));
                hoverOverlay.Opacity = 1;
            };
            
            card.MouseLeave += (s, e) => {
                card.RenderTransform = new ScaleTransform(1.0, 1.0);
                hoverOverlay.Opacity = 0;
            };
            
            return card;
        }

        // 📋 MOSTRA DETTAGLI CONTENUTO TMDB
        private async Task ShowTMDbDetails(TMDbContent content)
        {
            try
            {
                mainWindow?.ShowNotification($"📋 Caricamento dettagli '{content.Title}'...", NotificationType.Loading);
                
                var details = await tmdbManager.GetContentDetails(content);
                
                if (details != null)
                {
                    var message = $"🎬 {details.Title}\n\n" +
                                 $"📝 {details.Overview}\n\n" +
                                 $"⭐ Voto: {details.VoteAverage:F1}/10\n" +
                                 $"📅 Data: {details.ReleaseDate}\n" +
                                 $"🎭 Generi: {string.Join(", ", details.Genres)}\n" +
                                 $"👥 Cast: {string.Join(", ", details.Cast.Take(3))}";
                    
                    if (!string.IsNullOrEmpty(details.TrailerUrl))
                    {
                        message += $"\n\n🎥 Trailer disponibile";
                        
                        // Carica trailer nel player WebView2 già collegato
                        WebView2? webView = null;
                        foreach (var child in PlayerArea.Children)
                        {
                            if (child is WebView2 wv)
                            {
                                webView = wv;
                                break;
                            }
                        }
                        
                        if (webView != null)
                        {
                            webView.NavigateToString($@"
                                <html>
                                <body style='margin:0;padding:0;background:#000;'>
                                    <iframe width='100%' height='100%' 
                                            src='{details.TrailerUrl.Replace("watch?v=", "embed/")}' 
                                            frameborder='0' allowfullscreen>
                                    </iframe>
                                </body>
                                </html>");
                        }
                    }
                    
                    mainWindow?.ShowNotification(message, NotificationType.Info, 10000);
                }
                else
                {
                    mainWindow?.ShowNotification($"❌ Impossibile caricare dettagli per '{content.Title}'", NotificationType.Error);
                }
            }
            catch (Exception ex)
            {
                mainWindow?.ShowNotification($"❌ Errore dettagli: {ex.Message}", NotificationType.Error);
            }
        }

        // 🌐 ACCESSO WEBVIEW2 CONDIVISO (DEPRECATO - Ora usa AttachSharedPlayer)
        // Il WebView2 viene gestito automaticamente dal sistema di continuità video universale

        // 📜 GESTORE SCROLL PRINCIPALE
        private void MainScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            // Effetto scroll per nascondere/mostrare hero
            var scrollViewer = sender as ScrollViewer;
            if (scrollViewer != null && HeroSection != null)
            {
                var scrollOffset = scrollViewer.VerticalOffset;
                var maxScroll = 300; // Pixel per nascondere completamente la hero
                
                // Calcola opacità e altezza basate sullo scroll
                var opacity = Math.Max(0, 1 - (scrollOffset / maxScroll));
                var height = Math.Max(200, 500 - (scrollOffset * 0.8));
                
                HeroSection.Opacity = opacity;
                HeroRow.Height = new GridLength(height);
            }
        }

        // 🖱️ GESTORE MOUSE WHEEL PER SCROLL MIGLIORATO
        private void MainScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var scrollViewer = sender as ScrollViewer;
            if (scrollViewer != null)
            {
                // Scroll più fluido e veloce
                var delta = e.Delta > 0 ? -120 : 120; // Inverti direzione per naturalezza
                scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset + delta);
                e.Handled = true; // Previeni il comportamento di default
            }
        }

        // 🎯 CARICA CONTENUTI INIZIALI NETFLIX-STYLE
        private async Task LoadInitialContent()
        {
            try
            {
                DebugWindow.AddDebugMessage("🎬 [TWEEST] Inizio LoadInitialContent()");
                mainWindow?.ShowNotification("⏳ Caricamento contenuti Netflix-style...", NotificationType.Loading);
                
                // Pulisci contenuto esistente
                DynamicContentSections.Children.Clear();
                DebugWindow.AddDebugMessage($"🗑️ [TWEEST] DynamicContentSections pulito, children: {DynamicContentSections.Children.Count}");
                
                // 🎬 CARICA DIRETTAMENTE I CONTENUTI POPOLARI
                DebugWindow.AddDebugMessage("📡 [TWEEST] Chiamata API TMDb...");
                var italianMovies = await tmdbManager.GetPopularItalianContent();
                var englishMovies = await tmdbManager.GetPopularEnglishContent();
                var documentaries = await tmdbManager.GetPopularDocumentaries();
                
                DebugWindow.AddDebugMessage($"📊 [TWEEST] API Response - IT: {italianMovies.Count}, EN: {englishMovies.Count}, Docs: {documentaries.Count}");
                
                // 🎬 SEZIONE FILM
                var italianFilms = italianMovies.Where(c => c.ContentType == "Film").Take(20).ToList();
                var englishFilms = englishMovies.Where(c => c.ContentType == "Film").Take(20).ToList();
                
                DebugWindow.AddDebugMessage($"🎬 [TWEEST] Film filtrati - IT: {italianFilms.Count}, EN: {englishFilms.Count}");
                
                if (italianFilms.Any())
                {
                    DebugWindow.AddDebugMessage("🇮🇹 [TWEEST] Popolamento film italiani...");
                    await PopulateTMDbSection("🇮🇹 Film Italiani Popolari", italianFilms);
                    DebugWindow.AddDebugMessage($"✅ [TWEEST] Caricati {italianFilms.Count} film italiani");
                }
                
                if (englishFilms.Any())
                {
                    DebugWindow.AddDebugMessage("🇺🇸 [TWEEST] Popolamento film inglesi...");
                    await PopulateTMDbSection("🇺🇸 Film Inglesi Popolari", englishFilms);
                    DebugWindow.AddDebugMessage($"✅ [TWEEST] Caricati {englishFilms.Count} film inglesi");
                }
                
                // 📺 SEZIONE SERIE TV
                var italianSeries = italianMovies.Where(c => c.ContentType == "Serie TV").Take(20).ToList();
                var englishSeries = englishMovies.Where(c => c.ContentType == "Serie TV").Take(20).ToList();
                
                DebugWindow.AddDebugMessage($"📺 [TWEEST] Serie filtrate - IT: {italianSeries.Count}, EN: {englishSeries.Count}");
                
                if (italianSeries.Any())
                {
                    DebugWindow.AddDebugMessage("📺 [TWEEST] Popolamento serie italiane...");
                    await PopulateTMDbSection("📺 Serie TV Italiane", italianSeries);
                    DebugWindow.AddDebugMessage($"✅ [TWEEST] Caricate {italianSeries.Count} serie italiane");
                }
                
                if (englishSeries.Any())
                {
                    DebugWindow.AddDebugMessage("📺 [TWEEST] Popolamento serie internazionali...");
                    await PopulateTMDbSection("📺 Serie TV Internazionali", englishSeries);
                    DebugWindow.AddDebugMessage($"✅ [TWEEST] Caricate {englishSeries.Count} serie internazionali");
                }
                
                // 📚 SEZIONE DOCUMENTARI
                if (documentaries.Any())
                {
                    DebugWindow.AddDebugMessage("📚 [TWEEST] Popolamento documentari...");
                    await PopulateTMDbSection("📚 Documentari", documentaries.Take(20).ToList());
                    DebugWindow.AddDebugMessage($"✅ [TWEEST] Caricati {documentaries.Count} documentari");
                }
                
                // Aggiorna stile pulsanti (Film attivo di default)
                UpdateNavigationButtonStyles("Film");
                
                var totalContent = italianFilms.Count + englishFilms.Count + italianSeries.Count + englishSeries.Count + documentaries.Count;
                DebugWindow.AddDebugMessage($"📊 [TWEEST] DynamicContentSections children finali: {DynamicContentSections.Children.Count}");
                DebugWindow.AddDebugMessage($"🎬 [TWEEST] Popolamento completato: {totalContent} contenuti totali");
                
                // 🔍 DEBUG VISIBILITÀ CONTAINER
                DebugWindow.AddDebugMessage($"👁️ [TWEEST] DynamicContentSections Visibility: {DynamicContentSections.Visibility}");
                DebugWindow.AddDebugMessage($"📏 [TWEEST] DynamicContentSections Height: {DynamicContentSections.ActualHeight}");
                DebugWindow.AddDebugMessage($"📐 [TWEEST] DynamicContentSections Width: {DynamicContentSections.ActualWidth}");
                
                // 🔧 FORZA VISIBILITÀ E AGGIORNAMENTO
                DynamicContentSections.Visibility = Visibility.Visible;
                DynamicContentSections.UpdateLayout();
                
                DebugWindow.AddDebugMessage("🔧 [TWEEST] Visibilità forzata e layout aggiornato");
                
                mainWindow?.ShowNotification($"✅ Caricati {totalContent} contenuti Netflix-style!", NotificationType.Success);
            }
            catch (Exception ex)
            {
                mainWindow?.ShowNotification($"❌ Errore caricamento iniziale: {ex.Message}", NotificationType.Error);
                DebugWindow.AddDebugMessage($"❌ [TWEEST] Errore popolamento: {ex.Message}");
                DebugWindow.AddDebugMessage($"❌ [TWEEST] Stack trace: {ex.StackTrace}");
            }
        }

        // 🎬 CARICA TUTTE LE CATEGORIE NETFLIX-STYLE
        private async Task LoadAllCategories()
        {
            try
            {
                // Carica contenuti da TMDb API
                var italianMovies = await tmdbManager.GetPopularItalianContent();
                var englishMovies = await tmdbManager.GetPopularEnglishContent();
                var documentaries = await tmdbManager.GetPopularDocumentaries();
                
                // 🎬 SEZIONE FILM
                var italianFilms = italianMovies.Where(c => c.ContentType == "Film").Take(20).ToList();
                var englishFilms = englishMovies.Where(c => c.ContentType == "Film").Take(20).ToList();
                
                if (italianFilms.Any())
                    await PopulateTMDbSection("🇮🇹 Film Italiani Popolari", italianFilms);
                if (englishFilms.Any())
                    await PopulateTMDbSection("🇺🇸 Film Inglesi Popolari", englishFilms);
                
                // 📺 SEZIONE SERIE TV
                var italianSeries = italianMovies.Where(c => c.ContentType == "Serie TV").Take(20).ToList();
                var englishSeries = englishMovies.Where(c => c.ContentType == "Serie TV").Take(20).ToList();
                
                if (italianSeries.Any())
                    await PopulateTMDbSection("📺 Serie TV Italiane", italianSeries);
                if (englishSeries.Any())
                    await PopulateTMDbSection("📺 Serie TV Internazionali", englishSeries);
                
                // 📚 SEZIONE DOCUMENTARI
                if (documentaries.Any())
                    await PopulateTMDbSection("📚 Documentari", documentaries.Take(20).ToList());
            }
            catch (Exception ex)
            {
                mainWindow?.ShowNotification($"❌ Errore caricamento categorie: {ex.Message}", NotificationType.Error);
            }
        }

        // 🎬 CARICAMENTO HERO SECTION DINAMICA
        private async Task LoadHeroSection()
        {
            try
            {
                // Carica contenuti popolari per la hero
                var popularContent = await tmdbManager.GetPopularEnglishContent();
                featuredContent = popularContent.Take(5).ToList();
                
                if (featuredContent.Any())
                {
                    await SetHeroContent(featuredContent.First());
                }
            }
            catch (Exception ex)
            {
                HeroTitle.Text = "TWEEST - Streaming Netflix-Style";
                HeroDescription.Text = "Scopri film, serie TV e documentari con database cinematografico professionale.";
            }
        }

        // 🎯 IMPOSTA CONTENUTO HERO
        private async Task SetHeroContent(TMDbContent content)
        {
            try
            {
                currentHeroContent = content;
                
                // Aggiorna testi
                HeroTitle.Text = content.Title;
                HeroDescription.Text = content.Overview.Length > 300 
                    ? content.Overview.Substring(0, 300) + "..." 
                    : content.Overview;
                
                // Carica immagine di sfondo
                if (!string.IsNullOrEmpty(content.BackdropPath))
                {
                    await LoadHeroImage(content.BackdropPath);
                }
                
                // Aggiungi gestori eventi ai pulsanti hero
                BtnHeroPlay.Click -= BtnHeroPlay_Click;
                BtnHeroPlay.Click += BtnHeroPlay_Click;
                BtnHeroInfo.Click -= BtnHeroInfo_Click;
                BtnHeroInfo.Click += BtnHeroInfo_Click;
            }
            catch (Exception ex)
            {
                // Fallback in caso di errore
                HeroTitle.Text = "TWEEST - Streaming Professionale";
                HeroDescription.Text = "Database cinematografico TMDb con migliaia di film e serie TV.";
            }
        }

        // 🖼️ CARICA IMMAGINE HERO
        private async Task LoadHeroImage(string imagePath)
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(imagePath);
                bitmap.EndInit();
                
                HeroBackgroundImage.Source = bitmap;
            }
            catch
            {
                // Fallback: mantieni sfondo nero
            }
        }

        // 🔄 AVVIA ROTAZIONE AUTOMATICA HERO
        private void StartHeroRotation()
        {
            heroRotationTimer = new Timer(RotateHeroContent, null, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(10));
        }

        // 🎲 RUOTA CONTENUTO HERO
        private async void RotateHeroContent(object? state)
        {
            try
            {
                if (featuredContent.Count > 1)
                {
                    var currentIndex = featuredContent.IndexOf(currentHeroContent!);
                    var nextIndex = (currentIndex + 1) % featuredContent.Count;
                    
                    await Dispatcher.InvokeAsync(async () =>
                    {
                        await SetHeroContent(featuredContent[nextIndex]);
                    });
                }
            }
            catch
            {
                // Ignora errori di rotazione
            }
        }


        // 🎬 AVVIA STREAMING CONTENUTO
        private async Task PlayContent(TMDbContent content)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [TWEEST] PlayContent chiamato per: {content.Title}");
                mainWindow?.ShowNotification($"🔍 Ricerca streaming: {content.Title}...", NotificationType.Loading);
                
                // STEP 1: CERCA CONTENUTO SU CB01
                DebugWindow.AddDebugMessage($"🔍 [TWEEST] Ricerca su CB01: {content.Title}");
                var cb01Results = await cb01Scraper.SearchMovies(content.Title);
                
                if (cb01Results.Any())
                {
                    // Prendi il primo risultato (più rilevante)
                    var cb01Content = cb01Results.First();
                    DebugWindow.AddDebugMessage($"✅ [TWEEST] Trovato su CB01: {cb01Content.Title}");
                    
                    // 📺 GESTIONE SERIE TV
                    if (cb01Content.Source.Contains("Serie") || cb01Content.Url.Contains("/serietv/"))
                    {
                        DebugWindow.AddDebugMessage($"📺 [TWEEST] Rilevata Serie TV, carico episodi...");
                        mainWindow?.ShowNotification($"📺 Caricamento episodi: {cb01Content.Title}...", NotificationType.Loading);
                        
                        var seasons = await cb01Scraper.GetSeriesEpisodes(cb01Content.Url);
                        
                        if (seasons.Any() && seasons[0].Episodes.Any())
                        {
                            // Mostra dialog con episodi
                            await ShowSeriesEpisodesDialog(cb01Content, seasons);
                            return;
                        }
                        else
                        {
                            DebugWindow.AddDebugMessage("⚠️ [TWEEST] Nessun episodio trovato per la serie");
                            mainWindow?.ShowNotification($"⚠️ Episodi non disponibili", NotificationType.Warning);
                        }
                    }
                    // 🎬 GESTIONE FILM
                    else
                    {
                        mainWindow?.ShowNotification($"🎬 Caricamento: {cb01Content.Title}...", NotificationType.Loading);
                        
                        // STEP 2: ESTRAI LINK STREAMING
                        var streamingUrl = await cb01Scraper.GetBestStreamingUrl(cb01Content.Url);
                        
                        if (!string.IsNullOrEmpty(streamingUrl))
                        {
                            DebugWindow.AddDebugMessage($"✅ [TWEEST] Link streaming trovato: {streamingUrl}");
                            
                            // APRI PLAYER FULLSCREEN con link diretto
                            mainWindow?.ShowTweestFullscreen(streamingUrl, content.Title);
                            mainWindow?.ShowNotification($"▶️ {content.Title}", NotificationType.Success);
                            DebugWindow.AddDebugMessage("✅ [TWEEST] Streaming avviato da CB01");
                            return;
                        }
                        else
                        {
                            DebugWindow.AddDebugMessage("⚠️ [TWEEST] Nessun link streaming trovato su CB01");
                        }
                    }
                }
                else
                {
                    DebugWindow.AddDebugMessage($"⚠️ [TWEEST] Contenuto non trovato su CB01: {content.Title}");
                }
                
                // FALLBACK: USA TRAILER TMDB
                DebugWindow.AddDebugMessage("🔄 [TWEEST] Fallback a trailer TMDb...");
                var details = await tmdbManager.GetContentDetails(content);
                
                if (details != null && !string.IsNullOrEmpty(details.TrailerUrl))
                {
                    var embedUrl = details.TrailerUrl.Replace("watch?v=", "embed/");
                    mainWindow?.ShowTweestFullscreen(embedUrl, content.Title);
                    mainWindow?.ShowNotification($"▶️ Trailer: {content.Title}", NotificationType.Success);
                    DebugWindow.AddDebugMessage("✅ [TWEEST] Trailer TMDb avviato (fallback)");
                }
                else
                {
                    // Ultimo fallback: mostra dettagli
                    DebugWindow.AddDebugMessage($"❌ [TWEEST] Nessun contenuto disponibile per {content.Title}");
                    await ShowTMDbDetails(content);
                    mainWindow?.ShowNotification($"ℹ️ Contenuto non disponibile: {content.Title}", NotificationType.Warning);
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST] Errore PlayContent: {ex.Message}");
                DebugWindow.AddDebugMessage($"❌ [TWEEST] Stack trace: {ex.StackTrace}");
                mainWindow?.ShowNotification($"❌ Errore: {ex.Message}", NotificationType.Error);
            }
        }

        // 🔄 CONTINUITÀ VIDEO: Collega il WebView2 condiviso al player TWEEST
        public async Task AttachSharedPlayer(WebView2 sharedWebView)
        {
            try
            {
                // Rimuovi il WebView2 condiviso da qualsiasi parent precedente
                if (sharedWebView.Parent is Panel previousParent)
                {
                    previousParent.Children.Remove(sharedWebView);
                }
                
                // Rimuovi eventuali WebView2 esistenti dal PlayerArea
                for (int i = PlayerArea.Children.Count - 1; i >= 0; i--)
                {
                    if (PlayerArea.Children[i] is WebView2)
                    {
                        PlayerArea.Children.RemoveAt(i);
                    }
                }
                
                // Aggiungi il WebView2 condiviso al PlayerArea
                PlayerArea.Children.Add(sharedWebView);
                
                // Assicurati che il WebView2 riempia tutto lo spazio
                sharedWebView.HorizontalAlignment = HorizontalAlignment.Stretch;
                sharedWebView.VerticalAlignment = VerticalAlignment.Stretch;
                sharedWebView.Visibility = Visibility.Visible;
                
                // Espandi l'area player per mostrare il contenuto
                PlayerRow.Height = new GridLength(400);
                
                DebugWindow.AddDebugMessage("🎬 [TweestPage] WebView2 condiviso collegato al player TWEEST");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TweestPage] Errore collegamento WebView2: {ex.Message}");
            }
        }

        // 🔄 CONTINUITÀ VIDEO: Rimuovi il WebView2 condiviso dal player TWEEST
        public void DetachSharedPlayer()
        {
            try
            {
                // Rimuovi tutti i WebView2 dal PlayerArea
                for (int i = PlayerArea.Children.Count - 1; i >= 0; i--)
                {
                    if (PlayerArea.Children[i] is WebView2)
                    {
                        PlayerArea.Children.RemoveAt(i);
                    }
                }
                
                // Nascondi l'area player
                PlayerRow.Height = new GridLength(0);
                
                DebugWindow.AddDebugMessage("🔄 [TweestPage] WebView2 condiviso rimosso dal player TWEEST");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TweestPage] Errore rimozione WebView2: {ex.Message}");
            }
        }

        // 📺 MOSTRA DIALOG EPISODI SERIE TV
        private async Task ShowSeriesEpisodesDialog(CB01Content series, List<SeriesSeason> seasons)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📺 [TWEEST] Apertura dialog episodi per: {series.Title}");
                
                // Crea finestra dialog
                var dialog = new Window
                {
                    Title = $"📺 {series.Title} - Episodi",
                    Width = 800,
                    Height = 600,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen,
                    Background = new SolidColorBrush(Color.FromRgb(20, 20, 20)),
                    Foreground = Brushes.White
                };

                var mainGrid = new Grid();
                mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

                // Header con titolo e selector stagioni
                var headerPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(20, 20, 20, 10),
                    HorizontalAlignment = HorizontalAlignment.Center
                };

                var titleText = new TextBlock
                {
                    Text = series.Title,
                    FontSize = 24,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    Margin = new Thickness(0, 0, 20, 0)
                };
                headerPanel.Children.Add(titleText);

                // ComboBox stagioni
                var seasonSelector = new ComboBox
                {
                    Width = 150,
                    FontSize = 14,
                    Background = new SolidColorBrush(Color.FromRgb(40, 40, 40)),
                    Foreground = Brushes.White
                };

                foreach (var season in seasons)
                {
                    seasonSelector.Items.Add($"Stagione {season.SeasonNumber}");
                }
                seasonSelector.SelectedIndex = 0;
                headerPanel.Children.Add(seasonSelector);

                Grid.SetRow(headerPanel, 0);
                mainGrid.Children.Add(headerPanel);

                // ScrollViewer per episodi
                var scrollViewer = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Margin = new Thickness(20)
                };

                var episodesPanel = new StackPanel();
                scrollViewer.Content = episodesPanel;
                Grid.SetRow(scrollViewer, 1);
                mainGrid.Children.Add(scrollViewer);

                // Funzione per popolare episodi
                Action<int> populateEpisodes = (seasonIndex) =>
                {
                    episodesPanel.Children.Clear();
                    var selectedSeason = seasons[seasonIndex];

                    foreach (var episode in selectedSeason.Episodes)
                    {
                        var episodeCard = new Border
                        {
                            Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
                            BorderBrush = new SolidColorBrush(Color.FromRgb(60, 60, 60)),
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(8),
                            Margin = new Thickness(0, 0, 0, 10),
                            Padding = new Thickness(15),
                            Cursor = Cursors.Hand
                        };

                        var cardGrid = new Grid();
                        cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                        cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                        // Numero episodio
                        var epNumber = new TextBlock
                        {
                            Text = episode.EpisodeNumber == 0 ? "★" : episode.EpisodeNumber.ToString(),
                            FontSize = 32,
                            FontWeight = FontWeights.Bold,
                            Foreground = new SolidColorBrush(Color.FromRgb(30, 136, 229)),
                            VerticalAlignment = VerticalAlignment.Center,
                            Margin = new Thickness(0, 0, 20, 0)
                        };
                        Grid.SetColumn(epNumber, 0);
                        cardGrid.Children.Add(epNumber);

                        // Info episodio
                        var infoPanel = new StackPanel();
                        
                        var epTitle = new TextBlock
                        {
                            Text = episode.EpisodeNumber == 0 ? "Serie Completa" : $"Episodio {episode.EpisodeNumber}",
                            FontSize = 18,
                            FontWeight = FontWeights.SemiBold,
                            Foreground = Brushes.White
                        };
                        infoPanel.Children.Add(epTitle);

                        var linksText = new TextBlock
                        {
                            Text = $"{episode.Links.Count} link disponibili: {string.Join(", ", episode.Links.Select(l => l.Provider))}",
                            FontSize = 12,
                            Foreground = Brushes.LightGray,
                            Margin = new Thickness(0, 5, 0, 0)
                        };
                        infoPanel.Children.Add(linksText);

                        Grid.SetColumn(infoPanel, 1);
                        cardGrid.Children.Add(infoPanel);

                        episodeCard.Child = cardGrid;

                        // Click per riprodurre
                        episodeCard.MouseLeftButtonUp += (s, e) =>
                        {
                            if (episode.Links.Any())
                            {
                                var firstLink = episode.Links.First();
                                var episodeTitle = episode.EpisodeNumber == 0 
                                    ? $"{series.Title} - Serie Completa"
                                    : $"{series.Title} - S{episode.SeasonNumber}E{episode.EpisodeNumber}";
                                
                                mainWindow?.ShowTweestFullscreen(firstLink.Url, episodeTitle);
                                mainWindow?.ShowNotification($"▶️ {episodeTitle}", NotificationType.Success);
                                dialog.Close();
                            }
                        };

                        // Hover effect
                        episodeCard.MouseEnter += (s, e) =>
                        {
                            episodeCard.Background = new SolidColorBrush(Color.FromRgb(40, 40, 40));
                        };
                        episodeCard.MouseLeave += (s, e) =>
                        {
                            episodeCard.Background = new SolidColorBrush(Color.FromRgb(30, 30, 30));
                        };

                        episodesPanel.Children.Add(episodeCard);
                    }
                };

                // Popola episodi iniziali
                populateEpisodes(0);

                // Event handler cambio stagione
                seasonSelector.SelectionChanged += (s, e) =>
                {
                    if (seasonSelector.SelectedIndex >= 0)
                    {
                        populateEpisodes(seasonSelector.SelectedIndex);
                    }
                };

                dialog.Content = mainGrid;
                dialog.ShowDialog();

                mainWindow?.ShowNotification($"✅ Dialog episodi chiuso", NotificationType.Success);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST] Errore dialog episodi: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore: {ex.Message}", NotificationType.Error);
            }
        }

        // =====================================================
        // CINEMA AI CHATBOT
        // =====================================================
        
        /// <summary>
        /// Gestisce click su FAB Cinema AI in TWEEST3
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
                    _cinemaChatWindow = new CinemaChatWindow(userName, "tweest", mainWindow, this);
                    
                    // Posiziona la finestra a destra di TWEEST3
                    if (mainWindow != null)
                    {
                        var workArea = SystemParameters.WorkArea;
                        var margin = 20;
                        var targetLeft = mainWindow.Left + mainWindow.Width - _cinemaChatWindow.Width - margin;
                        var targetTop = mainWindow.Top + 100;

                        _cinemaChatWindow.Left = Math.Min(
                            Math.Max(targetLeft, workArea.Left + margin),
                            workArea.Right - _cinemaChatWindow.Width - margin);

                        _cinemaChatWindow.Top = Math.Min(
                            Math.Max(targetTop, workArea.Top + margin),
                            workArea.Bottom - _cinemaChatWindow.Height - margin);
                    }
                    
                    DebugWindow.AddDebugMessage($"🎭 [TWEEST] Cinema AI creato per utente: {userName}");
                }
                else
                {
                    // Aggiorna contesto se la finestra esiste già
                    _cinemaChatWindow.ChangeContext("tweest", mainWindow, this);

                    if (mainWindow != null)
                    {
                        var workArea = SystemParameters.WorkArea;
                        var margin = 20;
                        var targetLeft = mainWindow.Left + mainWindow.Width - _cinemaChatWindow.Width - margin;
                        var targetTop = mainWindow.Top + 100;

                        _cinemaChatWindow.Left = Math.Min(
                            Math.Max(targetLeft, workArea.Left + margin),
                            workArea.Right - _cinemaChatWindow.Width - margin);

                        _cinemaChatWindow.Top = Math.Min(
                            Math.Max(targetTop, workArea.Top + margin),
                            workArea.Bottom - _cinemaChatWindow.Height - margin);
                    }
                }
                
                // Mostra la finestra
                _cinemaChatWindow.ShowChat();
                
                DebugWindow.AddDebugMessage("🎭 [TWEEST] Cinema AI attivato da TWEEST3");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST] Errore apertura Cinema AI: {ex.Message}");
                
                // Fallback: mostra messaggio di errore
                MessageBox.Show("❌ Errore nell'apertura di Cinema AI. Riprova!", 
                               "Cinema AI - TWEEST", 
                               MessageBoxButton.OK, 
                               MessageBoxImage.Warning);
            }
        }
        
        /// <summary>
        /// Ottiene i contenuti attualmente caricati per Cinema AI
        /// </summary>
        public List<TMDbContent> GetLoadedContent()
        {
            try
            {
                var loadedContent = new List<TMDbContent>();
                
                // Aggiungi contenuto hero se disponibile
                if (currentHeroContent != null)
                {
                    loadedContent.Add(currentHeroContent);
                }
                
                // Aggiungi contenuto in evidenza
                loadedContent.AddRange(featuredContent);
                
                DebugWindow.AddDebugMessage($"🎬 [TWEEST] Contenuti disponibili per Cinema AI: {loadedContent.Count}");
                return loadedContent;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST] Errore recupero contenuti: {ex.Message}");
                return new List<TMDbContent>();
            }
        }
        
        /// <summary>
        /// Avvia riproduzione di un contenuto specifico per Cinema AI
        /// </summary>
        public async Task PlayContent(int tmdbId, string title)
        {
            try
            {
                DebugWindow.AddDebugMessage($"▶️ [TWEEST] Cinema AI richiede riproduzione: {title} (ID: {tmdbId})");
                
                // Cerca il contenuto nei dati caricati
                var content = GetLoadedContent().FirstOrDefault(c => c.Id == tmdbId);
                
                if (content != null)
                {
                    // Usa il metodo esistente per mostrare dettagli e avviare riproduzione
                    await ShowTMDbDetails(content);
                    mainWindow?.ShowNotification($"▶️ Riproduzione avviata: {title}", NotificationType.Success);
                }
                else
                {
                    // Cerca su TMDb se non è nei contenuti caricati
                    var searchResults = await tmdbManager.SearchMultiContent(title);
                    var foundContent = searchResults.FirstOrDefault(c => c.Id == tmdbId);
                    
                    if (foundContent != null)
                    {
                        await ShowTMDbDetails(foundContent);
                        mainWindow?.ShowNotification($"▶️ Riproduzione avviata: {title}", NotificationType.Success);
                    }
                    else
                    {
                        mainWindow?.ShowNotification($"❌ Contenuto non trovato: {title}", NotificationType.Error);
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST] Errore riproduzione Cinema AI: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore riproduzione: {ex.Message}", NotificationType.Error);
            }
        }

    }
}
