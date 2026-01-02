using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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

namespace SKYEmulator
{
    public partial class TweestDocumentaryPage : UserControl
    {
        private DocumentarySearchManager? _searchManager;
        private MainWindow? _mainWindow;
        private List<DocumentaryItem> _currentResults = new();
        private YouTubePlayerWindow? _currentPlayerWindow;
        private System.Windows.Threading.DispatcherTimer? _heroRotationTimer;

        // 🎬 DOWNLOAD YOUTUBE → MODALITÀ IMMERSIVA
        private YouTubeDownloadManager? _downloadManager;
        private string? _currentDownloadingVideoId;
        private int _currentHeroIndex = 0;

        public event EventHandler<string>? NavigateRequested;

        public TweestDocumentaryPage()
        {
            InitializeComponent();
            
            Loaded += TweestDocumentaryPage_Loaded;
            Unloaded += TweestDocumentaryPage_Unloaded;
        }

        private void TweestDocumentaryPage_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                // Ottieni MainWindow
                _mainWindow = Application.Current.MainWindow as MainWindow;
                
                // Carica e mostra il nome utente DOPO che il template è applicato
                UpdateUserNameDisplay();
                
                // Inizializza DocumentarySearchManager con API Key (configurabile)
                const string apiKey = "AIzaSyBnY6rhflwUfYLvZxAlOUnf5jXLDLVimtc";
                _searchManager = new DocumentarySearchManager(apiKey);

                DebugWindow.AddDebugMessage("📚 [Documentary] Pagina caricata");
                
                // Esegui ricerca iniziale
                PerformSearch();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Documentary] Errore caricamento: {ex.Message}");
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
                
