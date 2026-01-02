using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Wpf;

namespace SKYEmulator
{
    /// <summary>
    /// 🎬 TWEEST 3 - CB01 NETFLIX STYLE
    /// Interfaccia streaming identica a Netflix con scraping CB01
    /// </summary>
    public partial class Tweest3Page : UserControl
    {
        private MainWindow? mainWindow;
        private CB01Scraper cb01Scraper;
        private AltaDefinizioneScraper altaDefScraper; // Fallback AltaDefinizione
        private EuroStreamingScraper euroStreamingScraper; // 🔥 NUOVO: Fallback EuroStreaming
        private TMDbManager tmdbManager; // TMDb per upcoming
        private List<HybridContent> featuredHybridContent = new(); // Per hero con link corretti
        private int currentHeroIndex = 0;
        private System.Windows.Threading.DispatcherTimer? heroTimer;
        private System.Windows.Threading.DispatcherTimer? dateTimeTimer; // Timer per data/ora
        private string currentCategory = "Home";
        
        // TRACCIAMENTO PAGINE PER "MOSTRA ALTRI"
        private int currentHomePage = 1;
        private string currentGenre = "";
        private int currentGenrePage = 1;
        private int currentCategoryPage = 1; // Per Film e Serie TV
        private int currentFilmPage = 1;
        private int currentSeriePage = 1;
        private int currentTopRatedPage = 1;
        private int currentNewMoviesPage = 1; // Nuovi Film anno corrente
        private int currentNewSeriesPage = 1; // Nuove Serie TV anno corrente
        private int currentPage = 1; // Nuovo: numeratore di pagina
        
        // 👁️ OSSERVATI DI RECENTE (apertura dialog, max 20) - PERSISTENTE
        private static List<HybridContent> recentlyObserved = new();
        
        // ▶️ GUARDATI (streaming effettivo avviato, max 20) - PERSISTENTE
        private static List<HybridContent> actuallyWatched = new();
        
        // CONSIGLIATI BASATI SU ULTIMO VISTO - PERSISTENTE
        private static List<HybridContent> recommendedContent = new();
        
        // ❤️ PREFERITI (aggiunti manualmente dall'utente, max 50) - PERSISTENTE
        private static List<HybridContent> favoriteContent = new();
        
        // 📊 PROGRESSO VISIONE (NETFLIX-STYLE "CONTINUA A GUARDARE")
        private static List<WatchProgressItem> watchProgress = new();
        
        // 📅 IN ARRIVO QUESTA SETTIMANA (CACHE 24H)
        private static List<HybridContent> upcomingThisWeek = new();
        private static DateTime upcomingLastUpdate = DateTime.MinValue;
        
        // PATH FILE PERSISTENZA
        private static readonly string RECENTLY_OBSERVED_FILE = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SKYEmulator", "tweest_recently_observed.json");
        
        private static readonly string ACTUALLY_WATCHED_FILE = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SKYEmulator", "tweest_actually_watched.json");
        
        private static readonly string RECOMMENDED_FILE = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SKYEmulator", "tweest_recommended.json");
        
        private static readonly string FAVORITES_FILE = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SKYEmulator", "tweest_favorites.json");
        
        // TRACCIAMENTO CONTENUTI GIÀ CARICATI (per evitare duplicati)
        private HashSet<string> loadedContentUrls = new();

        // Finestra Cinema AI condivisa con HOME/TWEEST
        private CinemaChatWindow? _cinemaChatWindow;

        public Tweest3Page()
        {
            InitializeComponent();
            cb01Scraper = new CB01Scraper();
            altaDefScraper = new AltaDefinizioneScraper(); // Fallback AltaDefinizione
            euroStreamingScraper = new EuroStreamingScraper(); // 🔥 Fallback EuroStreaming
            tmdbManager = new TMDbManager(); // TMDb per upcoming
            
            // Sottoscrivi al cambio lingua
            LocalizationManager.Instance.LanguageChanged += OnLanguageChanged;
            
            // Carica e mostra il nome utente
            UpdateUserNameDisplay();
            
            Loaded += Tweest3Page_Loaded;
        }

        // =====================================================
        // CINEMA AI CHATBOT (FAB)
        // =====================================================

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
                    _cinemaChatWindow = new CinemaChatWindow(userName, "tweest", mainWindow, null, this);

                    // Posiziona la finestra a destra della MainWindow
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

                    DebugWindow.AddDebugMessage($"🎭 [TWEEST3] Cinema AI creato per utente: {userName}");
                }
                else
                {
                    // Aggiorna contesto se la finestra esiste già
                    _cinemaChatWindow.ChangeContext("tweest", mainWindow, null, this);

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

                DebugWindow.AddDebugMessage("🎭 [TWEEST3] Cinema AI attivato da TWEEST 3");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST3] Errore apertura Cinema AI: {ex.Message}");

                MessageBox.Show("❌ Errore nell'apertura di Cinema AI. Riprova!",
                               "Cinema AI - TWEEST 3",
                               MessageBoxButton.OK,
                               MessageBoxImage.Warning);
            }
        }

        public async Task OpenDetailsFromCinemaAIByCB01Url(string cb01Url, string title)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(cb01Url))
                {
                    await OpenDetailsFromCinemaAI(title);
                    return;
                }

                var allContent = new List<HybridContent>();
                allContent.AddRange(featuredHybridContent);
                allContent.AddRange(recentlyObserved);
                allContent.AddRange(actuallyWatched);
                allContent.AddRange(recommendedContent);
                allContent.AddRange(favoriteContent);
                allContent.AddRange(upcomingThisWeek);

                var match = allContent.FirstOrDefault(c => string.Equals(c.CB01Url, cb01Url, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    ShowContentDetails(match);
                    return;
                }

                var hybridManager = new HybridContentManager();
                var cb01Results = await hybridManager.SearchHybridContent(title);
                match = cb01Results?.FirstOrDefault(c => string.Equals(c.CB01Url, cb01Url, StringComparison.OrdinalIgnoreCase));

                if (match != null)
                {
                    ShowContentDetails(match);
                }
                else
                {
                    await OpenDetailsFromCinemaAI(title);
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaAI→TWEEST3] Errore OpenDetailsFromCinemaAIByCB01Url: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore apertura dettagli: {ex.Message}", NotificationType.Error);
            }
        }

        public async Task PlayFromCinemaAIByCB01Url(string cb01Url, string title, string provider)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(cb01Url))
                {
                    await PlayFromCinemaAI(title, title);
                    await PlayDialogContentWithProvider(provider);
                    return;
                }

                HybridContent? match = null;

                static string NormalizeCb01Url(string? url)
                {
                    if (string.IsNullOrWhiteSpace(url)) return string.Empty;
                    return url.Trim().TrimEnd('/');
                }

                var normalizedCb01Url = NormalizeCb01Url(cb01Url);

                var allContent = new List<HybridContent>();
                allContent.AddRange(featuredHybridContent);
                allContent.AddRange(recentlyObserved);
                allContent.AddRange(actuallyWatched);
                allContent.AddRange(recommendedContent);
                allContent.AddRange(favoriteContent);
                allContent.AddRange(upcomingThisWeek);

                match = allContent.FirstOrDefault(c => string.Equals(NormalizeCb01Url(c.CB01Url), normalizedCb01Url, StringComparison.OrdinalIgnoreCase));

                if (match == null)
                {
                    match = new HybridContent
                    {
                        Title = title,
                        CB01Url = cb01Url,
                        HasStreamingLink = true,
                        ContentType = (!string.IsNullOrEmpty(cb01Url) && (cb01Url.Contains("/serietv/") || cb01Url.Contains("/serie-tv/"))) ? "tv" : "movie"
                    };
                }

                currentDialogContent = match;
                await PlayDialogContentWithProvider(provider);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaAI→TWEEST3] Errore PlayFromCinemaAIByCB01Url: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore avvio riproduzione: {ex.Message}", NotificationType.Error);
            }
        }

        public async Task PlayFromCinemaAIByCB01UrlFromChatCard(string cb01UrlB64, string title, string provider)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(cb01UrlB64))
                {
                    await PlayFromCinemaAIByCB01Url("", title, provider);
                    return;
                }

                var cb01Url = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(cb01UrlB64));
                await PlayFromCinemaAIByCB01Url(cb01Url, title, provider);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaAI→TWEEST3] Errore PlayFromCinemaAIByCB01UrlFromChatCard: {ex.Message}");
                await PlayFromCinemaAIByCB01Url("", title, provider);
            }
        }

        public async Task OpenDetailsFromCinemaAIByCB01UrlFromChatCard(string cb01UrlB64, string title)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(cb01UrlB64))
                {
                    await OpenDetailsFromCinemaAI(title);
                    return;
                }

                var cb01Url = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(cb01UrlB64));
                await OpenDetailsFromCinemaAIByCB01Url(cb01Url, title);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaAI→TWEEST3] Errore OpenDetailsFromCinemaAIByCB01UrlFromChatCard: {ex.Message}");
                await OpenDetailsFromCinemaAI(title);
            }
        }

        public void SetMainWindow(MainWindow window)
        {
            mainWindow = window;
        }
        
        /// <summary>
        /// Apertura dettagli contenuto richiesta da Cinema AI (TWEEST3)
        /// Usa le stesse card/dialog già esistenti, senza modificare la logica di playback.
        /// </summary>
        public async Task OpenDetailsFromCinemaAI(string title)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [CinemaAI→TWEEST3] Richiesta dettagli per: {title}");

                var candidates = new List<HybridContent>();
                candidates.AddRange(featuredHybridContent);
                candidates.AddRange(recentlyObserved);
                candidates.AddRange(actuallyWatched);
                candidates.AddRange(recommendedContent);
                candidates.AddRange(upcomingThisWeek);

                // Match esatto sul titolo
                HybridContent? match = candidates
                    .FirstOrDefault(c => c.Title.Equals(title, StringComparison.OrdinalIgnoreCase));

                // Fallback: match parziale (contiene il titolo richiesto)
                if (match == null)
                {
                    match = candidates.FirstOrDefault(c =>
                        c.Title.IndexOf(title, StringComparison.OrdinalIgnoreCase) >= 0);
                }

                if (match == null)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [CinemaAI→TWEEST3] Nessun contenuto trovato per titolo: {title}");
                    mainWindow?.ShowNotification($"❌ Contenuto non trovato: {title}", NotificationType.Error);
                    return;
                }

                DebugWindow.AddDebugMessage($"✅ [CinemaAI→TWEEST3] Contenuto trovato: {match.Title} (Year: {match.Year}, Type: {match.ContentType})");

                // Usa la logica esistente del dialog integrato
                ShowContentDetails(match);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaAI→TWEEST3] Errore OpenDetailsFromCinemaAI: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore apertura dettagli: {ex.Message}", NotificationType.Error);
            }
        }
        
        /// <summary>
        /// Apre il ContentDialog dalla chat IA usando TMDb ID
        /// </summary>
        public async Task OpenContentDialogFromChat(int tmdbId, string title)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [CinemaChat→TWEEST3] Apertura dialog per: {title} (TMDb ID: {tmdbId})");
                
                // Cerca nei contenuti caricati
                var allContent = new List<HybridContent>();
                allContent.AddRange(featuredHybridContent);
                allContent.AddRange(recentlyObserved);
                allContent.AddRange(actuallyWatched);
                allContent.AddRange(recommendedContent);
                allContent.AddRange(favoriteContent);
                allContent.AddRange(upcomingThisWeek);
                
                // Cerca per titolo (HybridContent non ha TMDbId come proprietà diretta)
                var match = allContent.FirstOrDefault(c => 
                    c.Title.Equals(title, StringComparison.OrdinalIgnoreCase));
                
                if (match != null)
                {
                    DebugWindow.AddDebugMessage($"✅ [CinemaChat→TWEEST3] Contenuto trovato in cache: {match.Title}");
                    ShowContentDetails(match);
                    return;
                }
                
                // Se non trovato in cache, cerca su CB01 e TMDb
                DebugWindow.AddDebugMessage($"🔍 [CinemaChat→TWEEST3] Contenuto non in cache, cerco su CB01...");
                
                // Usa HybridContentManager per cercare
                var hybridManager = new HybridContentManager();
                var cb01Results = await hybridManager.SearchHybridContent(title);
                
                if (cb01Results != null && cb01Results.Any())
                {
                    // Cerca match per titolo esatto
                    match = cb01Results.FirstOrDefault(c => 
                        c.Title.Equals(title, StringComparison.OrdinalIgnoreCase));
                    
                    if (match == null)
                    {
                        // Fallback: match parziale
                        match = cb01Results.FirstOrDefault(c =>
                            c.Title.IndexOf(title, StringComparison.OrdinalIgnoreCase) >= 0);
                    }
                }
                
                if (match != null)
                {
                    DebugWindow.AddDebugMessage($"✅ [CinemaChat→TWEEST3] Contenuto trovato: {match.Title}");
                    ShowContentDetails(match);
                }
                else
                {
                    DebugWindow.AddDebugMessage($"⚠️ [CinemaChat→TWEEST3] Contenuto non trovato: {title}");
                    mainWindow?.ShowNotification($"❌ Non trovo '{title}' su CB01", NotificationType.Error);
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat→TWEEST3] Errore: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore: {ex.Message}", NotificationType.Error);
            }
        }
        
        /// <summary>
        /// Avvia il dialog dettagli da Cinema AI cercando su CB01 (come la ricerca manuale)
        /// </summary>
        public async Task PlayFromCinemaAI(string query, string originalTitleForMatch)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [CinemaAI→TWEEST3] Richiesta PLAY per query: {query}");

                // 1) CERCA SU CB01 (film + serie) con la stessa pipeline della ricerca manuale
                var cb01ResultsMovies = await cb01Scraper.SearchMovies(query);
                var cb01ResultsSeries = await cb01Scraper.SearchSeries(query);

                var allCB01Results = new List<CB01Content>();
                allCB01Results.AddRange(cb01ResultsMovies);
                allCB01Results.AddRange(cb01ResultsSeries);

                DebugWindow.AddDebugMessage($"📊 [CinemaAI→TWEEST3] CB01 risultati: Film={cb01ResultsMovies.Count}, Serie={cb01ResultsSeries.Count}");

                if (!allCB01Results.Any())
                {
                    mainWindow?.ShowNotification($"❌ Nessun risultato CB01 per '{query}'", NotificationType.Warning);
                    return;
                }

                // 2) ARRICCHISCI CON TMDb usando HybridContentManager (come PerformSearch)
                var hybridManager = new HybridContentManager();
                var hybridResults = await hybridManager.GetHybridContent(allCB01Results);

                if (!hybridResults.Any())
                {
                    DebugWindow.AddDebugMessage($"⚠️ [CinemaAI→TWEEST3] Nessun HybridContent ottenuto per '{query}'");
                    mainWindow?.ShowNotification($"❌ Nessun contenuto riproducibile per '{query}'", NotificationType.Warning);
                    return;
                }

                string NormalizeTitleForMatch(string title)
                {
                    if (string.IsNullOrWhiteSpace(title)) return string.Empty;
                    var decoded = System.Net.WebUtility.HtmlDecode(title);
                    decoded = decoded.ToLowerInvariant();
                    decoded = System.Text.RegularExpressions.Regex.Replace(decoded, @"[^\p{L}\p{Nd}\s]", " ");
                    decoded = System.Text.RegularExpressions.Regex.Replace(decoded, @"\s+", " ").Trim();
                    return decoded;
                }

                HybridContent match = null;

                if (!string.IsNullOrWhiteSpace(originalTitleForMatch))
                {
                    var normOrig = NormalizeTitleForMatch(originalTitleForMatch);
                    var origTokens = normOrig.Split(' ')
                        .Where(t => t.Length >= 4)
                        .Distinct()
                        .ToList();

                    if (origTokens.Count > 0)
                    {
                        var candidates = hybridResults
                            .Select(h => new { Item = h, Norm = NormalizeTitleForMatch(h.Title) })
                            .Where(x => origTokens.Any(tok => x.Norm.Contains(tok)))
                            .Select(x => x.Item)
                            .ToList();

                        if (candidates.Any())
                        {
                            match = candidates
                                .OrderByDescending(h => h.HasStreamingLink)
                                .ThenByDescending(h => h.Rating)
                                .First();
                        }
                    }
                }

                if (match == null)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [CinemaAI→TWEEST3] Nessun contenuto CB01 compatibile con '{originalTitleForMatch}' (query '{query}')");
                    mainWindow?.ShowNotification($"❌ Non trovo '{originalTitleForMatch}' su CB01", NotificationType.Warning);
                    return;
                }

                DebugWindow.AddDebugMessage($"✅ [CinemaAI→TWEEST3] Contenuto per dettagli: {match.Title} (Type: {match.ContentType}, Url: {match.CB01Url})");

                ShowContentDetails(match);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaAI→TWEEST3] Errore PlayFromCinemaAI: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore avvio riproduzione: {ex.Message}", NotificationType.Error);
            }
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
                    userName = "Clicca per impostare";
                }
                
                // Trova il TextBlock nel template del pulsante
                BtnUserNameTweest3.ApplyTemplate();
                if (BtnUserNameTweest3.Template?.FindName("TxtUserNameTweest3Display", BtnUserNameTweest3) is TextBlock txtDisplay)
                {
                    txtDisplay.Text = userName;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Tweest3] Errore aggiornamento nome utente: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Gestisce il click sul nome utente
        /// </summary>
        private void BtnUserNameTweest3_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Usa il tema Tweest3 (rosso Netflix) - cambio nome
                var welcomeDialog = new WelcomeDialog(DialogTheme.Tweest3, false);
                welcomeDialog.Owner = mainWindow;
                
                if (welcomeDialog.ShowDialog() == true)
                {
                    var newUserName = welcomeDialog.UserName;
                    if (!string.IsNullOrWhiteSpace(newUserName) && newUserName != "Utente")
                    {
                        mainWindow?.UpdateUserNameEverywhere(newUserName);
                    }
                }
                
                // Aggiorna la visualizzazione dopo il cambio
                UpdateUserNameDisplay();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Tweest3] Errore click nome utente: {ex.Message}");
            }
        }

        private async void Tweest3Page_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                // 🎬 MOSTRA TOGGLE STREAMING ESTERNO
                mainWindow?.UpdateExternalStreamingToggleUI("TWEEST3");
                
                // Applica traduzioni
                ApplyTranslations();
                
                // 🔍 VERIFICA AUTOMATICA DOMINIO CB01 (PRIMA DI TUTTO)
                LoadingOverlay.Visibility = Visibility.Visible;
                mainWindow?.ShowNotification("🔍 Verifica dominio CB01...", NotificationType.Loading);
                
                var domainCheckResult = await VerifyAndUpdateCB01DomainAsync();
                if (!domainCheckResult)
                {
                    // L'utente ha scelto di non procedere o errore critico
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                    return;
                }
                
                // CARICA DATI PERSISTENTI (AWAIT per completare prima di procedere)
                await LoadRecentlyObserved();
                await LoadActuallyWatched();
                await LoadRecommended();
                await LoadFavorites();
                watchProgress = WatchProgressManager.LoadProgress();
                
                DebugWindow.AddDebugMessage($"📂 [Progress] Caricati {watchProgress.Count} contenuti in corso");
                
                // 🔧 PULIZIA TITOLI DUPLICATI ALL'AVVIO (corregge concatenazioni)
                CleanupDuplicatedTitles();
                
                DebugWindow.AddDebugMessage($"📂 [TWEEST 3] Dati caricati: Osservati={recentlyObserved.Count}, Guardati={actuallyWatched.Count}, Consigliati={recommendedContent.Count}, Preferiti={favoriteContent.Count}");
                
                DebugWindow.AddDebugMessage("🚀 [TWEEST 3] Inizializzazione CB01 Netflix-style...");
                mainWindow?.ShowNotification("⏳ Caricamento TWEEST 3 CB01...", NotificationType.Loading);
                
                // Carica contenuti CB01 (questo risolve il DNS)
                DebugWindow.AddDebugMessage("📡 [TWEEST 3] Chiamata LoadCB01Content...");
                await LoadCB01Content();
                DebugWindow.AddDebugMessage("✅ [TWEEST 3] LoadCB01Content completato");
                
                LoadingOverlay.Visibility = Visibility.Collapsed;
                
                // Avvia rotazione hero
                DebugWindow.AddDebugMessage("🔄 [TWEEST 3] Avvio rotazione hero...");
                StartHeroRotation();
                
                DebugWindow.AddDebugMessage("✅ [TWEEST 3] Inizializzazione completata");
                mainWindow?.ShowNotification("✅ TWEEST 3 CB01 pronto!", NotificationType.Success);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] CRASH Inizializzazione: {ex.Message}");
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Stack: {ex.StackTrace}");
                mainWindow?.ShowNotification($"❌ Errore: {ex.Message}", NotificationType.Error);
                LoadingOverlay.Visibility = Visibility.Collapsed;
            }
        }

        // 📡 CARICA CONTENUTI IBRIDI (TMDb immagini + CB01 link)
        private async Task LoadCB01Content()
        {
            try
            {
                DebugWindow.AddDebugMessage("📡 [TWEEST 3] Caricamento contenuti IBRIDI (TMDb + CB01)...");
                
                // NUOVO: Usa HybridContentManager per TMDb + CB01 (PIÙ CONTENUTI!)
                var hybridManager = new HybridContentManager();
                var hybridContent = await hybridManager.GetPopularHybridContent(80); // Aumentato per avere più serie
                DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Ricevuti {hybridContent.Count} contenuti ibridi");
                
                // Separa film e serie TV (USA DIRETTAMENTE HybridContent!)
                var filmList = hybridContent.Where(h => h.ContentType != "tv").ToList();
                var seriesList = hybridContent.Where(h => h.ContentType == "tv").ToList();
                
                DebugWindow.AddDebugMessage($"📋 [TWEEST 3] Film: {filmList.Count}, Serie: {seriesList.Count}");
                
                // 🔄 AGGIORNA IMMAGINI HD per contenuti salvati (Osservati, Guardati, Continua a guardare)
                UpdateSavedContentImages(hybridContent);
                
                // Usa i primi 10 per hero section (con backdrop HD!)
                featuredHybridContent = hybridContent.Take(10).ToList();
                
                // Carica hero iniziale con BACKDROP HD
                if (featuredHybridContent.Any())
                {
                    DebugWindow.AddDebugMessage("🎬 [TWEEST 3] Caricamento hero con BACKDROP HD...");
                    await LoadHeroContentHD(featuredHybridContent[0]);
                }
                
                // Pulisci container
                DebugWindow.AddDebugMessage("🧹 [TWEEST 3] Pulizia container...");
                ContentRows.Children.Clear();
                
                // TRACCIA URL INIZIALI (per evitare duplicati con "Mostra altri")
                loadedContentUrls.Clear();
                foreach (var content in hybridContent)
                {
                    loadedContentUrls.Add(content.CB01Url);
                }
                DebugWindow.AddDebugMessage($"📝 [TWEEST 3] Tracciati {loadedContentUrls.Count} URL iniziali");
                
                // 🏷️ CARICA LISTE BADGE DA CB01 (PRIMA di creare le card)
                DebugWindow.AddDebugMessage("🏷️ [TWEEST 3] Caricamento liste badge da CB01...");
                await CB01BadgeManager.LoadBadgeListsAsync();
                DebugWindow.AddDebugMessage($"🏷️ [TWEEST 3] Badge caricati: {CB01BadgeManager.GetStats()}");
                
                // Crea righe Netflix-style con IMMAGINI HD (FILM + SERIE TV)
                DebugWindow.AddDebugMessage("📺 [TWEEST 3] Creazione righe Netflix con immagini HD...");
                DebugWindow.AddDebugMessage($"📊 [TWEEST 3] Disponibili: {filmList.Count} film, {seriesList.Count} serie");
                
                // 📊 CONTINUA A GUARDARE (Netflix-style con barra progresso)
                if (watchProgress.Any())
                {
                    await CreateContinueWatchingRow();
                    DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Creata riga 'Continua a guardare' con {watchProgress.Count} contenuti");
                }
                
                // ❤️ I MIEI PREFERITI (aggiunti manualmente dall'utente)
                if (favoriteContent.Any())
                {
                    await CreateNetflixRow(GetSectionTitle("Favorites"), favoriteContent.Take(50).ToList());
                    DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Creata riga 'Preferiti' con {favoriteContent.Count} contenuti");
                }
                
                // ▶️ GUARDATI (streaming effettivo avviato)
                if (actuallyWatched.Any())
                {
                    await CreateNetflixRow("▶️ Guardati", actuallyWatched.Take(20).ToList());
                    DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Creata riga 'Guardati' con {actuallyWatched.Count} contenuti");
                }
                
                // 👁️ OSSERVATI DI RECENTE (apertura dialog)
                if (recentlyObserved.Any())
                {
                    await CreateNetflixRow("👁️ Osservati di recente", recentlyObserved.Take(20).ToList());
                    DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Creata riga 'Osservati' con {recentlyObserved.Count} contenuti");
                }
                
                // 🎯 CONSIGLIATI (basati su guardati)
                if (actuallyWatched.Any())
                {
                    DebugWindow.AddDebugMessage($"🎯 [TWEEST 3] Tentativo generazione consigliati (guardati: {actuallyWatched.Count})...");
                    var recommended = await GetRecommendedContent(hybridContent);
                    
                    if (recommended.Any())
                    {
                        var lastWatched = actuallyWatched.First();
                        
                        // Decodifica titolo per rimuovere entità HTML (&amp;, &#39;, etc.)
                        string cleanTitle = System.Net.WebUtility.HtmlDecode(lastWatched.Title);
                        
                        string recommendTitle = lastWatched.ContentType == "tv" 
                            ? $"🎯 Perché hai guardato '{cleanTitle}'" 
                            : $"🎯 Perché hai guardato '{cleanTitle}'";
                        await CreateNetflixRow(recommendTitle, recommended);
                        DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Creata riga consigliati con {recommended.Count} contenuti");
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] GetRecommendedContent ha restituito 0 risultati");
                    }
                }
                else
                {
                    DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] Nessun contenuto in 'Visti di recente', skip consigliati");
                }
                
                // 🆕 AGGIUNTI DI RECENTE (30 film + 30 serie alternati = 60 totali con immagini TMDb)
                try
                {
                    DebugWindow.AddDebugMessage("🆕 [TWEEST 3] Caricamento Aggiunti di Recente...");
                    var recentlyAddedRaw = await CB01BadgeManager.GetRecentlyAddedContentAsync();
                    
                    if (recentlyAddedRaw.Any())
                    {
                        // ARRICCHISCI CON IMMAGINI TMDB (come per Top Rated)
                        var recentlyAddedEnriched = new List<HybridContent>();
                        
                        foreach (var item in recentlyAddedRaw)
                        {
                            // Cerca contenuto già caricato con immagini TMDb
                            var existing = hybridContent.FirstOrDefault(h => 
                                h.Title.Equals(item.Title, StringComparison.OrdinalIgnoreCase) ||
                                h.CB01Url == item.CB01Url);
                            
                            bool isComplete = existing != null && 
                                              existing.PosterUrl.Contains("image.tmdb.org") && 
                                              !string.IsNullOrEmpty(existing.Description);
                            
                            if (isComplete)
                            {
                                recentlyAddedEnriched.Add(existing);
                            }
                            else
                            {
                                // USA CONTENUTO CB01 (già ha immagini)
                                recentlyAddedEnriched.Add(item);
                            }
                        }
                        
                        await CreateNetflixRow("🆕 Aggiunti di Recente", recentlyAddedEnriched.Take(60).ToList());
                        DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Creata riga 'Aggiunti di Recente' con {recentlyAddedEnriched.Count} contenuti alternati");
                    }
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore caricamento Aggiunti di Recente: {ex.Message}");
                }
                
                // 🎬 FILM POPOLARI CON PAGINAZIONE
                if (filmList.Any())
                {
                    await CreateNetflixRowWithPagination("🎬 Film Popolari", filmList.Take(20).ToList(), "Film", 1);
                }
                
                // 🎬 NUOVI FILM ANNO CORRENTE CON PAGINAZIONE (STESSI DEL FILTRO ANNO)
                try
                {
                    int currentYear = DateTime.Now.Year;
                    DebugWindow.AddDebugMessage($"🎬 [TWEEST 3] Caricamento Nuovi Film {currentYear}...");
                    
                    // Carica SOLO FILM dell'anno corrente da CB01 (metodo dedicato)
                    var currentYearFilms = await cb01Scraper.GetMoviesByYear(currentYear, 1, 20);
                    
                    if (currentYearFilms.Any())
                    {
                        // Converti in HybridContent con TMDb (stesso sistema del filtro anno)
                        var tmdbManager = new TMDbManager();
                        var hybridFilms = new List<HybridContent>();
                        var seenUrls = new HashSet<string>();
                        
                        foreach (var cb01 in currentYearFilms.Take(20))
                        {
                            // Pulisci titolo
                            string cleanTitle = System.Net.WebUtility.HtmlDecode(cb01.Title);
                            cleanTitle = Regex.Replace(cleanTitle, @"\s*[-–—]\s*\d+[×x]\d+.*$", "", RegexOptions.IgnoreCase);
                            cleanTitle = Regex.Replace(cleanTitle, @"\s*[-–—]\s*Stagione.*$", "", RegexOptions.IgnoreCase);
                            cleanTitle = Regex.Replace(cleanTitle, @"\s*[-–—]\s*COMPLETA.*$", "", RegexOptions.IgnoreCase);
                            cleanTitle = cleanTitle.Trim();
                            
                            // Cerca su TMDb
                            var tmdbResults = await tmdbManager.SearchMultiContent(cleanTitle);
                            var tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                            
                            // Estrai anno
                            string contentYear = currentYear.ToString();
                            if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.ReleaseDate) && tmdbMatch.ReleaseDate.Length >= 4)
                            {
                                contentYear = tmdbMatch.ReleaseDate.Substring(0, 4);
                            }
                            
                            // Verifica anno
                            if (contentYear != currentYear.ToString())
                            {
                                continue;
                            }
                            
                            // Deduplica
                            if (seenUrls.Contains(cb01.Url))
                            {
                                continue;
                            }
                            seenUrls.Add(cb01.Url);
                            
                            // Immagini
                            string posterUrl = "";
                            string backdropUrl = "";
                            
                            if (tmdbMatch != null)
                            {
                                if (!string.IsNullOrEmpty(tmdbMatch.PosterPath))
                                    posterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                                if (!string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                                    backdropUrl = $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}";
                            }
                            
                            if (string.IsNullOrEmpty(posterUrl) && !string.IsNullOrEmpty(cb01.Thumbnail))
                                posterUrl = cb01.Thumbnail;
                            if (string.IsNullOrEmpty(backdropUrl) && !string.IsNullOrEmpty(cb01.Thumbnail))
                                backdropUrl = cb01.Thumbnail;
                            
                            if (string.IsNullOrEmpty(posterUrl))
                                posterUrl = "https://via.placeholder.com/500x750/1a1a1a/e50914?text=" + Uri.EscapeDataString(cb01.Title);
                            if (string.IsNullOrEmpty(backdropUrl))
                                backdropUrl = "https://via.placeholder.com/1280x720/1a1a1a/e50914?text=" + Uri.EscapeDataString(cb01.Title);
                            
                            // Descrizione
                            string description = cb01.Description;
                            if (string.IsNullOrEmpty(description) && tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.Overview))
                            {
                                description = tmdbMatch.Overview;
                            }
                            
                            hybridFilms.Add(new HybridContent
                            {
                                Title = cb01.Title,
                                Description = description,
                                CB01Url = cb01.Url,
                                PosterUrl = posterUrl,
                                BackdropUrl = backdropUrl,
                                HasStreamingLink = true,
                                ContentType = "movie",
                                Year = contentYear,
                                Rating = tmdbMatch?.VoteAverage ?? 0
                            });
                        }
                        
                        if (hybridFilms.Any())
                        {
                            await CreateNetflixRowWithPagination($"🎬 Nuovi Film {currentYear}", hybridFilms, "NewMovies", 1);
                            DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Nuovi Film {currentYear}: {hybridFilms.Count} film caricati");
                        }
                    }
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore caricamento Nuovi Film: {ex.Message}");
                }
                
                // 📺 SERIE TV CON PAGINAZIONE
                if (seriesList.Any())
                {
                    await CreateNetflixRowWithPagination("📺 Serie TV del Momento", seriesList.Take(20).ToList(), "Serie", 1);
                    DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Creata riga 'Serie TV del Momento' con {Math.Min(20, seriesList.Count)} serie");
                }
                else
                {
                    DebugWindow.AddDebugMessage("⚠️ [TWEEST 3] NESSUNA SERIE TV TROVATA!");
                }
                
                // 📺 NUOVE SERIE TV ANNO CORRENTE CON PAGINAZIONE (STESSE DEL FILTRO ANNO)
                try
                {
                    int currentYear = DateTime.Now.Year;
                    DebugWindow.AddDebugMessage($"📺 [TWEEST 3] Caricamento Nuove Serie TV {currentYear}...");
                    
                    // Carica SOLO SERIE TV dell'anno corrente da CB01 (metodo dedicato)
                    var currentYearSeries = await cb01Scraper.GetSeriesByYear(currentYear, 1, 20);
                    
                    if (currentYearSeries.Any())
                    {
                        // Converti in HybridContent con TMDb (stesso sistema del filtro anno)
                        var tmdbManager = new TMDbManager();
                        var hybridSeries = new List<HybridContent>();
                        var seenUrls = new HashSet<string>();
                        
                        foreach (var cb01 in currentYearSeries.Take(20))
                        {
                            // Pulisci titolo
                            string cleanTitle = System.Net.WebUtility.HtmlDecode(cb01.Title);
                            cleanTitle = Regex.Replace(cleanTitle, @"\s*[-–—]\s*\d+[×x]\d+.*$", "", RegexOptions.IgnoreCase);
                            cleanTitle = Regex.Replace(cleanTitle, @"\s*[-–—]\s*Stagione.*$", "", RegexOptions.IgnoreCase);
                            cleanTitle = Regex.Replace(cleanTitle, @"\s*[-–—]\s*COMPLETA.*$", "", RegexOptions.IgnoreCase);
                            cleanTitle = cleanTitle.Trim();
                            
                            // Cerca su TMDb (priorità Serie TV)
                            var tmdbResults = await tmdbManager.SearchMultiContent(cleanTitle);
                            var tmdbMatch = tmdbResults.FirstOrDefault(r => r.ContentType == "Serie TV" && !string.IsNullOrEmpty(r.PosterPath));
                            if (tmdbMatch == null)
                            {
                                tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                            }
                            
                            // Estrai anno
                            string contentYear = currentYear.ToString();
                            if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.ReleaseDate) && tmdbMatch.ReleaseDate.Length >= 4)
                            {
                                contentYear = tmdbMatch.ReleaseDate.Substring(0, 4);
                            }
                            
                            // Verifica anno
                            if (contentYear != currentYear.ToString())
                            {
                                continue;
                            }
                            
                            // Deduplica
                            if (seenUrls.Contains(cb01.Url))
                            {
                                continue;
                            }
                            seenUrls.Add(cb01.Url);
                            
                            // Immagini
                            string posterUrl = "";
                            string backdropUrl = "";
                            
                            if (tmdbMatch != null)
                            {
                                if (!string.IsNullOrEmpty(tmdbMatch.PosterPath))
                                    posterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                                if (!string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                                    backdropUrl = $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}";
                            }
                            
                            if (string.IsNullOrEmpty(posterUrl) && !string.IsNullOrEmpty(cb01.Thumbnail))
                                posterUrl = cb01.Thumbnail;
                            if (string.IsNullOrEmpty(backdropUrl) && !string.IsNullOrEmpty(cb01.Thumbnail))
                                backdropUrl = cb01.Thumbnail;
                            
                            if (string.IsNullOrEmpty(posterUrl))
                                posterUrl = "https://via.placeholder.com/500x750/1a1a1a/e50914?text=" + Uri.EscapeDataString(cb01.Title);
                            if (string.IsNullOrEmpty(backdropUrl))
                                backdropUrl = "https://via.placeholder.com/1280x720/1a1a1a/e50914?text=" + Uri.EscapeDataString(cb01.Title);
                            
                            // Descrizione
                            string description = cb01.Description;
                            if (string.IsNullOrEmpty(description) && tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.Overview))
                            {
                                description = tmdbMatch.Overview;
                            }
                            
                            hybridSeries.Add(new HybridContent
                            {
                                Title = cb01.Title,
                                Description = description,
                                CB01Url = cb01.Url,
                                PosterUrl = posterUrl,
                                BackdropUrl = backdropUrl,
                                HasStreamingLink = true,
                                ContentType = "tv",
                                Year = contentYear,
                                Rating = tmdbMatch?.VoteAverage ?? 0
                            });
                        }
                        
                        if (hybridSeries.Any())
                        {
                            await CreateNetflixRowWithPagination($"📺 Nuove Serie TV {currentYear}", hybridSeries, "NewSeries", 1);
                            DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Nuove Serie TV {currentYear}: {hybridSeries.Count} serie caricate");
                        }
                    }
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore caricamento Nuove Serie TV: {ex.Message}");
                }
                
                // 🏆 TOP RATED (Film + Serie TV più votati da CB01 - USA IMMAGINI GIÀ CARICATE!)
                try
                {
                    DebugWindow.AddDebugMessage("🏆 [TWEEST 3] Caricamento Top Rated da CB01...");
                    
                    var topRatedMovies = await cb01Scraper.GetTopRatedMovies(15);
                    var topRatedSeries = await cb01Scraper.GetTopRatedSeries(15);
                    
                    // ALTERNA Film e Serie TV (Film, Serie, Film, Serie, ...)
                    var allTopRated = new List<CB01Content>();
                    int maxCount = Math.Max(topRatedMovies.Count, topRatedSeries.Count);
                    
                    for (int i = 0; i < maxCount; i++)
                    {
                        if (i < topRatedMovies.Count)
                            allTopRated.Add(topRatedMovies[i]);
                        
                        if (i < topRatedSeries.Count)
                            allTopRated.Add(topRatedSeries[i]);
                    }
                    
                    if (allTopRated.Any())
                    {
                        // USA IMMAGINI GIÀ CARICATE da hybridContent!
                        var topRatedHybrid = new List<HybridContent>();
                        
                        foreach (var item in allTopRated)
                        {
                            // CERCA CONTENUTO GIÀ CARICATO (con immagini HD!)
                            var existing = hybridContent.FirstOrDefault(h => 
                                h.Title.Equals(item.Title, StringComparison.OrdinalIgnoreCase) ||
                                h.CB01Url == item.Url);
                            
                            // ✅ VERIFICA SE IL CONTENUTO È COMPLETO (immagine TMDb + descrizione)
                            bool isComplete = existing != null && 
                                              existing.PosterUrl.Contains("image.tmdb.org") && 
                                              !string.IsNullOrEmpty(existing.Description);
                            
                            if (isComplete)
                            {
                                // USA CONTENUTO GIÀ ESISTENTE COMPLETO
                                topRatedHybrid.Add(existing);
                                DebugWindow.AddDebugMessage($"✅ [Top Rated] {existing.Title} → Usato contenuto completo (TMDb HD)");
                            }
                            else
                            {
                                // FALLBACK: Cerca su TMDb come nella ricerca
                                try
                                {
                                    var isSeries = item.Source.Contains("Serie");
                                    
                                    // Pulisci titolo CB01 per ricerca TMDb (STESSO SISTEMA DELLA RICERCA!)
                                    var cleanTitle = item.Title;
                                    cleanTitle = System.Net.WebUtility.HtmlDecode(cleanTitle);
                                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*\d+[×x]\d+.*$", "").Trim();
                                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*Stagione\s+\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*COMPLETA.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*\(.*?\)\s*", "").Trim();
                                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*\[.*?\]\s*", "").Trim();
                                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*$", "").Trim();
                                    
                                    DebugWindow.AddDebugMessage($"🔍 [Top Rated] Titolo pulito: '{item.Title}' → '{cleanTitle}'");
                                    
                                    // Cerca su TMDb
                                    var tmdbSearchResults = await tmdbManager.SearchMultiContent(cleanTitle);
                                    var tmdbMatch = tmdbSearchResults.FirstOrDefault();
                                    
                                    // FALLBACK: Se non trova, prova con ricerca inglese
                                    if (tmdbMatch == null || string.IsNullOrEmpty(tmdbMatch.PosterPath))
                                    {
                                        var englishResults = await tmdbManager.SearchMultiContent(cleanTitle, "en-US");
                                        var englishMatch = englishResults.FirstOrDefault();
                                        if (englishMatch != null && !string.IsNullOrEmpty(englishMatch.PosterPath))
                                        {
                                            tmdbMatch = englishMatch;
                                            DebugWindow.AddDebugMessage($"🔍 [Top Rated] {cleanTitle} → Trovato con ricerca EN");
                                        }
                                    }
                                    
                                    // ESTRAI ANNO
                                    string year = "";
                                    if (tmdbMatch != null)
                                    {
                                        year = tmdbMatch.ReleaseDate?.Length >= 4 ? tmdbMatch.ReleaseDate.Substring(0, 4) : "";
                                    }
                                    
                                    // DESCRIZIONE: TMDb → CB01
                                    string description = "";
                                    if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.Overview))
                                    {
                                        description = tmdbMatch.Overview;
                                    }
                                    else if (!string.IsNullOrEmpty(item.Description))
                                    {
                                        description = item.Description;
                                    }
                                    
                                    // IMMAGINI: TMDb → CB01 → Placeholder
                                    string posterUrl = "";
                                    string backdropUrl = "";
                                    string cleanTitleForPlaceholder = System.Text.RegularExpressions.Regex.Replace(item.Title, @"\s*\(.*?\)\s*", "").Trim();
                                    
                                    if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.PosterPath))
                                    {
                                        posterUrl = "https://image.tmdb.org/t/p/w500" + tmdbMatch.PosterPath;
                                        DebugWindow.AddDebugMessage($"🖼️ [Top Rated] {cleanTitle} → Poster da TMDb");
                                    }
                                    else if (!string.IsNullOrEmpty(item.Thumbnail))
                                    {
                                        posterUrl = item.Thumbnail;
                                        DebugWindow.AddDebugMessage($"🖼️ [Top Rated] {cleanTitle} → Poster da CB01");
                                    }
                                    else
                                    {
                                        posterUrl = "https://via.placeholder.com/500x750/1a1a1a/e50914?text=" + Uri.EscapeDataString(cleanTitleForPlaceholder);
                                        DebugWindow.AddDebugMessage($"⚠️ [Top Rated] {cleanTitle} → Placeholder");
                                    }
                                    
                                    if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                                    {
                                        backdropUrl = "https://image.tmdb.org/t/p/w1280" + tmdbMatch.BackdropPath;
                                    }
                                    else if (!string.IsNullOrEmpty(item.Thumbnail))
                                    {
                                        backdropUrl = item.Thumbnail;
                                    }
                                    else
                                    {
                                        backdropUrl = "https://via.placeholder.com/1280x720/1a1a1a/e50914?text=" + Uri.EscapeDataString(cleanTitleForPlaceholder);
                                    }
                                    
                                    var hybrid = new HybridContent
                                    {
                                        Title = item.Title,
                                        Description = description,
                                        PosterUrl = posterUrl,
                                        BackdropUrl = backdropUrl,
                                        CB01Url = item.Url,
                                        ContentType = isSeries ? "tv" : "movie",
                                        HasStreamingLink = true,
                                        Year = year,
                                        Rating = tmdbMatch?.VoteAverage ?? 0
                                    };
                                    
                                    // ✅ VERIFICA COMPLETEZZA: Se manca immagine o descrizione, SALTA
                                    bool hasValidImage = !posterUrl.Contains("placeholder");
                                    bool hasDescription = !string.IsNullOrEmpty(description);
                                    
                                    if (hasValidImage || hasDescription)
                                    {
                                        topRatedHybrid.Add(hybrid);
                                        DebugWindow.AddDebugMessage($"✅ [Top Rated] {item.Title} → Creato con TMDb (Img: {(posterUrl.Contains("tmdb") ? "TMDb" : posterUrl.Contains("cb01") ? "CB01" : "Placeholder")})");
                                    }
                                    else
                                    {
                                        DebugWindow.AddDebugMessage($"⚠️ [Top Rated] {item.Title} → NASCOSTO (nessuna immagine né descrizione)");
                                    }
                                }
                                catch (Exception ex)
                                {
                                    DebugWindow.AddDebugMessage($"❌ [Top Rated] Errore processing {item.Title}: {ex.Message}");
                                    
                                    // FALLBACK FINALE: usa solo CB01 SE ha dati
                                    var isSeries = item.Source.Contains("Serie");
                                    bool hasImage = !string.IsNullOrEmpty(item.Thumbnail);
                                    bool hasDesc = !string.IsNullOrEmpty(item.Description);
                                    
                                    if (hasImage || hasDesc)
                                    {
                                        var hybrid = new HybridContent
                                        {
                                            Title = item.Title,
                                            Description = item.Description,
                                            PosterUrl = item.Thumbnail,
                                            BackdropUrl = item.Thumbnail,
                                            CB01Url = item.Url,
                                            ContentType = isSeries ? "tv" : "movie",
                                            HasStreamingLink = true
                                        };
                                        topRatedHybrid.Add(hybrid);
                                        DebugWindow.AddDebugMessage($"⚠️ [Top Rated] {item.Title} → Fallback CB01 (Img: {(hasImage ? "SI" : "NO")}, Desc: {(hasDesc ? "SI" : "NO")})");
                                    }
                                    else
                                    {
                                        DebugWindow.AddDebugMessage($"⚠️ [Top Rated] {item.Title} → NASCOSTO (nessun dato disponibile)");
                                    }
                                }
                            }
                        }
                        
                        // ⚠️ TOP RATED NON HA PAGINAZIONE REALE - USA RIGA NORMALE
                        await CreateNetflixRow(GetSectionTitle("TopRated"), topRatedHybrid);
                        DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Creata riga 'Top Rated' SENZA paginazione: {topRatedHybrid.Count} contenuti (CB01 ha solo 1 pagina)");
                    }
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] Errore caricamento Top Rated: {ex.Message}");
                }
                
                // 📅 IN ARRIVO QUESTA SETTIMANA (TMDb con cache 24h)
                try
                {
                    // Verifica se cache è valida (< 24h)
                    var cacheAge = DateTime.Now - upcomingLastUpdate;
                    bool needsRefresh = cacheAge.TotalHours >= 24 || !upcomingThisWeek.Any();
                    
                    if (needsRefresh)
                    {
                        DebugWindow.AddDebugMessage("📅 [TWEEST 3] Cache scaduta, ricarico 'In Arrivo Questa Settimana' da TMDb...");
                        var upcomingTMDb = await tmdbManager.GetUpcomingThisWeek("it-IT");
                        
                        // FALLBACK: Se italiano non trova, prova inglese
                        if (!upcomingTMDb.Any())
                        {
                            DebugWindow.AddDebugMessage("🔍 [In Arrivo] Nessun risultato IT, provo ricerca EN...");
                            upcomingTMDb = await tmdbManager.GetUpcomingThisWeek("en-US");
                            if (upcomingTMDb.Any())
                            {
                                DebugWindow.AddDebugMessage($"✅ [In Arrivo] Trovati {upcomingTMDb.Count} titoli con ricerca EN!");
                            }
                        }
                        
                        if (upcomingTMDb.Any())
                        {
                            var today = DateTime.Now.Date;
                            
                            // Filtra solo titoli con data >= oggi E CON POSTER DISPONIBILE
                            var filteredUpcoming = upcomingTMDb.Where(t =>
                            {
                                var releaseDate = t.ReleaseDate != "" ? t.ReleaseDate : t.FirstAirDate;
                                if (DateTime.TryParse(releaseDate, out DateTime date))
                                {
                                    // ✅ ESCLUDI TITOLI SENZA POSTER!
                                    return date.Date >= today && !string.IsNullOrEmpty(t.PosterPath);
                                }
                                return false; // Escludi se data non valida
                            }).ToList();
                            
                            // Converti TMDbContent in HybridContent CON DESCRIZIONE COMPLETA
                            upcomingThisWeek = filteredUpcoming.Select(t =>
                            {
                                var hasOverview = !string.IsNullOrEmpty(t.Overview) && t.Overview.Trim().Length > 0;
                                var description = hasOverview 
                                    ? t.Overview + $"\n\n📅 Uscita: {(t.ReleaseDate != "" ? t.ReleaseDate : t.FirstAirDate)}" 
                                    : $"🎬 {(t.ContentType == "tv" ? "Serie TV" : "Film")} in arrivo\n\n📅 Uscita: {(t.ReleaseDate != "" ? t.ReleaseDate : t.FirstAirDate)}\n⭐ Rating: {t.VoteAverage:F1}/10";
                                
                                if (!hasOverview)
                                {
                                    DebugWindow.AddDebugMessage($"⚠️ [In Arrivo] {t.Title} → Nessuna descrizione TMDb, uso fallback");
                                }
                                
                                return new HybridContent
                                {
                                    Title = t.Title,
                                    Description = description, // ✅ DESCRIZIONE SEMPRE PRESENTE!
                                    PosterUrl = t.PosterPath,
                                    BackdropUrl = t.BackdropPath,
                                    ContentType = t.ContentType,
                                    Rating = t.VoteAverage,
                                    Year = t.ReleaseDate != "" ? t.ReleaseDate.Substring(0, 4) : (t.FirstAirDate != "" ? t.FirstAirDate.Substring(0, 4) : ""),
                                    CB01Url = "",
                                    HasStreamingLink = false
                                };
                            }).ToList();
                            
                            upcomingLastUpdate = DateTime.Now;
                            var excludedCount = upcomingTMDb.Count - filteredUpcoming.Count;
                            DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Cache aggiornata: {upcomingThisWeek.Count()} titoli (esclusi {excludedCount} senza poster), valida fino a {upcomingLastUpdate.AddHours(24):dd/MM/yyyy HH:mm}");
                        }
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage($"📅 [TWEEST 3] Uso cache 'In Arrivo' (età: {cacheAge.Hours}h {cacheAge.Minutes}m, scade: {upcomingLastUpdate.AddHours(24):HH:mm})");
                    }
                    
                    if (upcomingThisWeek.Any())
                    {
                        // 🔄 Sincronizza immagini da osservati (se cliccati prima)
                        foreach (var upcoming in upcomingThisWeek)
                        {
                            var observed = recentlyObserved.FirstOrDefault(o => 
                                o.Title.Equals(upcoming.Title, StringComparison.OrdinalIgnoreCase));
                            
                            if (observed != null && !string.IsNullOrEmpty(observed.PosterUrl) && observed.PosterUrl.Contains("tmdb"))
                            {
                                upcoming.PosterUrl = observed.PosterUrl;
                                upcoming.BackdropUrl = observed.BackdropUrl;
                                DebugWindow.AddDebugMessage($"🖼️ [In Arrivo] {upcoming.Title} → Sincronizzata immagine da osservati");
                            }
                        }
                        
                        await CreateNetflixRow("📅 In Arrivo Questa Settimana", upcomingThisWeek);
                        DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Creata riga 'In Arrivo' con {upcomingThisWeek.Count()} titoli TMDb (tutti con poster e descrizione)");
                    }
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] Errore caricamento upcoming: {ex.Message}");
                }
                
                DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Caricati {hybridContent.Count} contenuti ibridi");
                
                // NASCONDI LOADER ALLA FINE
                LoadingOverlay.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                LoadingOverlay.Visibility = Visibility.Collapsed; // Nascondi anche in caso di errore
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] CRASH LoadCB01Content: {ex.Message}");
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Stack: {ex.StackTrace}");
                throw;
            }
        }
        
        // 🎬 CARICA HERO CON BACKDROP HD (da HybridContent)
        private async Task LoadHeroContentHD(HybridContent content)
        {
            try
            {
                // FORMATTA TITOLO E DESCRIZIONE (rimuovi caratteri speciali HTML)
                HeroTitle.Text = System.Net.WebUtility.HtmlDecode(content.Title);
                HeroDescription.Text = System.Net.WebUtility.HtmlDecode(content.Description);
                
                // USA BACKDROP HD (1280px) per hero!
                if (!string.IsNullOrEmpty(content.BackdropUrl))
                {
                    HeroBackdrop.Source = new BitmapImage(new Uri(content.BackdropUrl));
                    DebugWindow.AddDebugMessage($"🖼️ [TWEEST 3] Hero backdrop HD: {content.BackdropUrl}");
                }
                else if (!string.IsNullOrEmpty(content.PosterUrl))
                {
                    // Fallback: usa poster
                    HeroBackdrop.Source = new BitmapImage(new Uri(content.PosterUrl));
                    DebugWindow.AddDebugMessage($"🖼️ [TWEEST 3] Hero poster: {content.PosterUrl}");
                }
                
                DebugWindow.AddDebugMessage($"🎬 [TWEEST 3] Hero caricato: {content.Title}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore caricamento hero HD: {ex.Message}");
            }
        }

        // 📊 CREA RIGA "CONTINUA A GUARDARE" CON BARRA PROGRESSO (NETFLIX-STYLE)
        private async Task CreateContinueWatchingRow()
        {
            try
            {
                if (!watchProgress.Any()) return;
                
                // Converti WatchProgressItem in HybridContent per visualizzazione CON DESCRIZIONE COMPLETA!
                var progressContents = watchProgress.Select(p =>
                {
                    // 🔍 CERCA DESCRIZIONE da osservati o guardati
                    var observed = recentlyObserved.FirstOrDefault(o => 
                        o.Title.Equals(p.Title, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrEmpty(o.CB01Url) && !string.IsNullOrEmpty(p.CB01Url) && 
                         o.CB01Url.Equals(p.CB01Url, StringComparison.OrdinalIgnoreCase)));
                    
                    var watched = actuallyWatched.FirstOrDefault(w => 
                        w.Title.Equals(p.Title, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrEmpty(w.CB01Url) && !string.IsNullOrEmpty(p.CB01Url) && 
                         w.CB01Url.Equals(p.CB01Url, StringComparison.OrdinalIgnoreCase)));
                    
                    // ✅ USA DESCRIZIONE COMPLETA se disponibile!
                    var description = observed?.Description ?? watched?.Description ?? $"Progresso: {p.ProgressPercentage}% - {p.ProgressText}";
                    var rating = observed?.Rating ?? watched?.Rating ?? 0;
                    var year = observed?.Year ?? watched?.Year ?? "";
                    
                    // 🔍 LOG se manca descrizione
                    if (string.IsNullOrEmpty(observed?.Description) && string.IsNullOrEmpty(watched?.Description))
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [Continua] {p.Title} → Descrizione mancante (non in osservati/guardati)");
                    }
                    
                    return new HybridContent
                    {
                        Title = p.Title,
                        CB01Url = p.CB01Url,
                        PosterUrl = p.PosterUrl,
                        BackdropUrl = p.BackdropUrl,
                        ContentType = p.ContentType,
                        HasStreamingLink = true,
                        Description = description, // ✅ DESCRIZIONE COMPLETA!
                        Rating = rating, // ✅ RATING COMPLETO!
                        Year = year // ✅ YEAR per badge matching!
                    };
                }).ToList();
                
                // Crea riga Netflix con cards speciali che mostrano barra progresso
                await CreateNetflixRowWithProgress("▶️ Continua a guardare", progressContents, watchProgress);
                
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [ContinueWatching] Errore: {ex.Message}");
            }
        }
        
        // 📊 CREA RIGA CON BARRA PROGRESSO
        private async Task CreateNetflixRowWithProgress(string title, List<HybridContent> contents, List<WatchProgressItem> progressItems)
        {
            try
            {
                if (!contents.Any()) return;
                
                var rowPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 30) };
                
                // TITOLO RIGA
                var titleText = new TextBlock
                {
                    Text = title,
                    FontSize = 24,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    Margin = new Thickness(60, 0, 0, 15)
                };
                rowPanel.Children.Add(titleText);
                
                // CONTAINER SCROLL CON FRECCE
                var scrollContainer = new Grid();
                
                // ScrollViewer orizzontale (margini ridotti per card poster)
                var scrollViewer = new ScrollViewer
                {
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    Margin = new Thickness(40, 0, 40, 0) // Ridotto da 60 a 40 per card poster
                };
                
                var cardsPanel = new StackPanel { Orientation = Orientation.Horizontal };
                
                // ✅ FILTRA CONTENUTI ORFANI (senza immagini o URL/descrizione validi)
                var validPairs = new List<(HybridContent content, WatchProgressItem progress)>();
                for (int i = 0; i < Math.Min(contents.Count, progressItems.Count); i++)
                {
                    var content = contents[i];
                    var progress = progressItems[i];
                    
                    // Deve avere immagine valida (non placeholder)
                    bool hasValidImage = !string.IsNullOrEmpty(content.PosterUrl) && !content.PosterUrl.Contains("placeholder");
                    
                    // Deve avere URL CB01 O descrizione valida (per contenuti TMDb)
                    bool hasValidContent = !string.IsNullOrEmpty(content.CB01Url) || 
                                          (!string.IsNullOrEmpty(content.Description) && 
                                           !content.Description.Contains("Nessuna descrizione") &&
                                           content.Description.Length > 20);
                    
                    if (hasValidImage && hasValidContent)
                    {
                        validPairs.Add((content, progress));
                    }
                }
                
                if (validPairs.Count < contents.Count)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] Filtrati {contents.Count - validPairs.Count} contenuti orfani da '{title}'");
                }
                
                // ❌ NASCONDI RIGA SE NON CI SONO CONTENUTI VALIDI
                if (!validPairs.Any())
                {
                    DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] Riga '{title}' nascosta: nessun contenuto valido");
                    return;
                }
                
                // Crea cards con barra progresso solo per contenuti validi
                foreach (var (content, progress) in validPairs.Take(20))
                {
                    
                    var cardBorder = new Border
                    {
                        Width = 200,
                        Height = 300,
                        Margin = new Thickness(0, 0, 15, 0),
                        CornerRadius = new CornerRadius(5),
                        Background = new SolidColorBrush(Color.FromRgb(20, 20, 20)),
                        Cursor = Cursors.Hand
                    };
                    
                    var cardGrid = new Grid();
                    
                    // IMMAGINE POSTER (con cache disabilitato per evitare immagini sbagliate)
                    var bitmapImage = new BitmapImage();
                    bitmapImage.BeginInit();
                    bitmapImage.UriSource = new Uri(content.PosterUrl);
                    bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                    bitmapImage.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                    bitmapImage.EndInit();
                    
                    var image = new Image
                    {
                        Stretch = Stretch.UniformToFill,
                        Source = bitmapImage,
                        RenderTransformOrigin = new Point(0.5, 0.5)
                    };
                    cardGrid.Children.Add(image);
                    
                    // OVERLAY TITOLO (in alto) - LARGHEZZA PIENA ✅
                    var titleOverlay = new Border
                    {
                        VerticalAlignment = VerticalAlignment.Top,
                        HorizontalAlignment = HorizontalAlignment.Stretch, // ✅ LARGHEZZA PIENA
                        Background = new SolidColorBrush(Color.FromArgb(200, 0, 0, 0)),
                        Padding = new Thickness(8, 6, 8, 6),
                        Margin = new Thickness(0) // ✅ NESSUN MARGINE per occupare tutto lo spazio
                    };
                    
                    // TITOLO SU UNA RIGA CON 3 PUNTINI ✅
                    string displayTitle = System.Net.WebUtility.HtmlDecode(content.Title);
                    if (content.ContentType == "tv" && progress.CurrentSeason > 0 && progress.CurrentEpisode > 0)
                    {
                        displayTitle += $" • S{progress.CurrentSeason}E{progress.CurrentEpisode}"; // ✅ Tutto su una riga
                    }
                    
                    var cardTitleText = new TextBlock
                    {
                        Text = displayTitle,
                        FontSize = 12,
                        FontWeight = FontWeights.Bold,
                        Foreground = Brushes.White,
                        TextTrimming = TextTrimming.CharacterEllipsis, // ✅ 3 puntini automatici
                        TextWrapping = TextWrapping.NoWrap // ✅ UNA SOLA RIGA
                    };
                    titleOverlay.Child = cardTitleText;
                    cardGrid.Children.Add(titleOverlay);
                    
                    // 🏷️ BADGE INTELLIGENTE (solo se necessario)
                    var badgeType = CB01BadgeManager.GetBadgeType(content);
                    if (!string.IsNullOrEmpty(badgeType))
                    {
                        var badge = CreateNetflixBadge("", badgeType);
                        cardGrid.Children.Add(badge);
                    }
                    
                    // BARRA PROGRESSO (in basso, sempre visibile)
                    var progressBarContainer = new Grid
                    {
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Height = 4,
                        Margin = new Thickness(0, 0, 0, 0)
                    };
                    
                    var progressBarBg = new Border
                    {
                        Height = 4,
                        Background = new SolidColorBrush(Color.FromArgb(100, 255, 255, 255))
                    };
                    progressBarContainer.Children.Add(progressBarBg);
                    
                    var progressBarFill = new Border
                    {
                        Height = 4,
                        Background = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Width = 200 * (progress.ProgressPercentage / 100.0)
                    };
                    progressBarContainer.Children.Add(progressBarFill);
                    cardGrid.Children.Add(progressBarContainer);
                    
                    cardBorder.Child = cardGrid;
                    
                    // RENDER TRANSFORM PER ZOOM TUTTA LA CARD ✅
                    cardBorder.RenderTransform = new ScaleTransform(1, 1);
                    cardBorder.RenderTransformOrigin = new Point(0.5, 0.5);
                    
                    // CLICK HANDLER
                    cardBorder.MouseLeftButtonDown += (s, ev) => ShowContentDetails(content);
                    
                    // HOVER EFFECTS (zoom TUTTA LA CARD incluso titolo) ✅
                    cardBorder.MouseEnter += (s, ev) =>
                    {
                        var scaleTransform = cardBorder.RenderTransform as ScaleTransform;
                        if (scaleTransform != null)
                        {
                            scaleTransform.ScaleX = 1.05; // Zoom 5% tutta la card
                            scaleTransform.ScaleY = 1.05;
                        }
                        cardBorder.Background = new SolidColorBrush(Color.FromRgb(30, 30, 30));
                        Panel.SetZIndex(cardBorder, 10); // Porta in primo piano
                    };
                    cardBorder.MouseLeave += (s, ev) =>
                    {
                        var scaleTransform = cardBorder.RenderTransform as ScaleTransform;
                        if (scaleTransform != null)
                        {
                            scaleTransform.ScaleX = 1.0;
                            scaleTransform.ScaleY = 1.0;
                        }
                        cardBorder.Background = new SolidColorBrush(Color.FromRgb(20, 20, 20));
                        Panel.SetZIndex(cardBorder, 0);
                    };
                    
                    cardsPanel.Children.Add(cardBorder);
                }
                
                scrollViewer.Content = cardsPanel;
                scrollContainer.Children.Add(scrollViewer);
                
                // FRECCE NAVIGAZIONE (larghezza aumentata per card poster)
                var leftArrow = new Border
                {
                    Width = 70,
                    Background = new SolidColorBrush(Color.FromArgb(180, 0, 0, 0)),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Cursor = Cursors.Hand,
                    Visibility = Visibility.Collapsed
                };
                var leftArrowText = new TextBlock
                {
                    Text = "◀",
                    FontSize = 30,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                leftArrow.Child = leftArrowText;
                leftArrow.MouseLeftButtonDown += (s, ev) => { scrollViewer.ScrollToHorizontalOffset(scrollViewer.HorizontalOffset - 400); };
                scrollContainer.Children.Add(leftArrow);
                
                var rightArrow = new Border
                {
                    Width = 70,
                    Background = new SolidColorBrush(Color.FromArgb(180, 0, 0, 0)),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Cursor = Cursors.Hand
                };
                var rightArrowText = new TextBlock
                {
                    Text = "▶",
                    FontSize = 30,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                rightArrow.Child = rightArrowText;
                rightArrow.MouseLeftButtonDown += (s, ev) => { scrollViewer.ScrollToHorizontalOffset(scrollViewer.HorizontalOffset + 400); };
                scrollContainer.Children.Add(rightArrow);
                
                // Mostra frecce al hover
                scrollContainer.MouseEnter += (s, ev) => { leftArrow.Visibility = Visibility.Visible; rightArrow.Visibility = Visibility.Visible; };
                scrollContainer.MouseLeave += (s, ev) => { leftArrow.Visibility = Visibility.Collapsed; rightArrow.Visibility = Visibility.Collapsed; };
                
                rowPanel.Children.Add(scrollContainer);
                ContentRows.Children.Add(rowPanel);
                
                DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Riga '{title}' creata: {contents.Count} contenuti + frecce");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore creazione riga progresso: {ex.Message}");
            }
        }

        // 🎬 CREA ELEMENTO RIGA NETFLIX-STYLE (RESTITUISCE STACKPANEL)
        private async Task<StackPanel> CreateNetflixRowElement(string title, List<HybridContent> contents, bool showLoadMore = false, string category = "")
        {
            if (!contents.Any()) return null;
            
            // Usa il metodo esistente ma restituisci l'elemento invece di aggiungerlo
            var rowContainer = new StackPanel { Margin = new Thickness(0, 0, 0, 30) };
            
            // Header con titolo
            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            
            // Titolo riga
            var titleBlock = new TextBlock
            {
                Text = title,
                FontSize = 24,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 0, 15)
            };
            Grid.SetColumn(titleBlock, 0);
            headerGrid.Children.Add(titleBlock);
            
            rowContainer.Children.Add(headerGrid);
            
            // GRID per scroll
            var gridContainer = new Grid();
            
            // ScrollViewer orizzontale
            var scrollViewer = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Height = 200
            };
            
            // StackPanel orizzontale per cards
            var cardsPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal
            };
            
            // Crea cards
            foreach (var content in contents)
            {
                var card = CreateNetflixCard(content);
                cardsPanel.Children.Add(card);
            }
            
            scrollViewer.Content = cardsPanel;
            gridContainer.Children.Add(scrollViewer);
            rowContainer.Children.Add(gridContainer);
            
            return rowContainer;
        }
        
        // 🎬 CREA RIGA NETFLIX-STYLE CON FRECCE LATERALI E "MOSTRA ALTRI"
        private async Task CreateNetflixRow(string title, List<HybridContent> contents, bool showLoadMore = false, string category = "")
        {
            try
            {
                if (!contents.Any()) return;
                
                // Container riga
                var rowContainer = new StackPanel { Margin = new Thickness(0, 0, 0, 30) };
                
                // Header con titolo e pulsante "Mostra altri"
                var headerGrid = new Grid();
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                
                // Titolo riga
                var titleBlock = new TextBlock
                {
                    Text = title,
                    FontSize = 24,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    Margin = new Thickness(0, 0, 0, 15)
                };
                Grid.SetColumn(titleBlock, 0);
                headerGrid.Children.Add(titleBlock);
                
                // PAGINAZIONE STILE CB01 (se abilitato)
                if (showLoadMore)
                {
                    var paginationPanel = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Margin = new Thickness(0, 0, 0, 15)
                    };
                    
                    int currentPage = GetCurrentPage(category);
                    int maxPages = 999; // CB01 ha centinaia di pagine
                    
                    // Freccia sinistra ◀
                    var btnPrev = new Button
                    {
                        Content = "◀",
                        Background = currentPage > 1 ? new SolidColorBrush(Color.FromArgb(100, 229, 9, 20)) : Brushes.Gray,
                        Foreground = Brushes.White,
                        BorderThickness = new Thickness(1),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                        Padding = new Thickness(8, 5, 8, 5),
                        FontSize = 14,
                        Cursor = currentPage > 1 ? Cursors.Hand : Cursors.Arrow,
                        Margin = new Thickness(0, 0, 5, 0),
                        Tag = category,
                        IsEnabled = currentPage > 1
                    };
                    btnPrev.Click += async (s, e) => await GoToPage(category, currentPage - 1);
                    paginationPanel.Children.Add(btnPrev);
                    
                    // Numeri pagina (mostra 1 2 3 ... 10 stile CB01)
                    int startPage = Math.Max(1, currentPage - 2);
                    int endPage = Math.Min(maxPages, currentPage + 2);
                    
                    // Prima pagina
                    if (startPage > 1)
                    {
                        AddPageButton(paginationPanel, category, 1, currentPage);
                        if (startPage > 2)
                        {
                            var dots = new TextBlock
                            {
                                Text = "...",
                                Foreground = Brushes.White,
                                FontSize = 14,
                                VerticalAlignment = VerticalAlignment.Center,
                                Margin = new Thickness(5, 0, 5, 0)
                            };
                            paginationPanel.Children.Add(dots);
                        }
                    }
                    
                    // Pagine centrali
                    for (int i = startPage; i <= endPage; i++)
                    {
                        AddPageButton(paginationPanel, category, i, currentPage);
                    }
                    
                    // Ultima pagina
                    if (endPage < maxPages)
                    {
                        if (endPage < maxPages - 1)
                        {
                            var dots = new TextBlock
                            {
                                Text = "...",
                                Foreground = Brushes.White,
                                FontSize = 14,
                                VerticalAlignment = VerticalAlignment.Center,
                                Margin = new Thickness(5, 0, 5, 0)
                            };
                            paginationPanel.Children.Add(dots);
                        }
                        AddPageButton(paginationPanel, category, maxPages, currentPage);
                    }
                    
                    // Freccia destra ▶
                    var btnNext = new Button
                    {
                        Content = "▶",
                        Background = new SolidColorBrush(Color.FromArgb(100, 229, 9, 20)),
                        Foreground = Brushes.White,
                        BorderThickness = new Thickness(1),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                        Padding = new Thickness(8, 5, 8, 5),
                        FontSize = 14,
                        Cursor = Cursors.Hand,
                        Margin = new Thickness(5, 0, 0, 0),
                        Tag = category
                    };
                    btnNext.Click += async (s, e) => await GoToPage(category, currentPage + 1);
                    paginationPanel.Children.Add(btnNext);
                    
                    Grid.SetColumn(paginationPanel, 1);
                    headerGrid.Children.Add(paginationPanel);
                }
                
                rowContainer.Children.Add(headerGrid);
                
                // GRID per frecce + scroll
                var gridContainer = new Grid();
                
                // ScrollViewer orizzontale
                var scrollViewer = new ScrollViewer
                {
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    Height = 200
                    // RIMOSSO Name con emoji (non valido in XAML)
                };
                
                // StackPanel orizzontale per cards
                var cardsPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal
                };
                
                // ✅ FILTRA CONTENUTI ORFANI (senza immagini o URL/descrizione validi)
                var validContents = contents.Where(c => 
                {
                    // Deve avere immagine valida (non placeholder)
                    bool hasValidImage = !string.IsNullOrEmpty(c.PosterUrl) && !c.PosterUrl.Contains("placeholder");
                    
                    // Deve avere URL CB01 O descrizione valida (per contenuti TMDb)
                    bool hasValidContent = !string.IsNullOrEmpty(c.CB01Url) || 
                                          (!string.IsNullOrEmpty(c.Description) && 
                                           !c.Description.Contains("Nessuna descrizione") &&
                                           c.Description.Length > 20);
                    
                    return hasValidImage && hasValidContent;
                }).ToList();
                
                if (validContents.Count < contents.Count)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] Filtrati {contents.Count - validContents.Count} contenuti orfani da '{title}'");
                }
                
                // ❌ NASCONDI RIGA SE NON CI SONO CONTENUTI VALIDI
                if (!validContents.Any())
                {
                    DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] Riga '{title}' nascosta: nessun contenuto valido");
                    return;
                }
                
                // Crea cards solo per contenuti validi
                foreach (var content in validContents)
                {
                    var card = CreateNetflixCard(content);
                    cardsPanel.Children.Add(card);
                }
                
                scrollViewer.Content = cardsPanel;
                gridContainer.Children.Add(scrollViewer);
                
                // FRECCIA SINISTRA ◀
                var leftArrow = new Button
                {
                    Content = "◀",
                    Width = 80,
                    Height = 200,
                    Background = new SolidColorBrush(Color.FromArgb(180, 0, 0, 0)),
                    Foreground = Brushes.White,
                    FontSize = 30,
                    BorderThickness = new Thickness(0),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = Cursors.Hand,
                    Opacity = 0,
                    Style = null,
                    Margin = new Thickness(0, 0, 20, 0)
                };
                leftArrow.Click += (s, e) => scrollViewer.ScrollToHorizontalOffset(scrollViewer.HorizontalOffset - 600);
                gridContainer.Children.Add(leftArrow);
                
                // FRECCIA DESTRA ▶
                var rightArrow = new Button
                {
                    Content = "▶",
                    Width = 80,
                    Height = 200,
                    Background = new SolidColorBrush(Color.FromArgb(180, 0, 0, 0)),
                    Foreground = Brushes.White,
                    FontSize = 30,
                    BorderThickness = new Thickness(0),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = Cursors.Hand,
                    Opacity = 0,
                    Style = null,
                    Margin = new Thickness(20, 0, 0, 0)
                };
                rightArrow.Click += (s, e) => scrollViewer.ScrollToHorizontalOffset(scrollViewer.HorizontalOffset + 600);
                gridContainer.Children.Add(rightArrow);
                
                // HOVER EFFECTS per mostrare frecce
                gridContainer.MouseEnter += (s, e) =>
                {
                    leftArrow.Opacity = 1;
                    rightArrow.Opacity = 1;
                };
                gridContainer.MouseLeave += (s, e) =>
                {
                    leftArrow.Opacity = 0;
                    rightArrow.Opacity = 0;
                };
                
                rowContainer.Children.Add(gridContainer);
                ContentRows.Children.Add(rowContainer);
                
                DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Riga '{title}' creata: {contents.Count} contenuti + frecce");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore creazione riga: {ex.Message}");
            }
        }

        // 🎨 CREA CARD NETFLIX-STYLE
        private Border CreateNetflixCard(HybridContent content)
        {
            // 🔍 DEBUG: Log URL della card per troubleshooting
            DebugWindow.AddDebugMessage($"🎨 [Card] Creazione card: '{content.Title}' → CB01Url: '{content.CB01Url}'");
            
            var card = new Border
            {
                Width = 280,
                Height = 160,
                Margin = new Thickness(0, 0, 10, 0),
                Background = new SolidColorBrush(Color.FromRgb(26, 26, 26)),
                CornerRadius = new CornerRadius(8),
                Cursor = Cursors.Hand
            };
            
            var grid = new Grid();
            
            // Immagine thumbnail (usa PosterUrl → BackdropUrl → Placeholder)
            string imageUrl = content.PosterUrl;
            if (string.IsNullOrEmpty(imageUrl))
            {
                imageUrl = content.BackdropUrl; // Fallback a backdrop
            }
            if (string.IsNullOrEmpty(imageUrl))
            {
                imageUrl = "https://via.placeholder.com/280x160/1a1a1a/e50914?text=" + Uri.EscapeDataString(content.Title); // Placeholder finale
            }
            
            var image = new Image
            {
                Source = new BitmapImage(new Uri(imageUrl)),
                Stretch = System.Windows.Media.Stretch.UniformToFill
            };
            grid.Children.Add(image);
            
            // 📊 BARRA PROGRESSO OVERLAY (sempre visibile se presente)
            var progressItem = watchProgress.FirstOrDefault(p => 
                (!string.IsNullOrEmpty(p.CB01Url) && !string.IsNullOrEmpty(content.CB01Url) && 
                p.CB01Url.Equals(content.CB01Url, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(p.Title) && !string.IsNullOrEmpty(content.Title) &&
                p.Title.Equals(content.Title, StringComparison.OrdinalIgnoreCase)));
            
            if (progressItem != null)
            {
                double progressPercent = 0;
                
                // CALCOLA PROGRESSO: Film = secondi, Serie TV = episodi
                if (progressItem.ContentType == "tv" && progressItem.TotalEpisodes > 0)
                {
                    // Serie TV: calcola progresso basato su episodi
                    int watchedEpisodes = ((progressItem.CurrentSeason - 1) * (progressItem.TotalEpisodes / progressItem.TotalSeasons)) + progressItem.CurrentEpisode;
                    progressPercent = (double)watchedEpisodes / progressItem.TotalEpisodes * 100;
                }
                else if (progressItem.TotalSeconds > 0)
                {
                    // Film: calcola progresso basato su secondi
                    progressPercent = (double)progressItem.WatchedSeconds / progressItem.TotalSeconds * 100;
                }
                else if (progressItem.ContentType == "movie" && progressItem.WatchedSeconds > 0)
                {
                    // Film senza TotalSeconds: mostra barra al 50% se guardato
                    progressPercent = 50;
                    DebugWindow.AddDebugMessage($"⚠️ [Card] {content.Title} - Film senza TotalSeconds, barra al 50%");
                }
                
                if (progressPercent > 0)
                {
                    // Container barra progresso (in basso)
                    var progressContainer = new Grid
                    {
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Height = 4,
                        Background = new SolidColorBrush(Color.FromArgb(100, 255, 255, 255))
                    };
                    
                    // Barra progresso effettiva
                    var progressBar = new Border
                    {
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Width = 280 * (progressPercent / 100),
                        Height = 4,
                        Background = new SolidColorBrush(Color.FromRgb(229, 9, 20)) // Rosso Netflix
                    };
                    
                    progressContainer.Children.Add(progressBar);
                    grid.Children.Add(progressContainer);
                    
                    DebugWindow.AddDebugMessage($"📊 [Card] Barra progresso: {content.Title} - {progressPercent:F1}%");
                }
                
                // ✅ SPUNTA ROSSA per film completati (≥95% progresso)
                if (content.ContentType == "movie" && progressPercent >= 95)
                {
                    var checkmarkBorder = new Border
                    {
                        Width = 35,
                        Height = 35,
                        Background = new SolidColorBrush(Color.FromRgb(229, 9, 20)), // Rosso Netflix
                        CornerRadius = new CornerRadius(17.5),
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Top,
                        Margin = new Thickness(8)
                    };
                    
                    var checkmarkText = new TextBlock
                    {
                        Text = "✓",
                        FontSize = 20,
                        FontWeight = FontWeights.Bold,
                        Foreground = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    
                    checkmarkBorder.Child = checkmarkText;
                    grid.Children.Add(checkmarkBorder);
                    
                    DebugWindow.AddDebugMessage($"✅ [Card] Film completato: {content.Title}");
                }
            }
            
            // 🏷️ BADGE INTELLIGENTE (solo se necessario)
            var badgeType = CB01BadgeManager.GetBadgeType(content);
            if (!string.IsNullOrEmpty(badgeType))
            {
                var badge = CreateNetflixBadge("", badgeType);
                grid.Children.Add(badge);
            }
            
            // Overlay info
            var overlay = new Grid
            {
                Background = new SolidColorBrush(Color.FromArgb(200, 0, 0, 0)),
                Opacity = 0
            };
            
            var infoStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(10)
            };
            
            // 📺 TITOLO DINAMICO: Per serie TV, mostra solo ULTIMO episodio guardato
            string displayTitle = System.Net.WebUtility.HtmlDecode(content.Title);
            
            if (progressItem != null && content.ContentType == "tv")
            {
                // Estrai titolo base (rimuovi episodi dal titolo)
                string baseTitle = content.Title;
                
                // Rimuovi pattern come "- S1E1", "- S1E3", "- 1×01", etc.
                baseTitle = System.Text.RegularExpressions.Regex.Replace(baseTitle, @"\s*-\s*S\d+E\d+", "");
                baseTitle = System.Text.RegularExpressions.Regex.Replace(baseTitle, @"\s*-\s*\d+×\d+", "");
                baseTitle = System.Text.RegularExpressions.Regex.Replace(baseTitle, @"\s*-\s*Stagione\s+\d+", "");
                baseTitle = System.Text.RegularExpressions.Regex.Replace(baseTitle, @"\s*-\s*COMPLETA", "");
                
                // Aggiungi SOLO l'ultimo episodio guardato
                displayTitle = $"{baseTitle} - S{progressItem.CurrentSeason}E{progressItem.CurrentEpisode}";
                displayTitle = System.Net.WebUtility.HtmlDecode(displayTitle);
            }
            
            var titleBlock = new TextBlock
            {
                Text = displayTitle,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                TextWrapping = TextWrapping.Wrap
            };
            infoStack.Children.Add(titleBlock);
            
            // Anno e rating
            if (!string.IsNullOrEmpty(content.Year) || content.Rating > 0)
            {
                var metaText = "";
                if (!string.IsNullOrEmpty(content.Year))
                {
                    metaText = content.Year;
                }
                if (content.Rating > 0)
                {
                    if (!string.IsNullOrEmpty(metaText)) metaText += " • ";
                    metaText += $"⭐ {content.Rating:F1}";
                }
                
                var metaBlock = new TextBlock
                {
                    Text = metaText,
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 170)),
                    Margin = new Thickness(0, 3, 0, 0)
                };
                infoStack.Children.Add(metaBlock);
            }
            
            overlay.Children.Add(infoStack);
            grid.Children.Add(overlay);
            
            card.Child = grid;
            
            // Hover effects
            card.MouseEnter += (s, e) =>
            {
                card.Background = new SolidColorBrush(Color.FromRgb(40, 40, 40));
                overlay.Opacity = 1;
            };
            
            card.MouseLeave += (s, e) =>
            {
                card.Background = new SolidColorBrush(Color.FromRgb(26, 26, 26));
                overlay.Opacity = 0;
            };
            
            // Click → Apri Dialog Dettagli
            card.MouseLeftButtonDown += (s, e) =>
            {
                // 🔍 DEBUG: Log URL al momento del click
                DebugWindow.AddDebugMessage($"👆 [Card Click] '{content.Title}' → CB01Url: '{content.CB01Url}'");
                ShowContentDetails(content);
            };
            
            return card;
        }

        // 🏷️ CREA BADGE NETFLIX-STYLE
        private Border CreateNetflixBadge(string text, string badgeType = "recent")
        {
            Color backgroundColor;
            Color textColor = Colors.White;
            
            switch (badgeType.ToLower())
            {
                case "newmovie":
                    backgroundColor = Color.FromRgb(229, 9, 20); // Rosso Netflix
                    text = "NUOVO FILM";
                    break;
                case "newseries":
                    backgroundColor = Color.FromRgb(229, 9, 20); // Rosso Netflix
                    text = "NUOVA SERIE";
                    break;
                case "recent":
                default:
                    backgroundColor = Color.FromRgb(229, 9, 20); // Rosso Netflix
                    text = "AGGIUNTO DI RECENTE";
                    break;
            }
            
            var badge = new Border
            {
                Background = new SolidColorBrush(backgroundColor),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(8, 3, 8, 3),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 8), // Sopra la barra progresso
                Child = new TextBlock
                {
                    Text = text,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(textColor),
                    TextAlignment = TextAlignment.Center
                }
            };
            
            return badge;
        }

        // 🎬 CARICA HERO CONTENT
        private void LoadHeroFromCB01(CB01Content content)
        {
            try
            {
                HeroTitle.Text = System.Net.WebUtility.HtmlDecode(content.Title);
                HeroDescription.Text = System.Net.WebUtility.HtmlDecode(content.Description);
                
                // Carica backdrop se disponibile
                if (!string.IsNullOrEmpty(content.Thumbnail))
                {
                    HeroBackdrop.Source = new BitmapImage(new Uri(content.Thumbnail));
                }
                
                DebugWindow.AddDebugMessage($"🎬 [TWEEST 3] Hero caricato: {content.Title}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore caricamento hero: {ex.Message}");
            }
        }

        // 🔄 ROTAZIONE HERO AUTOMATICA
        private void StartHeroRotation()
        {
            // ⏱️ TIMER HERO ROTAZIONE AUTOMATICA
            heroTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(8)
            };
            heroTimer.Tick += (s, e) => RotateHero();
            heroTimer.Start();
            DebugWindow.AddDebugMessage("🔄 [TWEEST 3] Rotazione hero avviata");
            
            // ⏱️ TIMER DATA/ORA HEADER (aggiorna ogni secondo)
            dateTimeTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            dateTimeTimer.Tick += (s, e) => UpdateDateTime();
            dateTimeTimer.Start();
            UpdateDateTime(); // Aggiorna subito
            DebugWindow.AddDebugMessage("🕐 [TWEEST 3] Timer data/ora avviato");
        }
        
        // 🕐 AGGIORNA DATA E ORA NELL'HEADER
        private void UpdateDateTime()
        {
            try
            {
                var now = DateTime.Now;
                TxtDateTime.Text = now.ToString("dddd dd MMMM yyyy - HH:mm:ss", new System.Globalization.CultureInfo("it-IT"));
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore aggiornamento data/ora: {ex.Message}");
            }
        }
        
        // 🔄 ROTAZIONE HERO (CAMBIA CONTENUTO IN EVIDENZA)
        private void RotateHero()
        {
            try
            {
                if (!featuredHybridContent.Any()) return;
                
                currentHeroIndex = (currentHeroIndex + 1) % featuredHybridContent.Count;
                var heroContent = featuredHybridContent[currentHeroIndex];
                
                // Aggiorna UI hero
                Dispatcher.Invoke(() =>
                {
                    try
                    {
                        HeroTitle.Text = heroContent.Title;
                        HeroDescription.Text = heroContent.Description;
                        
                        if (!string.IsNullOrEmpty(heroContent.BackdropUrl))
                        {
                            HeroBackdrop.Source = new BitmapImage(new Uri(heroContent.BackdropUrl));
                        }
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore rotazione hero: {ex.Message}");
                    }
                });
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore rotazione hero: {ex.Message}");
            }
        }

        // 🎮 GESTORI EVENTI NAVIGAZIONE
        private async void BtnHome_Click(object sender, RoutedEventArgs e)
        {
            // ✅ PERMETTI SEMPRE NAVIGAZIONE (anche da ricerca/generi)
            currentCategory = "Home";
            UpdateNavigationButtons();
            
            // PULISCI COMPLETAMENTE LA PAGINA PRIMA DI RICARICARE
            ContentRows.Children.Clear();
            LoadingOverlay.Visibility = Visibility.Visible;
            
            await LoadCB01Content();
            DebugWindow.AddDebugMessage("🏠 [TWEEST 3] Navigazione Home");
        }

        private async void BtnFilm_Click(object sender, RoutedEventArgs e)
        {
            // ✅ PERMETTI SEMPRE NAVIGAZIONE (anche da ricerca/generi)
            currentCategory = "Movies";
            UpdateNavigationButtons();
            
            // PULISCI COMPLETAMENTE LA PAGINA PRIMA DI RICARICARE
            ContentRows.Children.Clear();
            LoadingOverlay.Visibility = Visibility.Visible;
            
            await LoadCategoryContent("movies");
            DebugWindow.AddDebugMessage("🎬 [TWEEST 3] Navigazione Film");
        }

        private async void BtnSerie_Click(object sender, RoutedEventArgs e)
        {
            // ✅ PERMETTI SEMPRE NAVIGAZIONE (anche da ricerca/generi)
            currentCategory = "Series";
            UpdateNavigationButtons();
            
            // PULISCI COMPLETAMENTE LA PAGINA PRIMA DI RICARICARE
            ContentRows.Children.Clear();
            LoadingOverlay.Visibility = Visibility.Visible;
            
            await LoadCategoryContent("series");
            DebugWindow.AddDebugMessage("📺 [TWEEST 3] Navigazione Serie TV");
        }
        
        // 🎭 TOGGLE MENU FILTRI GENERI
        private void BtnFiltri_Click(object sender, RoutedEventArgs e)
        {
            if (FiltriDropdown.Visibility == Visibility.Visible)
            {
                FiltriDropdown.Visibility = Visibility.Collapsed;
                TxtFiltriArrow.Text = " ▼";
            }
            else
            {
                // Chiudi dropdown anno se aperto
                AnnoDropdown.Visibility = Visibility.Collapsed;
                TxtAnnoArrow.Text = " ▼";
                
                FiltriDropdown.Visibility = Visibility.Visible;
                TxtFiltriArrow.Text = " ▲";
            }
        }
        
        // 📅 TOGGLE MENU FILTRI ANNO
        private void BtnAnno_Click(object sender, RoutedEventArgs e)
        {
            if (AnnoDropdown.Visibility == Visibility.Visible)
            {
                AnnoDropdown.Visibility = Visibility.Collapsed;
                TxtAnnoArrow.Text = " ▼";
            }
            else
            {
                // Chiudi dropdown generi se aperto
                FiltriDropdown.Visibility = Visibility.Collapsed;
                TxtFiltriArrow.Text = " ▼";
                
                AnnoDropdown.Visibility = Visibility.Visible;
                TxtAnnoArrow.Text = " ▲";
            }
        }
        
        // ✕ CHIUDI MENU FILTRI
        private void BtnChiudiFiltri_Click(object sender, RoutedEventArgs e)
        {
            FiltriDropdown.Visibility = Visibility.Collapsed;
            TxtFiltriArrow.Text = " ▼";
        }
        
        // 🎬 HANDLER GENERI UNIVERSALE (usa Tag per identificare il genere)
        private async void BtnGenre_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string genre)
            {
                FiltriDropdown.Visibility = Visibility.Collapsed;
                TxtFiltriArrow.Text = " ▼";
                await LoadGenreContent(genre);
            }
        }
        
        // 📅 HANDLER ANNO UNIVERSALE (usa Tag per identificare l'anno)
        private async void BtnYear_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string yearStr && int.TryParse(yearStr, out int year))
            {
                AnnoDropdown.Visibility = Visibility.Collapsed;
                TxtAnnoArrow.Text = " ▼";
                await LoadYearContent(year);
            }
        }
        
        // 📺 CARICA CONTENUTI PER CATEGORIA (CON PAGINAZIONE)
        private async Task LoadCategoryContent(string category, int page = 1)
        {
            try
            {
                // Salva categoria e pagina corrente
                currentCategoryPage = page;
                
                DebugWindow.AddDebugMessage($"📡 [TWEEST 3] Caricamento categoria: {category} - Pagina {page}");
                mainWindow?.ShowNotification($"⏳ Caricamento {category} (Pag. {page})...", NotificationType.Loading);
                
                LoadingOverlay.Visibility = Visibility.Visible;
                
                // 🔧 FIX: USA STESSO METODO DEI PULSANTI PAGINAZIONE
                string cb01Type = category == "movies" ? "movies" : "series";
                var cb01Contents = await cb01Scraper.GetMoviesByPage(page, cb01Type);
                
                DebugWindow.AddDebugMessage($"✅ [CB01] Ricevuti {cb01Contents.Count} contenuti per {category} (Pag. {page})");
                
                // Converti in HybridContent con immagini TMDb (STESSO SISTEMA DEI GENERI)
                var tmdbManager = new TMDbManager();
                var hybridContent = new List<HybridContent>();
                var seenUrls = new HashSet<string>();
                
                foreach (var cb01 in cb01Contents)
                {
                    // PULISCI TITOLO PER RICERCA TMDB
                    string cleanTitle = System.Net.WebUtility.HtmlDecode(cb01.Title);
                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*\d+[×x]\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*Stagione.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*COMPLETA.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    cleanTitle = cleanTitle.Trim();
                    
                    // Cerca su TMDb per immagini HD
                    var tmdbResults = await tmdbManager.SearchMultiContent(cleanTitle);
                    
                    // FILTRA RISULTATI: Preferisci Serie TV se è una serie, altrimenti prendi il primo
                    TMDbContent? tmdbMatch = null;
                    if (cb01.Source.Contains("Serie"))
                    {
                        tmdbMatch = tmdbResults.FirstOrDefault(r => r.ContentType == "Serie TV" && !string.IsNullOrEmpty(r.PosterPath));
                        if (tmdbMatch == null)
                        {
                            tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                        }
                    }
                    else
                    {
                        tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                    }
                    
                    // FALLBACK IMMAGINI: TMDb → CB01 → Placeholder
                    string posterUrl = "";
                    string backdropUrl = "";
                    
                    if (tmdbMatch != null)
                    {
                        if (!string.IsNullOrEmpty(tmdbMatch.PosterPath))
                            posterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                        if (!string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                            backdropUrl = $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}";
                    }
                    
                    if (string.IsNullOrEmpty(posterUrl) && !string.IsNullOrEmpty(cb01.Thumbnail))
                        posterUrl = cb01.Thumbnail;
                    if (string.IsNullOrEmpty(backdropUrl) && !string.IsNullOrEmpty(cb01.Thumbnail))
                        backdropUrl = cb01.Thumbnail;
                    
                    if (string.IsNullOrEmpty(posterUrl))
                        posterUrl = "https://via.placeholder.com/500x750/1a1a1a/e50914?text=" + Uri.EscapeDataString(cb01.Title);
                    if (string.IsNullOrEmpty(backdropUrl))
                        backdropUrl = "https://via.placeholder.com/1280x720/1a1a1a/e50914?text=" + Uri.EscapeDataString(cb01.Title);
                    
                    // DESCRIZIONE: CB01 → TMDb fallback
                    string description = cb01.Description;
                    if (string.IsNullOrEmpty(description) && tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.Overview))
                    {
                        description = tmdbMatch.Overview;
                    }
                    
                    // DEDUPLICA: Salta se URL già visto
                    if (seenUrls.Contains(cb01.Url))
                    {
                        continue;
                    }
                    seenUrls.Add(cb01.Url);
                    
                    hybridContent.Add(new HybridContent
                    {
                        Title = cb01.Title,
                        Description = description,
                        CB01Url = cb01.Url,
                        PosterUrl = posterUrl,
                        BackdropUrl = backdropUrl,
                        HasStreamingLink = true,
                        ContentType = cb01.Source.Contains("Serie") ? "tv" : "movie",
                        Year = tmdbMatch?.ReleaseDate?.Length >= 4 ? tmdbMatch.ReleaseDate.Substring(0, 4) : "",
                        Rating = tmdbMatch?.VoteAverage ?? 0
                    });
                }
                
                DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Creati {hybridContent.Count} contenuti ibridi");
                
                // Aggiorna hero
                featuredHybridContent = hybridContent.Take(10).ToList();
                if (featuredHybridContent.Any())
                {
                    await LoadHeroContentHD(featuredHybridContent[0]);
                }
                
                // Pulisci e ricrea righe (USA DIRETTAMENTE HybridContent!)
                ContentRows.Children.Clear();
                
                string categoryName = category == "movies" ? "Film" : "Serie TV";
                string categoryIcon = category == "movies" ? "🎬" : "📺";
                
                await CreateNetflixRow($"{categoryIcon} {categoryName} - Pagina {page}", hybridContent.Take(20).ToList());
                
                // CREA RIGHE "ALTRI" CON TUTTI I CONTENUTI RIMANENTI (fino a 80 totali)
                if (hybridContent.Count > 20)
                {
                    await CreateNetflixRow($"🔥 Altri {categoryName} (1)", hybridContent.Skip(20).Take(20).ToList());
                }
                if (hybridContent.Count > 40)
                {
                    await CreateNetflixRow($"🔥 Altri {categoryName} (2)", hybridContent.Skip(40).Take(20).ToList());
                }
                if (hybridContent.Count > 60)
                {
                    await CreateNetflixRow($"🔥 Altri {categoryName} (3)", hybridContent.Skip(60).Take(20).ToList());
                }
                if (hybridContent.Count > 80)
                {
                    await CreateNetflixRow($"🔥 Altri {categoryName} (4)", hybridContent.Skip(80).Take(20).ToList());
                }
                
                // PULSANTI PAGINAZIONE
                var paginationPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 30, 0, 30)
                };
                
                // Pulsante Pagina Precedente
                if (page > 1)
                {
                    var btnPrev = new Button
                    {
                        Content = "◀ Pagina Precedente",
                        Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
                        Foreground = Brushes.White,
                        BorderBrush = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                        BorderThickness = new Thickness(2),
                        Padding = new Thickness(20, 10, 20, 10),
                        FontSize = 16,
                        FontWeight = FontWeights.Bold,
                        Cursor = Cursors.Hand,
                        Margin = new Thickness(0, 0, 20, 0)
                    };
                    btnPrev.Click += async (s, e) => await LoadCategoryContent(category, page - 1);
                    paginationPanel.Children.Add(btnPrev);
                }
                
                // Indicatore Pagina Corrente
                var txtPage = new TextBlock
                {
                    Text = $"Pagina {page}",
                    FontSize = 18,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(20, 0, 20, 0)
                };
                paginationPanel.Children.Add(txtPage);
                
                // Pulsante Pagina Successiva (sempre disponibile)
                var btnNext = new Button
                {
                    Content = "Pagina Successiva ▶",
                    Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
                    Foreground = Brushes.White,
                    BorderBrush = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                    BorderThickness = new Thickness(2),
                    Padding = new Thickness(20, 10, 20, 10),
                    FontSize = 16,
                    FontWeight = FontWeights.Bold,
                    Cursor = Cursors.Hand,
                    Margin = new Thickness(20, 0, 0, 0)
                };
                btnNext.Click += async (s, e) => await LoadCategoryContent(category, page + 1);
                paginationPanel.Children.Add(btnNext);
                
                ContentRows.Children.Add(paginationPanel);
                
                LoadingOverlay.Visibility = Visibility.Collapsed;
                mainWindow?.ShowNotification($"✅ {categoryName} caricati (Pag. {page})!", NotificationType.Success);
            }
            catch (Exception ex)
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore caricamento categoria: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore: {ex.Message}", NotificationType.Error);
            }
        }

        // 🎭 CARICA CONTENUTI PER GENERE (CON PAGINAZIONE)
        private async Task LoadGenreContent(string genre, int page = 1)
        {
            try
            {
                // Salva genere e pagina corrente + IMPOSTA CATEGORIA A "Genre"
                currentCategory = "Genre";
                currentGenre = genre;
                currentGenrePage = page;
                UpdateNavigationButtons(); // Aggiorna stile pulsanti
                
                DebugWindow.AddDebugMessage($"🎭 [TWEEST 3] Caricamento genere: {genre} - Pagina {page}");
                mainWindow?.ShowNotification($"⏳ Caricamento {genre} (Pag. {page})...", NotificationType.Loading);
                
                LoadingOverlay.Visibility = Visibility.Visible;
                
                // Carica da CB01 per genere con paginazione (100 contenuti per popolare bene "Altri")
                var cb01Contents = await cb01Scraper.GetContentByGenre(genre, page, 100);
                DebugWindow.AddDebugMessage($"✅ [CB01] Ricevuti {cb01Contents.Count} contenuti per {genre} (Pag. {page})");
                
                // Converti in HybridContent con immagini TMDb
                var tmdbManager = new TMDbManager();
                var hybridContent = new List<HybridContent>();
                var seenUrls = new HashSet<string>(); // DEDUPLICA PER URL
                
                foreach (var cb01 in cb01Contents)
                {
                    // PULISCI TITOLO PER RICERCA TMDB
                    string cleanTitle = System.Net.WebUtility.HtmlDecode(cb01.Title);
                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*\d+[×x]\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*Stagione.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*COMPLETA.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    cleanTitle = cleanTitle.Trim();
                    
                    // Cerca su TMDb per immagini HD
                    var tmdbResults = await tmdbManager.SearchMultiContent(cleanTitle);
                    
                    // FILTRA RISULTATI: Preferisci Serie TV se è una serie, altrimenti prendi il primo
                    TMDbContent? tmdbMatch = null;
                    if (cb01.Source.Contains("Serie"))
                    {
                        // Per serie TV, cerca prima risultati "Serie TV" con immagini
                        tmdbMatch = tmdbResults.FirstOrDefault(r => r.ContentType == "Serie TV" && !string.IsNullOrEmpty(r.PosterPath));
                        if (tmdbMatch == null)
                        {
                            // Se non trova serie TV con immagini, prendi qualsiasi risultato con immagini
                            tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                        }
                    }
                    else
                    {
                        // Per film, prendi il primo con immagini
                        tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                    }
                    
                    // LOGGING RICERCA TMDB
                    if (tmdbMatch != null)
                    {
                        DebugWindow.AddDebugMessage($"✅ [TMDb] Trovato: {cleanTitle} → {tmdbMatch.Title} ({tmdbMatch.ContentType}) | Poster: {(!string.IsNullOrEmpty(tmdbMatch.PosterPath) ? "SI" : "NO")}");
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [TMDb] NON trovato: {cleanTitle} (o senza immagini)");
                    }
                    
                    // FALLBACK IMMAGINI: CB01 → TMDb → Placeholder
                    string posterUrl = "";
                    string backdropUrl = "";
                    
                    // 1. Prova TMDb (priorità)
                    if (tmdbMatch != null)
                    {
                        if (!string.IsNullOrEmpty(tmdbMatch.PosterPath))
                            posterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                        if (!string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                            backdropUrl = $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}";
                    }
                    
                    // 2. Fallback a CB01 thumbnail se TMDb non ha immagini
                    if (string.IsNullOrEmpty(posterUrl) && !string.IsNullOrEmpty(cb01.Thumbnail))
                        posterUrl = cb01.Thumbnail;
                    if (string.IsNullOrEmpty(backdropUrl) && !string.IsNullOrEmpty(cb01.Thumbnail))
                        backdropUrl = cb01.Thumbnail;
                    
                    // 3. Placeholder finale se nessuna immagine disponibile
                    if (string.IsNullOrEmpty(posterUrl))
                        posterUrl = "https://via.placeholder.com/500x750/1a1a1a/e50914?text=" + Uri.EscapeDataString(cb01.Title);
                    if (string.IsNullOrEmpty(backdropUrl))
                        backdropUrl = "https://via.placeholder.com/1280x720/1a1a1a/e50914?text=" + Uri.EscapeDataString(cb01.Title);
                    
                    // DESCRIZIONE: CB01 → TMDb fallback
                    string description = cb01.Description;
                    if (string.IsNullOrEmpty(description) && tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.Overview))
                    {
                        description = tmdbMatch.Overview;
                    }
                    
                    // DEDUPLICA: Salta se URL già visto (CB01 ripete contenuti)
                    if (seenUrls.Contains(cb01.Url))
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] Duplicato saltato: {cb01.Title}");
                        continue;
                    }
                    seenUrls.Add(cb01.Url);
                    
                    hybridContent.Add(new HybridContent
                    {
                        Title = cb01.Title,
                        Description = description, // FALLBACK TMDb se CB01 vuota
                        CB01Url = cb01.Url,
                        PosterUrl = posterUrl,
                        BackdropUrl = backdropUrl,
                        HasStreamingLink = true,
                        ContentType = cb01.Source.Contains("Serie") ? "tv" : "movie",
                        Year = tmdbMatch?.ReleaseDate?.Length >= 4 ? tmdbMatch.ReleaseDate.Substring(0, 4) : "",
                        Rating = tmdbMatch?.VoteAverage ?? 0
                    });
                }
                
                // Aggiorna hero
                featuredHybridContent = hybridContent.Take(10).ToList();
                if (featuredHybridContent.Any())
                {
                    await LoadHeroContentHD(featuredHybridContent[0]);
                }
                
                // Pulisci e ricrea righe
                ContentRows.Children.Clear();
                
                string genreIcon = GetGenreIcon(genre);
                string genreName = char.ToUpper(genre[0]) + genre.Substring(1);
                
                // SEPARA FILM E SERIE TV
                var filmContent = hybridContent.Where(h => h.ContentType == "movie").ToList();
                var seriesContent = hybridContent.Where(h => h.ContentType == "tv").ToList();
                
                DebugWindow.AddDebugMessage($"📊 [TWEEST 3] Genere {genre}: {filmContent.Count} film, {seriesContent.Count} serie TV");
                
                // MOSTRA FILM
                if (filmContent.Any())
                {
                    await CreateNetflixRow($"🎬 Film {genreName}", filmContent.Take(20).ToList());
                    
                    // Altri film se ce ne sono
                    if (filmContent.Count > 20)
                    {
                        await CreateNetflixRow($"🎬 Altri Film {genreName}", filmContent.Skip(20).Take(20).ToList());
                    }
                }
                
                // MOSTRA SERIE TV
                if (seriesContent.Any())
                {
                    await CreateNetflixRow($"📺 Serie TV {genreName}", seriesContent.Take(20).ToList());
                    
                    // Altre serie se ce ne sono
                    if (seriesContent.Count > 20)
                    {
                        await CreateNetflixRow($"📺 Altre Serie {genreName}", seriesContent.Skip(20).Take(20).ToList());
                    }
                }
                
                // PULSANTI PAGINAZIONE
                var paginationPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 30, 0, 30)
                };
                
                // Pulsante Pagina Precedente
                if (page > 1)
                {
                    var btnPrev = new Button
                    {
                        Content = "◀ Pagina Precedente",
                        Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
                        Foreground = Brushes.White,
                        BorderBrush = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                        BorderThickness = new Thickness(2),
                        Padding = new Thickness(20, 10, 20, 10),
                        FontSize = 16,
                        FontWeight = FontWeights.Bold,
                        Cursor = Cursors.Hand,
                        Margin = new Thickness(0, 0, 20, 0)
                    };
                    btnPrev.Click += async (s, e) => await LoadGenreContent(genre, page - 1);
                    paginationPanel.Children.Add(btnPrev);
                }
                
                // Indicatore Pagina Corrente
                var txtPage = new TextBlock
                {
                    Text = $"Pagina {page}",
                    FontSize = 18,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(20, 0, 20, 0)
                };
                paginationPanel.Children.Add(txtPage);
                
                // Pulsante Pagina Successiva (sempre disponibile)
                var btnNext = new Button
                {
                    Content = "Pagina Successiva ▶",
                    Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
                    Foreground = Brushes.White,
                    BorderBrush = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                    BorderThickness = new Thickness(2),
                    Padding = new Thickness(20, 10, 20, 10),
                    FontSize = 16,
                    FontWeight = FontWeights.Bold,
                    Cursor = Cursors.Hand,
                    Margin = new Thickness(20, 0, 0, 0)
                };
                btnNext.Click += async (s, e) => await LoadGenreContent(genre, page + 1);
                paginationPanel.Children.Add(btnNext);
                
                ContentRows.Children.Add(paginationPanel);
                
                LoadingOverlay.Visibility = Visibility.Collapsed;
                mainWindow?.ShowNotification($"✅ {genreName} caricati (Pag. {page})!", NotificationType.Success);
            }
            catch (Exception ex)
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore caricamento genere: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore: {ex.Message}", NotificationType.Error);
            }
        }
        
        // 📅 CARICA CONTENUTI PER ANNO (CON PAGINAZIONE)
        private async Task LoadYearContent(int year, int page = 1)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📅 [TWEEST 3] Caricamento anno: {year} - Pagina {page}");
                mainWindow?.ShowNotification($"⏳ Caricamento anno {year} (Pag. {page})...", NotificationType.Loading);
                
                // PULISCI COMPLETAMENTE LA PAGINA PRIMA DI RICARICARE
                ContentRows.Children.Clear();
                LoadingOverlay.Visibility = Visibility.Visible;
                
                // IMPOSTA CATEGORIA ANNO
                currentCategory = "Year";
                UpdateNavigationButtons();
                
                // CARICA FILM E SERIE SEPARATAMENTE (con URL corretto per anni < 2020)
                var filmContents = await cb01Scraper.GetMoviesByYear(year, page, 50);
                var seriesContents = await cb01Scraper.GetSeriesByYear(year, page, 50);
                
                // COMBINA FILM + SERIE
                var cb01Contents = new List<CB01Content>();
                cb01Contents.AddRange(filmContents);
                cb01Contents.AddRange(seriesContents);
                
                if (!cb01Contents.Any())
                {
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                    mainWindow?.ShowNotification($"⚠️ Nessun contenuto trovato per l'anno {year}", NotificationType.Warning);
                    
                    var emptyText = new TextBlock
                    {
                        Text = $"Nessun contenuto trovato per l'anno {year}",
                        FontSize = 20,
                        Foreground = new SolidColorBrush(Colors.Gray),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(0, 50, 0, 0)
                    };
                    ContentRows.Children.Add(emptyText);
                    return;
                }
                
                // CONVERTI CB01 → HYBRID CONTENT CON TMDB (STESSO SISTEMA DEI GENERI)
                var tmdbManager = new TMDbManager();
                var hybridContent = new List<HybridContent>();
                var seenUrls = new HashSet<string>();
                
                foreach (var cb01 in cb01Contents)
                {
                    // 1. PULISCI TITOLO
                    string cleanTitle = System.Net.WebUtility.HtmlDecode(cb01.Title);
                    cleanTitle = Regex.Replace(cleanTitle, @"\s*[-–—]\s*\d+[×x]\d+.*$", "", RegexOptions.IgnoreCase);
                    cleanTitle = Regex.Replace(cleanTitle, @"\s*[-–—]\s*Stagione.*$", "", RegexOptions.IgnoreCase);
                    cleanTitle = Regex.Replace(cleanTitle, @"\s*[-–—]\s*COMPLETA.*$", "", RegexOptions.IgnoreCase);
                    cleanTitle = cleanTitle.Trim();
                    
                    // 2. CERCA SU TMDB
                    var tmdbResults = await tmdbManager.SearchMultiContent(cleanTitle);
                    
                    // 3. FILTRA RISULTATI
                    TMDbContent? tmdbMatch = null;
                    if (cb01.Source.Contains("Serie"))
                    {
                        tmdbMatch = tmdbResults.FirstOrDefault(r => r.ContentType == "Serie TV" && !string.IsNullOrEmpty(r.PosterPath));
                        if (tmdbMatch == null)
                        {
                            tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                        }
                    }
                    else
                    {
                        tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                    }
                    
                    // 4. FALLBACK IMMAGINI: TMDb → CB01 → Placeholder
                    string posterUrl = "";
                    string backdropUrl = "";
                    
                    if (tmdbMatch != null)
                    {
                        if (!string.IsNullOrEmpty(tmdbMatch.PosterPath))
                            posterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                        if (!string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                            backdropUrl = $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}";
                    }
                    
                    if (string.IsNullOrEmpty(posterUrl) && !string.IsNullOrEmpty(cb01.Thumbnail))
                        posterUrl = cb01.Thumbnail;
                    if (string.IsNullOrEmpty(backdropUrl) && !string.IsNullOrEmpty(cb01.Thumbnail))
                        backdropUrl = cb01.Thumbnail;
                    
                    if (string.IsNullOrEmpty(posterUrl))
                        posterUrl = "https://via.placeholder.com/500x750/1a1a1a/e50914?text=" + Uri.EscapeDataString(cb01.Title);
                    if (string.IsNullOrEmpty(backdropUrl))
                        backdropUrl = "https://via.placeholder.com/1280x720/1a1a1a/e50914?text=" + Uri.EscapeDataString(cb01.Title);
                    
                    // 5. DESCRIZIONE: CB01 → TMDb fallback
                    string description = cb01.Description;
                    if (string.IsNullOrEmpty(description) && tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.Overview))
                    {
                        description = tmdbMatch.Overview;
                    }
                    
                    // 6. ESTRAI ANNO DAL TMDB O USA ANNO FILTRO
                    string contentYear = year.ToString();
                    if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.ReleaseDate) && tmdbMatch.ReleaseDate.Length >= 4)
                    {
                        contentYear = tmdbMatch.ReleaseDate.Substring(0, 4);
                    }
                    
                    // 7. FILTRA SOLO CONTENUTI DELL'ANNO SELEZIONATO
                    if (contentYear != year.ToString())
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] {cb01.Title} saltato (anno {contentYear} != {year})");
                        continue;
                    }
                    
                    // 8. DEDUPLICA
                    if (seenUrls.Contains(cb01.Url))
                    {
                        continue;
                    }
                    seenUrls.Add(cb01.Url);
                    
                    // 9. CREA HYBRID CONTENT
                    hybridContent.Add(new HybridContent
                    {
                        Title = cb01.Title,
                        Description = description,
                        CB01Url = cb01.Url,
                        PosterUrl = posterUrl,
                        BackdropUrl = backdropUrl,
                        HasStreamingLink = true,
                        ContentType = cb01.Source.Contains("Serie") ? "tv" : "movie",
                        Year = contentYear,
                        Rating = tmdbMatch?.VoteAverage ?? 0
                    });
                }
                
                // SEPARA FILM E SERIE TV
                var filmContent = hybridContent.Where(h => h.ContentType == "movie").ToList();
                var seriesContent = hybridContent.Where(h => h.ContentType == "tv").ToList();
                
                // ========== PAGINAZIONE CENTRATA SULLA RIGA DEL TITOLO FILM ==========
                // Crea Grid per titolo + paginazione sulla stessa riga
                var titlePaginationGrid = new Grid
                {
                    Margin = new Thickness(60, 30, 60, 0)
                };
                
                // Colonna sinistra per titolo
                titlePaginationGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                // Colonna centrale per paginazione
                titlePaginationGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                // Colonna destra per bilanciamento
                titlePaginationGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                
                // Titolo Film a sinistra
                var filmTitle = new TextBlock
                {
                    Text = $"🎬 Film {year}",
                    FontSize = 24,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(filmTitle, 0);
                titlePaginationGrid.Children.Add(filmTitle);
                
                // Paginazione centrata
                var paginationPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                
                // Pulsante Pagina Precedente
                if (page > 1)
                {
                    var btnPrev = new Button
                    {
                        Content = "◀ Precedente",
                        Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
                        Foreground = Brushes.White,
                        BorderThickness = new Thickness(0),
                        Padding = new Thickness(15, 8, 15, 8),
                        FontSize = 13,
                        Cursor = Cursors.Hand,
                        Margin = new Thickness(0, 0, 15, 0)
                    };
                    btnPrev.Click += async (s, e) => await LoadYearContent(year, page - 1);
                    paginationPanel.Children.Add(btnPrev);
                }
                
                // Numero Pagina Corrente
                var txtPage = new TextBlock
                {
                    Text = $"Pagina {page}",
                    FontSize = 15,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(15, 0, 15, 0)
                };
                paginationPanel.Children.Add(txtPage);
                
                // Pulsante Pagina Successiva
                var btnNext = new Button
                {
                    Content = "Successiva ▶",
                    Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(15, 8, 15, 8),
                    FontSize = 13,
                    Cursor = Cursors.Hand,
                    Margin = new Thickness(15, 0, 0, 0)
                };
                btnNext.Click += async (s, e) => await LoadYearContent(year, page + 1);
                paginationPanel.Children.Add(btnNext);
                
                Grid.SetColumn(paginationPanel, 1);
                titlePaginationGrid.Children.Add(paginationPanel);
                
                // AGGIUNGI GRID CON TITOLO + PAGINAZIONE
                ContentRows.Children.Add(titlePaginationGrid);
                
                // MOSTRA FILM IN RIGHE (MAX 20 PER RIGA)
                if (filmContent.Any())
                {
                    int filmRowCount = (int)Math.Ceiling(filmContent.Count / 20.0);
                    for (int i = 0; i < filmRowCount; i++)
                    {
                        var rowContents = filmContent.Skip(i * 20).Take(20).ToList();
                        // Non mostrare titolo qui, già mostrato sopra con paginazione
                        await CreateNetflixRow("", rowContents);
                    }
                }
                
                // MOSTRA SERIE TV IN RIGHE (MAX 20 PER RIGA)
                if (seriesContent.Any())
                {
                    int seriesRowCount = (int)Math.Ceiling(seriesContent.Count / 20.0);
                    for (int i = 0; i < seriesRowCount; i++)
                    {
                        var rowContents = seriesContent.Skip(i * 20).Take(20).ToList();
                        await CreateNetflixRow($"📺 Serie TV {year}" + (seriesRowCount > 1 ? $" - Parte {i + 1}" : ""), rowContents);
                    }
                }
                
                LoadingOverlay.Visibility = Visibility.Collapsed;
                mainWindow?.ShowNotification($"✅ Anno {year} caricato (Pag. {page})!", NotificationType.Success);
            }
            catch (Exception ex)
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore caricamento anno: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore: {ex.Message}", NotificationType.Error);
            }
        }
        
        // 🎨 ICONA PER GENERE (27 CATEGORIE CB01)
        private string GetGenreIcon(string genre)
        {
            return genre.ToLower() switch
            {
                "azione" => "🎬",
                "animazione" => "🎨",
                "avventura" => "🏹",
                "biografico" => "📖",
                "commedia" => "😂",
                "crimine" => "🔫",
                "documentario" => "📚",
                "drammatico" => "💔",
                "erotico" => "🔞",
                "fantascienza" => "🚀",
                "fantasy" => "🧙",
                "gangster" => "🎩",
                "giallo" => "🕵️",
                "grottesco" => "😱",
                "guerra" => "⚔️",
                "horror" => "🧛",
                "mistery" => "🔍",
                "musicale" => "🎵",
                "noir" => "🖤",
                "poliziesco" => "👮",
                "sentimentale" => "💕",
                "sit-com" => "😄",
                "storico" => "🏛️",
                "supereroi" => "🦸",
                "thriller" => "🔪",
                "western" => "🤠",
                "sub-ita" => "🌍",
                _ => "🎭"
            };
        }
        
        // 🎨 AGGIORNA STILE NAVIGAZIONE
        private void UpdateNavigationButtons()
        {
            BtnHome.Foreground = new SolidColorBrush(Color.FromRgb(204, 204, 204));
            BtnFilm.Foreground = new SolidColorBrush(Color.FromRgb(204, 204, 204));
            BtnSerie.Foreground = new SolidColorBrush(Color.FromRgb(204, 204, 204));
            
            switch (currentCategory)
            {
                case "Home":
                    BtnHome.Foreground = Brushes.White;
                    break;
                case "Movies":
                    BtnFilm.Foreground = Brushes.White;
                    break;
                case "Series":
                    BtnSerie.Foreground = Brushes.White;
                    break;
            }
        }

        // 📽️ CARICA CONTENUTI SPECIFICI
        private async Task LoadMoviesContent()
        {
            try
            {
                mainWindow?.ShowNotification("🎬 Caricamento film...", NotificationType.Loading);
                LoadingOverlay.Visibility = Visibility.Visible;
                
                var hybridManager = new HybridContentManager();
                var movies = await hybridManager.GetHybridContentByCategory("movies", 100);
                
                ContentRows.Children.Clear();
                await CreateNetflixRow("🔥 Film Recenti", movies.Take(20).ToList());
                
                // CREA RIGHE "ALTRI FILM" CON TUTTI I CONTENUTI RIMANENTI
                if (movies.Count > 20)
                    await CreateNetflixRow("🎬 Altri Film (1)", movies.Skip(20).Take(20).ToList());
                if (movies.Count > 40)
                    await CreateNetflixRow("🎬 Altri Film (2)", movies.Skip(40).Take(20).ToList());
                if (movies.Count > 60)
                    await CreateNetflixRow("🎬 Altri Film (3)", movies.Skip(60).Take(20).ToList());
                if (movies.Count > 80)
                    await CreateNetflixRow("🎬 Altri Film (4)", movies.Skip(80).Take(20).ToList());
                
                LoadingOverlay.Visibility = Visibility.Collapsed;
                mainWindow?.ShowNotification($"✅ Caricati {movies.Count} film", NotificationType.Success);
            }
            catch (Exception ex)
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore caricamento film: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore: {ex.Message}", NotificationType.Error);
            }
        }

        private async Task LoadSeriesContent()
        {
            try
            {
                mainWindow?.ShowNotification("📺 Caricamento serie TV...", NotificationType.Loading);
                LoadingOverlay.Visibility = Visibility.Visible;
                
                var hybridManager = new HybridContentManager();
                var series = await hybridManager.GetHybridContentByCategory("tv", 100);
                
                ContentRows.Children.Clear();
                await CreateNetflixRow("📺 Serie TV Popolari", series.Take(20).ToList());
                
                // CREA RIGHE "ALTRE SERIE" CON TUTTI I CONTENUTI RIMANENTI
                if (series.Count > 20)
                    await CreateNetflixRow("📺 Altre Serie (1)", series.Skip(20).Take(20).ToList());
                if (series.Count > 40)
                    await CreateNetflixRow("📺 Altre Serie (2)", series.Skip(40).Take(20).ToList());
                if (series.Count > 60)
                    await CreateNetflixRow("📺 Altre Serie (3)", series.Skip(60).Take(20).ToList());
                if (series.Count > 80)
                    await CreateNetflixRow("📺 Altre Serie (4)", series.Skip(80).Take(20).ToList());
                
                LoadingOverlay.Visibility = Visibility.Collapsed;
                mainWindow?.ShowNotification($"✅ Trovate {series.Count} serie TV", NotificationType.Success);
            }
            catch (Exception ex)
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore caricamento serie: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore: {ex.Message}", NotificationType.Error);
            }
        }

        // 🔍 RICERCA
        private void TxtSearch_GotFocus(object sender, RoutedEventArgs e)
        {
            if (TxtSearch.Text == "🔍 Cerca...")
            {
                TxtSearch.Text = "";
                TxtSearch.Foreground = new SolidColorBrush(Colors.White);
            }
        }
        
        private void TxtSearch_LostFocus(object sender, RoutedEventArgs e)
        {
            // Ripristina placeholder se vuoto
            if (string.IsNullOrWhiteSpace(TxtSearch.Text))
            {
                TxtSearch.Text = "🔍 Cerca...";
                TxtSearch.Foreground = new SolidColorBrush(Color.FromRgb(153, 153, 153)); // Grigio
            }
        }
        
        private async void TxtSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && !string.IsNullOrWhiteSpace(TxtSearch.Text))
            {
                var query = TxtSearch.Text.Trim();
                if (!string.IsNullOrEmpty(query) && query != "🔍 Cerca...")
                {
                    await PerformSearch(query);
                }
            }
        }

        private async Task PerformSearch(string query)
        {
            try
            {
                // ✅ IMPOSTA CATEGORIA RICERCA
                currentCategory = "Search";
                UpdateNavigationButtons();
                
                mainWindow?.ShowNotification($"🔍 Ricerca: {query}...", NotificationType.Loading);
                LoadingOverlay.Visibility = Visibility.Visible;
                
                DebugWindow.AddDebugMessage($"🔍 [TWEEST 3] *** RICERCA CON SISTEMA FILTRI (ANNO/GENERE) ***: {query}");
                
                // 🎯 USA LO STESSO SISTEMA DEI FILTRI ANNO/GENERE (PIÙ ACCURATO)
                var cb01Scraper = new CB01Scraper();
                
                // 1. CERCA SU CB01 (FILM + SERIE)
                var filmResults = await cb01Scraper.SearchMovies(query);
                var seriesResults = await cb01Scraper.SearchSeries(query);
                
                DebugWindow.AddDebugMessage($"📊 [Ricerca CB01] Film: {filmResults.Count}, Serie: {seriesResults.Count}");
                
                // 2. COMBINA RISULTATI CB01
                var allCB01Results = new List<CB01Content>();
                allCB01Results.AddRange(filmResults);
                allCB01Results.AddRange(seriesResults);
                
                if (allCB01Results.Any())
                {
                    // 3. CONVERTI IN HYBRID CONTENT CON TMDB (STESSO SISTEMA DEI FILTRI)
                    var tmdbManager = new TMDbManager();
                    var hybridContent = new List<HybridContent>();
                    var seenUrls = new HashSet<string>();
                    
                    foreach (var cb01 in allCB01Results)
                    {
                        // PULISCI TITOLO PER RICERCA TMDB (rimuovi episodi, stagioni, Sub ITA, etc.)
                        string cleanTitle = System.Net.WebUtility.HtmlDecode(cb01.Title);
                        cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*\d+[×x]\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*Stagione.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*COMPLETA.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*\(?\s*Sub\s*ITA\s*\)?", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*\(?\s*ITA\s*\)?", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        cleanTitle = cleanTitle.Trim();
                        
                        // Cerca su TMDb per immagini HD
                        var tmdbResults = await tmdbManager.SearchMultiContent(cleanTitle);
                        
                        // FILTRA RISULTATI: Preferisci Serie TV se è una serie, altrimenti prendi il primo
                        TMDbContent? tmdbMatch = null;
                        if (cb01.Source.Contains("Serie"))
                        {
                            tmdbMatch = tmdbResults.FirstOrDefault(r => r.ContentType == "Serie TV" && !string.IsNullOrEmpty(r.PosterPath));
                            if (tmdbMatch == null)
                            {
                                tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                            }
                        }
                        else
                        {
                            tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                        }
                        
                        // FALLBACK IMMAGINI: TMDb → CB01 → Placeholder
                        string posterUrl = "";
                        string backdropUrl = "";
                        
                        if (tmdbMatch != null)
                        {
                            if (!string.IsNullOrEmpty(tmdbMatch.PosterPath))
                                posterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                            if (!string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                                backdropUrl = $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}";
                        }
                        
                        if (string.IsNullOrEmpty(posterUrl) && !string.IsNullOrEmpty(cb01.Thumbnail))
                            posterUrl = cb01.Thumbnail;
                        if (string.IsNullOrEmpty(backdropUrl) && !string.IsNullOrEmpty(cb01.Thumbnail))
                            backdropUrl = cb01.Thumbnail;
                        
                        if (string.IsNullOrEmpty(posterUrl))
                            posterUrl = "https://via.placeholder.com/500x750/1a1a1a/e50914?text=" + Uri.EscapeDataString(cb01.Title);
                        if (string.IsNullOrEmpty(backdropUrl))
                            backdropUrl = "https://via.placeholder.com/1280x720/1a1a1a/e50914?text=" + Uri.EscapeDataString(cb01.Title);
                        
                        // DESCRIZIONE: CB01 → TMDb fallback
                        string description = cb01.Description;
                        if (string.IsNullOrEmpty(description) && tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.Overview))
                        {
                            description = tmdbMatch.Overview;
                        }
                        
                        // DEDUPLICA: Salta se URL già visto
                        if (seenUrls.Contains(cb01.Url))
                        {
                            continue;
                        }
                        seenUrls.Add(cb01.Url);
                        
                        hybridContent.Add(new HybridContent
                        {
                            Title = cb01.Title,
                            Description = description,
                            CB01Url = cb01.Url,
                            PosterUrl = posterUrl,
                            BackdropUrl = backdropUrl,
                            HasStreamingLink = true,
                            ContentType = cb01.Source.Contains("Serie") ? "tv" : "movie",
                            Year = tmdbMatch?.ReleaseDate?.Length >= 4 ? tmdbMatch.ReleaseDate.Substring(0, 4) : "",
                            Rating = tmdbMatch?.VoteAverage ?? 0
                        });
                    }
                    
                    DebugWindow.AddDebugMessage($"✅ [Ricerca] Convertiti {allCB01Results.Count} CB01 → {hybridContent.Count} Hybrid");
                    
                    ContentRows.Children.Clear();
                    
                    // 4. SEPARA FILM E SERIE TV
                    var hybridFilms = hybridContent.Where(h => h.ContentType == "movie").ToList();
                    var hybridSeries = hybridContent.Where(h => h.ContentType == "tv").ToList();
                    
                    DebugWindow.AddDebugMessage($"📊 [Ricerca Final] Film: {hybridFilms.Count}, Serie: {hybridSeries.Count}");
                    
                    // Mostra film
                    if (hybridFilms.Any())
                    {
                        await CreateNetflixRow($"🎬 Film per '{query}'", hybridFilms);
                    }
                    
                    // Mostra serie TV
                    if (hybridSeries.Any())
                    {
                        await CreateNetflixRow($"📺 Serie TV per '{query}'", hybridSeries);
                    }
                    
                    mainWindow?.ShowNotification($"✅ Trovati {hybridContent.Count} risultati ({hybridFilms.Count} film, {hybridSeries.Count} serie)", NotificationType.Success);
                }
                else
                {
                    mainWindow?.ShowNotification($"❌ Nessun risultato per '{query}'", NotificationType.Warning);
                }
                
                LoadingOverlay.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore ricerca: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore ricerca: {ex.Message}", NotificationType.Error);
            }
        }

        // 🎬 GESTORI HERO
        private async void BtnHeroPlay_Click(object sender, RoutedEventArgs e)
        {
            DebugWindow.AddDebugMessage($"🔴 [Hero] BtnHeroPlay_Click CHIAMATO!");
            await PlayHeroContentWithProvider("Maxstream");
        }

        private async void BtnHeroPlayMixdrop_Click(object sender, RoutedEventArgs e)
        {
            DebugWindow.AddDebugMessage($"🔴 [Hero] BtnHeroPlayMixdrop_Click CHIAMATO!");
            await PlayHeroContentWithProvider("Mixdrop");
        }

        private async Task PlayHeroContentWithProvider(string provider)
        {
            DebugWindow.AddDebugMessage($"🎬 [Hero] PlayHeroContentWithProvider chiamato con provider: {provider}");
            
            if (!featuredHybridContent.Any())
            {
                DebugWindow.AddDebugMessage($"❌ [Hero] featuredHybridContent vuoto");
                return;
            }

            var hybrid = featuredHybridContent[currentHeroIndex];
            if (hybrid == null || string.IsNullOrWhiteSpace(hybrid.CB01Url))
            {
                DebugWindow.AddDebugMessage($"❌ [Hero] hybrid null o CB01Url vuoto");
                mainWindow?.ShowNotification($"❌ Link non disponibile", NotificationType.Error);
                return;
            }

            DebugWindow.AddDebugMessage($"🎬 [Hero] Contenuto: {hybrid.Title}, CB01Url: {hybrid.CB01Url}, ContentType: {hybrid.ContentType}");
            
            // Usa la stessa pipeline del dialog (provider-specific), senza riusare PlayContent che non prende provider.
            currentDialogContent = hybrid;
            DebugWindow.AddDebugMessage($"🎬 [Hero] Chiamata PlayDialogContentWithProvider({provider})");
            await PlayDialogContentWithProvider(provider);
        }

        private void BtnHeroInfo_Click(object sender, RoutedEventArgs e)
        {
            if (featuredHybridContent.Any())
            {
                // Apri dialog dettagli per contenuto hero
                var hybrid = featuredHybridContent[currentHeroIndex];
                ShowContentDetails(hybrid);
            }
        }

        // 🎮 RIPRODUCI CONTENUTO (CON FALLBACK ALTADEFINIZIONE)
        private async Task PlayContent(CB01Content content)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [TWEEST 3] Riproduzione: {content.Title}");
                
                // PULISCI TITOLO PER RICERCA TMDB
                string cleanTitle = System.Net.WebUtility.HtmlDecode(content.Title);
                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*\d+[×x]\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*Stagione.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*COMPLETA.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                cleanTitle = cleanTitle.Trim();
                
                // AGGIUNGI A VISTI DI RECENTE CON IMMAGINI TMDB
                var tmdbManager = new TMDbManager();
                var tmdbResults = await tmdbManager.SearchMultiContent(cleanTitle);
                var tmdbMatch = tmdbResults.FirstOrDefault();
                
                // FALLBACK IMMAGINI: TMDb → CB01 → Placeholder
                string posterUrl = "";
                string backdropUrl = "";
                
                if (tmdbMatch != null)
                {
                    if (!string.IsNullOrEmpty(tmdbMatch.PosterPath))
                        posterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                    if (!string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                        backdropUrl = $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}";
                }
                
                if (string.IsNullOrEmpty(posterUrl) && !string.IsNullOrEmpty(content.Thumbnail))
                    posterUrl = content.Thumbnail;
                if (string.IsNullOrEmpty(backdropUrl) && !string.IsNullOrEmpty(content.Thumbnail))
                    backdropUrl = content.Thumbnail;
                
                if (string.IsNullOrEmpty(posterUrl))
                    posterUrl = "https://via.placeholder.com/500x750/1a1a1a/e50914?text=" + Uri.EscapeDataString(content.Title);
                if (string.IsNullOrEmpty(backdropUrl))
                    backdropUrl = "https://via.placeholder.com/1280x720/1a1a1a/e50914?text=" + Uri.EscapeDataString(content.Title);
                
                // 🔍 CERCA CONTENUTO ORIGINALE NELLE LISTE IBRIDE (per recuperare descrizione completa)
                HybridContent? originalContent = null;
                if (!string.IsNullOrEmpty(content.Url))
                {
                    originalContent = featuredHybridContent.FirstOrDefault(h => 
                        !string.IsNullOrEmpty(h.CB01Url) && h.CB01Url.Equals(content.Url, StringComparison.OrdinalIgnoreCase));
                }
                
                // ✅ USA DESCRIZIONE COMPLETA dal contenuto originale se disponibile!
                string description = content.Description;
                if (originalContent != null && !string.IsNullOrEmpty(originalContent.Description))
                {
                    description = originalContent.Description;
                    DebugWindow.AddDebugMessage($"✅ [Play] Recuperata descrizione completa da lista ibrida per: {content.Title}");
                }
                else if (string.IsNullOrEmpty(description) && tmdbMatch != null)
                {
                    description = tmdbMatch.Overview;
                }
                
                var hybridContent = new HybridContent
                {
                    Title = content.Title,
                    Description = description, // ✅ DESCRIZIONE COMPLETA!
                    CB01Url = content.Url,
                    PosterUrl = posterUrl,
                    BackdropUrl = backdropUrl,
                    HasStreamingLink = true,
                    ContentType = content.Source.Contains("Serie") || content.Source.Contains("TV") ? "tv" : "movie",
                    Year = tmdbMatch?.ReleaseDate?.Length >= 4 ? tmdbMatch.ReleaseDate.Substring(0, 4) : "",
                    Rating = tmdbMatch?.VoteAverage ?? 0
                };
                await AddToRecentlyObserved(hybridContent);
                
                // VERIFICA SE È UNA SERIE TV (controlla Source E URL)
                bool isSeries = content.Source.Contains("Serie") || 
                                content.Source.Contains("TV") ||
                                (!string.IsNullOrEmpty(content.Url) && 
                                 (content.Url.Contains("/serietv/") || content.Url.Contains("/serie-tv/")));
                
                if (isSeries)
                {
                    DebugWindow.AddDebugMessage($"📺 [TWEEST 3] Rilevata SERIE TV");
                    await PlaySeriesWithFallback(content);
                }
                else
                {
                    DebugWindow.AddDebugMessage($"🎬 [TWEEST 3] Rilevato FILM");
                    await PlayMovieWithFallback(content);
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore riproduzione: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore: {ex.Message}", NotificationType.Error);
            }
        }

        // 📺 RIPRODUCI SERIE TV CON FALLBACK
        private async Task PlaySeriesWithFallback(CB01Content content)
        {
            DebugWindow.AddDebugMessage($"📺 [TWEEST 3] Rilevata serie TV, tentativo CB01...");
            mainWindow?.ShowNotification($"🔍 Caricamento episodi...", NotificationType.Loading);
            
            // 1️⃣ PROVA CB01 PRIMA
            var cb01Episodes = await cb01Scraper.GetSeriesEpisodes(content.Url);
            
            if (cb01Episodes.Any())
            {
                DebugWindow.AddDebugMessage($"✅ [TWEEST 3] CB01: {cb01Episodes.Sum(s => s.Episodes.Count)} episodi trovati");
                mainWindow?.ShowNotification($"✅ Episodi caricati da CB01", NotificationType.Success);
                
                var seriesDialog = new SeriesDialog(content.Url, content.Title, mainWindow);
                seriesDialog.ShowDialog();
            }
            else
            {
                // 2️⃣ FALLBACK ALTADEFINIZIONE
                DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] CB01 senza episodi, tentativo AltaDefinizione...");
                mainWindow?.ShowNotification($"🔄 Tentativo AltaDefinizione...", NotificationType.Loading);
                
                var altaDefUrl = await altaDefScraper.SearchSeries(content.Title);
                
                if (!string.IsNullOrEmpty(altaDefUrl))
                {
                    var altaDefEpisodes = await altaDefScraper.GetSeriesEpisodes(altaDefUrl);
                    
                    if (altaDefEpisodes.Any())
                    {
                        DebugWindow.AddDebugMessage($"✅ [TWEEST 3] AltaDefinizione: {altaDefEpisodes.Sum(s => s.Episodes.Count)} episodi trovati");
                        mainWindow?.ShowNotification($"✅ Episodi caricati da AltaDefinizione", NotificationType.Success);
                        
                        var seriesDialog = new SeriesDialog(altaDefUrl, content.Title, mainWindow);
                        seriesDialog.ShowDialog();
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Nessuna fonte ha episodi disponibili");
                        mainWindow?.ShowNotification($"❌ Episodi non disponibili", NotificationType.Warning);
                    }
                }
                else
                {
                    DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Serie non trovata su AltaDefinizione");
                    mainWindow?.ShowNotification($"❌ Serie non disponibile", NotificationType.Warning);
                }
            }
        }

        // 🎬 RIPRODUCI FILM CON FALLBACK
        private async Task PlayMovieWithFallback(CB01Content content)
        {
            DebugWindow.AddDebugMessage($"🎬 [TWEEST 3] Film rilevato, tentativo CB01...");
            mainWindow?.ShowNotification($"🔍 Ricerca streaming: {content.Title}...", NotificationType.Loading);
            
            // CREA HYBRID CONTENT PER TRACKING
            var hybridContent = new HybridContent
            {
                Title = content.Title,
                CB01Url = content.Url,
                PosterUrl = content.Thumbnail ?? "",
                BackdropUrl = content.Thumbnail ?? "",
                ContentType = "movie",
                Description = content.Description ?? "",
                HasStreamingLink = true
            };
            
            // 1️⃣ PROVA CB01 PRIMA
            var streamingUrl = await cb01Scraper.GetBestStreamingUrl(content.Url);
            
            if (!string.IsNullOrEmpty(streamingUrl))
            {
                DebugWindow.AddDebugMessage($"✅ [TWEEST 3] CB01: Link streaming trovato");
                
                // 📊 SALVA PROGRESSO FILM (progresso iniziale 10%)
                var progressItem = new WatchProgressItem
                {
                    Title = content.Title,
                    CB01Url = content.Url,
                    PosterUrl = content.Thumbnail ?? "",
                    BackdropUrl = content.Thumbnail ?? "",
                    ContentType = "movie",
                    WatchedSeconds = 0, // Inizia da 0, verrà aggiornato dal player
                    TotalSeconds = 0, // Sconosciuto per ora
                    LastWatched = DateTime.Now
                };
                WatchProgressManager.UpdateProgress(watchProgress, progressItem);
                
                // AGGIORNA RIGA "CONTINUA A GUARDARE" IN TEMPO REALE
                await UpdateContinuaAGuardare();
                
                // AGGIUNGI A GUARDATI (streaming effettivo avviato)
                await AddToActuallyWatched(hybridContent);

                var urlLower = (streamingUrl ?? "").ToLowerInvariant();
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
                
                mainWindow?.ShowTweestFullscreen(streamingUrl, content.Title, sourceContent: hybridContent);
                mainWindow?.ShowNotification($"▶️ {content.Title}", NotificationType.Success);
                DebugWindow.AddDebugMessage("✅ [TWEEST 3] Streaming avviato da CB01");
            }
            else
            {
                // 2️⃣ FALLBACK ALTADEFINIZIONE
                DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] CB01 senza link, tentativo AltaDefinizione...");
                mainWindow?.ShowNotification($"🔄 Tentativo AltaDefinizione...", NotificationType.Loading);
                
                var altaDefResults = await altaDefScraper.SearchMovies(content.Title);
                
                if (altaDefResults.Any())
                {
                    var altaDefUrl = altaDefResults.First().Url;
                    DebugWindow.AddDebugMessage($"✅ [TWEEST 3] AltaDefinizione: Film trovato");
                    
                    // AGGIUNGI A GUARDATI
                    await AddToActuallyWatched(hybridContent);

                    var urlLower = (altaDefUrl ?? "").ToLowerInvariant();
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
                    
                    // Apri pagina AltaDefinizione nel player
                    mainWindow?.ShowTweestFullscreen(altaDefUrl, content.Title, sourceContent: hybridContent);
                    mainWindow?.ShowNotification($"▶️ {content.Title} (AltaDefinizione)", NotificationType.Success);
                    DebugWindow.AddDebugMessage("✅ [TWEEST 3] Streaming avviato da AltaDefinizione");
                }
                else
                {
                    DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Nessuna fonte disponibile");
                    mainWindow?.ShowNotification($"❌ Link non disponibile per {content.Title}", NotificationType.Warning);
                }
            }
        }

        // 🖱️ FIX SCROLL CON MOUSE WHEEL SU CARDS
        private void ScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (sender is ScrollViewer scrollViewer)
            {
                scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset - e.Delta);
                e.Handled = true;
            }
        }

        // VARIABILE PER MEMORIZZARE IL CONTENUTO CORRENTE NEL DIALOG
        private HybridContent? currentDialogContent = null;
        
        // 🎬 MOSTRA DIALOG DETTAGLI CONTENUTO (INTEGRATO NELLA PAGINA)
        private async void ShowContentDetails(HybridContent content)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📋 [TWEEST 3] Apertura dialog integrato: {content.Title}");
                
                // RESET STATO DIALOG (IMPORTANTE!)
                currentDialogContent = null;
                DialogSeasonSelector.Items.Clear();
                DialogEpisodesList.Children.Clear();
                
                // FIX: Se ha CB01Url, forza HasStreamingLink = true (per contenuti salvati)
                if (!string.IsNullOrEmpty(content.CB01Url) && !content.HasStreamingLink)
                {
                    content.HasStreamingLink = true;
                    DebugWindow.AddDebugMessage($"🔧 [Dialog] Forzato HasStreamingLink = true per: {content.Title}");
                }
                
                // RILEVA SE È CONTENUTO "IN ARRIVO" (senza CB01Url)
                bool isUpcoming = string.IsNullOrEmpty(content.CB01Url) || !content.HasStreamingLink;
                
                DebugWindow.AddDebugMessage($"🔍 [Dialog] CB01Url: '{content.CB01Url}', HasStreamingLink: {content.HasStreamingLink}, isUpcoming: {isUpcoming}");
                
                // AGGIUNGI A OSSERVATI QUANDO APRI DIALOG (solo se non è "In Arrivo")
                if (!isUpcoming)
                {
                    await AddToRecentlyObserved(content);
                }
                else
                {
                    DebugWindow.AddDebugMessage($"📅 [Dialog] Contenuto 'In Arrivo', skip osservati");
                }
                
                // MEMORIZZA CONTENUTO CORRENTE
                currentDialogContent = content;
                
                // RILEVA SE È SERIE TV (controlla ContentType E URL)
                bool isSeries = content.ContentType == "tv" || 
                                (!string.IsNullOrEmpty(content.CB01Url) && 
                                 (content.CB01Url.Contains("/serietv/") || content.CB01Url.Contains("/serie-tv/")));
                
                // POPOLA DIALOG INTEGRATO (DECODIFICA HTML ENTITIES PER DISPLAY)
                DialogTitle.Text = System.Net.WebUtility.HtmlDecode(content.Title);
                DialogYear.Text = content.Year ?? "";
                DialogRating.Text = content.Rating > 0 ? $"⭐ {content.Rating:F1}/10" : "";
                DialogType.Text = isSeries ? "Serie TV" : "Film"; // ✅ Usa rilevamento intelligente
                DialogDescription.Text = System.Net.WebUtility.HtmlDecode(content.Description ?? "Nessuna descrizione disponibile.");
                
                // CARICA BACKDROP
                if (!string.IsNullOrEmpty(content.BackdropUrl) && !content.BackdropUrl.Contains("placeholder"))
                {
                    DialogBackdrop.Source = new BitmapImage(new Uri(content.BackdropUrl));
                }
                else if (!string.IsNullOrEmpty(content.PosterUrl) && !content.PosterUrl.Contains("placeholder"))
                {
                    DialogBackdrop.Source = new BitmapImage(new Uri(content.PosterUrl));
                }
                else
                {
                    DialogBackdrop.Source = null;
                }
                
                // GESTIONE PULSANTE PLAY E EPISODI
                if (isUpcoming)
                {
                    // CONTENUTO "IN ARRIVO": Nascondi Play e Episodi
                    DebugWindow.AddDebugMessage($"📅 [Dialog] Contenuto 'In Arrivo', nascondo Play e Episodi");
                    DialogEpisodesPanel.Visibility = Visibility.Collapsed;
                    BtnDialogPlayMixdrop.Visibility = Visibility.Collapsed; // ❌ Nascondi Play per "In Arrivo"
                    BtnDialogPlayMaxstream.Visibility = Visibility.Collapsed;
                    DialogSeasonSelector.Items.Clear();
                    DialogEpisodesList.Children.Clear();
                }
                else if (isSeries)
                {
                    DebugWindow.AddDebugMessage($"📺 [Dialog] Serie TV rilevata, carico episodi...");
                    DialogEpisodesPanel.Visibility = Visibility.Visible;
                    BtnDialogPlayMixdrop.Visibility = Visibility.Visible; // Mostra Play per avviare primo episodio
                    BtnDialogPlayMaxstream.Visibility = Visibility.Visible;
                    await LoadDialogEpisodes(content);
                }
                else
                {
                    DebugWindow.AddDebugMessage($"🎬 [Dialog] Film rilevato, nascondo episodi");
                    DialogEpisodesPanel.Visibility = Visibility.Collapsed;
                    BtnDialogPlayMixdrop.Visibility = Visibility.Visible; // Mostra Play per film
                    BtnDialogPlayMaxstream.Visibility = Visibility.Visible;
                    DialogSeasonSelector.Items.Clear();
                    DialogEpisodesList.Children.Clear();
                }
                
                // AGGIORNA STELLA PREFERITI (verifica se è già nei preferiti)
                var isFavorite = favoriteContent.Any(f => 
                    f.CB01Url == content.CB01Url ||
                    f.Title.Equals(content.Title, StringComparison.OrdinalIgnoreCase));
                
                TxtFavoriteStar.Text = isFavorite ? "★" : "☆"; // Stella piena o vuota
                DebugWindow.AddDebugMessage($"⭐ [Dialog] Preferito: {isFavorite}");
                
                // MOSTRA OVERLAY E DIALOG
                DialogOverlay.Visibility = Visibility.Visible;
                
                DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Dialog mostrato per: {content.Title}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore dialog: {ex.Message}");
                DialogOverlay.Visibility = Visibility.Collapsed;
            }
        }
        
        // VARIABILE PER MEMORIZZARE LE STAGIONI
        private List<SeriesSeason> currentSeasons = new List<SeriesSeason>();
        
        // CARICA EPISODI NEL DIALOG CON COMBOBOX STAGIONI
        private async Task LoadDialogEpisodes(HybridContent content)
        {
            try
            {
                DialogSeasonSelector.Items.Clear();
                DialogEpisodesList.Children.Clear();
                currentSeasons.Clear();
                
                DebugWindow.AddDebugMessage($"📺 [Dialog] Caricamento episodi per: {content.Title}");
                DebugWindow.AddDebugMessage($"🔗 [Dialog] URL CB01: {content.CB01Url}");
                
                var episodes = await cb01Scraper.GetSeriesEpisodes(content.CB01Url);
                
                if (episodes.Any())
                {
                    DebugWindow.AddDebugMessage($"✅ [Dialog] CB01: {episodes.Count} stagioni, {episodes.Sum(s => s.Episodes.Count)} episodi");
                    
                    currentSeasons = episodes.OrderBy(s => s.SeasonNumber).ToList();
                    
                    // POPOLA COMBOBOX STAGIONI
                    foreach (var season in currentSeasons)
                    {
                        DialogSeasonSelector.Items.Add($"Stagione {season.SeasonNumber}");
                    }
                    
                    // SELEZIONA PRIMA STAGIONE
                    if (DialogSeasonSelector.Items.Count > 0)
                    {
                        DialogSeasonSelector.SelectedIndex = 0;
                    }
                }
                else
                {
                    var noEpisodes = new TextBlock
                    {
                        Text = "⚠️ Nessun episodio disponibile",
                        FontSize = 14,
                        Foreground = new SolidColorBrush(Color.FromArgb(255, 170, 170, 170)),
                        Margin = new Thickness(0, 10, 0, 0)
                    };
                    DialogEpisodesList.Children.Add(noEpisodes);
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Dialog] Errore caricamento episodi: {ex.Message}");
                
                // Se è un 404, rimuovi dagli osservati
                if (ex.Message.Contains("404"))
                {
                    DebugWindow.AddDebugMessage($"🗑️ [Dialog] Rimozione serie non disponibile: {content.Title}");
                    recentlyObserved.RemoveAll(c => c.CB01Url == content.CB01Url);
                    SaveRecentlyObserved();
                    
                    var errorText = new TextBlock
                    {
                        Text = "❌ Serie non più disponibile su CB01",
                        FontSize = 14,
                        Foreground = new SolidColorBrush(Color.FromArgb(255, 231, 76, 60)),
                        Margin = new Thickness(0, 10, 0, 0)
                    };
                    DialogEpisodesList.Children.Add(errorText);
                }
            }
        }
        
        // GESTIONE CAMBIO STAGIONE NEL COMBOBOX
        private void DialogSeasonSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DialogSeasonSelector.SelectedIndex < 0 || DialogSeasonSelector.SelectedIndex >= currentSeasons.Count)
                return;
            
            var selectedSeason = currentSeasons[DialogSeasonSelector.SelectedIndex];
            
            DialogEpisodesList.Children.Clear();
            
            // TROVA PROGRESSO SERIE CORRENTE
            var seriesProgress = watchProgress.FirstOrDefault(p => 
                p.CB01Url == currentDialogContent?.CB01Url && p.ContentType == "tv");
            
            // AGGIUNGI EPISODI DELLA STAGIONE SELEZIONATA CON THUMBNAIL
            foreach (var episode in selectedSeason.Episodes.OrderBy(ep => ep.EpisodeNumber))
            {
                // DETERMINA SE EPISODIO È VISTO O IN CORSO
                bool isWatched = seriesProgress != null && 
                    (selectedSeason.SeasonNumber < seriesProgress.CurrentSeason || 
                    (selectedSeason.SeasonNumber == seriesProgress.CurrentSeason && episode.EpisodeNumber < seriesProgress.CurrentEpisode));
                
                bool isCurrent = seriesProgress != null && 
                    selectedSeason.SeasonNumber == seriesProgress.CurrentSeason && 
                    episode.EpisodeNumber == seriesProgress.CurrentEpisode;
                
                // Prepara link per provider
                EpisodeLink? mixdropLink = episode.Links
                    .Where(l => !string.IsNullOrWhiteSpace(l.Provider) && l.Provider.Contains("Mixdrop", StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(l => GetQualityScore(l.Quality))
                    .FirstOrDefault();

                EpisodeLink? maxstreamLink = episode.Links
                    .Where(l => !string.IsNullOrWhiteSpace(l.Provider) && l.Provider.Contains("Maxstream", StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(l => GetQualityScore(l.Quality))
                    .FirstOrDefault();

                // BORDER EPISODIO (evidenziato se visto o in corso)
                var episodeBorder = new Border
                {
                    Background = isCurrent
                        ? new SolidColorBrush(Color.FromArgb(255, 229, 9, 20)) // Rosso Netflix per episodio corrente
                        : isWatched
                            ? new SolidColorBrush(Color.FromArgb(255, 40, 40, 40)) // Grigio scuro per visti
                            : new SolidColorBrush(Color.FromArgb(255, 26, 26, 26)), // Grigio normale
                    CornerRadius = new CornerRadius(5),
                    Margin = new Thickness(0, 0, 0, 10),
                    Padding = new Thickness(15),
                    Tag = new { Season = selectedSeason.SeasonNumber, Episode = episode.EpisodeNumber, IsWatched = isWatched, IsCurrent = isCurrent }
                };
                
                // GRID LAYOUT (5 COLONNE: Numero, Thumbnail, Info, Mixdrop, Maxstream)
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) }); // Numero
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) }); // Thumbnail
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Info
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Mixdrop
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Maxstream
                
                // NUMERO EPISODIO
                var numberText = new TextBlock
                {
                    Text = episode.EpisodeNumber.ToString(),
                    FontSize = 24,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromArgb(255, 128, 128, 128)),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(numberText, 0);
                grid.Children.Add(numberText);
                
                // THUMBNAIL EPISODIO (USA BACKDROP SERIE COME FALLBACK)
                var thumbnailBorder = new Border
                {
                    Width = 140,
                    Height = 80,
                    CornerRadius = new CornerRadius(5),
                    Margin = new Thickness(10, 0, 10, 0),
                    Background = new SolidColorBrush(Color.FromArgb(255, 40, 40, 40))
                };
                
                // PROVA A CARICARE BACKDROP SERIE COME THUMBNAIL
                if (currentDialogContent != null && !string.IsNullOrEmpty(currentDialogContent.BackdropUrl) && !currentDialogContent.BackdropUrl.Contains("placeholder"))
                {
                    try
                    {
                        var thumbnailImage = new Image
                        {
                            Stretch = Stretch.UniformToFill,
                            Source = new BitmapImage(new Uri(currentDialogContent.BackdropUrl))
                        };
                        thumbnailBorder.Child = thumbnailImage;
                    }
                    catch
                    {
                        // FALLBACK ICONA
                        var thumbnailIcon = new TextBlock
                        {
                            Text = "📺",
                            FontSize = 32,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                            Foreground = new SolidColorBrush(Color.FromArgb(255, 128, 128, 128))
                        };
                        thumbnailBorder.Child = thumbnailIcon;
                    }
                }
                else
                {
                    // FALLBACK ICONA
                    var thumbnailIcon = new TextBlock
                    {
                        Text = "📺",
                        FontSize = 32,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Foreground = new SolidColorBrush(Color.FromArgb(255, 128, 128, 128))
                    };
                    thumbnailBorder.Child = thumbnailIcon;
                }
                
                Grid.SetColumn(thumbnailBorder, 1);
                grid.Children.Add(thumbnailBorder);
                
                // INFO EPISODIO
                var infoPanel = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(10, 0, 10, 0)
                };
                
                var titleText = new TextBlock
                {
                    Text = isCurrent 
                        ? $"▶️ Episodio {episode.EpisodeNumber} (In corso)"
                        : isWatched 
                            ? $"✓ Episodio {episode.EpisodeNumber} (Visto)"
                            : $"Episodio {episode.EpisodeNumber}",
                    FontSize = 16,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Colors.White),
                    Margin = new Thickness(0, 0, 0, 5)
                };
                infoPanel.Children.Add(titleText);
                
                Grid.SetColumn(infoPanel, 2);
                grid.Children.Add(infoPanel);

                // BOTTONI PROVIDER
                var btnMixdrop = new Button
                {
                    Content = "Mixdrop",
                    Width = 90,
                    Height = 32,
                    Margin = new Thickness(6, 0, 6, 0),
                    Background = new SolidColorBrush(Color.FromArgb(255, 230, 230, 230)),
                    Foreground = new SolidColorBrush(Colors.Black),
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand,
                    IsEnabled = mixdropLink != null && !string.IsNullOrWhiteSpace(mixdropLink.Url)
                };
                Grid.SetColumn(btnMixdrop, 3);
                grid.Children.Add(btnMixdrop);

                var btnMaxstream = new Button
                {
                    Content = "Maxstream",
                    Width = 95,
                    Height = 32,
                    Margin = new Thickness(6, 0, 0, 0),
                    Background = new SolidColorBrush(Color.FromArgb(255, 230, 230, 230)),
                    Foreground = new SolidColorBrush(Colors.Black),
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand,
                    IsEnabled = maxstreamLink != null && !string.IsNullOrWhiteSpace(maxstreamLink.Url)
                };
                Grid.SetColumn(btnMaxstream, 4);
                grid.Children.Add(btnMaxstream);
                
                episodeBorder.Child = grid;

                async Task PlayEpisodeWithProvider(int seasonNumber, int episodeNumber, EpisodeLink? selectedLink, string provider)
                {
                    if (selectedLink == null || string.IsNullOrWhiteSpace(selectedLink.Url))
                    {
                        mainWindow?.ShowNotification($"❌ Link {provider} non disponibile", NotificationType.Error);
                        return;
                    }

                    SharedPlayerManager.Instance.SetWebPlaybackProvider(provider);

                    // 📊 SALVA PROGRESSO SERIE TV
                    if (currentDialogContent != null)
                    {
                        var progressItem = new WatchProgressItem
                        {
                            Title = currentDialogContent.Title,
                            CB01Url = currentDialogContent.CB01Url,
                            PosterUrl = currentDialogContent.PosterUrl,
                            BackdropUrl = currentDialogContent.BackdropUrl,
                            ContentType = "tv",
                            CurrentSeason = seasonNumber,
                            CurrentEpisode = episodeNumber,
                            TotalSeasons = currentSeasons.Count,
                            TotalEpisodes = currentSeasons.Sum(s => s.Episodes.Count),
                            LastWatched = DateTime.Now
                        };
                        WatchProgressManager.UpdateProgress(watchProgress, progressItem);
                        await UpdateContinuaAGuardare();

                        var episodeContent = new HybridContent
                        {
                            Title = $"{currentDialogContent.Title} - S{seasonNumber}E{episodeNumber}",
                            CB01Url = currentDialogContent.CB01Url,
                            PosterUrl = currentDialogContent.PosterUrl,
                            BackdropUrl = currentDialogContent.BackdropUrl,
                            ContentType = "tv",
                            Description = currentDialogContent.Description,
                            Year = currentDialogContent.Year,
                            Rating = currentDialogContent.Rating,
                            HasStreamingLink = true
                        };
                        await AddToActuallyWatched(episodeContent);
                    }

                    DialogOverlay.Visibility = Visibility.Collapsed;

                    // PREPARA LISTA EPISODI PER NAVIGAZIONE (provider fixed)
                    var allEpisodes = new List<DialogEpisode>();
                    int currentIndex = -1;

                    foreach (var season in currentSeasons)
                    {
                        foreach (var ep in season.Episodes.OrderBy(e => e.EpisodeNumber))
                        {
                            var bestProviderLink = ep.Links
                                .Where(l => !string.IsNullOrWhiteSpace(l.Provider) && l.Provider.Contains(provider, StringComparison.OrdinalIgnoreCase))
                                .OrderByDescending(l => GetQualityScore(l.Quality))
                                .FirstOrDefault();

                            var dialogEp = new DialogEpisode
                            {
                                Season = season.SeasonNumber,
                                Episode = ep.EpisodeNumber,
                                Title = $"Episodio {ep.EpisodeNumber}",
                                Url = bestProviderLink?.Url ?? "",
                                Number = $"S{season.SeasonNumber}E{ep.EpisodeNumber}"
                            };

                            if (season.SeasonNumber == seasonNumber && ep.EpisodeNumber == episodeNumber)
                            {
                                currentIndex = allEpisodes.Count;
                            }

                            allEpisodes.Add(dialogEp);
                        }
                    }

                    Action<DialogEpisode>? onEpisodeChange = null;
                    onEpisodeChange = (nextEp) =>
                    {
                        DebugWindow.AddDebugMessage($"📺 [Tweest3] Cambio episodio: S{nextEp.Season}E{nextEp.Episode} ({provider})");

                        var progressItem = new WatchProgressItem
                        {
                            CB01Url = currentDialogContent?.CB01Url ?? "",
                            Title = currentDialogContent?.Title ?? "",
                            ContentType = "tv",
                            CurrentSeason = nextEp.Season,
                            CurrentEpisode = nextEp.Episode,
                            WatchedSeconds = 0,
                            TotalSeconds = 0,
                            LastWatched = DateTime.Now
                        };
                        WatchProgressManager.UpdateProgress(watchProgress, progressItem);

                        string newTitle = $"{currentDialogContent?.Title} - Stagione {nextEp.Season} Episodio {nextEp.Episode}";
                        string newDescription = currentDialogContent?.Description ?? "";
                        mainWindow?.UpdateNewsText(newTitle, newDescription);

                        if (string.IsNullOrWhiteSpace(nextEp.Url))
                        {
                            mainWindow?.ShowNotification($"❌ Link {provider} non disponibile per S{nextEp.Season}E{nextEp.Episode}", NotificationType.Warning);
                            return;
                        }

                        SharedPlayerManager.Instance.SetWebPlaybackProvider(provider);
                        mainWindow?.ShowTweestFullscreen(nextEp.Url, $"{currentDialogContent?.Title} - S{nextEp.Season}E{nextEp.Episode}", allEpisodes, allEpisodes.IndexOf(nextEp), onEpisodeChange, currentDialogContent);
                        mainWindow?.ShowNotification($"▶️ {provider} S{nextEp.Season}E{nextEp.Episode}", NotificationType.Success);
                    };

                    SharedPlayerManager.Instance.SetWebPlaybackProvider(provider);
                    mainWindow?.ShowTweestFullscreen(selectedLink.Url, $"{currentDialogContent?.Title} - S{seasonNumber}E{episodeNumber}", allEpisodes, currentIndex, onEpisodeChange, currentDialogContent);
                    mainWindow?.ShowNotification($"▶️ {provider} S{seasonNumber}E{episodeNumber}", NotificationType.Success);
                }

                btnMixdrop.Click += async (s, ev) =>
                {
                    await PlayEpisodeWithProvider(selectedSeason.SeasonNumber, episode.EpisodeNumber, mixdropLink, "Mixdrop");
                };

                btnMaxstream.Click += async (s, ev) =>
                {
                    await PlayEpisodeWithProvider(selectedSeason.SeasonNumber, episode.EpisodeNumber, maxstreamLink, "Maxstream");
                };
                
                // HOVER EFFECTS (mantieni colore originale al mouse leave)
                var originalBackground = episodeBorder.Background;
                episodeBorder.MouseEnter += (s, ev) =>
                {
                    var border = s as Border;
                    var data = border?.Tag as dynamic;
                    if (data?.IsCurrent == true)
                    {
                        border.Background = new SolidColorBrush(Color.FromArgb(255, 200, 8, 18)); // Rosso più scuro
                    }
                    else
                    {
                        border.Background = new SolidColorBrush(Color.FromArgb(255, 50, 50, 50));
                    }
                };
                episodeBorder.MouseLeave += (s, ev) =>
                {
                    (s as Border).Background = originalBackground;
                };
                
                DialogEpisodesList.Children.Add(episodeBorder);
            }
        }
        
        // CHIUDI DIALOG
        private void BtnCloseDialog_Click(object sender, RoutedEventArgs e)
        {
            DialogOverlay.Visibility = Visibility.Collapsed;
            currentDialogContent = null;
            DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Dialog chiuso");
        }

         private async void BtnDialogPlayMixdrop_Click(object sender, RoutedEventArgs e)
         {
             await PlayDialogContentWithProvider("Mixdrop");
         }

         private async void BtnDialogPlayMaxstream_Click(object sender, RoutedEventArgs e)
         {
             await PlayDialogContentWithProvider("Maxstream");
         }

         private static int GetQualityScore(string quality)
         {
             if (string.IsNullOrWhiteSpace(quality))
                 return 0;

             quality = quality.Trim();
             if (quality.Contains("4K", StringComparison.OrdinalIgnoreCase))
                 return 5;
             if (quality.Contains("1080", StringComparison.OrdinalIgnoreCase))
                 return 4;
             if (quality.Contains("720", StringComparison.OrdinalIgnoreCase))
                 return 3;
             if (quality.Contains("HD", StringComparison.OrdinalIgnoreCase))
                 return 2;
             return 1;
         }

         private async Task<string?> GetMovieStreamingUrlForProvider(string movieUrl, string provider)
         {
             var links = await cb01Scraper.GetStreamingLinks(movieUrl);
             if (links == null || links.Count == 0)
                 return null;

             var providerLinks = links
                 .Where(l => !string.IsNullOrEmpty(l.Provider) && l.Provider.StartsWith(provider, StringComparison.OrdinalIgnoreCase))
                 .ToList();

             if (!providerLinks.Any())
                 return null;

             StreamingLink? selectedLink;
             if (provider.Equals("Mixdrop", StringComparison.OrdinalIgnoreCase))
             {
                 selectedLink = providerLinks
                     .OrderByDescending(l => !string.IsNullOrEmpty(l.Url) && l.Url.Contains("/l/", StringComparison.OrdinalIgnoreCase))
                     .ThenByDescending(l => GetQualityScore(l.Quality))
                     .ThenByDescending(l => !string.IsNullOrEmpty(l.Provider) && !l.Provider.Contains("Direct", StringComparison.OrdinalIgnoreCase))
                     .FirstOrDefault();
             }
             else
             {
                 selectedLink = providerLinks
                     .OrderByDescending(l => !string.IsNullOrEmpty(l.Provider) && !l.Provider.Contains("Direct", StringComparison.OrdinalIgnoreCase))
                     .ThenByDescending(l => GetQualityScore(l.Quality))
                     .FirstOrDefault();
             }

             if (selectedLink == null || string.IsNullOrWhiteSpace(selectedLink.Url))
                 return null;

             var finalUrl = selectedLink.Url;

             if (provider.Equals("Maxstream", StringComparison.OrdinalIgnoreCase))
             {
                 finalUrl = await cb01Scraper.ResolveIntermediatePage(finalUrl);
             }

             return finalUrl;
         }

         private async Task PlayDialogContentWithProvider(string provider)
         {
             DebugWindow.AddDebugMessage($"🎬 [DialogPlay] PlayDialogContentWithProvider START - provider richiesto: {provider}");
             
             // 🎬 CHECK STREAMING ESTERNO ABILITATO
             if (!Properties.Settings.Default.ExternalStreamingEnabled)
             {
                 DebugWindow.AddDebugMessage($"⚠️ [DialogPlay] Streaming esterno DISABILITATO - mostro guida");
                 ShowStreamingDisabledDialog();
                 return;
             }
             
             if (currentDialogContent == null)
             {
                 DebugWindow.AddDebugMessage($"❌ [DialogPlay] currentDialogContent è NULL!");
                 return;
             }

             DebugWindow.AddDebugMessage($"🎬 [DialogPlay] Contenuto: {currentDialogContent.Title}, CB01Url: {currentDialogContent.CB01Url}");
             SharedPlayerManager.Instance.SetWebPlaybackProvider(provider);

             BtnDialogPlayMixdrop.IsEnabled = false;
             BtnDialogPlayMaxstream.IsEnabled = false;

             try
             {
                 if (string.IsNullOrEmpty(currentDialogContent.CB01Url))
                 {
                     mainWindow?.ShowNotification($"❌ Link non disponibile", NotificationType.Error);
                     return;
                 }

                 bool isSeries = currentDialogContent.ContentType == "tv" ||
                                 (!string.IsNullOrEmpty(currentDialogContent.CB01Url) &&
                                  (currentDialogContent.CB01Url.Contains("/serietv/") || currentDialogContent.CB01Url.Contains("/serie-tv/")));

                 if (isSeries)
                 {
                     DebugWindow.AddDebugMessage($" [Dialog Play] Avvio primo episodio ({provider}) di: {currentDialogContent.Title}");

                     var episodes = await cb01Scraper.GetSeriesEpisodes(currentDialogContent.CB01Url);
                     if (!episodes.Any())
                     {
                         DebugWindow.AddDebugMessage($" [Dialog Play] Nessun episodio trovato");
                         mainWindow?.ShowNotification($" Nessun episodio trovato", NotificationType.Warning);
                         return;
                     }

                     var firstEpisode = episodes.OrderBy(s => s.SeasonNumber).First().Episodes.OrderBy(e => e.EpisodeNumber).First();
                     var providerUsed = provider;
                     var selectedLink = firstEpisode.Links
                         .Where(l => !string.IsNullOrEmpty(l.Provider) && l.Provider.Contains(providerUsed, StringComparison.OrdinalIgnoreCase))
                         .OrderByDescending(l => GetQualityScore(l.Quality))
                         .FirstOrDefault();

                     if (selectedLink == null || string.IsNullOrWhiteSpace(selectedLink.Url))
                     {
                         var fallbackProvider = providerUsed.Equals("Mixdrop", StringComparison.OrdinalIgnoreCase) ? "Maxstream" : "Mixdrop";
                         selectedLink = firstEpisode.Links
                             .Where(l => !string.IsNullOrEmpty(l.Provider) && l.Provider.Contains(fallbackProvider, StringComparison.OrdinalIgnoreCase))
                             .OrderByDescending(l => GetQualityScore(l.Quality))
                             .FirstOrDefault();

                         if (selectedLink != null && !string.IsNullOrWhiteSpace(selectedLink.Url))
                         {
                             providerUsed = fallbackProvider;
                         }
                     }

                     if (selectedLink == null || string.IsNullOrWhiteSpace(selectedLink.Url))
                     {
                         DebugWindow.AddDebugMessage($" [Dialog Play] Link {provider} non disponibile per il primo episodio");
                         mainWindow?.ShowNotification($" Link {provider} non disponibile", NotificationType.Error);
                         return;
                     }

                     var episodeContent = new HybridContent
                     {
                         Title = $"{currentDialogContent.Title} - S{firstEpisode.SeasonNumber}E{firstEpisode.EpisodeNumber}",
                         CB01Url = currentDialogContent.CB01Url,
                         PosterUrl = currentDialogContent.PosterUrl,
                         BackdropUrl = currentDialogContent.BackdropUrl,
                         ContentType = "tv",
                         Description = currentDialogContent.Description,
                         Year = currentDialogContent.Year,
                         Rating = currentDialogContent.Rating,
                         HasStreamingLink = true
                     };
                     await AddToActuallyWatched(episodeContent);

                     DialogOverlay.Visibility = Visibility.Collapsed;

                     DebugWindow.AddDebugMessage($"▶️ [Dialog Play] Riproduzione {providerUsed} S{firstEpisode.SeasonNumber}E{firstEpisode.EpisodeNumber}");
                     SharedPlayerManager.Instance.SetWebPlaybackProvider(providerUsed);
                     mainWindow?.ShowTweestFullscreen(selectedLink.Url, $"{currentDialogContent.Title} - S{firstEpisode.SeasonNumber}E{firstEpisode.EpisodeNumber}", sourceContent: currentDialogContent);
                     mainWindow?.ShowNotification($"▶️ {providerUsed}", NotificationType.Success);
                     
                     // 🛡️ MOSTRA GUIDA MIXDROP SE NECESSARIO (DOPO avvio player)
                     if (providerUsed.Contains("Mixdrop", StringComparison.OrdinalIgnoreCase))
                     {
                         ShowMixdropPopupKillerGuide();
                     }
                 }
                 else
                 {
                     DebugWindow.AddDebugMessage($"🎬 [Dialog Play] Avvio film ({provider}): {currentDialogContent.Title}");

                     mainWindow?.ShowNotification($"🔍 Ricerca {provider}: {currentDialogContent.Title}...", NotificationType.Loading);

                     var providerUsed = provider;
                     DebugWindow.AddDebugMessage($"🔍 [Dialog Play] Ricerca URL per provider: {providerUsed}");
                     var streamingUrl = await GetMovieStreamingUrlForProvider(currentDialogContent.CB01Url, providerUsed);
                     DebugWindow.AddDebugMessage($"🔍 [Dialog Play] URL trovato per {providerUsed}: {(string.IsNullOrEmpty(streamingUrl) ? "NESSUNO" : streamingUrl)}");
                     
                     if (string.IsNullOrEmpty(streamingUrl))
                     {
                         var fallbackProvider = providerUsed.Equals("Mixdrop", StringComparison.OrdinalIgnoreCase) ? "Maxstream" : "Mixdrop";
                         DebugWindow.AddDebugMessage($"🔄 [Dialog Play] Fallback a: {fallbackProvider}");
                         streamingUrl = await GetMovieStreamingUrlForProvider(currentDialogContent.CB01Url, fallbackProvider);
                         DebugWindow.AddDebugMessage($"🔍 [Dialog Play] URL trovato per {fallbackProvider}: {(string.IsNullOrEmpty(streamingUrl) ? "NESSUNO" : streamingUrl)}");
                         if (!string.IsNullOrEmpty(streamingUrl))
                         {
                             providerUsed = fallbackProvider;
                             DebugWindow.AddDebugMessage($"✅ [Dialog Play] Usando fallback provider: {providerUsed}");
                         }
                     }
                     else
                     {
                         DebugWindow.AddDebugMessage($"✅ [Dialog Play] Usando provider richiesto: {providerUsed}");
                     }
                     if (string.IsNullOrEmpty(streamingUrl))
                     {
                         DebugWindow.AddDebugMessage($" [Dialog Play] Link {provider} non disponibile per: {currentDialogContent.Title}");
                         mainWindow?.ShowNotification($" Link {provider} non disponibile", NotificationType.Warning);
                         return;
                     }

                     var progressItem = new WatchProgressItem
                     {
                         Title = currentDialogContent.Title,
                         CB01Url = currentDialogContent.CB01Url,
                         PosterUrl = currentDialogContent.PosterUrl ?? "",
                         BackdropUrl = currentDialogContent.BackdropUrl ?? "",
                         ContentType = "movie",
                         WatchedSeconds = 0,
                         TotalSeconds = 0,
                         LastWatched = DateTime.Now
                     };
                     WatchProgressManager.UpdateProgress(watchProgress, progressItem);
                     await UpdateContinuaAGuardare();

                     await AddToActuallyWatched(currentDialogContent);

                     DialogOverlay.Visibility = Visibility.Collapsed;

                     SharedPlayerManager.Instance.SetWebPlaybackProvider(providerUsed);
                     mainWindow?.ShowTweestFullscreen(streamingUrl, currentDialogContent.Title, sourceContent: currentDialogContent);
                     mainWindow?.ShowNotification($"▶️ {providerUsed}: {currentDialogContent.Title}", NotificationType.Success);
                     DebugWindow.AddDebugMessage($"✅ [Dialog Play] Streaming avviato ({providerUsed})");
                     
                     // 🛡️ MOSTRA GUIDA MIXDROP SE NECESSARIO (DOPO avvio player)
                     if (providerUsed.Contains("Mixdrop", StringComparison.OrdinalIgnoreCase))
                     {
                         ShowMixdropPopupKillerGuide();
                     }
                 }
             }
             catch (Exception ex)
             {
                 DebugWindow.AddDebugMessage($"❌ [Dialog Play] Errore riproduzione ({provider}): {ex.Message}");
                 mainWindow?.ShowNotification($"❌ Errore: {ex.Message}", NotificationType.Error);
             }
             finally
             {
                 BtnDialogPlayMixdrop.IsEnabled = true;
                 BtnDialogPlayMaxstream.IsEnabled = true;
             }
         }
        
        // PLAY DAL DIALOG
        private async void BtnDialogPlay_Click(object sender, RoutedEventArgs e)
        {
            await PlayDialogContentWithProvider("Maxstream");
        }
        
        // PREVIENI CHIUSURA CLICCANDO SUL DIALOG
        private void DialogContainer_MouseDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true; // Blocca propagazione al DialogOverlay
        }
        
        // Chiudi overlay cliccando fuori dal dialog
        private void DialogOverlay_MouseDown(object sender, MouseButtonEventArgs e)
        {
            // Chiudi solo se click sull'overlay (non sul dialog)
            if (e.Source == DialogOverlay)
            {
                DialogOverlay.Visibility = Visibility.Collapsed;
                currentDialogContent = null;
                DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Dialog chiuso (click overlay)");
            }
        }
        
        // 💾 RIAPRI ULTIMO DIALOG (chiamato da MainWindow dopo ritorno da fullscreen)
        public void ReopenLastDialog(HybridContent content)
        {
            try
            {
                DebugWindow.AddDebugMessage($"💾 [TWEEST 3] Riapertura dialog: {content.Title}");
                ShowContentDetails(content);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore riapertura dialog: {ex.Message}");
            }
        }
        
        // 📄 CARICA PIÙ CONTENUTI (PAGINAZIONE)
        private async Task LoadMoreContent(string category)
        {
            try
            {
                LoadingOverlay.Visibility = Visibility.Visible;
                
                int nextPage = 0;
                string categoryName = "";
                
                switch (category)
                {
                    case "Home":
                        currentHomePage++;
                        nextPage = currentHomePage;
                        categoryName = "Home";
                        DebugWindow.AddDebugMessage($"📄 [TWEEST 3] Home: currentHomePage={currentHomePage}");
                        break;
                    case "Film":
                        currentFilmPage++;
                        nextPage = currentFilmPage;
                        categoryName = "Film";
                        DebugWindow.AddDebugMessage($"📄 [TWEEST 3] Film: currentFilmPage={currentFilmPage}");
                        break;
                    case "Serie":
                        currentSeriePage++;
                        nextPage = currentSeriePage;
                        categoryName = "Serie TV";
                        DebugWindow.AddDebugMessage($"📄 [TWEEST 3] Serie: currentSeriePage={currentSeriePage}");
                        break;
                }
                
                DebugWindow.AddDebugMessage($"📄 [TWEEST 3] Caricamento pagina {nextPage} per {categoryName}...");
                
                // Determina tipo per URL CB01
                string cb01Type = category == "Film" ? "movies" : category == "Serie" ? "series" : "all";
                DebugWindow.AddDebugMessage($"📄 [TWEEST 3] Tipo CB01: {cb01Type}");
                
                // Carica pagina successiva da CB01 CON TIPO SPECIFICO
                var cb01Results = await cb01Scraper.GetMoviesByPage(nextPage, cb01Type);
                
                if (cb01Results.Any())
                {
                    // NON SERVE PIÙ FILTRARE: L'URL È GIÀ SPECIFICO!
                    // /serietv/page/2/ → Solo serie TV
                    // /page/2/ → Solo film
                    
                    DebugWindow.AddDebugMessage($"✅ [CB01] Ricevuti {cb01Results.Count} contenuti da URL specifico");
                    
                    // FILTRA DUPLICATI (già caricati in precedenza)
                    var newContent = cb01Results.Where(c => !loadedContentUrls.Contains(c.Url)).ToList();
                    DebugWindow.AddDebugMessage($"🔍 [TWEEST 3] Contenuti nuovi: {newContent.Count} su {cb01Results.Count} (duplicati: {cb01Results.Count - newContent.Count})");
                    
                    if (!newContent.Any())
                    {
                        mainWindow?.ShowNotification($"⚠️ Nessun nuovo contenuto - CB01 ha solo {nextPage - 1} pagine per {categoryName}", NotificationType.Warning);
                        LoadingOverlay.Visibility = Visibility.Collapsed;
                        return;
                    }
                    
                    // Converti in HybridContent CON IMMAGINI TMDB
                    var tmdbManager = new TMDbManager();
                    var hybridContent = new List<HybridContent>();
                    
                    DebugWindow.AddDebugMessage($"🔍 [TWEEST 3] Ricerca immagini TMDb per {newContent.Count} contenuti...");
                    
                    foreach (var cb01 in newContent.Take(20))
                    {
                        // PULISCI TITOLO SERIE TV (rimuovi stagione/episodio)
                        string cleanTitle = cb01.Title;
                        if (cb01.Source.Contains("Serie"))
                        {
                            // DECODIFICA HTML PRIMA (&#8211; → –, &#215; → ×)
                            cleanTitle = System.Net.WebUtility.HtmlDecode(cleanTitle);
                            
                            // Rimuovi pattern tipo "– Stagione 5 – COMPLETA", "– 2×05/06 –", "– 1×01 –"
                            cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*(Stagione\s+\d+|S\d+|\d+[×x]\d+(/\d+)?)\s*[–-]?\s*(COMPLETA)?", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                            cleanTitle = cleanTitle.Trim().TrimEnd('–', '-').Trim();
                            DebugWindow.AddDebugMessage($"🧹 [TMDb] Titolo pulito: '{cb01.Title}' → '{cleanTitle}'");
                        }
                        
                        // Cerca su TMDb per ottenere immagini HD
                        DebugWindow.AddDebugMessage($"🔍 [TMDb] Ricerca: {cleanTitle}");
                        var tmdbResults = await tmdbManager.SearchMultiContent(cleanTitle);
                        var tmdbMatch = tmdbResults.FirstOrDefault();
                        
                        string posterUrl = cb01.Thumbnail;
                        string backdropUrl = cb01.Thumbnail;
                        
                        if (tmdbMatch != null)
                        {
                            if (!string.IsNullOrEmpty(tmdbMatch.PosterPath))
                            {
                                posterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                                DebugWindow.AddDebugMessage($"✅ [TMDb] {cb01.Title} → Poster HD: {posterUrl}");
                            }
                            if (!string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                            {
                                backdropUrl = $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}";
                                DebugWindow.AddDebugMessage($"✅ [TMDb] {cb01.Title} → Backdrop HD: {backdropUrl}");
                            }
                        }
                        else
                        {
                            DebugWindow.AddDebugMessage($"⚠️ [TMDb] {cb01.Title} → Nessun match, uso CB01");
                        }
                        
                        var hybrid = new HybridContent
                        {
                            Title = cb01.Title,
                            Description = cb01.Description,
                            CB01Url = cb01.Url,
                            HasStreamingLink = true,
                            ContentType = cb01.Source.Contains("Serie") ? "tv" : "movie",
                            PosterUrl = posterUrl,
                            BackdropUrl = backdropUrl,
                            Year = tmdbMatch?.ReleaseDate?.Length >= 4 ? tmdbMatch.ReleaseDate.Substring(0, 4) : "",
                            Rating = tmdbMatch?.VoteAverage ?? 0
                        };
                        
                        hybridContent.Add(hybrid);
                    }
                    
                    if (hybridContent.Any())
                    {
                        // AGGIUNGI URL AL TRACCIAMENTO (per evitare duplicati futuri)
                        foreach (var content in hybridContent)
                        {
                            loadedContentUrls.Add(content.CB01Url);
                        }
                        DebugWindow.AddDebugMessage($"📝 [TWEEST 3] Tracciati {hybridContent.Count} nuovi URL (totale: {loadedContentUrls.Count})");
                        
                        // Aggiungi nuova riga
                        string rowTitle = $"📄 Pagina {nextPage} - {categoryName}";
                        await CreateNetflixRow(rowTitle, hybridContent, true, category);
                        
                        mainWindow?.ShowNotification($"✅ Caricati {hybridContent.Count} nuovi contenuti", NotificationType.Success);
                    }
                    else
                    {
                        mainWindow?.ShowNotification($"⚠️ Nessun {categoryName.ToLower()} trovato in questa pagina", NotificationType.Warning);
                    }
                }
                else
                {
                    mainWindow?.ShowNotification($"⚠️ Nessun altro contenuto disponibile", NotificationType.Warning);
                }
                
                LoadingOverlay.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore caricamento pagina: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore caricamento", NotificationType.Error);
            }
        }
        
        // 👁️ AGGIUNGI A OSSERVATI DI RECENTE (apertura dialog)
        private async Task AddToRecentlyObserved(HybridContent content)
        {
            // VERIFICA E RICARICA IMMAGINI TMDB SE MANCANTI
            if (string.IsNullOrEmpty(content.PosterUrl) || 
                content.PosterUrl.Contains("placeholder") ||
                string.IsNullOrEmpty(content.BackdropUrl) ||
                content.BackdropUrl.Contains("placeholder"))
            {
                DebugWindow.AddDebugMessage($"🔍 [TWEEST 3] Immagini mancanti per '{content.Title}', ricerca TMDb...");
                
                // PULISCI TITOLO PER RICERCA TMDB (rimuovi HTML entities, episodi, stagioni, info extra)
                string cleanTitle = System.Net.WebUtility.HtmlDecode(content.Title);
                
                // Rimuovi info episodi: "3×03", "1×05", "S01E05", etc.
                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*\d+[×xX]\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*S\d+E\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                
                // Rimuovi info stagioni: "Stagione 4", "Season 2", etc.
                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*(Stagione|Season)\s*\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                
                // Rimuovi "COMPLETA", "ITA", "SUB-ITA", "[HD]", etc.
                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*(COMPLETA|ITA|SUB-ITA|HD|4K).*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\[(HD|4K|ITA|SUB-ITA)\]", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                
                // Rimuovi spazi multipli e trim
                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s+", " ").Trim();
                
                DebugWindow.AddDebugMessage($"🔍 [TWEEST 3] Titolo pulito per TMDb: '{cleanTitle}'");
                
                var tmdbManager = new TMDbManager();
                var tmdbResults = await tmdbManager.SearchMultiContent(cleanTitle);
                
                // FILTRA RISULTATI: Preferisci Serie TV se è una serie, altrimenti prendi il primo CON IMMAGINI
                TMDbContent? tmdbMatch = null;
                if (content.ContentType == "tv")
                {
                    tmdbMatch = tmdbResults.FirstOrDefault(r => r.ContentType == "Serie TV" && !string.IsNullOrEmpty(r.PosterPath));
                    if (tmdbMatch == null)
                        tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                }
                else
                {
                    tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                }
                
                DebugWindow.AddDebugMessage($"🔍 [AddToRecent] TMDb: {(tmdbMatch != null ? $"{tmdbMatch.Title} ({tmdbMatch.ContentType}) | Poster: {(!string.IsNullOrEmpty(tmdbMatch.PosterPath) ? "SI" : "NO")}" : "NON trovato (o senza immagini)")}");
                
                if (tmdbMatch != null)
                {
                    if (!string.IsNullOrEmpty(tmdbMatch.PosterPath))
                    {
                        content.PosterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                        DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Poster TMDb trovato per '{content.Title}'");
                    }
                    if (!string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                    {
                        content.BackdropUrl = $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}";
                        DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Backdrop TMDb trovato per '{content.Title}'");
                    }
                    
                    if (string.IsNullOrEmpty(content.Description) && !string.IsNullOrEmpty(tmdbMatch.Overview))
                    {
                        content.Description = tmdbMatch.Overview;
                    }
                    
                    if (string.IsNullOrEmpty(content.Year) && tmdbMatch.ReleaseDate?.Length >= 4)
                    {
                        content.Year = tmdbMatch.ReleaseDate.Substring(0, 4);
                    }
                    
                    if (content.Rating == 0)
                    {
                        content.Rating = tmdbMatch.VoteAverage;
                    }
                }
                else
                {
                    DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] TMDb non trovato per '{content.Title}'");
                    
                    // PROVA A RECUPERARE THUMBNAIL CB01 DALLA SERIE ORIGINALE
                    // Cerca nella lista osservati se esiste una serie con lo stesso nome base
                    var seriesName = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*\d+[×x]\d+.*$", "").Trim();
                    var originalSeries = recentlyObserved?.FirstOrDefault(c => 
                        c.Title.Contains(seriesName, StringComparison.OrdinalIgnoreCase) && 
                        !string.IsNullOrEmpty(c.PosterUrl) && 
                        !c.PosterUrl.Contains("placeholder"));
                    
                    if (originalSeries != null)
                    {
                        DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Uso thumbnail dalla serie originale: {originalSeries.Title}");
                        if (string.IsNullOrEmpty(content.PosterUrl) || content.PosterUrl.Contains("placeholder"))
                            content.PosterUrl = originalSeries.PosterUrl;
                        if (string.IsNullOrEmpty(content.BackdropUrl) || content.BackdropUrl.Contains("placeholder"))
                            content.BackdropUrl = originalSeries.BackdropUrl;
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] Nessuna thumbnail disponibile, uso placeholder");
                        // Fallback placeholder (usa placehold.co invece di via.placeholder.com)
                        if (string.IsNullOrEmpty(content.PosterUrl) || content.PosterUrl.Contains("placeholder"))
                            content.PosterUrl = "https://placehold.co/500x750/1a1a1a/e50914?text=" + Uri.EscapeDataString(content.Title.Substring(0, Math.Min(20, content.Title.Length)));
                        if (string.IsNullOrEmpty(content.BackdropUrl) || content.BackdropUrl.Contains("placeholder"))
                            content.BackdropUrl = "https://placehold.co/1280x720/1a1a1a/e50914?text=" + Uri.EscapeDataString(content.Title.Substring(0, Math.Min(20, content.Title.Length)));
                    }
                }
            }
            
            // RIMUOVI DUPLICATI: Confronta URL CB01 (più affidabile) o titolo normalizzato
            string normalizedTitle = NormalizeTitle(content.Title);
            
            recentlyObserved.RemoveAll(c => 
            {
                // Confronta URL se disponibili (identificatore univoco)
                if (!string.IsNullOrEmpty(content.CB01Url) && !string.IsNullOrEmpty(c.CB01Url))
                {
                    return c.CB01Url.Equals(content.CB01Url, StringComparison.OrdinalIgnoreCase);
                }
                
                // Altrimenti confronta titoli normalizzati
                return NormalizeTitle(c.Title).Equals(normalizedTitle, StringComparison.OrdinalIgnoreCase);
            });
            
            // Aggiungi in testa (prima posizione)
            recentlyObserved.Insert(0, content);
            
            // Limita a 20
            if (recentlyObserved.Count > 20)
            {
                recentlyObserved = recentlyObserved.Take(20).ToList();
            }
            
            DebugWindow.AddDebugMessage($"👁️ [TWEEST 3] Aggiunto a osservati: {content.Title}");
            
            // SALVA SUBITO
            SaveRecentlyObserved();
            
            // AGGIORNA SOLO LE CARD NELLA RIGA ESISTENTE (non ricreare riga)
            await UpdateRowCards("👁️ Osservati di recente", recentlyObserved.Take(20).ToList());
        }
        
        // ▶️ AGGIUNGI A GUARDATI (streaming effettivo avviato)
        private async Task AddToActuallyWatched(HybridContent content)
        {
            // VERIFICA E RICARICA IMMAGINI TMDB SE MANCANTI
            if (string.IsNullOrEmpty(content.PosterUrl) || 
                content.PosterUrl.Contains("placeholder") ||
                string.IsNullOrEmpty(content.BackdropUrl) ||
                content.BackdropUrl.Contains("placeholder"))
            {
                DebugWindow.AddDebugMessage($"🔍 [TWEEST 3] Immagini mancanti per '{content.Title}', ricerca TMDb...");
                
                // PULISCI TITOLO PER RICERCA TMDB
                string cleanTitle = System.Net.WebUtility.HtmlDecode(content.Title);
                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*\d+[×xX]\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*S\d+E\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*(Stagione|Season)\s*\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*(COMPLETA|ITA|SUB-ITA|HD|4K).*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\[(HD|4K|ITA|SUB-ITA)\]", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s+", " ").Trim();
                
                var tmdbManager = new TMDbManager();
                var tmdbResults = await tmdbManager.SearchMultiContent(cleanTitle);
                
                TMDbContent? tmdbMatch = null;
                if (content.ContentType == "tv")
                {
                    tmdbMatch = tmdbResults.FirstOrDefault(r => r.ContentType == "tv" && !string.IsNullOrEmpty(r.PosterPath));
                }
                if (tmdbMatch == null)
                {
                    tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                }
                
                if (tmdbMatch != null)
                {
                    if (!string.IsNullOrEmpty(tmdbMatch.PosterPath))
                        content.PosterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                    if (!string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                        content.BackdropUrl = $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}";
                    if (string.IsNullOrEmpty(content.Description) && !string.IsNullOrEmpty(tmdbMatch.Overview))
                        content.Description = tmdbMatch.Overview;
                    if (string.IsNullOrEmpty(content.Year) && tmdbMatch.ReleaseDate?.Length >= 4)
                        content.Year = tmdbMatch.ReleaseDate.Substring(0, 4);
                    if (content.Rating == 0)
                        content.Rating = tmdbMatch.VoteAverage;
                }
                else
                {
                    // Cerca nella lista guardati
                    var seriesName = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*\d+[×x]\d+.*$", "").Trim();
                    var originalSeries = actuallyWatched?.FirstOrDefault(c => 
                        c.Title.Contains(seriesName, StringComparison.OrdinalIgnoreCase) && 
                        !string.IsNullOrEmpty(c.PosterUrl) && 
                        !c.PosterUrl.Contains("placeholder"));
                    
                    if (originalSeries != null)
                    {
                        if (string.IsNullOrEmpty(content.PosterUrl) || content.PosterUrl.Contains("placeholder"))
                            content.PosterUrl = originalSeries.PosterUrl;
                        if (string.IsNullOrEmpty(content.BackdropUrl) || content.BackdropUrl.Contains("placeholder"))
                            content.BackdropUrl = originalSeries.BackdropUrl;
                    }
                    else
                    {
                        // Fallback placeholder
                        if (string.IsNullOrEmpty(content.PosterUrl) || content.PosterUrl.Contains("placeholder"))
                            content.PosterUrl = "https://placehold.co/500x750/1a1a1a/e50914?text=" + Uri.EscapeDataString(content.Title.Substring(0, Math.Min(20, content.Title.Length)));
                        if (string.IsNullOrEmpty(content.BackdropUrl) || content.BackdropUrl.Contains("placeholder"))
                            content.BackdropUrl = "https://placehold.co/1280x720/1a1a1a/e50914?text=" + Uri.EscapeDataString(content.Title.Substring(0, Math.Min(20, content.Title.Length)));
                    }
                }
            }
            
            // RIMUOVI DUPLICATI
            string normalizedTitle = NormalizeTitle(content.Title);
            actuallyWatched.RemoveAll(c => 
            {
                if (!string.IsNullOrEmpty(content.CB01Url) && !string.IsNullOrEmpty(c.CB01Url))
                {
                    return c.CB01Url.Equals(content.CB01Url, StringComparison.OrdinalIgnoreCase);
                }
                return NormalizeTitle(c.Title).Equals(normalizedTitle, StringComparison.OrdinalIgnoreCase);
            });
            
            // Aggiungi in testa
            actuallyWatched.Insert(0, content);
            
            // Limita a 20
            if (actuallyWatched.Count > 20)
            {
                actuallyWatched = actuallyWatched.Take(20).ToList();
            }
            
            DebugWindow.AddDebugMessage($"▶️ [TWEEST 3] ⭐ STREAMING AVVIATO: {content.Title}");
            DebugWindow.AddDebugMessage($"📝 [TWEEST 3] Aggiunto a lista 'Guardati' (totale: {actuallyWatched.Count})");
            
            // SALVA SUBITO
            SaveActuallyWatched();
            
            // AGGIORNA SOLO LE CARD NELLA RIGA ESISTENTE (non ricreare riga)
            await UpdateRowCards("▶️ Guardati", actuallyWatched.Take(20).ToList());
        }
        
        // 🔄 AGGIORNA SOLO LE CARD NELLA RIGA (non ricrea riga)
        private async Task UpdateRowCards(string rowTitle, List<HybridContent> newContents)
        {
            try
            {
                await Dispatcher.InvokeAsync(() =>
                {
                    DebugWindow.AddDebugMessage($"🔄 [UpdateCards] Inizio aggiornamento '{rowTitle}' con {newContents.Count} card");
                    
                    // Trova la riga cercando nel primo figlio (Grid con titolo)
                    StackPanel targetRow = null;
                    foreach (var child in ContentRows.Children)
                    {
                        if (child is StackPanel sp)
                        {
                            // Cerca il Grid header che contiene il TextBlock titolo
                            var headerGrid = sp.Children.OfType<Grid>().FirstOrDefault();
                            if (headerGrid != null)
                            {
                                var titleBlock = headerGrid.Children.OfType<TextBlock>().FirstOrDefault();
                                if (titleBlock != null && titleBlock.Text == rowTitle)
                                {
                                    targetRow = sp;
                                    break;
                                }
                            }
                        }
                    }
                    
                    if (targetRow == null)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [UpdateCards] Riga '{rowTitle}' non trovata");
                        return;
                    }
                    
                    DebugWindow.AddDebugMessage($"✅ [UpdateCards] Riga trovata, cerco container card...");
                    
                    // Trova il secondo Grid (quello con ScrollViewer)
                    Grid gridContainer = null;
                    int gridCount = 0;
                    foreach (var child in targetRow.Children)
                    {
                        if (child is Grid g)
                        {
                            gridCount++;
                            if (gridCount == 2) // Secondo Grid = container card
                            {
                                gridContainer = g;
                                break;
                            }
                        }
                    }
                    
                    if (gridContainer == null)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [UpdateCards] Grid container non trovato (trovati {gridCount} Grid)");
                        return;
                    }
                    
                    // Trova ScrollViewer
                    ScrollViewer scrollViewer = null;
                    foreach (var child in gridContainer.Children)
                    {
                        if (child is ScrollViewer sv)
                        {
                            scrollViewer = sv;
                            break;
                        }
                    }
                    
                    if (scrollViewer == null)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [UpdateCards] ScrollViewer non trovato");
                        return;
                    }
                    
                    var cardsPanel = scrollViewer.Content as StackPanel;
                    if (cardsPanel == null)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [UpdateCards] StackPanel card non trovato");
                        return;
                    }
                    
                    DebugWindow.AddDebugMessage($"✅ [UpdateCards] Container trovato, aggiorno {cardsPanel.Children.Count} → {newContents.Count} card");
                    
                    // AGGIORNA SOLO LE CARD (non ricreare tutto)
                    cardsPanel.Children.Clear();
                    
                    foreach (var content in newContents)
                    {
                        var card = CreateNetflixCard(content);
                        cardsPanel.Children.Add(card);
                    }
                    
                    DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Aggiornate {newContents.Count} card in '{rowTitle}'");
                });
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore aggiornamento card: {ex.Message}\n{ex.StackTrace}");
            }
        }
        
        // 📊 AGGIORNA "CONTINUA A GUARDARE" IN TEMPO REALE
        private async Task UpdateContinuaAGuardare()
        {
            try
            {
                await Dispatcher.InvokeAsync(() =>
                {
                    DebugWindow.AddDebugMessage($"🔄 [UpdateCards] Aggiornamento 'Continua a guardare' con {watchProgress.Count} contenuti");
                    
                    if (!watchProgress.Any())
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [UpdateCards] Nessun progresso da mostrare");
                        return;
                    }
                    
                    // Converti WatchProgressItem in HybridContent CON DESCRIZIONE COMPLETA!
                    var progressContents = watchProgress.Select(p =>
                    {
                        // 🔍 CERCA DESCRIZIONE da osservati o guardati
                        var observed = recentlyObserved.FirstOrDefault(o => 
                            o.Title.Equals(p.Title, StringComparison.OrdinalIgnoreCase) ||
                            (!string.IsNullOrEmpty(o.CB01Url) && !string.IsNullOrEmpty(p.CB01Url) && 
                             o.CB01Url.Equals(p.CB01Url, StringComparison.OrdinalIgnoreCase)));
                        
                        var watched = actuallyWatched.FirstOrDefault(w => 
                            w.Title.Equals(p.Title, StringComparison.OrdinalIgnoreCase) ||
                            (!string.IsNullOrEmpty(w.CB01Url) && !string.IsNullOrEmpty(p.CB01Url) && 
                             w.CB01Url.Equals(p.CB01Url, StringComparison.OrdinalIgnoreCase)));
                        
                        // ✅ USA DESCRIZIONE COMPLETA se disponibile!
                        var description = observed?.Description ?? watched?.Description ?? 
                            (p.ContentType == "tv" 
                                ? $"S{p.CurrentSeason}E{p.CurrentEpisode} • {p.ProgressPercentage}% completato"
                                : $"{p.ProgressPercentage}% completato");
                        
                        var rating = observed?.Rating ?? watched?.Rating ?? 0;
                        var year = observed?.Year ?? watched?.Year ?? "";
                        
                        return new HybridContent
                        {
                            Title = p.Title,
                            CB01Url = p.CB01Url,
                            PosterUrl = p.PosterUrl,
                            BackdropUrl = p.BackdropUrl,
                            ContentType = p.ContentType,
                            Description = description, // ✅ DESCRIZIONE COMPLETA!
                            Rating = rating, // ✅ RATING COMPLETO!
                            Year = year, // ✅ YEAR per badge matching!
                            HasStreamingLink = true
                        };
                    }).ToList();
                    
                    // Trova la riga "Continua a guardare" (cerca TextBlock diretto o in Grid)
                    StackPanel targetRow = null;
                    foreach (var child in ContentRows.Children)
                    {
                        if (child is StackPanel sp)
                        {
                            // Cerca TextBlock direttamente nel StackPanel (CreateNetflixRowWithProgress)
                            var directTitleBlock = sp.Children.OfType<TextBlock>().FirstOrDefault();
                            if (directTitleBlock != null && (directTitleBlock.Text.Contains("Continua a guardare") || directTitleBlock.Text == "▶️ Continua a guardare"))
                            {
                                targetRow = sp;
                                DebugWindow.AddDebugMessage($"✅ [UpdateCards] Riga trovata (TextBlock diretto): '{directTitleBlock.Text}'");
                                break;
                            }
                            
                            // Fallback: cerca in Grid (CreateNetflixRow)
                            var headerGrid = sp.Children.OfType<Grid>().FirstOrDefault();
                            if (headerGrid != null)
                            {
                                var titleBlock = headerGrid.Children.OfType<TextBlock>().FirstOrDefault();
                                if (titleBlock != null && (titleBlock.Text.Contains("Continua a guardare") || titleBlock.Text == "▶️ Continua a guardare"))
                                {
                                    targetRow = sp;
                                    DebugWindow.AddDebugMessage($"✅ [UpdateCards] Riga trovata (Grid): '{titleBlock.Text}'");
                                    break;
                                }
                            }
                        }
                    }
                    
                    if (targetRow == null)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [UpdateCards] Riga 'Continua a guardare' non trovata");
                        return;
                    }
                    
                    // Trova il Grid container (secondo figlio dopo TextBlock)
                    Grid gridContainer = null;
                    foreach (var child in targetRow.Children)
                    {
                        if (child is Grid g)
                        {
                            gridContainer = g;
                            DebugWindow.AddDebugMessage($"✅ [UpdateCards] Grid container trovato");
                            break;
                        }
                    }
                    
                    if (gridContainer == null)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [UpdateCards] Grid container non trovato");
                        return;
                    }
                    
                    ScrollViewer scrollViewer = null;
                    foreach (var child in gridContainer.Children)
                    {
                        if (child is ScrollViewer sv)
                        {
                            scrollViewer = sv;
                            break;
                        }
                    }
                    
                    if (scrollViewer == null)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [UpdateCards] ScrollViewer non trovato");
                        return;
                    }
                    
                    var cardsPanel = scrollViewer.Content as StackPanel;
                    if (cardsPanel == null)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [UpdateCards] StackPanel card non trovato");
                        return;
                    }
                    
                    // AGGIORNA LE CARD CON BARRA PROGRESSO (FORMATO POSTER 200x300)
                    cardsPanel.Children.Clear();
                    
                    for (int i = 0; i < progressContents.Count; i++)
                    {
                        var content = progressContents[i];
                        var progress = watchProgress[i];
                        
                        // CREA CARD FORMATO POSTER (200x300) come in CreateNetflixRowWithProgress
                        var cardBorder = new Border
                        {
                            Width = 200,
                            Height = 300,
                            Margin = new Thickness(0, 0, 15, 0),
                            CornerRadius = new CornerRadius(5),
                            Background = new SolidColorBrush(Color.FromRgb(20, 20, 20)),
                            Cursor = Cursors.Hand
                        };
                        
                        var cardGrid = new Grid();
                        
                        // IMMAGINE POSTER (con cache disabilitato per evitare immagini sbagliate)
                        var bitmapImage = new BitmapImage();
                        bitmapImage.BeginInit();
                        bitmapImage.UriSource = new Uri(content.PosterUrl);
                        bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                        bitmapImage.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                        bitmapImage.EndInit();
                        
                        var image = new Image
                        {
                            Stretch = Stretch.UniformToFill,
                            Source = bitmapImage,
                            RenderTransformOrigin = new Point(0.5, 0.5)
                        };
                        cardGrid.Children.Add(image);
                        
                        // OVERLAY TITOLO (in alto) - LARGHEZZA PIENA ✅
                        var titleOverlay = new Border
                        {
                            VerticalAlignment = VerticalAlignment.Top,
                            HorizontalAlignment = HorizontalAlignment.Stretch, // ✅ LARGHEZZA PIENA
                            Background = new SolidColorBrush(Color.FromArgb(200, 0, 0, 0)),
                            Padding = new Thickness(8, 6, 8, 6),
                            Margin = new Thickness(0) // ✅ NESSUN MARGINE per occupare tutto lo spazio
                        };
                        
                        // TITOLO SU UNA RIGA CON 3 PUNTINI ✅
                        string displayTitle = System.Net.WebUtility.HtmlDecode(content.Title);
                        if (content.ContentType == "tv" && progress.CurrentSeason > 0 && progress.CurrentEpisode > 0)
                        {
                            displayTitle += $" • S{progress.CurrentSeason}E{progress.CurrentEpisode}"; // ✅ Tutto su una riga
                        }
                        
                        var cardTitleText = new TextBlock
                        {
                            Text = displayTitle,
                            FontSize = 12,
                            FontWeight = FontWeights.Bold,
                            Foreground = Brushes.White,
                            TextTrimming = TextTrimming.CharacterEllipsis, // ✅ 3 puntini automatici
                            TextWrapping = TextWrapping.NoWrap // ✅ UNA SOLA RIGA
                        };
                        titleOverlay.Child = cardTitleText;
                        cardGrid.Children.Add(titleOverlay);
                        
                        // BARRA PROGRESSO (in basso, sempre visibile) - IDENTICA ALLA CREAZIONE INIZIALE ✅
                        var progressBarContainer = new Grid
                        {
                            VerticalAlignment = VerticalAlignment.Bottom,
                            Height = 4,
                            Margin = new Thickness(0, 0, 0, 0)
                        };
                        
                        var progressBarBg = new Border
                        {
                            Height = 4,
                            Background = new SolidColorBrush(Color.FromArgb(100, 255, 255, 255))
                        };
                        progressBarContainer.Children.Add(progressBarBg);
                        
                        var progressBarFill = new Border
                        {
                            Height = 4,
                            Background = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                            HorizontalAlignment = HorizontalAlignment.Left,
                            Width = 200 * (progress.ProgressPercentage / 100.0)
                        };
                        progressBarContainer.Children.Add(progressBarFill);
                        cardGrid.Children.Add(progressBarContainer);
                        
                        cardBorder.Child = cardGrid;
                        
                        // RENDER TRANSFORM PER ZOOM TUTTA LA CARD ✅
                        cardBorder.RenderTransform = new ScaleTransform(1, 1);
                        cardBorder.RenderTransformOrigin = new Point(0.5, 0.5);
                        
                        // CLICK HANDLER
                        cardBorder.MouseLeftButtonDown += (s, e) => ShowContentDetails(content);
                        
                        // HOVER EFFECTS (zoom TUTTA LA CARD incluso titolo) ✅
                        cardBorder.MouseEnter += (s, e) =>
                        {
                            var scaleTransform = cardBorder.RenderTransform as ScaleTransform;
                            if (scaleTransform != null)
                            {
                                scaleTransform.ScaleX = 1.05; // Zoom 5% tutta la card
                                scaleTransform.ScaleY = 1.05;
                            }
                            cardBorder.Background = new SolidColorBrush(Color.FromRgb(30, 30, 30));
                            Panel.SetZIndex(cardBorder, 10); // Porta in primo piano
                        };
                        cardBorder.MouseLeave += (s, e) =>
                        {
                            var scaleTransform = cardBorder.RenderTransform as ScaleTransform;
                            if (scaleTransform != null)
                            {
                                scaleTransform.ScaleX = 1.0;
                                scaleTransform.ScaleY = 1.0;
                            }
                            cardBorder.Background = new SolidColorBrush(Color.FromRgb(20, 20, 20));
                            Panel.SetZIndex(cardBorder, 0);
                        };
                        
                        cardsPanel.Children.Add(cardBorder);
                    }
                    
                    DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Aggiornate {progressContents.Count} card in 'Continua a guardare' con barra progresso");
                });
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore aggiornamento 'Continua a guardare': {ex.Message}");
            }
        }
        
        // 🔄 AGGIORNA RIGA SPECIFICA IN REAL-TIME (senza navigazione)
        private async Task RefreshRow(string rowTitle)
        {
            try
            {
                await Dispatcher.InvokeAsync(async () =>
                {
                    // 🧹 RIMUOVI TUTTE LE RIGHE CON QUESTO TITOLO (evita duplicati)
                    var allMatchingRows = ContentRows.Children.OfType<StackPanel>()
                        .Where(sp =>
                        {
                            var titleBlock = sp.Children.OfType<TextBlock>().FirstOrDefault();
                            return titleBlock != null && titleBlock.Text == rowTitle;
                        }).ToList();
                    
                    int firstRowIndex = -1;
                    if (allMatchingRows.Any())
                    {
                        firstRowIndex = ContentRows.Children.IndexOf(allMatchingRows.First());
                        DebugWindow.AddDebugMessage($"🧹 [TWEEST 3] Rimozione {allMatchingRows.Count} righe duplicate: {rowTitle}");
                        
                        foreach (var row in allMatchingRows)
                        {
                            ContentRows.Children.Remove(row);
                        }
                    }
                    
                    // 🆕 RICREA UNA SOLA RIGA AGGIORNATA
                    if (rowTitle == "▶️ Guardati" && actuallyWatched.Any())
                    {
                        await CreateNetflixRow("▶️ Guardati", actuallyWatched.Take(20).ToList());
                    }
                    else if (rowTitle == "👁️ Osservati di recente" && recentlyObserved.Any())
                    {
                        await CreateNetflixRow("👁️ Osservati di recente", recentlyObserved.Take(20).ToList());
                    }
                    else if (rowTitle.Contains("Continua a guardare") && watchProgress.Any())
                    {
                        await CreateContinueWatchingRow();
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] Nessun dato per riga: {rowTitle}");
                        return;
                    }
                    
                    // 📍 RIPOSIZIONA NELLA POSIZIONE ORIGINALE (se esisteva)
                    if (firstRowIndex >= 0 && ContentRows.Children.Count > 0)
                    {
                        var newRow = ContentRows.Children[ContentRows.Children.Count - 1];
                        ContentRows.Children.RemoveAt(ContentRows.Children.Count - 1);
                        ContentRows.Children.Insert(Math.Min(firstRowIndex, ContentRows.Children.Count), newRow);
                        DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Riga aggiornata: {rowTitle} (indice {firstRowIndex})");
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage($"➕ [TWEEST 3] Nuova riga creata: {rowTitle}");
                    }
                });
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore aggiornamento riga: {ex.Message}");
            }
        }
        
        // 🎯 GENERA CONSIGLIATI BASATI SU ULTIMO GUARDATO O CONTINUA A GUARDARE
        private async Task<List<HybridContent>> GetRecommendedContent(List<HybridContent> availableContent)
        {
            try
            {
                // USA GUARDATI O CONTINUA A GUARDARE
                HybridContent lastWatched = null;
                
                if (actuallyWatched.Any())
                {
                    lastWatched = actuallyWatched.First();
                }
                else if (watchProgress.Any())
                {
                    // Converti da WatchProgressItem a HybridContent
                    var progressItem = watchProgress.First();
                    lastWatched = new HybridContent
                    {
                        Title = progressItem.Title,
                        CB01Url = progressItem.CB01Url,
                        ContentType = progressItem.ContentType,
                        PosterUrl = progressItem.PosterUrl,
                        BackdropUrl = progressItem.BackdropUrl
                    };
                }
                
                if (lastWatched == null)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [Consigliati] Nessun contenuto guardato o in corso");
                    return new List<HybridContent>();
                }
                
                DebugWindow.AddDebugMessage($"🎯 [TWEEST 3] Generazione consigliati basati su: {lastWatched.Title} ({lastWatched.ContentType})");
                
                // ESTRAI GENERE PER CONSIGLIATI MIRATI
                string searchQuery;
                if (lastWatched.ContentType == "tv")
                {
                    // Per serie TV, cerca per genere
                    string[] generi = { "horror", "thriller", "commedia", "drammatico", "azione", "fantascienza", "fantasy", "romantico", "giallo", "poliziesco", "documentario", "animazione" };
                    
                    // Cerca genere nel titolo
                    string genereRilevato = generi.FirstOrDefault(g => lastWatched.Title.ToLower().Contains(g)) ?? "";
                    
                    if (!string.IsNullOrEmpty(genereRilevato))
                    {
                        searchQuery = $"{genereRilevato} serie";
                        DebugWindow.AddDebugMessage($"🎭 [Consigliati] Genere rilevato: {genereRilevato} → Ricerca: '{searchQuery}'");
                    }
                    else
                    {
                        // Fallback: usa contenuti già caricati (film + serie TV)
                        DebugWindow.AddDebugMessage($"📺 [Consigliati] Nessun genere rilevato, uso contenuti già caricati");
                        
                        if (availableContent.Any())
                        {
                            var fallbackFiltered = availableContent
                                .Where(c => c.CB01Url != lastWatched.CB01Url)
                                .OrderBy(x => Guid.NewGuid())
                                .Take(20)
                                .ToList();
                            
                            var filmCount = fallbackFiltered.Count(c => c.ContentType == "movie");
                            var seriesCount = fallbackFiltered.Count(c => c.ContentType == "tv");
                            DebugWindow.AddDebugMessage($"✅ [Consigliati] Usati {fallbackFiltered.Count} contenuti già caricati ({filmCount} film, {seriesCount} serie)");
                            
                            // Salva e ritorna
                            recommendedContent = fallbackFiltered;
                            SaveRecommended();
                            return fallbackFiltered;
                        }
                        else
                        {
                            searchQuery = "serie";
                        }
                    }
                }
                else
                {
                    // Per i film, estrai titolo pulito
                    string cleanTitle = lastWatched.Title.Split('-')[0].Trim();
                    
                    if (cleanTitle.Length <= 3)
                    {
                        searchQuery = "film";
                        DebugWindow.AddDebugMessage($"⚠️ [Consigliati] Titolo troppo corto '{cleanTitle}', uso categoria: film");
                    }
                    else
                    {
                        searchQuery = cleanTitle;
                        DebugWindow.AddDebugMessage($"🔍 [Consigliati] Ricerca CB01: {searchQuery}");
                    }
                }
                
                var cb01Results = await cb01Scraper.SearchMovies(searchQuery);
                DebugWindow.AddDebugMessage($"📊 [Consigliati] CB01 ha restituito {cb01Results.Count} risultati");
                
                // Filtra per STESSO TIPO (film con film, serie con serie)
                var filtered = cb01Results
                    .Where(c => lastWatched.ContentType == "tv" ? c.Source.Contains("Serie") : !c.Source.Contains("Serie"))
                    .Where(c => c.Url != lastWatched.CB01Url) // Escludi stesso contenuto
                    .OrderBy(x => Guid.NewGuid())
                    .Take(20)
                    .ToList();
                
                DebugWindow.AddDebugMessage($"✅ [Consigliati] Filtrati {filtered.Count}/{cb01Results.Count} contenuti ({lastWatched.ContentType})");
                
                // Converti in HybridContent CON IMMAGINI TMDB
                var tmdbManager = new TMDbManager();
                var recommended = new List<HybridContent>();
                
                foreach (var cb01 in filtered)
                {
                    // PULISCI TITOLO SUPER AGGRESSIVO (COME AddToRecentlyWatched)
                    string cb01CleanTitle = System.Net.WebUtility.HtmlDecode(cb01.Title);
                    
                    // Rimuovi info episodi: "3×03", "1×05", "Stagione 4", etc.
                    cb01CleanTitle = System.Text.RegularExpressions.Regex.Replace(cb01CleanTitle, @"\s*[-–—]\s*\d+[×x]\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    cb01CleanTitle = System.Text.RegularExpressions.Regex.Replace(cb01CleanTitle, @"\s*[-–—]\s*Stagione.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    cb01CleanTitle = System.Text.RegularExpressions.Regex.Replace(cb01CleanTitle, @"\s*[-–—]\s*COMPLETA.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    
                    // Rimuovi parentesi e quadre
                    cb01CleanTitle = System.Text.RegularExpressions.Regex.Replace(cb01CleanTitle, @"\s*\(.*?\)\s*", "").Trim();
                    cb01CleanTitle = System.Text.RegularExpressions.Regex.Replace(cb01CleanTitle, @"\s*\[.*?\]\s*", "").Trim();
                    
                    // Rimuovi trattini finali
                    cb01CleanTitle = cb01CleanTitle.TrimEnd('-', '–', '—', ' ').Trim();
                    
                    DebugWindow.AddDebugMessage($"🔍 [Consigliati] Titolo originale: '{cb01.Title}' → Pulito: '{cb01CleanTitle}'");
                    
                    // Cerca su TMDb per immagini HD - PREFERISCI RISULTATI CON POSTER
                    var tmdbResults = await tmdbManager.SearchMultiContent(cb01CleanTitle);
                    
                    // LOGICA INTELLIGENTE: Preferisci risultati CON IMMAGINI
                    TMDbContent? tmdbMatch;
                    if (cb01.Source.Contains("Serie"))
                    {
                        // Serie TV: preferisci "Serie TV" CON poster
                        tmdbMatch = tmdbResults.FirstOrDefault(r => r.ContentType.Contains("Serie") && !string.IsNullOrEmpty(r.PosterPath))
                                   ?? tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath))
                                   ?? tmdbResults.FirstOrDefault();
                    }
                    else
                    {
                        // Film: preferisci risultati CON poster
                        tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath))
                                   ?? tmdbResults.FirstOrDefault();
                    }
                    
                    string posterUrl = cb01.Thumbnail ?? "";
                    string backdropUrl = cb01.Thumbnail ?? "";
                    string description = cb01.Description ?? "";
                    double rating = 0;
                    string year = "";
                    
                    if (tmdbMatch != null)
                    {
                        if (!string.IsNullOrEmpty(tmdbMatch.PosterPath))
                        {
                            posterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                            DebugWindow.AddDebugMessage($"✅ [Consigliati] {cb01CleanTitle} → Poster TMDb trovato");
                        }
                        if (!string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                        {
                            backdropUrl = $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}";
                        }
                        if (!string.IsNullOrEmpty(tmdbMatch.Overview))
                        {
                            description = tmdbMatch.Overview;
                        }
                        rating = tmdbMatch.VoteAverage;
                        year = tmdbMatch.ReleaseDate?.Length >= 4 ? tmdbMatch.ReleaseDate.Substring(0, 4) : "";
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [Consigliati] {cb01CleanTitle} → Nessun match TMDb");
                    }
                    
                    // ✅ FILTRA: Aggiungi SOLO se ha immagine valida (TMDb o CB01, NO placeholder)
                    bool hasValidImage = !string.IsNullOrEmpty(posterUrl) && !posterUrl.Contains("placeholder");
                    bool hasValidDescription = !string.IsNullOrEmpty(description) && description.Length > 20;
                    
                    if (hasValidImage || hasValidDescription)
                    {
                        recommended.Add(new HybridContent
                        {
                            Title = cb01.Title,
                            Description = description,
                            CB01Url = cb01.Url,
                            PosterUrl = posterUrl,
                            BackdropUrl = backdropUrl,
                            HasStreamingLink = true,
                            ContentType = cb01.Source.Contains("Serie") ? "tv" : "movie",
                            Year = year,
                            Rating = rating
                        });
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [Consigliati] {cb01CleanTitle} → NASCOSTO (nessuna immagine né descrizione)");
                    }
                }
                
                // SALVA CONSIGLIATI PER PERSISTENZA
                recommendedContent = recommended;
                SaveRecommended();  // Salva su disco
                
                return recommended;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore generazione consigliati: {ex.Message}");
                return new List<HybridContent>();
            }
        }

        // 📄 OTTIENI PAGINA CORRENTE
        private int GetCurrentPage(string category)
        {
            return category switch
            {
                "Film" => currentFilmPage,
                "Serie" => currentSeriePage,
                "Home" => currentHomePage,
                "TopRated" => currentTopRatedPage,
                "NewMovies" => currentNewMoviesPage,
                "NewSeries" => currentNewSeriesPage,
                _ => 1
            };
        }
        
        // 🔘 AGGIUNGI PULSANTE PAGINA
        private void AddPageButton(StackPanel panel, string category, int pageNumber, int currentPage)
        {
            var btn = new Button
            {
                Content = pageNumber.ToString(),
                Background = pageNumber == currentPage 
                    ? new SolidColorBrush(Color.FromRgb(229, 9, 20))  // Rosso CB01 per pagina attiva
                    : new SolidColorBrush(Color.FromArgb(100, 229, 9, 20)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                Padding = new Thickness(10, 5, 10, 5),
                FontSize = 14,
                FontWeight = pageNumber == currentPage ? FontWeights.Bold : FontWeights.Normal,
                Cursor = Cursors.Hand,
                Margin = new Thickness(2, 0, 2, 0),
                Tag = category,
                MinWidth = 35
            };
            btn.Click += async (s, e) => await GoToPage(category, pageNumber);
            panel.Children.Add(btn);
        }
        
        // 📄 VAI A PAGINA SPECIFICA
        private async Task GoToPage(string category, int pageNumber)
        {
            try
            {
                if (pageNumber < 1) return;
                
                LoadingOverlay.Visibility = Visibility.Visible;
                
                // Aggiorna numero pagina
                switch (category)
                {
                    case "Film":
                        currentFilmPage = pageNumber;
                        break;
                    case "Serie":
                        currentSeriePage = pageNumber;
                        break;
                    case "Home":
                        currentHomePage = pageNumber;
                        break;
                    case "TopRated":
                        currentTopRatedPage = pageNumber;
                        break;
                    case "NewMovies":
                        currentNewMoviesPage = pageNumber;
                        break;
                    case "NewSeries":
                        currentNewSeriesPage = pageNumber;
                        break;
                }
                
                DebugWindow.AddDebugMessage($"📄 [TWEEST 3] Vai a pagina {pageNumber} ({category})");
                
                // 🎬 LOGICA SPECIALE PER NUOVI FILM ANNO CORRENTE
                if (category == "NewMovies")
                {
                    int currentYear = DateTime.Now.Year;
                    DebugWindow.AddDebugMessage($"🔄 [PAGINAZIONE] Nuovi Film {currentYear} - Caricamento pagina {pageNumber}");
                    
                    // Carica SOLO FILM dell'anno corrente da CB01 (metodo dedicato)
                    var currentYearFilms = await cb01Scraper.GetMoviesByYear(currentYear, pageNumber, 20);
                    
                    if (currentYearFilms.Any())
                    {
                        // Converti in HybridContent con TMDb
                        var tmdbManager = new TMDbManager();
                        var hybridFilms = new List<HybridContent>();
                        var seenUrls = new HashSet<string>();
                        
                        foreach (var cb01 in currentYearFilms.Take(20))
                        {
                            // Pulisci titolo
                            string cleanTitle = System.Net.WebUtility.HtmlDecode(cb01.Title);
                            cleanTitle = Regex.Replace(cleanTitle, @"\s*[-–—]\s*\d+[×x]\d+.*$", "", RegexOptions.IgnoreCase);
                            cleanTitle = Regex.Replace(cleanTitle, @"\s*[-–—]\s*Stagione.*$", "", RegexOptions.IgnoreCase);
                            cleanTitle = Regex.Replace(cleanTitle, @"\s*[-–—]\s*COMPLETA.*$", "", RegexOptions.IgnoreCase);
                            cleanTitle = cleanTitle.Trim();
                            
                            // Cerca su TMDb
                            var tmdbResults = await tmdbManager.SearchMultiContent(cleanTitle);
                            var tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                            
                            // Estrai anno
                            string contentYear = currentYear.ToString();
                            if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.ReleaseDate) && tmdbMatch.ReleaseDate.Length >= 4)
                            {
                                contentYear = tmdbMatch.ReleaseDate.Substring(0, 4);
                            }
                            
                            // Verifica anno
                            if (contentYear != currentYear.ToString())
                            {
                                continue;
                            }
                            
                            // Deduplica
                            if (seenUrls.Contains(cb01.Url))
                            {
                                continue;
                            }
                            seenUrls.Add(cb01.Url);
                            
                            // Immagini
                            string posterUrl = "";
                            string backdropUrl = "";
                            
                            if (tmdbMatch != null)
                            {
                                if (!string.IsNullOrEmpty(tmdbMatch.PosterPath))
                                    posterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                                if (!string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                                    backdropUrl = $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}";
                            }
                            
                            if (string.IsNullOrEmpty(posterUrl) && !string.IsNullOrEmpty(cb01.Thumbnail))
                                posterUrl = cb01.Thumbnail;
                            if (string.IsNullOrEmpty(backdropUrl) && !string.IsNullOrEmpty(cb01.Thumbnail))
                                backdropUrl = cb01.Thumbnail;
                            
                            if (string.IsNullOrEmpty(posterUrl))
                                posterUrl = "https://via.placeholder.com/500x750/1a1a1a/e50914?text=" + Uri.EscapeDataString(cb01.Title);
                            if (string.IsNullOrEmpty(backdropUrl))
                                backdropUrl = "https://via.placeholder.com/1280x720/1a1a1a/e50914?text=" + Uri.EscapeDataString(cb01.Title);
                            
                            // Descrizione
                            string description = cb01.Description;
                            if (string.IsNullOrEmpty(description) && tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.Overview))
                            {
                                description = tmdbMatch.Overview;
                            }
                            
                            hybridFilms.Add(new HybridContent
                            {
                                Title = cb01.Title,
                                Description = description,
                                CB01Url = cb01.Url,
                                PosterUrl = posterUrl,
                                BackdropUrl = backdropUrl,
                                HasStreamingLink = true,
                                ContentType = "movie",
                                Year = contentYear,
                                Rating = tmdbMatch?.VoteAverage ?? 0
                            });
                        }
                        
                        if (hybridFilms.Any())
                        {
                            // SOSTITUISCI SOLO LA RIGA NUOVI FILM (NON TUTTA LA HOME)
                            await ReplaceRowContentAndPagination("NewMovies", hybridFilms);
                            DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Nuovi Film {currentYear} Pag {pageNumber}: {hybridFilms.Count} film caricati");
                        }
                    }
                    
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                    return;
                }
                
                // 📺 LOGICA SPECIALE PER NUOVE SERIE TV ANNO CORRENTE
                if (category == "NewSeries")
                {
                    int currentYear = DateTime.Now.Year;
                    DebugWindow.AddDebugMessage($"🔄 [PAGINAZIONE] Nuove Serie TV {currentYear} - Caricamento pagina {pageNumber}");
                    
                    // Carica SOLO SERIE TV dell'anno corrente da CB01 (metodo dedicato)
                    var currentYearSeries = await cb01Scraper.GetSeriesByYear(currentYear, pageNumber, 20);
                    
                    if (currentYearSeries.Any())
                    {
                        // Converti in HybridContent con TMDb
                        var tmdbManager = new TMDbManager();
                        var hybridSeries = new List<HybridContent>();
                        var seenUrls = new HashSet<string>();
                        
                        foreach (var cb01 in currentYearSeries.Take(20))
                        {
                            // Pulisci titolo
                            string cleanTitle = System.Net.WebUtility.HtmlDecode(cb01.Title);
                            cleanTitle = Regex.Replace(cleanTitle, @"\s*[-–—]\s*\d+[×x]\d+.*$", "", RegexOptions.IgnoreCase);
                            cleanTitle = Regex.Replace(cleanTitle, @"\s*[-–—]\s*Stagione.*$", "", RegexOptions.IgnoreCase);
                            cleanTitle = Regex.Replace(cleanTitle, @"\s*[-–—]\s*COMPLETA.*$", "", RegexOptions.IgnoreCase);
                            cleanTitle = cleanTitle.Trim();
                            
                            // Cerca su TMDb (priorità Serie TV)
                            var tmdbResults = await tmdbManager.SearchMultiContent(cleanTitle);
                            var tmdbMatch = tmdbResults.FirstOrDefault(r => r.ContentType == "Serie TV" && !string.IsNullOrEmpty(r.PosterPath));
                            if (tmdbMatch == null)
                            {
                                tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                            }
                            
                            // Estrai anno
                            string contentYear = currentYear.ToString();
                            if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.ReleaseDate) && tmdbMatch.ReleaseDate.Length >= 4)
                            {
                                contentYear = tmdbMatch.ReleaseDate.Substring(0, 4);
                            }
                            
                            // Verifica anno
                            if (contentYear != currentYear.ToString())
                            {
                                continue;
                            }
                            
                            // Deduplica
                            if (seenUrls.Contains(cb01.Url))
                            {
                                continue;
                            }
                            seenUrls.Add(cb01.Url);
                            
                            // Immagini
                            string posterUrl = "";
                            string backdropUrl = "";
                            
                            if (tmdbMatch != null)
                            {
                                if (!string.IsNullOrEmpty(tmdbMatch.PosterPath))
                                    posterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                                if (!string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                                    backdropUrl = $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}";
                            }
                            
                            if (string.IsNullOrEmpty(posterUrl) && !string.IsNullOrEmpty(cb01.Thumbnail))
                                posterUrl = cb01.Thumbnail;
                            if (string.IsNullOrEmpty(backdropUrl) && !string.IsNullOrEmpty(cb01.Thumbnail))
                                backdropUrl = cb01.Thumbnail;
                            
                            if (string.IsNullOrEmpty(posterUrl))
                                posterUrl = "https://via.placeholder.com/500x750/1a1a1a/e50914?text=" + Uri.EscapeDataString(cb01.Title);
                            if (string.IsNullOrEmpty(backdropUrl))
                                backdropUrl = "https://via.placeholder.com/1280x720/1a1a1a/e50914?text=" + Uri.EscapeDataString(cb01.Title);
                            
                            // Descrizione
                            string description = cb01.Description;
                            if (string.IsNullOrEmpty(description) && tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.Overview))
                            {
                                description = tmdbMatch.Overview;
                            }
                            
                            hybridSeries.Add(new HybridContent
                            {
                                Title = cb01.Title,
                                Description = description,
                                CB01Url = cb01.Url,
                                PosterUrl = posterUrl,
                                BackdropUrl = backdropUrl,
                                HasStreamingLink = true,
                                ContentType = "tv",
                                Year = contentYear,
                                Rating = tmdbMatch?.VoteAverage ?? 0
                            });
                        }
                        
                        if (hybridSeries.Any())
                        {
                            // SOSTITUISCI SOLO LA RIGA NUOVE SERIE TV (NON TUTTA LA HOME)
                            await ReplaceRowContentAndPagination("NewSeries", hybridSeries);
                            DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Nuove Serie TV {currentYear} Pag {pageNumber}: {hybridSeries.Count} serie caricate");
                        }
                    }
                    
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                    return;
                }
                
                List<CB01Content> cb01Results;
                
                // 🏆 LOGICA SPECIALE PER TOP RATED
                if (category == "TopRated")
                {
                    DebugWindow.AddDebugMessage($"🔄 [PAGINAZIONE] TopRated - Caricamento pagina {pageNumber}");
                    
                    // ⚠️ CB01 TOP RATED NON HA PAGINAZIONE REALE - USA SEMPRE PAGINA 1
                    if (pageNumber > 1)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [TopRated] CB01 non ha pagina {pageNumber} - TopRated ha solo 1 pagina");
                        return; // Non fare nulla se si cerca di andare oltre pagina 1
                    }
                    
                    var topRatedMovies = await cb01Scraper.GetTopRatedMovies(15, 1); // Sempre pagina 1
                    var topRatedSeries = await cb01Scraper.GetTopRatedSeries(15, 1); // Sempre pagina 1
                    
                    // ALTERNA Film e Serie TV (Film, Serie, Film, Serie, ...)
                    cb01Results = new List<CB01Content>();
                    int maxCount = Math.Max(topRatedMovies.Count, topRatedSeries.Count);
                    
                    for (int i = 0; i < maxCount; i++)
                    {
                        if (i < topRatedMovies.Count)
                            cb01Results.Add(topRatedMovies[i]);
                        
                        if (i < topRatedSeries.Count)
                            cb01Results.Add(topRatedSeries[i]);
                    }
                }
                else
                {
                    // Determina tipo per URL CB01
                    string cb01Type = category == "Film" ? "movies" : category == "Serie" ? "series" : "all";
                    
                    // Carica pagina normale
                    cb01Results = await cb01Scraper.GetMoviesByPage(pageNumber, cb01Type);
                }
                
                if (cb01Results.Any())
                {
                    // Converti in HybridContent CON IMMAGINI TMDB (LOGICA COMPLETA COME TOP RATED)
                    var tmdbManager = new TMDbManager();
                    var hybridContent = new List<HybridContent>();
                    
                    foreach (var cb01 in cb01Results.Take(20))
                    {
                        try
                        {
                            var isSeries = cb01.Source.Contains("Serie");
                            
                            // PULISCI TITOLO SERIE TV
                            string cleanTitle = cb01.Title;
                            cleanTitle = System.Net.WebUtility.HtmlDecode(cleanTitle);
                            cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*\d+[×x]\d+.*$", "").Trim();
                            cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*Stagione\s+\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                            cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*COMPLETA.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                            cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*$", "").Trim();
                            
                            // Cerca su TMDb
                            var tmdbResults = await tmdbManager.SearchMultiContent(cleanTitle);
                            var tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                            
                            // FALLBACK: Ricerca inglese se non trova
                            if (tmdbMatch == null)
                            {
                                var englishResults = await tmdbManager.SearchMultiContent(cleanTitle, "en-US");
                                tmdbMatch = englishResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                            }
                            
                            // DESCRIZIONE: TMDb → CB01
                            string description = "";
                            if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.Overview))
                                description = tmdbMatch.Overview;
                            else if (!string.IsNullOrEmpty(cb01.Description))
                                description = cb01.Description;
                            
                            // IMMAGINI: TMDb → CB01 → Placeholder
                            string posterUrl = "";
                            string backdropUrl = "";
                            
                            if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.PosterPath))
                            {
                                posterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                                backdropUrl = !string.IsNullOrEmpty(tmdbMatch.BackdropPath) 
                                    ? $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}" 
                                    : posterUrl;
                            }
                            else if (!string.IsNullOrEmpty(cb01.Thumbnail))
                            {
                                posterUrl = cb01.Thumbnail;
                                backdropUrl = cb01.Thumbnail;
                            }
                            else
                            {
                                posterUrl = "https://via.placeholder.com/500x750/1a1a1a/e50914?text=" + Uri.EscapeDataString(cleanTitle);
                                backdropUrl = "https://via.placeholder.com/1280x720/1a1a1a/e50914?text=" + Uri.EscapeDataString(cleanTitle);
                            }
                            
                            // ✅ VERIFICA COMPLETEZZA: Nascondi se mancano sia immagine che descrizione
                            bool hasValidImage = !posterUrl.Contains("placeholder");
                            bool hasDescription = !string.IsNullOrEmpty(description);
                            
                            if (hasValidImage || hasDescription)
                            {
                                hybridContent.Add(new HybridContent
                                {
                                    Title = cb01.Title,
                                    Description = description,
                                    CB01Url = cb01.Url,
                                    HasStreamingLink = true,
                                    ContentType = isSeries ? "tv" : "movie",
                                    PosterUrl = posterUrl,
                                    BackdropUrl = backdropUrl,
                                    Year = tmdbMatch?.ReleaseDate?.Length >= 4 ? tmdbMatch.ReleaseDate.Substring(0, 4) : "",
                                    Rating = tmdbMatch?.VoteAverage ?? 0
                                });
                                DebugWindow.AddDebugMessage($"✅ [Pag {pageNumber}] {cb01.Title} → Img: {(posterUrl.Contains("tmdb") ? "TMDb" : posterUrl.Contains("cb01") ? "CB01" : "Placeholder")}");
                            }
                            else
                            {
                                DebugWindow.AddDebugMessage($"⚠️ [Pag {pageNumber}] {cb01.Title} → NASCOSTO (nessuna immagine né descrizione)");
                            }
                        }
                        catch (Exception ex)
                        {
                            DebugWindow.AddDebugMessage($"❌ [Pag {pageNumber}] Errore processing {cb01.Title}: {ex.Message}");
                        }
                    }
                    
                    // SOSTITUISCI CARD E RICOSTRUISCI PAGINAZIONE
                    await ReplaceRowContentAndPagination(category, hybridContent);
                    
                    mainWindow?.ShowNotification($"✅ Pagina {pageNumber} caricata", NotificationType.Success);
                }
                else
                {
                    mainWindow?.ShowNotification($"⚠️ Nessun contenuto in questa pagina", NotificationType.Warning);
                }
                
                LoadingOverlay.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore vai a pagina: {ex.Message}");
            }
        }
        
        // 📄 CAMBIA PAGINA (NUOVO SISTEMA)
        private async Task ChangePage(string category, int direction)
        {
            try
            {
                LoadingOverlay.Visibility = Visibility.Visible;
                
                // Aggiorna numero pagina
                switch (category)
                {
                    case "Film":
                        currentFilmPage = Math.Max(1, currentFilmPage + direction);
                        break;
                    case "Serie":
                        currentSeriePage = Math.Max(1, currentSeriePage + direction);
                        break;
                    case "Home":
                        currentHomePage = Math.Max(1, currentHomePage + direction);
                        break;
                }
                
                int page = GetCurrentPage(category);
                DebugWindow.AddDebugMessage($"📄 [TWEEST 3] Cambio pagina {category}: {page}");
                
                // Determina tipo per URL CB01
                string cb01Type = category == "Film" ? "movies" : category == "Serie" ? "series" : "all";
                
                // Carica nuova pagina
                var cb01Results = await cb01Scraper.GetMoviesByPage(page, cb01Type);
                
                if (cb01Results.Any())
                {
                    // Converti in HybridContent CON IMMAGINI TMDB (LOGICA COMPLETA COME TOP RATED)
                    var tmdbManager = new TMDbManager();
                    var hybridContent = new List<HybridContent>();
                    
                    foreach (var cb01 in cb01Results.Take(20))
                    {
                        try
                        {
                            var isSeries = cb01.Source.Contains("Serie");
                            
                            // PULISCI TITOLO SERIE TV
                            string cleanTitle = cb01.Title;
                            cleanTitle = System.Net.WebUtility.HtmlDecode(cleanTitle);
                            cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*\d+[×x]\d+.*$", "").Trim();
                            cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*Stagione\s+\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                            cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*COMPLETA.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                            cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*$", "").Trim();
                            
                            // Cerca su TMDb
                            var tmdbResults = await tmdbManager.SearchMultiContent(cleanTitle);
                            var tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                            
                            // FALLBACK: Ricerca inglese se non trova
                            if (tmdbMatch == null)
                            {
                                var englishResults = await tmdbManager.SearchMultiContent(cleanTitle, "en-US");
                                tmdbMatch = englishResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                            }
                            
                            // DESCRIZIONE: TMDb → CB01
                            string description = "";
                            if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.Overview))
                                description = tmdbMatch.Overview;
                            else if (!string.IsNullOrEmpty(cb01.Description))
                                description = cb01.Description;
                            
                            // IMMAGINI: TMDb → CB01 → Placeholder
                            string posterUrl = "";
                            string backdropUrl = "";
                            
                            if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.PosterPath))
                            {
                                posterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                                backdropUrl = !string.IsNullOrEmpty(tmdbMatch.BackdropPath) 
                                    ? $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}" 
                                    : posterUrl;
                            }
                            else if (!string.IsNullOrEmpty(cb01.Thumbnail))
                            {
                                posterUrl = cb01.Thumbnail;
                                backdropUrl = cb01.Thumbnail;
                            }
                            else
                            {
                                posterUrl = "https://via.placeholder.com/500x750/1a1a1a/e50914?text=" + Uri.EscapeDataString(cleanTitle);
                                backdropUrl = "https://via.placeholder.com/1280x720/1a1a1a/e50914?text=" + Uri.EscapeDataString(cleanTitle);
                            }
                            
                            // ✅ VERIFICA COMPLETEZZA: Nascondi se mancano sia immagine che descrizione
                            bool hasValidImage = !posterUrl.Contains("placeholder");
                            bool hasDescription = !string.IsNullOrEmpty(description);
                            
                            if (hasValidImage || hasDescription)
                            {
                                hybridContent.Add(new HybridContent
                                {
                                    Title = cb01.Title,
                                    Description = description,
                                    CB01Url = cb01.Url,
                                    HasStreamingLink = true,
                                    ContentType = isSeries ? "tv" : "movie",
                                    PosterUrl = posterUrl,
                                    BackdropUrl = backdropUrl,
                                    Year = tmdbMatch?.ReleaseDate?.Length >= 4 ? tmdbMatch.ReleaseDate.Substring(0, 4) : "",
                                    Rating = tmdbMatch?.VoteAverage ?? 0
                                });
                                DebugWindow.AddDebugMessage($"✅ [Pag {page}] {cb01.Title} → Img: {(posterUrl.Contains("tmdb") ? "TMDb" : posterUrl.Contains("cb01") ? "CB01" : "Placeholder")}");
                            }
                            else
                            {
                                DebugWindow.AddDebugMessage($"⚠️ [Pag {page}] {cb01.Title} → NASCOSTO (nessuna immagine né descrizione)");
                            }
                        }
                        catch (Exception ex)
                        {
                            DebugWindow.AddDebugMessage($"❌ [Pag {page}] Errore processing {cb01.Title}: {ex.Message}");
                        }
                    }
                    
                    // SOSTITUISCI CARD INVECE DI AGGIUNGERE
                    await ReplaceRowContent(category, hybridContent);
                    
                    mainWindow?.ShowNotification($"✅ Pagina {page} caricata", NotificationType.Success);
                }
                else
                {
                    // Torna indietro se non ci sono risultati
                    switch (category)
                    {
                        case "Film": currentFilmPage = Math.Max(1, currentFilmPage - direction); break;
                        case "Serie": currentSeriePage = Math.Max(1, currentSeriePage - direction); break;
                        case "Home": currentHomePage = Math.Max(1, currentHomePage - direction); break;
                    }
                    mainWindow?.ShowNotification($"⚠️ Nessun contenuto in questa pagina", NotificationType.Warning);
                }
                
                LoadingOverlay.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore cambio pagina: {ex.Message}");
            }
        }
        
        // 🔄 SOSTITUISCI CONTENUTO RIGA E PAGINAZIONE
        private async Task ReplaceRowContentAndPagination(string category, List<HybridContent> newContent)
        {
            // Determina il pattern di ricerca per il titolo
            string searchPattern = category switch
            {
                "Film" => "Film Popolari",
                "Serie" => "Serie TV del Momento",
                "TopRated" => "Top Rated",
                "Home" => "Home",
                "NewMovies" => "Nuovi Film",
                "NewSeries" => "Nuove Serie TV",
                _ => category
            };
            
            DebugWindow.AddDebugMessage($"🔍 [TWEEST 3] Ricerca riga con pattern: '{searchPattern}'");
            
            // Trova la riga corrispondente
            foreach (var child in ContentRows.Children)
            {
                if (child is StackPanel rowContainer)
                {
                    // Trova l'header per identificare la categoria
                    var header = rowContainer.Children.OfType<Grid>().FirstOrDefault();
                    if (header != null)
                    {
                        var titleBlock = header.Children.OfType<TextBlock>().FirstOrDefault();
                        if (titleBlock != null && titleBlock.Text.Contains(searchPattern))
                        {
                            DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Match! Sostituisco contenuto e paginazione...");
                            
                            // RICOSTRUISCI PAGINAZIONE
                            var paginationPanel = header.Children.OfType<StackPanel>().FirstOrDefault();
                            if (paginationPanel != null)
                            {
                                paginationPanel.Children.Clear();
                                
                                int currentPage = GetCurrentPage(category);
                                int maxPages = 999;
                                
                                // Freccia sinistra ◀
                                var btnPrev = new Button
                                {
                                    Content = "◀",
                                    Background = currentPage > 1 ? new SolidColorBrush(Color.FromArgb(100, 229, 9, 20)) : Brushes.Gray,
                                    Foreground = Brushes.White,
                                    BorderThickness = new Thickness(1),
                                    BorderBrush = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                                    Padding = new Thickness(8, 5, 8, 5),
                                    FontSize = 14,
                                    Cursor = currentPage > 1 ? Cursors.Hand : Cursors.Arrow,
                                    Margin = new Thickness(0, 0, 5, 0),
                                    IsEnabled = currentPage > 1
                                };
                                btnPrev.Click += async (s, e) => await GoToPage(category, currentPage - 1);
                                paginationPanel.Children.Add(btnPrev);
                                
                                // Numeri pagina
                                int startPage = Math.Max(1, currentPage - 2);
                                int endPage = Math.Min(maxPages, currentPage + 2);
                                
                                if (startPage > 1)
                                {
                                    AddPageButton(paginationPanel, category, 1, currentPage);
                                    if (startPage > 2)
                                    {
                                        paginationPanel.Children.Add(new TextBlock
                                        {
                                            Text = "...",
                                            Foreground = Brushes.White,
                                            FontSize = 14,
                                            VerticalAlignment = VerticalAlignment.Center,
                                            Margin = new Thickness(5, 0, 5, 0)
                                        });
                                    }
                                }
                                
                                for (int i = startPage; i <= endPage; i++)
                                {
                                    AddPageButton(paginationPanel, category, i, currentPage);
                                }
                                
                                if (endPage < maxPages)
                                {
                                    if (endPage < maxPages - 1)
                                    {
                                        paginationPanel.Children.Add(new TextBlock
                                        {
                                            Text = "...",
                                            Foreground = Brushes.White,
                                            FontSize = 14,
                                            VerticalAlignment = VerticalAlignment.Center,
                                            Margin = new Thickness(5, 0, 5, 0)
                                        });
                                    }
                                    AddPageButton(paginationPanel, category, maxPages, currentPage);
                                }
                                
                                // Freccia destra ▶
                                var btnNext = new Button
                                {
                                    Content = "▶",
                                    Background = new SolidColorBrush(Color.FromArgb(100, 229, 9, 20)),
                                    Foreground = Brushes.White,
                                    BorderThickness = new Thickness(1),
                                    BorderBrush = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                                    Padding = new Thickness(8, 5, 8, 5),
                                    FontSize = 14,
                                    Cursor = Cursors.Hand,
                                    Margin = new Thickness(5, 0, 0, 0)
                                };
                                btnNext.Click += async (s, e) => await GoToPage(category, currentPage + 1);
                                paginationPanel.Children.Add(btnNext);
                                
                                DebugWindow.AddDebugMessage($"🔢 [TWEEST 3] Paginazione ricostruita: Pagina {currentPage}");
                            }
                            
                            // SOSTITUISCI CARD
                            // Trova il grid container (è il secondo figlio dopo l'header)
                            if (rowContainer.Children.Count > 1)
                            {
                                var gridContainer = rowContainer.Children[1] as Grid;
                                if (gridContainer != null)
                                {
                                    var scrollViewer = gridContainer.Children.OfType<ScrollViewer>().FirstOrDefault();
                                    if (scrollViewer?.Content is StackPanel cardsPanel)
                                    {
                                        cardsPanel.Children.Clear();
                                        DebugWindow.AddDebugMessage($"🗑️ [TWEEST 3] Card vecchie rimosse");
                                        
                                        foreach (var content in newContent)
                                        {
                                            var card = CreateNetflixCard(content);
                                            cardsPanel.Children.Add(card);
                                        }
                                        DebugWindow.AddDebugMessage($"➕ [TWEEST 3] Aggiunte {newContent.Count} nuove card");
                                        
                                        DebugWindow.AddDebugMessage($"🔄 [TWEEST 3] Sostituito contenuto riga {category}");
                                        return;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            
            DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] ERRORE: Riga '{searchPattern}' non trovata!");
        }
        
        // 🔄 SOSTITUISCI CONTENUTO RIGA (invece di aggiungere)
        private async Task ReplaceRowContent(string category, List<HybridContent> newContent)
        {
            // Determina il pattern di ricerca per il titolo
            string searchPattern = category switch
            {
                "Film" => "Film Popolari",
                "Serie" => "Serie TV del Momento",
                "TopRated" => "Top Rated",
                "Home" => "Home",
                _ => category
            };
            
            DebugWindow.AddDebugMessage($"🔍 [TWEEST 3] Ricerca riga con pattern: '{searchPattern}'");
            
            // Trova la riga corrispondente
            foreach (var child in ContentRows.Children)
            {
                if (child is StackPanel rowContainer)
                {
                    // Trova l'header per identificare la categoria
                    var header = rowContainer.Children.OfType<Grid>().FirstOrDefault();
                    if (header != null)
                    {
                        var titleBlock = header.Children.OfType<TextBlock>().FirstOrDefault();
                        if (titleBlock != null)
                        {
                            DebugWindow.AddDebugMessage($"📋 [TWEEST 3] Riga trovata: '{titleBlock.Text}'");
                            
                            if (titleBlock.Text.Contains(searchPattern))
                            {
                                DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Match! Sostituisco contenuto...");
                                
                                // Trova il grid container con le card
                                var gridContainer = rowContainer.Children.OfType<Grid>().FirstOrDefault();
                                if (gridContainer != null)
                                {
                                    var scrollViewer = gridContainer.Children.OfType<ScrollViewer>().FirstOrDefault();
                                    if (scrollViewer?.Content is StackPanel cardsPanel)
                                    {
                                        // SOSTITUISCI LE CARD
                                        cardsPanel.Children.Clear();
                                        DebugWindow.AddDebugMessage($"🗑️ [TWEEST 3] Card vecchie rimosse");
                                        
                                        foreach (var content in newContent)
                                        {
                                            var card = CreateNetflixCard(content);
                                            cardsPanel.Children.Add(card);
                                        }
                                        DebugWindow.AddDebugMessage($"➕ [TWEEST 3] Aggiunte {newContent.Count} nuove card");
                                        
                                        // Aggiorna numeratore pagina nell'header
                                        var paginationPanel = header.Children.OfType<StackPanel>().FirstOrDefault();
                                        if (paginationPanel != null)
                                        {
                                            var pageNumber = paginationPanel.Children.OfType<TextBlock>().FirstOrDefault();
                                            if (pageNumber != null)
                                            {
                                                pageNumber.Text = $"Pagina {GetCurrentPage(category)}";
                                                DebugWindow.AddDebugMessage($"🔢 [TWEEST 3] Numeratore aggiornato: Pagina {GetCurrentPage(category)}");
                                            }
                                        }
                                        
                                        DebugWindow.AddDebugMessage($"🔄 [TWEEST 3] Sostituito contenuto riga {category}");
                                        return;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            
            DebugWindow.AddDebugMessage($"⚠️ [TWEEST 3] ERRORE: Riga '{searchPattern}' non trovata!");
        }

        // 💾 SALVA VISTI DI RECENTE (OBSOLETO - Mantenuto per compatibilità)
        private void SaveRecentlyWatched()
        {
            // Reindirizza al nuovo metodo
            SaveRecentlyObserved();
        }
        
        // 🔧 PULIZIA TITOLI DUPLICATI E DEDUPLICAZIONE ALL'AVVIO (TUTTE LE LISTE)
        private void CleanupDuplicatedTitles()
        {
            try
            {
                int cleanedCount = 0;
                int deduplicatedCount = 0;
                
                // 1️⃣ PULIZIA CONTINUA A GUARDARE (watchProgress)
                foreach (var item in watchProgress)
                {
                    if (item.ContentType == "tv" && !string.IsNullOrEmpty(item.Title))
                    {
                        string originalTitle = item.Title;
                        string cleanedTitle = CleanSeriesTitle(originalTitle);
                        
                        // Aggiungi SOLO l'ultimo episodio guardato
                        cleanedTitle = $"{cleanedTitle} - S{item.CurrentSeason}E{item.CurrentEpisode}";
                        
                        if (originalTitle != cleanedTitle)
                        {
                            item.Title = cleanedTitle;
                            cleanedCount++;
                            DebugWindow.AddDebugMessage($"🔧 [Cleanup WatchProgress] '{originalTitle}' → '{cleanedTitle}'");
                        }
                    }
                }
                
                // 2️⃣ PULIZIA GUARDATI (actuallyWatched)
                foreach (var item in actuallyWatched)
                {
                    if (item.ContentType == "tv" && !string.IsNullOrEmpty(item.Title))
                    {
                        string originalTitle = item.Title;
                        string cleanedTitle = CleanSeriesTitle(originalTitle);
                        
                        if (originalTitle != cleanedTitle)
                        {
                            item.Title = cleanedTitle;
                            cleanedCount++;
                            DebugWindow.AddDebugMessage($"🔧 [Cleanup Guardati] '{originalTitle}' → '{cleanedTitle}'");
                        }
                    }
                }
                
                // 3️⃣ PULIZIA OSSERVATI DI RECENTE (recentlyObserved)
                foreach (var item in recentlyObserved)
                {
                    if (item.ContentType == "tv" && !string.IsNullOrEmpty(item.Title))
                    {
                        string originalTitle = item.Title;
                        string cleanedTitle = CleanSeriesTitle(originalTitle);
                        
                        if (originalTitle != cleanedTitle)
                        {
                            item.Title = cleanedTitle;
                            cleanedCount++;
                            DebugWindow.AddDebugMessage($"🔧 [Cleanup Osservati] '{originalTitle}' → '{cleanedTitle}'");
                        }
                    }
                }
                
                // 4️⃣ PULIZIA PREFERITI (favoriteContent)
                foreach (var item in favoriteContent)
                {
                    if (item.ContentType == "tv" && !string.IsNullOrEmpty(item.Title))
                    {
                        string originalTitle = item.Title;
                        string cleanedTitle = CleanSeriesTitle(originalTitle);
                        
                        if (originalTitle != cleanedTitle)
                        {
                            item.Title = cleanedTitle;
                            cleanedCount++;
                            DebugWindow.AddDebugMessage($"🔧 [Cleanup Preferiti] '{originalTitle}' → '{cleanedTitle}'");
                        }
                    }
                }
                
                // 🔧 DEDUPLICAZIONE: Rimuovi contenuti duplicati dalle liste
                
                // DEDUPLICAZIONE OSSERVATI
                var originalObservedCount = recentlyObserved.Count;
                recentlyObserved = DeduplicateList(recentlyObserved);
                deduplicatedCount += originalObservedCount - recentlyObserved.Count;
                
                // DEDUPLICAZIONE GUARDATI
                var originalWatchedCount = actuallyWatched.Count;
                actuallyWatched = DeduplicateList(actuallyWatched);
                deduplicatedCount += originalWatchedCount - actuallyWatched.Count;
                
                // DEDUPLICAZIONE PREFERITI
                var originalFavoritesCount = favoriteContent.Count;
                favoriteContent = DeduplicateList(favoriteContent);
                deduplicatedCount += originalFavoritesCount - favoriteContent.Count;
                
                if (cleanedCount > 0 || deduplicatedCount > 0)
                {
                    // Salva TUTTE le modifiche
                    WatchProgressManager.SaveProgress(watchProgress);
                    SaveActuallyWatched();
                    SaveRecentlyObserved();
                    SaveFavorites();
                    DebugWindow.AddDebugMessage($"✅ [Cleanup] Puliti {cleanedCount} titoli, rimossi {deduplicatedCount} duplicati in TUTTE le liste e salvati");
                }
                else
                {
                    DebugWindow.AddDebugMessage($"✅ [Cleanup] Nessun titolo duplicato o duplicato trovato");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Cleanup] Errore pulizia titoli: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 🔧 DEDUPLICAZIONE: Rimuovi duplicati da lista HybridContent
        /// </summary>
        private List<HybridContent> DeduplicateList(List<HybridContent> items)
        {
            var uniqueItems = new List<HybridContent>();
            var seenTitles = new HashSet<string>();
            var seenUrls = new HashSet<string>();
            
            foreach (var item in items)
            {
                var normalizedTitle = NormalizeTitle(item.Title);
                
                // Controlla se è già presente per URL o titolo
                bool isDuplicate = false;
                
                if (!string.IsNullOrEmpty(item.CB01Url) && seenUrls.Contains(item.CB01Url))
                {
                    isDuplicate = true;
                    DebugWindow.AddDebugMessage($"🗑️ [Dedup] Rimosso duplicato per URL: '{item.Title}' (URL: {item.CB01Url})");
                }
                else if (seenTitles.Contains(normalizedTitle))
                {
                    isDuplicate = true;
                    DebugWindow.AddDebugMessage($"🗑️ [Dedup] Rimosso duplicato per titolo: '{item.Title}' (normalizzato: {normalizedTitle})");
                }
                
                if (!isDuplicate)
                {
                    uniqueItems.Add(item);
                    if (!string.IsNullOrEmpty(item.CB01Url))
                        seenUrls.Add(item.CB01Url);
                    seenTitles.Add(normalizedTitle);
                }
            }
            
            return uniqueItems;
        }
        
        // 🧹 HELPER: Pulisce titolo serie TV da episodi duplicati
        private string CleanSeriesTitle(string title)
        {
            // Rimuovi TUTTI i pattern episodio concatenati
            string cleaned = System.Text.RegularExpressions.Regex.Replace(title, @"\s*-\s*S\d+E\d+", "");
            cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"\s*-\s*\d+×\d+", "");
            cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"\s*-\s*Stagione\s+\d+", "");
            cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"\s*-\s*COMPLETA", "");
            cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"\s*-\s*\[.*?\]", ""); // Rimuovi [HD], [ITA], etc.
            
            return cleaned.Trim();
        }
        
        // 📂 CARICA OSSERVATI DI RECENTE (apertura dialog)
        private async Task LoadRecentlyObserved()
        {
            try
            {
                if (File.Exists(RECENTLY_OBSERVED_FILE))
                {
                    var json = File.ReadAllText(RECENTLY_OBSERVED_FILE);
                    var loaded = System.Text.Json.JsonSerializer.Deserialize<List<HybridContent>>(json);
                    
                    if (loaded != null && loaded.Any())
                    {
                        // RIMUOVI TITOLI "IN ARRIVO" (senza CB01Url o HasStreamingLink = false)
                        var validObserved = loaded.Where(c => 
                            !string.IsNullOrEmpty(c.CB01Url) && c.HasStreamingLink).ToList();
                        
                        int removedCount = loaded.Count - validObserved.Count;
                        if (removedCount > 0)
                        {
                            DebugWindow.AddDebugMessage($"🗑️ [TWEEST 3] Rimossi {removedCount} titoli 'In Arrivo' da osservati");
                        }
                        
                        recentlyObserved = validObserved;
                        DebugWindow.AddDebugMessage($"📂 [TWEEST 3] Caricati {recentlyObserved.Count} osservati di recente");
                        
                        // AGGIORNA DOMINIO CB01 NEI OSSERVATI
                        var currentDomain = CB01Config.GetDominio();
                        foreach (var content in recentlyObserved)
                        {
                            if (content.CB01Url.Contains("cb01net.website"))
                            {
                                content.CB01Url = content.CB01Url.Replace("cb01net.website", currentDomain.Replace("https://", "").Replace("http://", ""));
                                DebugWindow.AddDebugMessage($"🔄 [TWEEST 3] Aggiornato dominio per: {content.Title}");
                            }
                        }
                        
                        // RICARICA IMMAGINI TMDB PER CONTENUTI SENZA IMMAGINI
                        var tmdbManager = new TMDbManager();
                        bool updated = false;
                        
                        for (int i = 0; i < recentlyObserved.Count; i++)
                        {
                            var content = recentlyObserved[i];
                            
                            // Se mancano immagini o sono placeholder, cerca su TMDb
                            if (string.IsNullOrEmpty(content.PosterUrl) || 
                                content.PosterUrl.Contains("placeholder") ||
                                string.IsNullOrEmpty(content.BackdropUrl) ||
                                content.BackdropUrl.Contains("placeholder"))
                            {
                                // PULISCI TITOLO PER RICERCA TMDB
                                string cleanTitle = System.Net.WebUtility.HtmlDecode(content.Title);
                                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*\d+[×x]\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*Stagione.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*COMPLETA.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                                cleanTitle = cleanTitle.Trim();
                                
                                var tmdbResults = await tmdbManager.SearchMultiContent(cleanTitle);
                                var tmdbMatch = tmdbResults.FirstOrDefault();
                                
                                if (tmdbMatch != null)
                                {
                                    if (!string.IsNullOrEmpty(tmdbMatch.PosterPath))
                                        content.PosterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                                    if (!string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                                        content.BackdropUrl = $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}";
                                    
                                    if (string.IsNullOrEmpty(content.Description) && !string.IsNullOrEmpty(tmdbMatch.Overview))
                                        content.Description = tmdbMatch.Overview;
                                    
                                    updated = true;
                                    DebugWindow.AddDebugMessage($"🖼️ [TWEEST 3] Aggiornate immagini TMDb per: {content.Title}");
                                }
                            }
                        }
                        
                        // Salva se ci sono stati aggiornamenti
                        if (updated)
                        {
                            SaveRecentlyObserved();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore caricamento osservati: {ex.Message}");
            }
        }
        
        // 📂 CARICA GUARDATI (streaming effettivo)
        private async Task LoadActuallyWatched()
        {
            try
            {
                if (File.Exists(ACTUALLY_WATCHED_FILE))
                {
                    var json = File.ReadAllText(ACTUALLY_WATCHED_FILE);
                    var loaded = System.Text.Json.JsonSerializer.Deserialize<List<HybridContent>>(json);
                    
                    if (loaded != null && loaded.Any())
                    {
                        actuallyWatched = loaded;
                        DebugWindow.AddDebugMessage($"📂 [TWEEST 3] Caricati {actuallyWatched.Count} guardati");
                        
                        // AGGIORNA DOMINIO CB01
                        var currentDomain = CB01Config.GetDominio();
                        foreach (var content in actuallyWatched)
                        {
                            if (content.CB01Url.Contains("cb01net.website"))
                            {
                                content.CB01Url = content.CB01Url.Replace("cb01net.website", currentDomain.Replace("https://", "").Replace("http://", ""));
                            }
                        }
                        
                        // RICARICA IMMAGINI TMDB SE NECESSARIO
                        var tmdbManager = new TMDbManager();
                        bool updated = false;
                        
                        for (int i = 0; i < actuallyWatched.Count; i++)
                        {
                            var content = actuallyWatched[i];
                            
                            if (string.IsNullOrEmpty(content.PosterUrl) || content.PosterUrl.Contains("placeholder"))
                            {
                                string cleanTitle = System.Net.WebUtility.HtmlDecode(content.Title);
                                cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[-–—]\s*\d+[×x]\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                                cleanTitle = cleanTitle.Trim();
                                
                                var tmdbResults = await tmdbManager.SearchMultiContent(cleanTitle);
                                var tmdbMatch = tmdbResults.FirstOrDefault();
                                
                                if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.PosterPath))
                                {
                                    content.PosterUrl = $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}";
                                    if (!string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                                        content.BackdropUrl = $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}";
                                    updated = true;
                                }
                            }
                        }
                        
                        if (updated)
                        {
                            SaveActuallyWatched();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore caricamento guardati: {ex.Message}");
            }
        }
        
        // 💾 SALVA OSSERVATI DI RECENTE
        private void SaveRecentlyObserved()
        {
            try
            {
                var directory = Path.GetDirectoryName(RECENTLY_OBSERVED_FILE);
                if (!Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory!);
                }
                
                var json = System.Text.Json.JsonSerializer.Serialize(recentlyObserved, new System.Text.Json.JsonSerializerOptions
                {
                    WriteIndented = true
                });
                
                File.WriteAllText(RECENTLY_OBSERVED_FILE, json);
                DebugWindow.AddDebugMessage($"💾 [TWEEST 3] Salvati {recentlyObserved.Count} osservati");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore salvataggio osservati: {ex.Message}");
            }
        }
        
        // 💾 SALVA GUARDATI
        private void SaveActuallyWatched()
        {
            try
            {
                var directory = Path.GetDirectoryName(ACTUALLY_WATCHED_FILE);
                if (!Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory!);
                }
                
                var json = System.Text.Json.JsonSerializer.Serialize(actuallyWatched, new System.Text.Json.JsonSerializerOptions
                {
                    WriteIndented = true
                });
                
                File.WriteAllText(ACTUALLY_WATCHED_FILE, json);
                DebugWindow.AddDebugMessage($"💾 [TWEEST 3] Salvati {actuallyWatched.Count} guardati");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore salvataggio guardati: {ex.Message}");
            }
        }
        
        // 💾 SALVA CONSIGLIATI
        private void SaveRecommended()
        {
            try
            {
                var directory = Path.GetDirectoryName(RECOMMENDED_FILE);
                if (!Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory!);
                }
                
                var json = System.Text.Json.JsonSerializer.Serialize(recommendedContent, new System.Text.Json.JsonSerializerOptions
                {
                    WriteIndented = true
                });
                
                File.WriteAllText(RECOMMENDED_FILE, json);
                DebugWindow.AddDebugMessage($"💾 [TWEEST 3] Salvati {recommendedContent.Count} consigliati");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore salvataggio consigliati: {ex.Message}");
            }
        }
        
        // 📂 CARICA PREFERITI
        private async Task LoadFavorites()
        {
            try
            {
                if (File.Exists(FAVORITES_FILE))
                {
                    var json = File.ReadAllText(FAVORITES_FILE);
                    var loaded = System.Text.Json.JsonSerializer.Deserialize<List<HybridContent>>(json);
                    
                    if (loaded != null && loaded.Any())
                    {
                        favoriteContent = loaded;
                        DebugWindow.AddDebugMessage($"📂 [TWEEST 3] Caricati {favoriteContent.Count} preferiti");
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore caricamento preferiti: {ex.Message}");
            }
        }
        
        // 💾 SALVA PREFERITI
        private void SaveFavorites()
        {
            try
            {
                var directory = Path.GetDirectoryName(FAVORITES_FILE);
                if (!Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory!);
                }
                
                var json = System.Text.Json.JsonSerializer.Serialize(favoriteContent, new System.Text.Json.JsonSerializerOptions
                {
                    WriteIndented = true
                });
                
                File.WriteAllText(FAVORITES_FILE, json);
                DebugWindow.AddDebugMessage($"💾 [TWEEST 3] Salvati {favoriteContent.Count} preferiti");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore salvataggio preferiti: {ex.Message}");
            }
        }
        
        // 🔄 AGGIORNA O CREA RIGA PREFERITI IN TEMPO REALE
        private async Task UpdateOrCreateFavoritesRow()
        {
            try
            {
                await Dispatcher.InvokeAsync(async () =>
                {
                    if (!favoriteContent.Any())
                    {
                        // NESSUN PREFERITO: Rimuovi riga se esiste
                        DebugWindow.AddDebugMessage("🗑️ [Preferiti] Lista vuota, rimuovo riga se esiste");
                        
                        StackPanel targetRow = null;
                        foreach (var child in ContentRows.Children)
                        {
                            if (child is StackPanel sp)
                            {
                                var headerGrid = sp.Children.OfType<Grid>().FirstOrDefault();
                                if (headerGrid != null)
                                {
                                    var titleBlock = headerGrid.Children.OfType<TextBlock>().FirstOrDefault();
                                    if (titleBlock != null && titleBlock.Text == "❤️ I Miei Preferiti")
                                    {
                                        targetRow = sp;
                                        break;
                                    }
                                }
                            }
                        }
                        
                        if (targetRow != null)
                        {
                            ContentRows.Children.Remove(targetRow);
                            DebugWindow.AddDebugMessage("✅ [Preferiti] Riga rimossa");
                        }
                        
                        return;
                    }
                    
                    // VERIFICA SE LA RIGA ESISTE
                    bool rowExists = false;
                    foreach (var child in ContentRows.Children)
                    {
                        if (child is StackPanel sp)
                        {
                            var headerGrid = sp.Children.OfType<Grid>().FirstOrDefault();
                            if (headerGrid != null)
                            {
                                var titleBlock = headerGrid.Children.OfType<TextBlock>().FirstOrDefault();
                                if (titleBlock != null && titleBlock.Text == "❤️ I Miei Preferiti")
                                {
                                    rowExists = true;
                                    break;
                                }
                            }
                        }
                    }
                    
                    if (rowExists)
                    {
                        // RIGA ESISTE: Aggiorna solo le card
                        DebugWindow.AddDebugMessage($"🔄 [Preferiti] Aggiorno riga esistente con {favoriteContent.Count} card");
                        await UpdateRowCards("❤️ I Miei Preferiti", favoriteContent.Take(50).ToList());
                    }
                    else
                    {
                        // RIGA NON ESISTE: Creala nella posizione corretta (dopo "Continua a guardare")
                        DebugWindow.AddDebugMessage($"➕ [Preferiti] Creo nuova riga con {favoriteContent.Count} card");
                        
                        // Trova l'indice della riga "Continua a guardare"
                        int insertIndex = 0;
                        for (int i = 0; i < ContentRows.Children.Count; i++)
                        {
                            if (ContentRows.Children[i] is StackPanel sp)
                            {
                                var headerGrid = sp.Children.OfType<Grid>().FirstOrDefault();
                                if (headerGrid != null)
                                {
                                    var titleBlock = headerGrid.Children.OfType<TextBlock>().FirstOrDefault();
                                    if (titleBlock != null && titleBlock.Text.Contains("Continua a guardare"))
                                    {
                                        insertIndex = i + 1; // Dopo "Continua a guardare"
                                        break;
                                    }
                                }
                            }
                        }
                        
                        // Crea la riga
                        var favoritesRow = await CreateNetflixRowElement("❤️ I Miei Preferiti", favoriteContent.Take(50).ToList());
                        
                        // Inserisci nella posizione corretta
                        if (insertIndex > 0 && insertIndex <= ContentRows.Children.Count)
                        {
                            ContentRows.Children.Insert(insertIndex, favoritesRow);
                            DebugWindow.AddDebugMessage($"✅ [Preferiti] Riga creata in posizione {insertIndex}");
                        }
                        else
                        {
                            ContentRows.Children.Add(favoritesRow);
                            DebugWindow.AddDebugMessage($"✅ [Preferiti] Riga creata in fondo");
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Preferiti] Errore aggiornamento riga: {ex.Message}");
            }
        }
        
        // ⭐ AGGIUNGI/RIMUOVI DAI PREFERITI (TOGGLE)
        private async void BtnDialogFavorite_Click(object sender, RoutedEventArgs e)
        {
            if (currentDialogContent == null) return;
            
            try
            {
                // Verifica se è già nei preferiti
                var existing = favoriteContent.FirstOrDefault(f => 
                    f.CB01Url == currentDialogContent.CB01Url ||
                    f.Title.Equals(currentDialogContent.Title, StringComparison.OrdinalIgnoreCase));
                
                if (existing != null)
                {
                    // RIMUOVI DAI PREFERITI
                    favoriteContent.Remove(existing);
                    TxtFavoriteStar.Text = "☆"; // Stella vuota
                    DebugWindow.AddDebugMessage($"💔 [Preferiti] Rimosso: {currentDialogContent.Title}");
                    mainWindow?.ShowNotification($"💔 Rimosso dai preferiti", NotificationType.Success);
                }
                else
                {
                    // AGGIUNGI AI PREFERITI (con verifica completezza)
                    // Il contenuto dal dialog è SEMPRE completo (immagini + descrizione)
                    favoriteContent.Insert(0, currentDialogContent);
                    
                    // Limita a 50
                    if (favoriteContent.Count > 50)
                    {
                        favoriteContent = favoriteContent.Take(50).ToList();
                    }
                    
                    TxtFavoriteStar.Text = "★"; // Stella piena
                    DebugWindow.AddDebugMessage($"❤️ [Preferiti] Aggiunto: {currentDialogContent.Title}");
                    mainWindow?.ShowNotification($"❤️ Aggiunto ai preferiti", NotificationType.Success);
                }
                
                // Salva preferiti
                SaveFavorites();
                
                // AGGIORNA O CREA RIGA PREFERITI IN TEMPO REALE
                await UpdateOrCreateFavoritesRow();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Preferiti] Errore toggle: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore gestione preferiti", NotificationType.Error);
            }
        }
        
        // 🔄 AGGIORNA IMMAGINI HD PER CONTENUTI SALVATI
        private void UpdateSavedContentImages(List<HybridContent> freshContent)
        {
            try
            {
                int updatedCount = 0;
                
                // Aggiorna OSSERVATI DI RECENTE
                foreach (var saved in recentlyObserved)
                {
                    var fresh = freshContent.FirstOrDefault(f => 
                        f.Title.Equals(saved.Title, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrEmpty(f.CB01Url) && !string.IsNullOrEmpty(saved.CB01Url) && 
                         f.CB01Url.Equals(saved.CB01Url, StringComparison.OrdinalIgnoreCase)));
                    
                    if (fresh != null && !string.IsNullOrEmpty(fresh.PosterUrl) && fresh.PosterUrl.Contains("tmdb"))
                    {
                        saved.PosterUrl = fresh.PosterUrl;
                        saved.BackdropUrl = fresh.BackdropUrl;
                        saved.Description = fresh.Description; // ✅ AGGIORNA DESCRIZIONE!
                        saved.Rating = fresh.Rating; // ✅ AGGIORNA RATING!
                        updatedCount++;
                        DebugWindow.AddDebugMessage($"🖼️ [Update] {saved.Title} → Immagine HD + Descrizione aggiornata");
                    }
                }
                
                // Aggiorna GUARDATI
                foreach (var saved in actuallyWatched)
                {
                    var fresh = freshContent.FirstOrDefault(f => 
                        f.Title.Equals(saved.Title, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrEmpty(f.CB01Url) && !string.IsNullOrEmpty(saved.CB01Url) && 
                         f.CB01Url.Equals(saved.CB01Url, StringComparison.OrdinalIgnoreCase)));
                    
                    if (fresh != null && !string.IsNullOrEmpty(fresh.PosterUrl) && fresh.PosterUrl.Contains("tmdb"))
                    {
                        saved.PosterUrl = fresh.PosterUrl;
                        saved.BackdropUrl = fresh.BackdropUrl;
                        saved.Description = fresh.Description; // ✅ AGGIORNA DESCRIZIONE!
                        saved.Rating = fresh.Rating; // ✅ AGGIORNA RATING!
                        updatedCount++;
                    }
                }
                
                // Aggiorna CONTINUA A GUARDARE (watchProgress non ha immagini, usa HybridContent)
                // Le immagini vengono prese da recentlyObserved/actuallyWatched quando si crea la card
                
                if (updatedCount > 0)
                {
                    DebugWindow.AddDebugMessage($"✅ [Update] Aggiornate {updatedCount} immagini HD nei contenuti salvati");
                    
                    // Salva le modifiche
                    SaveRecentlyObserved();
                    SaveActuallyWatched();
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [Update] Errore aggiornamento immagini: {ex.Message}");
            }
        }
        
        // 📂 CARICA CONSIGLIATI SALVATI
        private async Task LoadRecommended()
        {
            try
            {
                if (File.Exists(RECOMMENDED_FILE))
                {
                    var json = File.ReadAllText(RECOMMENDED_FILE);
                    var loaded = System.Text.Json.JsonSerializer.Deserialize<List<HybridContent>>(json);
                    
                    if (loaded != null && loaded.Any())
                    {
                        recommendedContent = loaded;
                        DebugWindow.AddDebugMessage($"📂 [TWEEST 3] Caricati {recommendedContent.Count} consigliati");
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore caricamento consigliati: {ex.Message}");
            }
        }

        // 🧹 CLEANUP
        public void Cleanup()
        {
            // Salva prima di chiudere
            SaveRecentlyWatched();
            SaveRecommended();
            
            heroTimer?.Stop();
            heroTimer = null;
        }
        
        // 🔧 NORMALIZZA TITOLO per confronto duplicati
        private string NormalizeTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return "";
            
            // Decodifica HTML entities
            string normalized = System.Net.WebUtility.HtmlDecode(title);
            
            // Rimuovi info episodi: "3×03", "1×05", "S01E05", etc.
            normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\s*[-–—]\s*\d+[×xX]\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\s*[-–—]\s*S\d+E\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            
            // Rimuovi info stagioni: "Stagione 4", "Season 2", etc.
            normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\s*[-–—]\s*(Stagione|Season)\s*\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            
            // Rimuovi "COMPLETA", "ITA", "SUB-ITA", "[HD]", etc.
            normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\s*[-–—]\s*(COMPLETA|ITA|SUB-ITA|HD|4K).*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\[(HD|4K|ITA|SUB-ITA)\]", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            
            // Rimuovi spazi multipli e trim
            normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\s+", " ").Trim();
            
            // Lowercase per confronto case-insensitive
            return normalized.ToLowerInvariant();
        }
        
        // ⚙️ GESTORI OPZIONI
        private void BtnOpzioni_Click(object sender, RoutedEventArgs e)
        {
            OpzioniPopup.IsOpen = !OpzioniPopup.IsOpen;
        }
        
        private void BtnImpostazioni_Click(object sender, RoutedEventArgs e)
        {
            OpzioniPopup.IsOpen = false;
            ShowSettingsDialog();
        }
        
        // 🎬 DIALOG STREAMING DISABILITATO - GUIDA ATTIVAZIONE
        private void ShowStreamingDisabledDialog()
        {
            var dialog = new Window
            {
                Title = "Streaming Esterno Disabilitato",
                Width = 550,
                Height = 480,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = mainWindow,
                Background = new SolidColorBrush(Color.FromRgb(26, 26, 26)),
                ResizeMode = ResizeMode.NoResize
            };
            
            var mainGrid = new Grid { Margin = new Thickness(25) };
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            
            // ========== TITOLO ==========
            var title = new TextBlock
            {
                Text = "🎬 Streaming Esterno Disabilitato",
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                Margin = new Thickness(0, 0, 0, 20),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Grid.SetRow(title, 0);
            mainGrid.Children.Add(title);
            
            // ========== CONTENUTO ==========
            var contentStack = new StackPanel();
            Grid.SetRow(contentStack, 1);
            
            var warningIcon = new TextBlock
            {
                Text = "⚠",
                FontSize = 52,
                Foreground = new SolidColorBrush(Color.FromRgb(255, 193, 7)), // Giallo/Arancione
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 15)
            };
            contentStack.Children.Add(warningIcon);
            
            var description = new TextBlock
            {
                Text = "Lo streaming da fonti esterne è attualmente disabilitato.\n\n" +
                       "Per guardare film e serie TV, devi abilitare lo streaming esterno.\n" +
                       "Questa funzione utilizza siti di terze parti per lo streaming dei contenuti.",
                FontSize = 14,
                Foreground = new SolidColorBrush(Color.FromRgb(200, 200, 200)),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 20)
            };
            contentStack.Children.Add(description);
            
            // Guida
            var guideTitle = new TextBlock
            {
                Text = "📖 Come abilitare lo streaming:",
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0, 200, 100)),
                Margin = new Thickness(0, 0, 0, 10)
            };
            contentStack.Children.Add(guideTitle);
            
            var guideSteps = new TextBlock
            {
                Text = "1. Guarda in alto nella barra del titolo\n" +
                       "2. Trova il toggle \"🎬 Streaming: OFF\"\n" +
                       "3. Clicca sul toggle per attivarlo (diventerà verde)\n" +
                       "4. Ora puoi riprodurre i contenuti!",
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(180, 180, 180)),
                Margin = new Thickness(20, 0, 0, 20),
                LineHeight = 22
            };
            contentStack.Children.Add(guideSteps);
            
            var disclaimer = new TextBlock
            {
                Text = "⚠ Disclaimer: L'utente è responsabile dell'uso che fa di questa funzione.",
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(255, 193, 7)),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                FontStyle = FontStyles.Italic
            };
            contentStack.Children.Add(disclaimer);
            
            mainGrid.Children.Add(contentStack);
            
            // ========== PULSANTE CHIUDI ==========
            var closeButton = new Button
            {
                Content = "Ho capito",
                Width = 150,
                Height = 40,
                Margin = new Thickness(0, 25, 0, 0),
                Background = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                Foreground = Brushes.White,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            closeButton.Click += (s, ev) => dialog.Close();
            Grid.SetRow(closeButton, 2);
            mainGrid.Children.Add(closeButton);
            
            dialog.Content = mainGrid;
            dialog.ShowDialog();
        }
        
        // 🛡️ DIALOG GUIDA MIXDROP POPUPKILLER
        private void ShowMixdropPopupKillerGuide()
        {
            // Non mostrare se l'utente ha scelto di non vedere più
            if (Properties.Settings.Default.DontShowMixdropGuideAgain)
                return;
            
            var dialog = new Window
            {
                Title = "Guida Mixdrop - PopupKiller",
                Width = 580,
                Height = 480,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = mainWindow,
                Background = new SolidColorBrush(Color.FromRgb(26, 26, 26)),
                ResizeMode = ResizeMode.NoResize
            };
            
            var mainGrid = new Grid { Margin = new Thickness(25) };
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            
            // ========== TITOLO ==========
            var title = new TextBlock
            {
                Text = "🛡️ Guida Mixdrop - PopupKiller",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                Margin = new Thickness(0, 0, 0, 15),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Grid.SetRow(title, 0);
            mainGrid.Children.Add(title);
            
            // ========== CONTENUTO ==========
            var contentStack = new StackPanel();
            Grid.SetRow(contentStack, 1);
            
            var infoIcon = new TextBlock
            {
                Text = "ℹ",
                FontSize = 44,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 180, 255)), // Blu info
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10)
            };
            contentStack.Children.Add(infoIcon);
            
            var description = new TextBlock
            {
                Text = "Mixdrop richiede una gestione speciale dei popup per funzionare correttamente.\n\n" +
                       "⚠️ IMPORTANTE: Per attivare il fullscreen su Mixdrop, il PopupKiller deve essere DISABILITATO durante l'avvio del video.",
                FontSize = 14,
                Foreground = new SolidColorBrush(Color.FromRgb(200, 200, 200)),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 15)
            };
            contentStack.Children.Add(description);
            
            // Guida
            var guideTitle = new TextBlock
            {
                Text = "📖 Come usare Mixdrop senza pubblicità:",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0, 200, 100)),
                Margin = new Thickness(0, 0, 0, 8)
            };
            contentStack.Children.Add(guideTitle);
            
            var guideSteps = new TextBlock
            {
                Text = "1. Avvia il video con PopupKiller OFF (default)\n" +
                       "2. Attiva il fullscreen cliccando sul video\n" +
                       "3. Ora puoi ABILITARE il PopupKiller dalla barra in alto\n" +
                       "4. Il video continuerà a funzionare senza popup!\n\n" +
                       "💡 Il toggle \"🛡️ PopupKiller\" appare nella barra del titolo\n" +
                       "   quando sei in modalità fullscreen con Mixdrop.",
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(180, 180, 180)),
                Margin = new Thickness(15, 0, 0, 15),
                LineHeight = 20
            };
            contentStack.Children.Add(guideSteps);
            
            var tip = new TextBlock
            {
                Text = "💡 Suggerimento: Chiudi manualmente eventuali popup che si aprono prima di attivare il fullscreen.",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 180, 255)),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                FontStyle = FontStyles.Italic
            };
            contentStack.Children.Add(tip);
            
            mainGrid.Children.Add(contentStack);
            
            // ========== CHECKBOX NON MOSTRARE PIÙ ==========
            var dontShowCheckbox = new CheckBox
            {
                Content = "Non mostrare più questa guida",
                Foreground = new SolidColorBrush(Color.FromRgb(150, 150, 150)),
                FontSize = 12,
                Margin = new Thickness(0, 10, 0, 15),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Grid.SetRow(dontShowCheckbox, 2);
            mainGrid.Children.Add(dontShowCheckbox);
            
            // ========== PULSANTE CHIUDI ==========
            var closeButton = new Button
            {
                Content = "Ho capito",
                Width = 150,
                Height = 40,
                Margin = new Thickness(0, 15, 0, 0),
                Background = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                Foreground = Brushes.White,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            closeButton.Click += (s, ev) => 
            {
                if (dontShowCheckbox.IsChecked == true)
                {
                    Properties.Settings.Default.DontShowMixdropGuideAgain = true;
                    Properties.Settings.Default.Save();
                    DebugWindow.AddDebugMessage("🛡️ [Mixdrop Guide] Utente ha scelto di non mostrare più la guida");
                }
                dialog.Close();
            };
            Grid.SetRow(closeButton, 3);
            mainGrid.Children.Add(closeButton);
            
            dialog.Content = mainGrid;
            dialog.ShowDialog();
        }
        
        // ⚙️ DIALOG IMPOSTAZIONI GENERALI
        private void ShowSettingsDialog()
        {
            var dialog = new Window
            {
                Title = "Impostazioni TWEEST",
                Width = 600,
                Height = 400,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = mainWindow,
                Background = new SolidColorBrush(Color.FromRgb(26, 26, 26)),
                ResizeMode = ResizeMode.NoResize
            };
            
            var mainGrid = new Grid { Margin = new Thickness(20) };
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            
            // ========== TITOLO ==========
            var title = new TextBlock
            {
                Text = "⚙️ Impostazioni",
                FontSize = 24,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 0, 20)
            };
            Grid.SetRow(title, 0);
            mainGrid.Children.Add(title);
            
            // ========== CONTENUTO SCROLLABILE ==========
            var scrollViewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(0, 0, 0, 20)
            };
            Grid.SetRow(scrollViewer, 1);
            
            var contentStack = new StackPanel();
            
            // ========== SEZIONE CACHE ==========
            var cacheSection = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(35, 35, 35)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(15),
                Margin = new Thickness(0, 0, 0, 15)
            };
            
            var cacheStack = new StackPanel();
            
            // Titolo sezione
            var cacheSectionTitle = new TextBlock
            {
                Text = "🗑️ Cache e Dati",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 0, 10)
            };
            cacheStack.Children.Add(cacheSectionTitle);
            
            // Descrizione
            var cacheDescription = new TextBlock
            {
                Text = "Gestisci i dati di navigazione salvati localmente",
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(180, 180, 180)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 15)
            };
            cacheStack.Children.Add(cacheDescription);
            
            // Pulsante Resetta Cache
            var btnResetCache = new Button
            {
                Content = "🗑️ Resetta Cache Navigazione",
                Height = 40,
                Background = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                Foreground = Brushes.White,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            
            // Template con hover scuro per pulsante rosso
            var resetTemplate = new ControlTemplate(typeof(Button));
            var resetFactory = new FrameworkElementFactory(typeof(Border));
            resetFactory.Name = "border";
            resetFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            resetFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            var resetContent = new FrameworkElementFactory(typeof(ContentPresenter));
            resetContent.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            resetContent.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            resetFactory.AppendChild(resetContent);
            resetTemplate.VisualTree = resetFactory;
            
            // Trigger hover per pulsante rosso (più scuro)
            var resetHoverTrigger = new System.Windows.Trigger { Property = Button.IsMouseOverProperty, Value = true };
            resetHoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(180, 7, 15)), "border"));
            resetTemplate.Triggers.Add(resetHoverTrigger);
            
            // Trigger pressed per pulsante rosso (ancora più scuro)
            var resetPressedTrigger = new System.Windows.Trigger { Property = Button.IsPressedProperty, Value = true };
            resetPressedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(150, 5, 12)), "border"));
            resetTemplate.Triggers.Add(resetPressedTrigger);
            
            btnResetCache.Template = resetTemplate;
            
            btnResetCache.Click += (s, e) =>
            {
                var result = MessageBox.Show(
                    "Sei sicuro di voler resettare la cache di navigazione?\n\n" +
                    "Verranno rimossi:\n" +
                    "• Osservati di recente\n" +
                    "• Guardati\n" +
                    "• Continua a guardare\n" +
                    "• Consigliati\n\n" +
                    "Questa operazione non può essere annullata.",
                    "Conferma Reset Cache",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );
                
                if (result == MessageBoxResult.Yes)
                {
                    ResetNavigationCache();
                    MessageBox.Show(
                        "✅ Cache resettata con successo!\n\nLa pagina verrà ricaricata.",
                        "Reset Completato",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                    dialog.Close();
                    
                    // Ricarica la pagina
                    ContentRows.Children.Clear();
                    LoadingOverlay.Visibility = Visibility.Visible;
                    _ = LoadCB01Content();
                }
            };
            
            cacheStack.Children.Add(btnResetCache);
            cacheSection.Child = cacheStack;
            contentStack.Children.Add(cacheSection);
            
            // ========== SEZIONE INFO E VERSIONE ==========
            var infoSection = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(35, 35, 35)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(15),
                Margin = new Thickness(0, 0, 0, 15)
            };
            
            var infoStack = new StackPanel();
            
            // Titolo sezione
            var infoSectionTitle = new TextBlock
            {
                Text = "ℹ️ Informazioni",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 0, 10)
            };
            infoStack.Children.Add(infoSectionTitle);
            
            // Nome app e versione
            var appNameVersion = new TextBlock
            {
                Text = "SKY Emulator - TWEEST 3",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(0, 122, 255)),
                Margin = new Thickness(0, 0, 0, 5)
            };
            infoStack.Children.Add(appNameVersion);
            
            var versionText = new TextBlock
            {
                Text = "Versione 3.0.0 - CB01 Netflix-Style",
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(180, 180, 180)),
                Margin = new Thickness(0, 0, 0, 15)
            };
            infoStack.Children.Add(versionText);
            
            // Disclaimer
            var disclaimerTitle = new TextBlock
            {
                Text = "⚠️ Disclaimer",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(255, 193, 7)),
                Margin = new Thickness(0, 0, 0, 8)
            };
            infoStack.Children.Add(disclaimerTitle);
            
            var disclaimerText = new TextBlock
            {
                Text = "Questa applicazione è fornita esclusivamente a scopo educativo e dimostrativo. " +
                       "L'utente è responsabile dell'uso che ne fa e deve rispettare le leggi sul copyright " +
                       "e i termini di servizio dei contenuti visualizzati. Gli sviluppatori non sono " +
                       "responsabili per eventuali violazioni o usi impropri dell'applicazione.",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(180, 180, 180)),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 18,
                Margin = new Thickness(0, 0, 0, 15)
            };
            infoStack.Children.Add(disclaimerText);
            
            // Copyright
            var copyrightText = new TextBlock
            {
                Text = "© 2025 SKY Emulator. Tutti i diritti riservati.",
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(140, 140, 140)),
                FontStyle = FontStyles.Italic,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            infoStack.Children.Add(copyrightText);
            
            infoSection.Child = infoStack;
            contentStack.Children.Add(infoSection);
            
            scrollViewer.Content = contentStack;
            mainGrid.Children.Add(scrollViewer);
            
            // ========== PULSANTE CHIUDI ==========
            var btnClose = new Button
            {
                Content = "Chiudi",
                Height = 40,
                Width = 120,
                Background = new SolidColorBrush(Color.FromRgb(60, 60, 60)),
                Foreground = Brushes.White,
                FontSize = 14,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            
            // Template con hover scuro per pulsante grigio
            var closeTemplate = new ControlTemplate(typeof(Button));
            var closeFactory = new FrameworkElementFactory(typeof(Border));
            closeFactory.Name = "border";
            closeFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            closeFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            var closeContent = new FrameworkElementFactory(typeof(ContentPresenter));
            closeContent.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            closeContent.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            closeFactory.AppendChild(closeContent);
            closeTemplate.VisualTree = closeFactory;
            
            // Trigger hover per pulsante grigio (più scuro)
            var closeHoverTrigger = new System.Windows.Trigger { Property = Button.IsMouseOverProperty, Value = true };
            closeHoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(40, 40, 40)), "border"));
            closeTemplate.Triggers.Add(closeHoverTrigger);
            
            // Trigger pressed per pulsante grigio (ancora più scuro)
            var closePressedTrigger = new System.Windows.Trigger { Property = Button.IsPressedProperty, Value = true };
            closePressedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(30, 30, 30)), "border"));
            closeTemplate.Triggers.Add(closePressedTrigger);
            
            btnClose.Template = closeTemplate;
            
            btnClose.Click += (s, e) => dialog.Close();
            Grid.SetRow(btnClose, 2);
            mainGrid.Children.Add(btnClose);
            
            dialog.Content = mainGrid;
            dialog.ShowDialog();
        }
        
        // 🗑️ RESETTA CACHE NAVIGAZIONE
        private void ResetNavigationCache()
        {
            try
            {
                // Pulisci liste in memoria
                recentlyObserved.Clear();
                actuallyWatched.Clear();
                recommendedContent.Clear();
                watchProgress.Clear();
                
                // Salva file vuoti
                var appDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SKYEmulator");
                Directory.CreateDirectory(appDataPath);
                
                File.WriteAllText(Path.Combine(appDataPath, "tweest3_observed.json"), "[]");
                File.WriteAllText(Path.Combine(appDataPath, "tweest3_watched.json"), "[]");
                File.WriteAllText(Path.Combine(appDataPath, "tweest3_recommended.json"), "[]");
                File.WriteAllText(Path.Combine(appDataPath, "tweest3_progress.json"), "[]");
                
                DebugWindow.AddDebugMessage("✅ [Settings] Cache navigazione resettata");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Settings] Errore reset cache: {ex.Message}");
                MessageBox.Show($"Errore durante il reset della cache:\n{ex.Message}", "Errore", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        private void BtnDominioCB01_Click(object sender, RoutedEventArgs e)
        {
            OpzioniPopup.IsOpen = false;
            ShowDominioCB01Dialog();
        }
        
        // 🔍 VERIFICA AUTOMATICA DOMINIO CB01 ALL'AVVIO
        private async Task<bool> VerifyAndUpdateCB01DomainAsync()
        {
            try
            {
                DebugWindow.AddDebugMessage("🔍 [DomainCheck] Avvio verifica automatica dominio CB01...");
                
                var result = await CB01DomainChecker.CheckAndDetectNewDomainAsync();
                
                // CASO 1: Dominio raggiungibile e nessun cambio
                if (result.IsReachable && !result.HasNewDomain)
                {
                    DebugWindow.AddDebugMessage($"✅ [DomainCheck] Dominio OK: {result.OriginalDomain}");
                    
                    // Se serve DNS resolve, applicalo automaticamente
                    if (result.RequiresDnsResolve && !string.IsNullOrEmpty(result.ResolvedIp))
                    {
                        DebugWindow.AddDebugMessage($"🔧 [DomainCheck] Auto-applicazione DNS: {result.ResolvedIp}");
                        await CB01Config.AutoResolveIpAsync();
                        mainWindow?.ShowNotification($"✅ DNS auto-risolto: {result.ResolvedIp}", NotificationType.Success);
                    }
                    
                    return true;
                }
                
                // CASO 2: Nuovo dominio rilevato tramite redirect
                if (result.HasNewDomain)
                {
                    DebugWindow.AddDebugMessage($"🆕 [DomainCheck] Nuovo dominio rilevato: {result.NewDomainDetected}");
                    
                    // Mostra dialog per confermare aggiornamento automatico
                    var dialogResult = ShowNewDomainDetectedDialog(result.OriginalDomain, result.NewDomainDetected!);
                    
                    if (dialogResult == true)
                    {
                        // Applica nuovo dominio
                        var applied = await CB01DomainChecker.ApplyNewDomainAsync(result.NewDomainDetected!);
                        if (applied)
                        {
                            mainWindow?.ShowNotification($"✅ Dominio aggiornato: {result.NewDomainDetected}", NotificationType.Success);
                            DebugWindow.AddDebugMessage($"✅ [DomainCheck] Dominio aggiornato con successo");
                        }
                    }
                    
                    return true;
                }
                
                // CASO 3: Dominio non raggiungibile - mostra dialog fallback
                if (!result.IsReachable)
                {
                    DebugWindow.AddDebugMessage($"❌ [DomainCheck] Dominio non raggiungibile: {result.OriginalDomain}");
                    
                    // Mostra dialog con opzioni fallback
                    var fallbackResult = ShowDomainUnreachableDialog(result);
                    
                    return fallbackResult;
                }
                
                return true;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [DomainCheck] Errore verifica: {ex.Message}");
                // In caso di errore, procedi comunque
                return true;
            }
        }
        
        // 🆕 DIALOG: Nuovo dominio CB01 rilevato
        private bool? ShowNewDomainDetectedDialog(string oldDomain, string newDomain)
        {
            var dialog = new Window
            {
                Title = "Nuovo Dominio CB01 Rilevato",
                Width = 550,
                Height = 320,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = mainWindow,
                Background = new SolidColorBrush(Color.FromRgb(26, 26, 26)),
                ResizeMode = ResizeMode.NoResize
            };
            
            var mainGrid = new Grid { Margin = new Thickness(25) };
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            
            // Icona e titolo
            var headerStack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 20) };
            var icon = new TextBlock
            {
                Text = "🔄",
                FontSize = 36,
                Margin = new Thickness(0, 0, 15, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var title = new TextBlock
            {
                Text = "Nuovo Dominio CB01 Rilevato!",
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(76, 175, 80)),
                VerticalAlignment = VerticalAlignment.Center
            };
            headerStack.Children.Add(icon);
            headerStack.Children.Add(title);
            Grid.SetRow(headerStack, 0);
            mainGrid.Children.Add(headerStack);
            
            // Contenuto
            var contentStack = new StackPanel();
            Grid.SetRow(contentStack, 1);
            
            var oldDomainText = new TextBlock
            {
                Text = $"Dominio attuale: {oldDomain}",
                FontSize = 14,
                Foreground = new SolidColorBrush(Color.FromRgb(180, 180, 180)),
                Margin = new Thickness(0, 0, 0, 8)
            };
            contentStack.Children.Add(oldDomainText);
            
            var newDomainText = new TextBlock
            {
                Text = $"Nuovo dominio: {newDomain}",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(76, 175, 80)),
                Margin = new Thickness(0, 0, 0, 15)
            };
            contentStack.Children.Add(newDomainText);
            
            var infoText = new TextBlock
            {
                Text = "CB01 ha cambiato dominio. Vuoi aggiornare automaticamente?\n\n" +
                       "L'aggiornamento include:\n" +
                       "• Salvataggio nuovo dominio\n" +
                       "• Auto-risoluzione DNS\n" +
                       "• Aggiornamento URL contenuti salvati",
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(200, 200, 200)),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 20
            };
            contentStack.Children.Add(infoText);
            mainGrid.Children.Add(contentStack);
            
            // Pulsanti
            var buttonPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 20, 0, 0)
            };
            Grid.SetRow(buttonPanel, 2);
            
            bool? dialogResult = null;
            
            var btnUpdate = new Button
            {
                Content = "✅ Aggiorna Automaticamente",
                Width = 200,
                Height = 40,
                Background = new SolidColorBrush(Color.FromRgb(76, 175, 80)),
                Foreground = Brushes.White,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 10, 0)
            };
            btnUpdate.Click += (s, e) => { dialogResult = true; dialog.Close(); };
            
            var btnManual = new Button
            {
                Content = "⚙️ Configura Manualmente",
                Width = 180,
                Height = 40,
                Background = new SolidColorBrush(Color.FromRgb(60, 60, 60)),
                Foreground = Brushes.White,
                FontSize = 14,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            btnManual.Click += (s, e) => { dialogResult = false; dialog.Close(); ShowDominioCB01Dialog(); };
            
            buttonPanel.Children.Add(btnUpdate);
            buttonPanel.Children.Add(btnManual);
            mainGrid.Children.Add(buttonPanel);
            
            dialog.Content = mainGrid;
            dialog.ShowDialog();
            
            return dialogResult;
        }
        
        // ❌ DIALOG: Dominio CB01 non raggiungibile
        private bool ShowDomainUnreachableDialog(DomainCheckResult result)
        {
            var dialog = new Window
            {
                Title = "CB01 Non Raggiungibile",
                Width = 600,
                Height = 420,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = mainWindow,
                Background = new SolidColorBrush(Color.FromRgb(26, 26, 26)),
                ResizeMode = ResizeMode.NoResize
            };
            
            var mainGrid = new Grid { Margin = new Thickness(25) };
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            
            // Icona e titolo
            var headerStack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 20) };
            var icon = new TextBlock
            {
                Text = "⚠️",
                FontSize = 36,
                Margin = new Thickness(0, 0, 15, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var title = new TextBlock
            {
                Text = "CB01 Non Raggiungibile",
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(255, 193, 7)),
                VerticalAlignment = VerticalAlignment.Center
            };
            headerStack.Children.Add(icon);
            headerStack.Children.Add(title);
            Grid.SetRow(headerStack, 0);
            mainGrid.Children.Add(headerStack);
            
            // Contenuto
            var contentStack = new StackPanel();
            Grid.SetRow(contentStack, 1);
            
            var currentDomainText = new TextBlock
            {
                Text = $"Dominio attuale: {result.OriginalDomain}",
                FontSize = 14,
                Foreground = new SolidColorBrush(Color.FromRgb(255, 100, 100)),
                Margin = new Thickness(0, 0, 0, 15)
            };
            contentStack.Children.Add(currentDomainText);
            
            var infoText = new TextBlock
            {
                Text = "Il dominio CB01 attuale non è raggiungibile.\n\n" +
                       "Possibili cause:\n" +
                       "• Il dominio è stato oscurato dal provider\n" +
                       "• CB01 ha cambiato dominio\n" +
                       "• Problemi di connessione temporanei\n\n" +
                       "Opzioni disponibili:",
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(200, 200, 200)),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 20,
                Margin = new Thickness(0, 0, 0, 15)
            };
            contentStack.Children.Add(infoText);
            
            // Opzione fallback se disponibile
            if (result.HasAlternative)
            {
                var altBorder = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(40, 76, 175, 80)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(76, 175, 80)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(15),
                    Margin = new Thickness(0, 0, 0, 10)
                };
                var altText = new TextBlock
                {
                    Text = $"✅ Trovato dominio alternativo funzionante:\n{result.AlternativeDomainFound}",
                    FontSize = 14,
                    Foreground = new SolidColorBrush(Color.FromRgb(150, 255, 150)),
                    TextWrapping = TextWrapping.Wrap
                };
                altBorder.Child = altText;
                contentStack.Children.Add(altBorder);
            }
            
            mainGrid.Children.Add(contentStack);
            
            // Pulsanti
            var buttonPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 15, 0, 0)
            };
            Grid.SetRow(buttonPanel, 2);
            
            bool proceedResult = false;
            
            // Pulsante usa fallback (se disponibile)
            if (result.HasAlternative || result.HasNewDomain)
            {
                var fallbackDomain = result.NewDomainDetected ?? result.AlternativeDomainFound;
                var btnUseFallback = new Button
                {
                    Content = $"🔄 Usa {ExtractDomainHost(fallbackDomain!)}",
                    Height = 40,
                    Padding = new Thickness(20, 0, 20, 0),
                    Background = new SolidColorBrush(Color.FromRgb(76, 175, 80)),
                    Foreground = Brushes.White,
                    FontSize = 14,
                    FontWeight = FontWeights.Bold,
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand,
                    Margin = new Thickness(0, 0, 10, 0)
                };
                btnUseFallback.Click += async (s, e) =>
                {
                    await CB01DomainChecker.ApplyNewDomainAsync(fallbackDomain!);
                    mainWindow?.ShowNotification($"✅ Dominio cambiato: {fallbackDomain}", NotificationType.Success);
                    proceedResult = true;
                    dialog.Close();
                };
                buttonPanel.Children.Add(btnUseFallback);
            }
            
            // Pulsante configura manualmente
            var btnManual = new Button
            {
                Content = "⚙️ Configura Manualmente",
                Height = 40,
                Padding = new Thickness(20, 0, 20, 0),
                Background = new SolidColorBrush(Color.FromRgb(30, 136, 229)),
                Foreground = Brushes.White,
                FontSize = 14,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 10, 0)
            };
            btnManual.Click += (s, e) =>
            {
                dialog.Close();
                ShowDominioCB01Dialog();
                proceedResult = true;
            };
            buttonPanel.Children.Add(btnManual);
            
            // Pulsante prova comunque
            var btnTryAnyway = new Button
            {
                Content = "▶️ Prova Comunque",
                Height = 40,
                Padding = new Thickness(20, 0, 20, 0),
                Background = new SolidColorBrush(Color.FromRgb(60, 60, 60)),
                Foreground = Brushes.White,
                FontSize = 14,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            btnTryAnyway.Click += (s, e) =>
            {
                proceedResult = true;
                dialog.Close();
            };
            buttonPanel.Children.Add(btnTryAnyway);
            
            mainGrid.Children.Add(buttonPanel);
            
            dialog.Content = mainGrid;
            dialog.ShowDialog();
            
            return proceedResult;
        }
        
        // 🔧 Helper: Estrae host da dominio
        private string ExtractDomainHost(string domain)
        {
            try
            {
                return new Uri(domain).Host;
            }
            catch
            {
                return domain.Replace("https://", "").Replace("http://", "").Split('/')[0];
            }
        }
        
        // 🌐 DIALOG DOMINIO CB01 AVANZATO CON AUTO-RESOLVE IP
        private async void ShowDominioCB01Dialog()
        {
            var dialog = new Window
            {
                Title = "Imposta Dominio CB01",
                Width = 650,
                Height = 550,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = mainWindow,
                Background = new SolidColorBrush(Color.FromRgb(26, 26, 26)),
                ResizeMode = ResizeMode.CanResize,
                MinHeight = 550,
                MinWidth = 650
            };
            
            var scrollViewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(20)
            };
            
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Titolo
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Descrizione
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Label Dominio
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // TextBox Dominio
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Spacer
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Label IP
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // TextBox IP + Auto-resolve
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Guida
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Spacer
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Pulsanti
            
            // Titolo
            var title = new TextBlock
            {
                Text = "🌐 Configurazione Dominio CB01",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 0, 15)
            };
            Grid.SetRow(title, 0);
            grid.Children.Add(title);
            
            // ✅ VERIFICA CONFIGURAZIONE ATTIVA
            var ipManuale = CB01Config.GetIpManuale();
            var ipAutoRisolto = CB01Config.GetAutoResolvedIp();
            
            // Determina quale configurazione è in uso
            bool isIpManualeAttivo = !string.IsNullOrEmpty(ipManuale);
            bool isAutoResolveAttivo = string.IsNullOrEmpty(ipManuale) && !string.IsNullOrEmpty(ipAutoRisolto);
            bool isDominioAttivo = string.IsNullOrEmpty(ipManuale) && string.IsNullOrEmpty(ipAutoRisolto);
            
            // ✅ BANNER STATO ATTIVO
            var statusBanner = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(80, 76, 175, 80)), // Verde semi-trasparente
                BorderBrush = new SolidColorBrush(Color.FromRgb(76, 175, 80)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(15, 10, 15, 10),
                Margin = new Thickness(0, 10, 0, 20)
            };
            
            var statusText = new TextBlock
            {
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(200, 255, 200)),
                TextWrapping = TextWrapping.Wrap
            };
            
            if (isIpManualeAttivo)
            {
                statusText.Text = $"✓ Configurazione attiva: IP MANUALE ({ipManuale})";
            }
            else if (isAutoResolveAttivo)
            {
                statusText.Text = $"✓ Configurazione attiva: IP AUTO-RISOLTO ({ipAutoRisolto})\nDominio: {CB01Config.GetDominio()}";
            }
            else
            {
                statusText.Text = $"✓ Configurazione attiva: DOMINIO ({CB01Config.GetDominio()})";
            }
            
            statusBanner.Child = statusText;
            Grid.SetRow(statusBanner, 1);
            grid.Children.Add(statusBanner);
            
            // Label Dominio con indicatore attivo
            var lblDominioPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 8)
            };
            
            var lblDominio = new TextBlock
            {
                Text = "📍 Dominio CB01:",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White
            };
            lblDominioPanel.Children.Add(lblDominio);
            
            if (isDominioAttivo)
            {
                var lblDominioAttivo = new TextBlock
                {
                    Text = " ✓ In uso",
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(76, 175, 80)), // Verde
                    Margin = new Thickness(10, 0, 0, 0)
                };
                lblDominioPanel.Children.Add(lblDominioAttivo);
            }
            
            Grid.SetRow(lblDominioPanel, 2);
            grid.Children.Add(lblDominioPanel);
            
            // TextBox dominio con bordo verde se attivo
            var txtDominio = new TextBox
            {
                FontSize = 16,
                Padding = new Thickness(10),
                Background = new SolidColorBrush(Color.FromRgb(40, 40, 40)),
                Foreground = isDominioAttivo ? new SolidColorBrush(Color.FromRgb(76, 175, 80)) : Brushes.White,
                BorderBrush = isDominioAttivo ? new SolidColorBrush(Color.FromRgb(76, 175, 80)) : new SolidColorBrush(Color.FromRgb(85, 85, 85)),
                BorderThickness = isDominioAttivo ? new Thickness(2) : new Thickness(1),
                Text = CB01Config.GetDominio(),
                Margin = new Thickness(0, 0, 0, 20)
            };
            Grid.SetRow(txtDominio, 3);
            grid.Children.Add(txtDominio);
            
            // Spacer
            var spacer = new Border { Height = 10 };
            Grid.SetRow(spacer, 4);
            grid.Children.Add(spacer);
            
            // Label IP con indicatore attivo
            var lblIpPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 8)
            };
            
            var lblIp = new TextBlock
            {
                Text = "🔧 IP Diretto (opzionale):",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White
            };
            lblIpPanel.Children.Add(lblIp);
            
            if (isIpManualeAttivo)
            {
                var lblIpAttivo = new TextBlock
                {
                    Text = " ✓ In uso (Manuale)",
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(76, 175, 80)), // Verde
                    Margin = new Thickness(10, 0, 0, 0)
                };
                lblIpPanel.Children.Add(lblIpAttivo);
            }
            else if (isAutoResolveAttivo)
            {
                var lblIpAutoAttivo = new TextBlock
                {
                    Text = $" ⚡ Auto-risolto: {ipAutoRisolto}",
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(255, 193, 7)), // Giallo/Oro
                    Margin = new Thickness(10, 0, 0, 0)
                };
                lblIpPanel.Children.Add(lblIpAutoAttivo);
            }
            
            Grid.SetRow(lblIpPanel, 5);
            grid.Children.Add(lblIpPanel);
            
            // Panel IP + Auto-resolve
            var ipPanel = new Grid();
            ipPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ipPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            
            var txtIp = new TextBox
            {
                FontSize = 16,
                Padding = new Thickness(10),
                Background = new SolidColorBrush(Color.FromRgb(40, 40, 40)),
                Foreground = isIpManualeAttivo ? new SolidColorBrush(Color.FromRgb(76, 175, 80)) : Brushes.White,
                BorderBrush = isIpManualeAttivo ? new SolidColorBrush(Color.FromRgb(76, 175, 80)) : new SolidColorBrush(Color.FromRgb(85, 85, 85)),
                BorderThickness = isIpManualeAttivo ? new Thickness(2) : new Thickness(1),
                Text = ipManuale ?? "",
                Margin = new Thickness(0, 0, 10, 0)
            };
            Grid.SetColumn(txtIp, 0);
            ipPanel.Children.Add(txtIp);
            
            var btnAutoResolve = new Button
            {
                Content = "🔍 Auto-Resolve",
                Width = 140,
                Height = 40,
                Background = new SolidColorBrush(Color.FromRgb(30, 136, 229)),
                Foreground = Brushes.White,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            Grid.SetColumn(btnAutoResolve, 1);
            ipPanel.Children.Add(btnAutoResolve);
            
            Grid.SetRow(ipPanel, 6);
            grid.Children.Add(ipPanel);
            
            // Guida
            var guida = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(40, 255, 193, 7)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(255, 193, 7)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(15),
                Margin = new Thickness(0, 15, 0, 0)
            };
            
            var guidaText = new TextBlock
            {
                Text = "💡 GUIDA RAPIDA:\n\n" +
                       "1️⃣ Se il dominio funziona → Lascia IP vuoto\n\n" +
                       "2️⃣ Se il dominio NON si risolve:\n" +
                       "   • Click '🔍 Auto-Resolve' per trovare l'IP automaticamente\n" +
                       "   • Oppure inserisci manualmente l'IP (es: 172.67.164.6)\n\n" +
                       "3️⃣ Per trovare l'IP manualmente:\n" +
                       "   • Apri il browser e vai sul sito CB01\n" +
                       "   • Premi F12 → Network → Ricarica pagina\n" +
                       "   • Guarda 'Remote Address' nella prima richiesta",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(255, 235, 150)),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 18
            };
            guida.Child = guidaText;
            Grid.SetRow(guida, 7);
            grid.Children.Add(guida);
            
            // Auto-resolve handler
            btnAutoResolve.Click += async (s, e) =>
            {
                btnAutoResolve.IsEnabled = false;
                btnAutoResolve.Content = "⏳ Risoluzione...";
                
                try
                {
                    var dominio = txtDominio.Text.Trim();
                    if (string.IsNullOrEmpty(dominio))
                    {
                        MessageBox.Show("Inserisci prima un dominio!", "Errore", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    
                    mainWindow?.ShowNotification("🔍 Risoluzione IP in corso...", NotificationType.Loading);
                    
                    var ip = await DnsResolver.ResolveIpAsync(dominio);
                    
                    if (!string.IsNullOrEmpty(ip))
                    {
                        txtIp.Text = ip;
                        mainWindow?.ShowNotification($"✅ IP risolto: {ip}", NotificationType.Success);
                        MessageBox.Show($"IP risolto con successo!\n\n{ip}", "Successo", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        mainWindow?.ShowNotification("❌ Impossibile risolvere IP", NotificationType.Error);
                        MessageBox.Show("Impossibile risolvere l'IP automaticamente.\n\nProva a inserirlo manualmente seguendo la guida.", "Errore", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
                finally
                {
                    btnAutoResolve.IsEnabled = true;
                    btnAutoResolve.Content = "🔍 Auto-Resolve";
                }
            };
            
            // Pulsanti
            var buttonPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 20, 0, 0)
            };
            
            var btnSalva = new Button
            {
                Content = "💾 Salva e Riavvia",
                Width = 150,
                Height = 40,
                Background = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                Foreground = Brushes.White,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 10, 0)
            };
            
            var btnAnnulla = new Button
            {
                Content = "Annulla",
                Width = 100,
                Height = 40,
                Background = new SolidColorBrush(Color.FromRgb(60, 60, 60)),
                Foreground = Brushes.White,
                FontSize = 14,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            
            btnSalva.Click += async (s, e) =>
            {
                var dominio = txtDominio.Text.Trim();
                var ip = txtIp.Text.Trim();
                
                if (string.IsNullOrEmpty(dominio))
                {
                    MessageBox.Show("Inserisci un dominio valido!", "Errore", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                
                if (!dominio.StartsWith("http://") && !dominio.StartsWith("https://"))
                {
                    MessageBox.Show("Il dominio deve iniziare con http:// o https://", "Errore", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                
                // Valida IP se presente
                if (!string.IsNullOrEmpty(ip) && !DnsResolver.IsValidIp(ip))
                {
                    MessageBox.Show("L'IP inserito non è valido!\n\nFormato corretto: xxx.xxx.xxx.xxx", "Errore", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                
                // Salva dominio e IP
                var oldDomain = CB01Config.GetDominio();
                CB01Config.SaveDominio(dominio);
                CB01Config.SaveIpManuale(string.IsNullOrEmpty(ip) ? null : ip);
                
                // AGGIORNA TUTTI GLI URL NELLE LISTE CARICATE
                DebugWindow.AddDebugMessage($"🔄 [Config] Aggiornamento URL da {oldDomain} a {dominio}");
                
                var oldDomainHost = oldDomain.Replace("https://", "").Replace("http://", "");
                var newDomainHost = dominio.Replace("https://", "").Replace("http://", "");
                
                int updatedCount = 0;
                
                // Aggiorna featuredHybridContent
                foreach (var content in featuredHybridContent)
                {
                    if (content.CB01Url.Contains(oldDomainHost))
                    {
                        content.CB01Url = content.CB01Url.Replace(oldDomainHost, newDomainHost);
                        updatedCount++;
                    }
                }
                
                // Aggiorna recentlyObserved
                foreach (var content in recentlyObserved)
                {
                    if (content.CB01Url.Contains(oldDomainHost))
                    {
                        content.CB01Url = content.CB01Url.Replace(oldDomainHost, newDomainHost);
                        updatedCount++;
                    }
                }
                
                // Aggiorna recommendedContent
                foreach (var content in recommendedContent)
                {
                    if (content.CB01Url.Contains(oldDomainHost))
                    {
                        content.CB01Url = content.CB01Url.Replace(oldDomainHost, newDomainHost);
                        updatedCount++;
                    }
                }
                
                // Salva visti di recente con URL aggiornati
                SaveRecentlyWatched();
                
                DebugWindow.AddDebugMessage($"✅ [Config] Aggiornati {updatedCount} URL");
                
                dialog.Close();
                
                // Richiedi riavvio
                var ipInfo = string.IsNullOrEmpty(ip) ? "" : $"\nIP diretto: {ip}";
                var result = MessageBox.Show(
                    $"Dominio salvato e {updatedCount} URL aggiornati!{ipInfo}\n\nL'applicazione verrà riavviata per applicare completamente le modifiche.\n\nRiavviare ora?",
                    "Riavvio Richiesto",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                
                if (result == MessageBoxResult.Yes)
                {
                    System.Diagnostics.Process.Start(Application.ResourceAssembly.Location.Replace(".dll", ".exe"));
                    Application.Current.Shutdown();
                }
                else
                {
                    // Se non riavvia, ricarica comunque i contenuti
                    mainWindow?.ShowNotification("🔄 Ricaricamento contenuti...", NotificationType.Loading);
                    await LoadCB01Content();
                    mainWindow?.ShowNotification("✅ Contenuti ricaricati con nuovo dominio!", NotificationType.Success);
                }
            };
            
            btnAnnulla.Click += (s, e) => dialog.Close();
            
            buttonPanel.Children.Add(btnSalva);
            buttonPanel.Children.Add(btnAnnulla);
            Grid.SetRow(buttonPanel, 9);
            grid.Children.Add(buttonPanel);
            
            scrollViewer.Content = grid;
            dialog.Content = scrollViewer;
            dialog.ShowDialog();
        }

        // =====================================================
        // LOCALIZZAZIONE
        // =====================================================

        private void ApplyTranslations()
        {
            var loc = LocalizationManager.Instance;
            
            // Aggiorna i pulsanti di navigazione
            BtnHome.Content = loc.GetString("Home");
            BtnFilm.Content = loc.GetString("Movies");
            BtnSerie.Content = loc.GetString("Series");
            
            // Aggiorna placeholder ricerca se esiste
            if (TxtSearch != null && string.IsNullOrEmpty(TxtSearch.Text))
            {
                TxtSearch.Text = loc.GetString("SearchContent");
            }
            
            DebugWindow.AddDebugMessage($"🌍 [Tweest3Page] Traduzioni applicate: {loc.CurrentLanguage}");
        }

        private void OnLanguageChanged(object? sender, EventArgs e)
        {
            ApplyTranslations();
        }

        // 📄 CREA RIGA NETFLIX CON PAGINAZIONE
        private async Task CreateNetflixRowWithPagination(string title, List<HybridContent> content, string category, int currentPage)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📄 [TWEEST 3] Creazione riga con paginazione: '{title}' (Categoria: {category}, Pagina: {currentPage})");
                
                var rowContainer = new StackPanel
                {
                    Margin = new Thickness(0, 0, 0, 30),
                    Background = Brushes.Transparent
                };
                
                // HEADER CON TITOLO E PAGINAZIONE
                var headerGrid = new Grid
                {
                    Margin = new Thickness(20, 0, 20, 15)
                };
                
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                
                // Titolo sezione
                var titleBlock = new TextBlock
                {
                    Text = title,
                    FontSize = 24,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(titleBlock, 0);
                headerGrid.Children.Add(titleBlock);
                
                // PAGINAZIONE
                var paginationPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                
                // Freccia sinistra ◀
                var btnPrev = new Button
                {
                    Content = "◀",
                    Background = currentPage > 1 ? new SolidColorBrush(Color.FromArgb(100, 229, 9, 20)) : Brushes.Gray,
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(1),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                    Padding = new Thickness(8, 5, 8, 5),
                    FontSize = 14,
                    Cursor = currentPage > 1 ? Cursors.Hand : Cursors.Arrow,
                    Margin = new Thickness(0, 0, 5, 0),
                    IsEnabled = currentPage > 1
                };
                btnPrev.Click += async (s, e) => await GoToPage(category, currentPage - 1);
                paginationPanel.Children.Add(btnPrev);
                
                // Numeri pagina (1, 2, 3, ...)
                int startPage = Math.Max(1, currentPage - 2);
                int endPage = Math.Min(999, currentPage + 2);
                
                for (int i = startPage; i <= endPage; i++)
                {
                    AddPageButton(paginationPanel, category, i, currentPage);
                }
                
                // Freccia destra ▶
                var btnNext = new Button
                {
                    Content = "▶",
                    Background = new SolidColorBrush(Color.FromArgb(100, 229, 9, 20)),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(1),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                    Padding = new Thickness(8, 5, 8, 5),
                    FontSize = 14,
                    Cursor = Cursors.Hand,
                    Margin = new Thickness(5, 0, 0, 0)
                };
                btnNext.Click += async (s, e) => await GoToPage(category, currentPage + 1);
                paginationPanel.Children.Add(btnNext);
                
                Grid.SetColumn(paginationPanel, 1);
                headerGrid.Children.Add(paginationPanel);
                
                rowContainer.Children.Add(headerGrid);
                
                // CONTENUTO (CARD) CON FRECCE SCROLL
                var scrollContainer = new Grid
                {
                    Height = 300,
                    Margin = new Thickness(20, 0, 20, 0)
                };
                
                var scrollViewer = new ScrollViewer
                {
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    Margin = new Thickness(40, 0, 40, 0),
                    Background = Brushes.Transparent
                };
                
                var cardsPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Background = Brushes.Transparent
                };
                
                // Aggiungi card
                foreach (var item in content)
                {
                    var card = CreateNetflixCard(item);
                    cardsPanel.Children.Add(card);
                }
                
                scrollViewer.Content = cardsPanel;
                scrollContainer.Children.Add(scrollViewer);
                
                // FRECCE NAVIGAZIONE SCROLL
                var leftArrow = new Border
                {
                    Width = 70,
                    Background = new SolidColorBrush(Color.FromArgb(180, 0, 0, 0)),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Cursor = Cursors.Hand,
                    Visibility = Visibility.Collapsed
                };
                var leftArrowText = new TextBlock
                {
                    Text = "◀",
                    FontSize = 30,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                leftArrow.Child = leftArrowText;
                leftArrow.MouseLeftButtonDown += (s, ev) => { scrollViewer.ScrollToHorizontalOffset(scrollViewer.HorizontalOffset - 400); };
                scrollContainer.Children.Add(leftArrow);
                
                var rightArrow = new Border
                {
                    Width = 70,
                    Background = new SolidColorBrush(Color.FromArgb(180, 0, 0, 0)),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Cursor = Cursors.Hand
                };
                var rightArrowText = new TextBlock
                {
                    Text = "▶",
                    FontSize = 30,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                rightArrow.Child = rightArrowText;
                rightArrow.MouseLeftButtonDown += (s, ev) => { scrollViewer.ScrollToHorizontalOffset(scrollViewer.HorizontalOffset + 400); };
                scrollContainer.Children.Add(rightArrow);
                
                // Mostra frecce al hover
                scrollContainer.MouseEnter += (s, ev) => { leftArrow.Visibility = Visibility.Visible; rightArrow.Visibility = Visibility.Visible; };
                scrollContainer.MouseLeave += (s, ev) => { leftArrow.Visibility = Visibility.Collapsed; rightArrow.Visibility = Visibility.Collapsed; };
                
                rowContainer.Children.Add(scrollContainer);
                
                ContentRows.Children.Add(rowContainer);
                
                DebugWindow.AddDebugMessage($"✅ [TWEEST 3] Riga con paginazione '{title}' creata: {content.Count} contenuti");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST 3] Errore creazione riga paginazione: {ex.Message}");
            }
        }

        private string GetSectionTitle(string key)
        {
            var loc = LocalizationManager.Instance;
            
            return key switch
            {
                "TopRated" => $"🏆 {loc.GetString("TopRated")}",
                "RecentlyWatched" => $"👁️ {loc.GetString("RecentlyWatched")}",
                "ContinueWatching" => $"▶️ {loc.GetString("ContinueWatching")}",
                "Recommended" => $"⭐ {loc.GetString("Recommended")}",
                "Favorites" => $"❤️ {loc.GetString("Favorites")}",
                "Popular" => $"🔥 {loc.GetString("Popular")}",
                "Trending" => $"📈 {loc.GetString("Trending")}",
                "NewReleases" => $"🆕 {loc.GetString("NewReleases")}",
                _ => key
            };
        }
    }
}