                // Accedi direttamente al TextBlock nel Button
                if (BtnUserNameDoc != null && BtnUserNameDoc.Content is TextBlock txtDisplay)
                {
                    txtDisplay.Text = userName;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Documentary] Errore aggiornamento nome utente: {ex.Message}");
            }
        }

        /// <summary>
        /// Gestisce il click sul nome utente
        /// </summary>
        private void BtnUserName_Click(object sender, RoutedEventArgs e)
        {
            try
            {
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
                
                UpdateUserNameDisplay();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Documentary] Errore click nome utente: {ex.Message}");
            }
        }

        /// <summary>
        /// Gestisce Enter nella barra di ricerca
        /// </summary>
        private void TxtSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Return)
            {
                PerformSearch();
                e.Handled = true;
            }
        }

        /// <summary>
        /// Gestisce click sul pulsante Cerca
        /// </summary>
        private void BtnSearch_Click(object sender, RoutedEventArgs e)
        {
            PerformSearch();
        }

        /// <summary>
        /// Gestisce cambio tipo contenuto
        /// </summary>
        private void CmbContentType_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            PerformSearch();
        }

        /// <summary>
        /// Gestisce cambio genere
        /// </summary>
        private void CmbGenre_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            PerformSearch();
        }

        /// <summary>
        /// Gestisce cambio data
        /// </summary>
        private void CmbDate_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            PerformSearch();
        }

        /// <summary>
        /// Gestisce cambio durata
        /// </summary>
        private void CmbDuration_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            PerformSearch();
        }

        /// <summary>
        /// Gestisce cambio ordine
        /// </summary>
        private void CmbOrder_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            PerformSearch();
        }

        /// <summary>
        /// Esegue la ricerca con i filtri attuali
        /// </summary>
        private async void PerformSearch()
        {
            if (_searchManager == null)
                return;

            try
            {
                // Mostra indicatore caricamento
                TxtLoading.Visibility = Visibility.Visible;
                DocumentaryGrid.ItemsSource = null;
                TxtEmpty.Visibility = Visibility.Collapsed;

                // Costruisci parametri di ricerca
                var searchParams = BuildSearchParams();

                // Esegui ricerca
                _currentResults = await _searchManager.SearchDocumentariesAsync(searchParams);

                // Mostra risultati
                if (_currentResults.Count > 0)
                {
                    DocumentaryGrid.ItemsSource = _currentResults;
                    TxtEmpty.Visibility = Visibility.Collapsed;
                    
                    // Aggiorna e avvia hero section
                    _currentHeroIndex = 0;
                    UpdateHeroSection();
                    StartHeroRotation();
                    
                    DebugWindow.AddDebugMessage($"✅ [Documentary] Trovati {_currentResults.Count} documentari");
                }
                else
                {
                    TxtEmpty.Visibility = Visibility.Visible;
                    HeroSection.Visibility = Visibility.Collapsed;
                    DebugWindow.AddDebugMessage("⚠️ [Documentary] Nessun documentario trovato");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Documentary] Errore ricerca: {ex.Message}");
                TxtEmpty.Visibility = Visibility.Visible;
            }
            finally
            {
                TxtLoading.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>
        /// Estrae il valore dal ComboBoxItem (dopo i due punti)
        /// </summary>
        private string ExtractComboValue(string fullText)
        {
            if (string.IsNullOrEmpty(fullText))
                return "";
            
            // Se contiene ":", estrai la parte dopo
            if (fullText.Contains(":"))
            {
                var parts = fullText.Split(':');
                return parts.Length > 1 ? parts[1].Trim() : fullText;
            }
            
            return fullText;
        }

        /// <summary>
        /// Costruisce parametri di ricerca dai filtri
        /// </summary>
        private DocumentarySearchParams BuildSearchParams()
        {
            // Query di base
            var query = TxtSearch.Text.Trim();

            // Tipo contenuto (Documentari / Film completi) basato sul Tag
            var contentTypeItem = CmbContentType.SelectedItem as ComboBoxItem;
            var contentTypeTag = (contentTypeItem?.Tag as string) ?? "Documentari";

            if (string.IsNullOrEmpty(query))
            {
                query = contentTypeTag.Contains("Film", StringComparison.OrdinalIgnoreCase)
                    ? "film completi italiano"
                    : "documentari italiani";
            }

            // Genere (Tag già pronto: "", "storia", "scienza", ...)
            var genreItem = CmbGenre.SelectedItem as ComboBoxItem;
            var genreTag = (genreItem?.Tag as string) ?? string.Empty;
            var genre = genreTag; // viene aggiunto in coda alla query in DocumentarySearchManager

            // Data (Tag: "", "7d", "1m", "3m", "1y")
            var dateItem = CmbDate.SelectedItem as ComboBoxItem;
            var dateTag = (dateItem?.Tag as string) ?? string.Empty;
            DateTime? minDate = null;
            switch (dateTag)
            {
                case "7d":
                    minDate = DateTime.Now.AddDays(-7);
                    break;
                case "1m":
                    minDate = DateTime.Now.AddMonths(-1);
                    break;
                case "3m":
                    minDate = DateTime.Now.AddMonths(-3);
                    break;
                case "1y":
                    minDate = DateTime.Now.AddYears(-1);
                    break;
            }

            // Durata (Tag: "all", "<30", "30-60", ">60")
            var durationItem = CmbDuration.SelectedItem as ComboBoxItem;
            var durationTag = (durationItem?.Tag as string) ?? "all";
            int? maxDuration = null;
            int? minDuration = null;
            switch (durationTag)
            {
                case "<30":
                    maxDuration = 30;
                    break;
                case "30-60":
                    minDuration = 30;
                    maxDuration = 60;
                    break;
                case ">60":
                    minDuration = 60;
                    break;
                // "all" => nessun filtro durata
            }

            // Ordina per (Tag: "relevance", "date", "viewCount")
            var orderItem = CmbOrder.SelectedItem as ComboBoxItem;
            var orderTag = (orderItem?.Tag as string) ?? "relevance";
            var orderBy = orderTag;

            return new DocumentarySearchParams
            {
                Query = query,
                Genre = genre,
                MinDate = minDate,
                MaxDurationMinutes = maxDuration,
                MinDurationMinutes = minDuration,
                OrderBy = orderBy,
                MaxResults = 50
            };
        }

        /// <summary>
        /// Gestisce il click sul pulsante Play
        /// </summary>
        private void BtnPlay_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var button = sender as Button;
                if (button?.Tag is string videoId)
                {
                    var documentary = _currentResults.FirstOrDefault(d => d.VideoId == videoId);
                    if (documentary != null)
                    {
                        // Mostra il dialog dei dettagli
                        ShowDocumentaryDetails(documentary);
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Documentary] Errore click play: {ex.Message}");
            }
        }

        /// <summary>
        /// Mostra il dialog dei dettagli del documentario
        /// </summary>
        private void ShowDocumentaryDetails(DocumentaryItem documentary)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📋 [Documentary] Apertura dialog: {documentary.Title}");
                
                var dialog = new DocumentaryDetailsDialog(
                    documentary,
                    (doc) => OpenDocumentaryPlayer(doc)
                );
                dialog.Owner = Application.Current.MainWindow;
                dialog.ShowDialog();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Documentary] Errore apertura dialog: {ex.Message}");
            }
        }

        private void OpenDocumentaryPlayer(DocumentaryItem documentary)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [Documentary] Avvio riproduzione per: {documentary.Title} ({documentary.VideoId})");

                // Assicurati di avere il riferimento alla MainWindow
                if (_mainWindow == null)
                {
                    _mainWindow = Application.Current.MainWindow as MainWindow;
                }

                // Annulla eventuale download precedente
                if (_downloadManager != null)
                {
                    try
                    {
                        _downloadManager.Cancel();
                    }
                    catch { }
                    _downloadManager = null;
                }

                _currentDownloadingVideoId = documentary.VideoId;

                // Crea nuovo download manager (stessa logica di YouTubePlayerWindow)
                _downloadManager = new YouTubeDownloadManager(documentary.VideoId);

                _downloadManager.OnProgressChanged += (progress) =>
                {
                    DebugWindow.AddDebugMessage($"📊 [Documentary] Download {documentary.VideoId}: {progress}% (lastProgress aggiornato)");
                };

                _downloadManager.OnStatusChanged += (status) =>
                {
                    DebugWindow.AddDebugMessage($"📋 [Documentary] Stato download: {status}");
                };

                _downloadManager.OnError += (ex) =>
                {
                    DebugWindow.AddDebugMessage($"❌ [Documentary] Errore download: {ex.Message}");
                    _mainWindow?.ShowNotification($"❌ Errore download documentario: {ex.Message}", NotificationType.Error);
                };

                _downloadManager.OnPlayReady += (filePath) =>
                {
                    // Quando il file locale è pronto al 5% circa, avvia la modalità immersiva condivisa
                    Application.Current.Dispatcher.Invoke(async () =>
                    {
                        try
                        {
                            // Se nel frattempo è cambiato il video richiesto, ignora questo callback
                            if (_currentDownloadingVideoId != documentary.VideoId)
                            {
                                DebugWindow.AddDebugMessage($"⚠️ [Documentary] PlayReady ignorato per {documentary.VideoId} (richiesta cambiata)");
                                return;
                            }

                            DebugWindow.AddDebugMessage($"▶️ [Documentary] Video pronto, avvio modalità immersiva per: {documentary.Title}");

                            if (_mainWindow == null)
                            {
                                _mainWindow = Application.Current.MainWindow as MainWindow;
                            }

                            if (_mainWindow != null)
                            {
                                await _mainWindow.PlayDocumentaryImmersiveAsync(filePath, documentary.Title, documentary.ChannelTitle);
                            }
                            else
                            {
                                DebugWindow.AddDebugMessage("❌ [Documentary] MainWindow NON trovata, impossibile avviare modalità immersiva");
                            }
                        }
                        catch (Exception ex)
                        {
                            DebugWindow.AddDebugMessage($"❌ [Documentary] Errore avvio modalità immersiva: {ex.Message}");
                            _mainWindow?.ShowNotification($"❌ Errore avvio documentario: {ex.Message}", NotificationType.Error);
                        }
                    });
                };

                // Avvia il download in background (NON bloccante)
                _ = _downloadManager.DownloadAsync();
                DebugWindow.AddDebugMessage($"🎬 [Documentary] Download avviato in background per: {documentary.VideoId}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Documentary] Errore apertura player: {ex.Message}");
            }
        }

        /// <summary>
        /// Stoppa qualsiasi video in riproduzione quando la pagina viene nascosta
        /// </summary>
        private void TweestDocumentaryPage_Unloaded(object sender, RoutedEventArgs e)
        {
            try
            {
                StopAllPlayback();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Documentary] Errore unload: {ex.Message}");
            }
        }

        /// <summary>
        /// Stoppa tutti i video in riproduzione
        /// </summary>
        public void StopAllPlayback()
        {
            try
            {
                // Chiudi il player YouTube se aperto
                if (_currentPlayerWindow != null)
                {
                    try
                    {
                        _currentPlayerWindow.Close();
                    }
                    catch { }
                    _currentPlayerWindow = null;
                    DebugWindow.AddDebugMessage("⏹️ [Documentary] Player YouTube chiuso");
                }

                // Stoppa il download se in corso
                if (_downloadManager != null)
                {
                    try
                    {
                        _downloadManager.Cancel();
                    }
                    catch { }

                    _downloadManager = null;
                    _currentDownloadingVideoId = null;
                    DebugWindow.AddDebugMessage("⏹️ [Documentary] Download YouTube cancellato");
                }

                DebugWindow.AddDebugMessage("⏹️ [Documentary] Tutti i video stoppati");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Documentary] Errore stop playback: {ex.Message}");
            }
        }

        /// <summary>
        /// Effetto hover sulla card
        /// </summary>
        private void Card_MouseEnter(object sender, MouseEventArgs e)
        {
            if (sender is Border border && border.Child is Grid grid)
            {
                var playBtn = grid.Children.OfType<Button>().FirstOrDefault();
                if (playBtn != null)
                {
                    playBtn.Opacity = 1;
                }
            }
        }

        /// <summary>
        /// Effetto hover sulla card
        /// </summary>
        private void Card_MouseLeave(object sender, MouseEventArgs e)
        {
            if (sender is Border border && border.Child is Grid grid)
            {
                var playBtn = grid.Children.OfType<Button>().FirstOrDefault();
                if (playBtn != null)
                {
                    playBtn.Opacity = 0;
                }
            }
        }

        /// <summary>
        /// Imposta il riferimento a MainWindow
        /// </summary>
        public void SetMainWindow(MainWindow window)
        {
            _mainWindow = window;
        }

        /// <summary>
        /// Aggiorna la hero section con il documentario corrente
        /// </summary>
        private void UpdateHeroSection()
        {
            try
            {
                if (_currentResults.Count == 0)
                {
                    HeroSection.Visibility = Visibility.Collapsed;
                    return;
                }

                HeroSection.Visibility = Visibility.Visible;
                var documentary = _currentResults[_currentHeroIndex];

                // Carica immagine
                if (!string.IsNullOrEmpty(documentary.ThumbnailUrl))
                {
                    try
                    {
                        HeroBackdrop.Source = new BitmapImage(new Uri(documentary.ThumbnailUrl));
                    }
                    catch { }
                }

                // Titolo
                HeroTitle.Text = System.Net.WebUtility.HtmlDecode(documentary.Title);

                // Descrizione (primi 150 caratteri)
                var description = System.Net.WebUtility.HtmlDecode(documentary.Description);
                if (description.Length > 150)
                {
                    description = description.Substring(0, 150) + "...";
                }
                HeroDescription.Text = description;

                DebugWindow.AddDebugMessage($"🎬 [Hero] Aggiornata: {documentary.Title}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Hero] Errore aggiornamento: {ex.Message}");
            }
        }

        /// <summary>
        /// Avvia la rotazione automatica della hero section
        /// </summary>
        private void StartHeroRotation()
        {
            try
            {
                if (_heroRotationTimer != null)
                {
                    _heroRotationTimer.Stop();
                }

                _heroRotationTimer = new System.Windows.Threading.DispatcherTimer();
                _heroRotationTimer.Interval = TimeSpan.FromSeconds(8);
                _heroRotationTimer.Tick += (s, e) =>
                {
                    if (_currentResults.Count > 0)
                    {
                        _currentHeroIndex = (_currentHeroIndex + 1) % _currentResults.Count;
                        UpdateHeroSection();
                    }
                };
                _heroRotationTimer.Start();

                DebugWindow.AddDebugMessage($"🔄 [Hero] Rotazione avviata (8 secondi)");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Hero] Errore avvio rotazione: {ex.Message}");
            }
        }

        /// <summary>
        /// Gestisce click su pulsante Play hero
        /// </summary>
        private void BtnHeroPlay_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_currentResults.Count > 0)
                {
                    var documentary = _currentResults[_currentHeroIndex];
                    ShowDocumentaryDetails(documentary);
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Hero] Errore click play: {ex.Message}");
            }
        }

        /// <summary>
        /// Gestisce click su pulsante Info hero
        /// </summary>
        private void BtnHeroInfo_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_currentResults.Count > 0)
                {
                    var documentary = _currentResults[_currentHeroIndex];
                    ShowDocumentaryDetails(documentary);
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Hero] Errore click info: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Converter per formattare la durata
    /// </summary>
    public class DurationConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value is int seconds)
            {
                return DocumentarySearchManager.FormatDuration(seconds);
            }
            return value?.ToString() ?? "";
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// Converter per formattare la data
    /// </summary>
    public class DateConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value is DateTime date)
            {
                return DocumentarySearchManager.FormatDate(date);
            }
            return value?.ToString() ?? "";
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// Converter per formattare le visualizzazioni
    /// </summary>
    public class ViewCountConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value is int views)
            {
                if (views >= 1000000)
                    return $"{views / 1000000}M";
                else if (views >= 1000)
                    return $"{views / 1000}K";
                else
                    return views.ToString();
            }
            return value?.ToString() ?? "";
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
