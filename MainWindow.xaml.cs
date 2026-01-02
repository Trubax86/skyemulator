using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;

namespace SKYEmulator
{
    public enum NotificationType
    {
        Info,
        Success,
        Warning,
        Error,
        Loading
    }

    public partial class MainWindow : Window
    {
        // API Windows per nascondere taskbar
        [DllImport("user32.dll")]
        private static extern int FindWindow(string? className, string? windowText);
        
        [DllImport("user32.dll")]
        private static extern int ShowWindow(int hwnd, int command);
        
        private const int SW_HIDE = 0;
        private const int SW_SHOW = 1;
        
        private bool _webViewReady = false;
        private RemoteControlServer? _remoteServer;
        private IPTVManager? _iptvManager;
        // 🎮 Pagine dell'applicazione
        private HomePage? homePage;
        private IPTVPage? _iptvPage;
        private TweestPage? _tweestPage;
        private Tweest3Page? _tweest3Page;
        private TweestSportPage? tweestSportPage;
        private TweestSportPage? _tweestSportPage;
        private Tweest3Page? tweest3Page;
        private TweestDocumentaryPage? _tweestDocumentaryPage;
        private AndroidAppsPage? _androidAppsPage;
        private FullscreenAndroidPage? _fullscreenAndroidPage;
        private SportsChatWindow? sportsChatWindow;
        private bool _isInTrueFullscreen = false;
        private WindowState _previousWindowState;
        private WindowStyle _previousWindowStyle;
        
        // 📺 Traccia pagina corrente per StatusBar
        private string _currentPage = "Home";

        public MainWindow()
        {
            InitializeComponent();
            Loaded += MainWindow_Loaded;
            KeyDown += MainWindow_KeyDown;
            
            // Imposta istanza corrente per accesso statico
            _currentInstance = this;
        }
        
        /// <summary>
        /// Gestisce il caricamento della finestra principale
        /// </summary>
        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // 🗑️ PULIZIA FILE TEMPORANEI VECCHI (prima di tutto)
            AutoUpdateManager.CleanupOldUpdates();
            
            // 🔄 CONTROLLO AGGIORNAMENTI ALL'AVVIO
            await CheckForUpdatesAsync();
            
            // Controlla nome utente dopo che la finestra è completamente caricata
            // Usa un piccolo delay per assicurarsi che tutto sia renderizzato
            Dispatcher.BeginInvoke(new Action(() =>
            {
                CheckUserName();
            }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            
            // Inizializzazione WebView2 e altri componenti
            await EnsureWebView2Async();
            
            // INIZIALIZZA SUBITO IL PLAYER CONDIVISO (prima di tutto)
            // Questo previene l'autoplay quando si apre TWEEST o IPTV
            await InitializeSharedPlayer();
            
            await StartRemoteServerAsync();
            InitializeIPTVManager();
            NavigateHome();
            
            // Autoplay IPTV se c'è una lista e un canale salvati
            await Task.Delay(1000); // Attendi che HomePage sia caricata
            await AutoplayLastIPTVChannel();
            
            // Verifica e installa Android SDK se necessario (solo primo avvio)
            await Task.Delay(2000); // Attendi che la finestra sia completamente caricata
            await CheckAndInstallAndroidSDK();
        }
        
        /// <summary>
        /// 🔄 Controlla se sono disponibili aggiornamenti all'avvio
        /// </summary>
        private async Task CheckForUpdatesAsync()
        {
            try
            {
                // Mostra stato nella barra di stato
                StatusText.Text = "🔄 Connessione al server aggiornamenti...";
                DebugWindow.AddDebugMessage("🔄 [Update] Controllo aggiornamenti in corso...");
                
                // Piccolo delay per mostrare il messaggio
                await Task.Delay(500);
                StatusText.Text = "🔄 Verifica versione in corso...";
                
                var updateInfo = await UpdateChecker.CheckForUpdatesAsync();
                
                if (updateInfo != null)
                {
                    DebugWindow.AddDebugMessage($"🔄 [Update] Aggiornamento disponibile: v{updateInfo.Version} ({updateInfo.Type})");
                    StatusText.Text = $"🔄 Aggiornamento disponibile: v{updateInfo.Version}!";
                    
                    // Mostra dialog aggiornamento
                    var updateDialog = new UpdateDialog(updateInfo);
                    updateDialog.Owner = this;
                    updateDialog.ShowDialog();
                    
                    // Se aggiornamento obbligatorio e l'utente ha chiuso senza scaricare, l'app si chiude
                    // (gestito nel dialog stesso)
                }
                else
                {
                    var version = UpdateChecker.GetCurrentVersion();
                    DebugWindow.AddDebugMessage($"✅ [Update] Nessun aggiornamento disponibile (v{version})");
                    StatusText.Text = $"✅ SKY Emulator v{version} - Nessun aggiornamento disponibile";
                    
                    // Mantieni il messaggio per 3 secondi poi torna al normale
                    await Task.Delay(3000);
                    StatusText.Text = "SKY Emulator - Le Mie App";
                }
            }
            catch (Exception ex)
            {
                // Non bloccare l'app se il controllo aggiornamenti fallisce
                DebugWindow.AddDebugMessage($"⚠️ [Update] Errore controllo aggiornamenti: {ex.Message}");
                StatusText.Text = $"⚠️ Impossibile verificare aggiornamenti";
                
                // Mantieni il messaggio per 2 secondi poi torna al normale
                await Task.Delay(2000);
                StatusText.Text = "SKY Emulator - Le Mie App";
            }
        }
        
        /// <summary>
        /// Controlla se il nome utente è salvato e mostra il dialog se necessario
        /// </summary>
        private void CheckUserName()
        {
            try
            {
                // Controlla se il nome utente è salvato e valido
                var userName = WelcomeDialog.LoadUserName();
                bool isFirstRun = WelcomeDialog.IsFirstRun();
                bool isValidUserName = !string.IsNullOrWhiteSpace(userName) && userName != "Utente";
                
                if (isFirstRun || !isValidUserName)
                {
                    if (isFirstRun)
                    {
                        DebugWindow.AddDebugMessage("🏆 [Welcome] Primo avvio - Mostra dialog nome utente");
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage("⚠️ [Welcome] Nome utente non valido o mancante - Mostra dialog");
                    }
                    
                    var welcomeDialog = new WelcomeDialog(DialogTheme.SkyEmulator, isFirstRun);
                    welcomeDialog.Owner = this;
                    
                    if (welcomeDialog.ShowDialog() == true)
                    {
                        var newUserName = welcomeDialog.UserName;
                        DebugWindow.AddDebugMessage($"✅ [Welcome] Nome utente configurato: {newUserName}");
                        ShowNotification($"Benvenuto {newUserName}! TWEEST ti conosce ora 🎉", NotificationType.Success);
                        UpdateUserNameEverywhere(newUserName);
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage("⚠️ [Welcome] Dialog saltato - Nome default 'Utente'");
                        ShowNotification("Nome utente impostato come 'Utente'", NotificationType.Info);
                    }
                }
                else
                {
                    // Nome già salvato e valido, mostra notifica di benvenuto dopo un breve delay
                    DebugWindow.AddDebugMessage($"👋 [Welcome] Bentornato {userName}!");
                    
                    // Ritarda la notifica di 2 secondi per non interferire con il caricamento
                    Task.Delay(2000).ContinueWith(_ =>
                    {
                        Dispatcher.Invoke(() =>
                        {
                            ShowNotification($"Bentornato {userName}! 👋", NotificationType.Info);
                        });
                    });
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Welcome] Errore controllo nome utente: {ex.Message}");
                ShowNotification("Errore caricamento nome utente", NotificationType.Warning);
                
                // In caso di errore, mostra comunque il dialog
                try
                {
                    var welcomeDialog = new WelcomeDialog(DialogTheme.SkyEmulator);
                    welcomeDialog.Owner = this;
                    welcomeDialog.ShowDialog();
                }
                catch (Exception ex2)
                {
                    DebugWindow.AddDebugMessage($"❌ [Welcome] Errore critico dialog: {ex2.Message}");
                }
            }
        }
        
        /// <summary>
        /// Mostra il dialog per cambiare il nome utente
        /// </summary>
        public void ShowChangeUserNameDialog()
        {
            try
            {
                var welcomeDialog = new WelcomeDialog(DialogTheme.SkyEmulator, false);
                welcomeDialog.Owner = this;
                
                if (welcomeDialog.ShowDialog() == true)
                {
                    var newUserName = welcomeDialog.UserName;
                    if (!string.IsNullOrWhiteSpace(newUserName) && newUserName != "Utente")
                    {
                        DebugWindow.AddDebugMessage($"✅ [Welcome] Nome utente cambiato: {newUserName}");
                        
                        // Aggiorna il nome utente in tutte le pagine e componenti
                        UpdateUserNameEverywhere(newUserName);
                        
                        ShowNotification($"Nome utente aggiornato: {newUserName}", NotificationType.Success);
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage("⚠️ [Welcome] Cambio nome annullato - Nome default");
                        ShowNotification("Cambio nome annullato", NotificationType.Info);
                    }
                }
                else
                {
                    DebugWindow.AddDebugMessage("❌ [Welcome] Cambio nome annullato dall'utente");
                    ShowNotification("Cambio nome annullato", NotificationType.Info);
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Welcome] Errore cambio nome: {ex.Message}");
                ShowNotification("Errore durante il cambio nome", NotificationType.Warning);
            }
        }
        
        /// <summary>
        /// Aggiorna il nome utente in tutte le pagine e componenti
        /// </summary>
        public void UpdateUserNameEverywhere(string newUserName)
        {
            try
            {
                // Aggiorna HomePage
                if (homePage != null)
                {
                    homePage.UpdateUserNameDisplay(newUserName);
                }
                
                // Aggiorna TweestSportPage
                if (tweestSportPage != null)
                {
                    tweestSportPage.UpdateUserNameDisplay(newUserName);
                }
                
                // Aggiorna Tweest3Page
                if (tweest3Page != null)
                {
                    tweest3Page.UpdateUserNameDisplay(newUserName);
                }
                
                // Aggiorna TweestDocumentaryPage
                if (_tweestDocumentaryPage != null)
                {
                    _tweestDocumentaryPage.UpdateUserNameDisplay(newUserName);
                }
                
                // Aggiorna SportsChatWindow se aperta
                if (sportsChatWindow != null)
                {
                    sportsChatWindow.UpdateUserName(newUserName);
                }
                
                DebugWindow.AddDebugMessage($"🔄 [MainWindow] Nome utente aggiornato ovunque: {newUserName}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore aggiornamento nome: {ex.Message}");
            }
        }
        
        private void MainWindow_KeyDown(object sender, KeyEventArgs e)
        {
            // F11 per toggle fullscreen vero
            if (e.Key == Key.F11)
            {
                if (_isInTrueFullscreen)
                {
                    ExitTrueFullscreen();
                }
                else
                {
                    EnterTrueFullscreen();
                }
                e.Handled = true;
            }
            
            // ESC per uscire da fullscreen vero
            if (e.Key == Key.Escape && _isInTrueFullscreen)
            {
                ExitTrueFullscreen();
                e.Handled = true;
            }
        }
        
        private async Task InitializeSharedPlayer()
        {
            try
            {
                DebugWindow.AddDebugMessage("🎬 [MainWindow] Inizializzazione player condiviso...");
                
                // Ottieni e inizializza il WebView2 condiviso
                var sharedWebView = await SharedPlayerManager.Instance.GetSharedWebView();
                
                // Aspetta che sia completamente inizializzato
                int attempts = 0;
                while (sharedWebView?.CoreWebView2 == null && attempts < 50)
                {
                    await Task.Delay(100);
                    attempts++;
                }
                
                if (sharedWebView?.CoreWebView2 != null)
                {
                    DebugWindow.AddDebugMessage("✅ [MainWindow] Player condiviso inizializzato con successo");
                }
                else
                {
                    DebugWindow.AddDebugMessage("⚠️ [MainWindow] Player condiviso non completamente inizializzato");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore inizializzazione player: {ex.Message}");
            }
        }
        
        private async Task AutoplayLastIPTVChannel()
        {
            try
            {
                // Verifica se c'è una lista IPTV caricata e un canale salvato
                if (_iptvManager != null && _iptvManager.AllChannels.Any())
                {
                    var sharedPlayer = SharedPlayerManager.Instance;
                    
                    // Verifica se c'è un canale salvato dall'ultimo utilizzo
                    if (sharedPlayer.CurrentChannel != null)
                    {
                        DebugWindow.AddDebugMessage($"🎬 [MainWindow] Autoplay ultimo canale: {sharedPlayer.CurrentChannel.Name}");
                        
                        // Avvia il player nell'anteprima HomePage
                        await sharedPlayer.LoadChannel(sharedPlayer.CurrentChannel, autoplay: true);
                        
                        // Notifica HomePage per mostrare l'anteprima
                        if (HomePageControl != null)
                        {
                            HomePageControl.OnNavigatedTo();
                        }
                        
                        DebugWindow.AddDebugMessage("✅ [MainWindow] Autoplay avviato con successo");
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage("ℹ️ [MainWindow] Nessun canale salvato, skip autoplay");
                    }
                }
                else
                {
                    DebugWindow.AddDebugMessage("ℹ️ [MainWindow] Nessuna lista IPTV caricata, skip autoplay");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore autoplay: {ex.Message}");
            }
        }
        
        private async Task CheckAndInstallAndroidSDK()
        {
            try
            {
                var installer = new AndroidSDKInstaller();
                
                // Se SDK già installato, non fare nulla
                if (installer.IsSDKInstalled())
                {
                    DebugWindow.AddDebugMessage("✅ [Android] SDK già installato");
                    return;
                }
                
                // Mostra dialog installazione Android
                DebugWindow.AddDebugMessage("🤖 [Android] SDK non trovato, avvio installazione...");
                
                var dialog = new AndroidSetupDialog
                {
                    Owner = this
                };
                
                var result = dialog.ShowDialog();
                
                if (result == true && dialog.InstallationSuccessful)
                {
                    ShowNotification("✅ Android SDK installato con successo!", NotificationType.Success, 10);
                    ShowNotification("🎉 Ora puoi usare app Android native!", NotificationType.Info, 8);
                    DebugWindow.AddDebugMessage("✅ [Android] Installazione completata con successo");
                }
                else
                {
                    ShowNotification("⚠️ Android non disponibile", NotificationType.Warning, 8);
                    ShowNotification("💡 Puoi installarlo dalle impostazioni", NotificationType.Info, 6);
                    DebugWindow.AddDebugMessage("⚠️ [Android] Installazione saltata dall'utente");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore verifica SDK: {ex.Message}");
            }
        }

        private void InitializeIPTVManager()
        {
            _iptvManager = new IPTVManager();
        }

        public IPTVManager? GetIPTVManager()
        {
            return _iptvManager;
        }

        public SharedPlayerManager GetSharedPlayerManager()
        {
            return SharedPlayerManager.Instance;
        }

        private async Task StartRemoteServerAsync()
        {
            try
            {
                _remoteServer = new RemoteControlServer(this);
                _remoteServer.NavigationRequested += (s, url) => Navigate(url);
                _remoteServer.HomeRequested += (s, e) => ShowHomePage();
                await _remoteServer.StartAsync();
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Errore server remoto: {ex.Message}";
            }
        }

        public void UpdateServerStatus(string status)
        {
            // Update status text with server info
            StatusText.Text = status;
        }

        /// <summary>
        /// 🔄 Aggiorna la barra di stato con un messaggio
        /// </summary>
        public void UpdateStatusBar(string message)
        {
            Dispatcher.Invoke(() =>
            {
                StatusText.Text = message;
            });
        }

        public void UpdateCurrentChannelDisplay(string channelName)
        {
            try
            {
                // Aggiorna il display del canale corrente in IPTVPage
                if (_iptvPage != null)
                {
                    _iptvPage.UpdateCurrentChannelDisplay(channelName);
                }
                
                // Aggiorna anche il testo di status
                StatusText.Text = $"📺 IPTV Player - Canale: {channelName}";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Errore aggiornamento display canale: {ex.Message}");
            }
        }

        // 🔄 METODO STATICO PER ACCESSO AL SERVER DA SHAREDPLAYERMANAGER
        private static MainWindow? _currentInstance;
        
        public static RemoteControlServer? GetRemoteControlServer()
        {
            return _currentInstance?._remoteServer;
        }

        public Tweest3Page? GetTweest3Page()
        {
            return _tweest3Page;
        }

        // 📺 SIMULA CLICK PULSANTE FULLSCREEN PERSONALIZZATO
        public void SimulateFullscreenButtonClick()
        {
            try
            {
                if (_iptvPage != null)
                {
                    _iptvPage.SimulateFullscreenButtonClick();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Errore simulazione click fullscreen: {ex.Message}");
            }
        }
        
        // ✅ AGGIORNA CANALE SELEZIONATO IN IPTVPAGE
        public void UpdateIPTVPageSelectedChannel(IPTVChannel channel)
        {
            try
            {
                if (_iptvPage != null)
                {
                    _iptvPage.SetSelectedChannel(channel);
                    DebugWindow.AddDebugMessage($"✅ [MainWindow] Canale IPTVPage aggiornato: {channel.Name}");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore aggiornamento canale IPTVPage: {ex.Message}");
            }
        }

        private async Task EnsureWebView2Async()
        {
            try
            {
                if (Browser.CoreWebView2 == null)
                {
                    // Persist profile so logins remain across app restarts
                    string userDataFolder = System.IO.Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "SKYEmulator",
                        "WebView2");
                    var env = await CoreWebView2Environment.CreateAsync(userDataFolder: userDataFolder);
                    await Browser.EnsureCoreWebView2Async(env);
                }

                if (Browser.CoreWebView2 is CoreWebView2 core)
                {
                    var settings = core.Settings;
                    settings.AreDefaultContextMenusEnabled = false;
                    settings.AreDevToolsEnabled = false;
                    settings.AreBrowserAcceleratorKeysEnabled = false;
                    settings.IsZoomControlEnabled = false;

                    core.NewWindowRequested += (s, e) =>
                    {
                        // Open target in same view
                        if (!string.IsNullOrEmpty(e.Uri))
                        {
                            e.Handled = true;
                            core.Navigate(e.Uri);
                        }
                    };

                    core.NavigationStarting += (s, e) =>
                    {
                        Dispatcher.Invoke(() => StatusText.Text = "Caricamento...");
                    };

                    core.NavigationCompleted += (s, e) =>
                    {
                        Dispatcher.Invoke(() => StatusText.Text = e.IsSuccess ? "Pronto" : $"Errore: {e.WebErrorStatus}");
                    };

                    core.WebMessageReceived += (s, e) =>
                    {
                        Dispatcher.Invoke(() => HandleWebMessage(e.TryGetWebMessageAsString()));
                    };

                    _webViewReady = true;
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = $"WebView2 error: {ex.Message}";
            }
        }

        public async Task NavigateAsync(string url)
        {
            if (url.StartsWith("iptv://"))
            {
                HandleIPTVNavigation(url);
                return;
            }
            
            if (url == "HOME")
            {
                ShowHomePage();
                // Aggiorna contesto Cinema AI
                HomePageControl?.UpdateCinemaAIContext("home");
                return;
            }
            
            if (url == "TWEEST")
            {
                ShowTweestPage();
                this.Title = "TWEEST";
                // Aggiorna contesto Cinema AI
                HomePageControl?.UpdateCinemaAIContext("tweest");
                return;
            }
            
            if (url == "TWEEST3")
            {
                await ShowTweest3PageAsync();
                this.Title = "TWEEST 3";
                // Aggiorna contesto Cinema AI
                HomePageControl?.UpdateCinemaAIContext("tweest");
                return;
            }
            
            if (url == "TWEESTSPORT")
            {
                ShowTweestSportPage();
                this.Title = "TWEEST SPORT";
                return;
            }
            
            if (url == "DOCUMENTARY")
            {
                ShowTweestDocumentaryPage();
                this.Title = "TWEEST DOCUMENTARY";
                return;
            }
            
            if (url == "ANDROID")
            {
                ShowAndroidAppsPage();
                this.Title = "Android Apps";
                return;
            }

            try
            {
                DebugWindow.AddDebugMessage($"🌐 [MainWindow] Navigazione a: {url}");
                
                // AUTO-INIZIALIZZAZIONE: Se è il primo avvio, inizializza il WebView2 condiviso
                await EnsureSharedWebViewInitialized();
                
                // USA IL WEBVIEW2 CONDIVISO per tutto (IPTV + app esterne)
                var sharedWebView = await SharedPlayerManager.Instance.GetSharedWebView();
                if (sharedWebView == null || sharedWebView.CoreWebView2 == null)
                {
                    DebugWindow.AddDebugMessage("❌ [MainWindow] WebView2 condiviso non pronto dopo inizializzazione");
                    return;
                }
                
                // Nascondi HomePage e IPTVPage, mostra Browser container
                HomePageControl.Visibility = Visibility.Collapsed;
                if (_iptvPage != null)
                {
                    // Rimuovi WebView2 dall'IPTVPage
                    _iptvPage.DetachSharedPlayer();
                    _iptvPage.Visibility = Visibility.Collapsed;
                }
                
                // Sposta WebView2 condiviso al Browser container principale
                if (sharedWebView.Parent is Panel oldParent)
                {
                    oldParent.Children.Remove(sharedWebView);
                }
                
                // Aggiungi al ContentGrid per mostrare app esterna
                if (!ContentGrid.Children.Contains(sharedWebView))
                {
                    ContentGrid.Children.Add(sharedWebView);
                    Grid.SetRow(sharedWebView, 0); // Nella riga del contenuto
                    Grid.SetColumn(sharedWebView, 0);
                    // Non serve RowSpan perché le barre si collassano dinamicamente
                }
                
                sharedWebView.Visibility = Visibility.Visible;
                
                // ATTIVA FULLSCREEN IMMERSIVO per app esterne
                EnableImmersiveMode();
                
                // Naviga all'URL (Netflix, Prime, ecc.)
                sharedWebView.CoreWebView2.Navigate(url);
                
                // Salva l'URL corrente per l'anteprima
                SharedPlayerManager.Instance.CurrentExternalUrl = url;
                
                // Aggiorna titolo finestra
                UpdateTitleFromUrl(url);
                
                DebugWindow.AddDebugMessage($"✅ [MainWindow] Navigato a app esterna: {url}");
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Errore navigazione: {ex.Message}";
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore navigazione: {ex.Message}");
            }
        }
        
        public async void Navigate(string url)
        {
            await NavigateAsync(url);
        }

        public void HandleIPTVNavigation(string iptvUrl)
        {
            if (iptvUrl == "iptv://player")
            {
                // Show IPTV page (UNICO PLAYER)
                ShowIPTVPage();
                this.Title = "IPTV Player";
            }
            else if (iptvUrl == "iptv://add")
            {
                // Show add IPTV dialog
                ShowAddIPTVDialog();
            }
        }

        private void UpdateTitleFromUrl(string url)
        {
            string appName = "";
            
            if (url.Contains("netflix.com"))
                appName = "Netflix";
            else if (url.Contains("primevideo.com") || url.Contains("amazon."))
                appName = "Prime Video";
            else if (url.Contains("disneyplus.com"))
                appName = "Disney+";
            else if (url.Contains("mediasetinfinity.mediaset.it"))
                appName = "Mediaset Infinity";
            else if (url.Contains("raiplay.it"))
                appName = "RaiPlay";
            else if (url.Contains("discoveryplus.com"))
                appName = "Discovery+";
            else if (url.Contains("paramountplus.com"))
                appName = "Paramount+";
            else if (url.Contains("nowtv.it"))
                appName = "NOW TV";
            else if (url.Contains("skygo.sky.it"))
                appName = "Sky Go";
            else if (url.Contains("dazn.com"))
                appName = "DAZN";
            else if (url.Contains("youtube.com"))
                appName = "YouTube";
            else if (url.Contains("twitch.tv"))
                appName = "Twitch";
            else if (url.Contains("hulu.com"))
                appName = "Hulu";
            else if (url.Contains("hbo"))
                appName = "HBO Max";
            else if (url.Contains("apple.com/tv"))
                appName = "Apple TV+";
            else
                appName = "Browser";
            
            // Aggiorna sia il titolo della finestra che la StatusText
            this.Title = appName;
            StatusText.Text = appName;
        }

        public async void ShowIPTVPage()
        {
            // DISATTIVA MODALITÀ IMMERSIVA quando si va all'IPTV Player
            DisableImmersiveMode();
            
            // Nasconde HomePage e WebView
            HomePageControl.Visibility = Visibility.Collapsed;
            Browser.Visibility = Visibility.Collapsed;
            
            // Nasconde TWEEST se presente
            if (_tweestPage != null)
            {
                _tweestPage.Visibility = Visibility.Collapsed;
            }
            
            // Nasconde TWEEST 3 se presente
            if (_tweest3Page != null)
            {
                _tweest3Page.Visibility = Visibility.Collapsed;
            }
            
            // Crea o mostra la pagina IPTV (UNICO PLAYER)
            if (_iptvPage == null)
            {
                _iptvPage = new IPTVPage();
                _iptvPage.NavigateRequested += IPTVPage_NavigateRequested;
                
                // Aggiunge la pagina al grid principale
                ContentGrid.Children.Add(_iptvPage);
            }
            
            // CONTINUITÀ VIDEO UNIVERSALE: Sposta il WebView2 all'IPTVPage (da HomePage o da app esterna)
            await MovePlayerToIPTVPage();
            
            // IMPORTANTE: Forza refresh dell'IPTVPage con l'IPTVManager aggiornato
            _iptvPage.RefreshWithIPTVManager(_iptvManager);
            
            _iptvPage.Visibility = Visibility.Visible;
            StatusText.Text = "IPTV Player";
            this.Title = "IPTV Player"; // ✅ Aggiorna titolo finestra
        }
        
        private async void ShowTweestPage()
        {
            // DISATTIVA MODALITÀ IMMERSIVA quando si va a TWEEST
            DisableImmersiveMode();
            
            // AUTO-INIZIALIZZAZIONE: Assicura che il WebView2 condiviso sia pronto
            await EnsureSharedWebViewInitialized();
            
            // Nasconde HomePage e Browser
            HomePageControl.Visibility = Visibility.Collapsed;
            Browser.Visibility = Visibility.Collapsed;
            
            // Gestisce IPTVPage
            if (_iptvPage != null)
            {
                DebugWindow.AddDebugMessage("📺 [MainWindow] IPTVPage trovata, nascondo...");
                _iptvPage.Visibility = Visibility.Collapsed;
            }
            
            // Nasconde TWEEST 3 se presente
            if (_tweest3Page != null)
            {
                _tweest3Page.Visibility = Visibility.Collapsed;
            }
            
            // Crea o mostra la pagina TWEEST
            if (_tweestPage == null)
            {
                _tweestPage = new TweestPage();
                _tweestPage.SetMainWindow(this);
                
                // Aggiunge la pagina al grid principale
                ContentGrid.Children.Add(_tweestPage);
            }
            
            // CONTINUITÀ VIDEO UNIVERSALE: Sposta il WebView2 a TWEEST (da HomePage o IPTVPage)
            await MovePlayerToTweest();
            
            _tweestPage.Visibility = Visibility.Visible;
            StatusText.Text = "TWEEST";
            this.Title = "TWEEST"; // ✅ Aggiorna titolo finestra
            
            DebugWindow.AddDebugMessage("🎬 [MainWindow] TWEEST Page mostrata con WebView2 condiviso");
        }

        private async Task ShowTweest3PageAsync()
        {
            try
            {
                DebugWindow.AddDebugMessage("🚀 [MainWindow] ShowTweest3Page chiamato");
                
                // DISATTIVA MODALITÀ IMMERSIVA
                DisableImmersiveMode();
                DebugWindow.AddDebugMessage("✅ [MainWindow] Modalità immersiva disattivata");
                
                // STOPPA PLAYER ANTEPRIMA SE IN ESECUZIONE (con tracciamento per ripristino)
                var sharedPlayer = SharedPlayerManager.Instance;
                if (sharedPlayer.IsPlayerActive())
                {
                    DebugWindow.AddDebugMessage("⏸️ [MainWindow] Player anteprima attivo, metto in pausa...");
                    await sharedPlayer.PauseForNavigation();
                }
                else
                {
                    DebugWindow.AddDebugMessage("ℹ️ [MainWindow] Nessun player attivo, skip pausa");
                }
                
                // AUTO-INIZIALIZZAZIONE WebView2
                await EnsureSharedWebViewInitialized();
                DebugWindow.AddDebugMessage("✅ [MainWindow] WebView2 inizializzato");
                
                // Nasconde tutte le altre pagine
                HomePageControl.Visibility = Visibility.Collapsed;
                Browser.Visibility = Visibility.Collapsed;
                DebugWindow.AddDebugMessage("✅ [MainWindow] HomePage e Browser nascosti");
                
                if (_tweestPage != null)
                {
                    _tweestPage.Visibility = Visibility.Collapsed;
                    DebugWindow.AddDebugMessage("✅ [MainWindow] TweestPage nascosta");
                }
                
                if (_iptvPage != null)
                {
                    _iptvPage.Visibility = Visibility.Collapsed;
                    DebugWindow.AddDebugMessage("✅ [MainWindow] IPTVPage nascosta");
                }
                
                // Crea o mostra TWEEST 3
                if (_tweest3Page == null)
                {
                    DebugWindow.AddDebugMessage("🔨 [MainWindow] Creazione Tweest3Page...");
                    _tweest3Page = new Tweest3Page();
                    tweest3Page = _tweest3Page; // Assegna anche alla variabile senza underscore
                    DebugWindow.AddDebugMessage("✅ [MainWindow] Tweest3Page istanziata");
                    
                    _tweest3Page.SetMainWindow(this);
                    DebugWindow.AddDebugMessage("✅ [MainWindow] MainWindow impostata");
                    
                    ContentGrid.Children.Add(_tweest3Page);
                    DebugWindow.AddDebugMessage("✅ [MainWindow] Tweest3Page aggiunta al ContentGrid");
                }
                
                _tweest3Page.Visibility = Visibility.Visible;
                _currentPage = "TWEEST3"; // Traccia pagina corrente
                StatusText.Text = "TWEEST 3";
                this.Title = "TWEEST 3"; // ✅ Aggiorna titolo finestra
                
                // 🎨 CAMBIA COLORE BARRE IN GRIGIO SCURO
                TitleBar.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2a2a2a"));
                StatusBarGrid.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2a2a2a"));
                DebugWindow.AddDebugMessage("🎨 [MainWindow] Barre cambiate in grigio scuro per TWEEST");
                
                // 🎬 MOSTRA TOGGLE STREAMING ESTERNO
                UpdateExternalStreamingToggleUI("TWEEST3");
                
                DebugWindow.AddDebugMessage("🎬 [MainWindow] TWEEST 3 CB01 mostrato con successo");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] CRASH ShowTweest3Page: {ex.Message}");
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Stack: {ex.StackTrace}");
                ShowNotification($"❌ Errore apertura TWEEST 3: {ex.Message}", NotificationType.Error);
            }
        }

        private async void ShowTweestSportPage()
        {
            try
            {
                DebugWindow.AddDebugMessage("🏆 [MainWindow] ShowTweestSportPage chiamato");
                
                // DISATTIVA MODALITÀ IMMERSIVA
                DisableImmersiveMode();
                
                // STOPPA PLAYER ANTEPRIMA SE IN ESECUZIONE
                var sharedPlayer = SharedPlayerManager.Instance;
                if (sharedPlayer.IsPlayerActive())
                {
                    await sharedPlayer.PauseForNavigation();
                }
                
                // Nasconde tutte le altre pagine
                HomePageControl.Visibility = Visibility.Collapsed;
                Browser.Visibility = Visibility.Collapsed;
                
                if (_tweestPage != null)
                {
                    _tweestPage.Visibility = Visibility.Collapsed;
                }
                
                if (_tweest3Page != null)
                {
                    _tweest3Page.Visibility = Visibility.Collapsed;
                }
                
                if (_iptvPage != null)
                {
                    _iptvPage.Visibility = Visibility.Collapsed;
                }
                
                // Crea o mostra TWEEST SPORT
                if (_tweestSportPage == null)
                {
                    DebugWindow.AddDebugMessage("🔨 [MainWindow] Creazione TweestSportPage...");
                    _tweestSportPage = new TweestSportPage();
                    tweestSportPage = _tweestSportPage; // Assegna anche alla variabile senza underscore
                    _tweestSportPage.SetMainWindow(this);
                    _tweestSportPage.NavigateRequested += (destination) => NavigateAsync(destination);
                    ContentGrid.Children.Add(_tweestSportPage);
                    DebugWindow.AddDebugMessage("✅ [MainWindow] TweestSportPage aggiunta al ContentGrid");
                }
                
                _tweestSportPage.Visibility = Visibility.Visible;
                _currentPage = "TWEESTSPORT";
                StatusText.Text = "TWEEST SPORT - Eventi Sportivi Live";
                this.Title = "TWEEST SPORT";
                
                // 🎨 CAMBIA COLORE BARRE IN VERDE SPORTIVO
                TitleBar.Background = new SolidColorBrush(Color.FromRgb(0, 100, 0)); // Verde scuro
                StatusBarGrid.Background = new SolidColorBrush(Color.FromRgb(0, 100, 0));
                
                // 🎬 MOSTRA TOGGLE STREAMING ESTERNO
                UpdateExternalStreamingToggleUI("TWEESTSPORT");
                
                DebugWindow.AddDebugMessage("🏆 [MainWindow] TWEEST SPORT mostrato con successo");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore ShowTweestSportPage: {ex.Message}");
                ShowNotification($"❌ Errore apertura TWEEST SPORT: {ex.Message}", NotificationType.Error);
            }
        }

        private async void ShowTweestDocumentaryPage()
        {
            try
            {
                DebugWindow.AddDebugMessage("📚 [MainWindow] ShowTweestDocumentaryPage chiamato");
                
                // DISATTIVA MODALITÀ IMMERSIVA
                DisableImmersiveMode();
                
                // STOPPA PLAYER ANTEPRIMA SE IN ESECUZIONE
                var sharedPlayer = SharedPlayerManager.Instance;
                if (sharedPlayer.IsPlayerActive())
                {
                    await sharedPlayer.PauseForNavigation();
                }
                
                // Nasconde tutte le altre pagine
                HomePageControl.Visibility = Visibility.Collapsed;
                Browser.Visibility = Visibility.Collapsed;
                
                if (_tweestPage != null)
                {
                    _tweestPage.Visibility = Visibility.Collapsed;
                }
                
                if (_tweest3Page != null)
                {
                    _tweest3Page.Visibility = Visibility.Collapsed;
                }
                
                if (_tweestSportPage != null)
                {
                    _tweestSportPage.Visibility = Visibility.Collapsed;
                }
                
                if (_iptvPage != null)
                {
                    _iptvPage.Visibility = Visibility.Collapsed;
                }
                
                // Crea o mostra TWEEST DOCUMENTARY
                if (_tweestDocumentaryPage == null)
                {
                    DebugWindow.AddDebugMessage("🔨 [MainWindow] Creazione TweestDocumentaryPage...");
                    _tweestDocumentaryPage = new TweestDocumentaryPage();
                    _tweestDocumentaryPage.SetMainWindow(this);
                    ContentGrid.Children.Add(_tweestDocumentaryPage);
                    DebugWindow.AddDebugMessage("✅ [MainWindow] TweestDocumentaryPage aggiunta al ContentGrid");
                }
                
                _tweestDocumentaryPage.Visibility = Visibility.Visible;
                _currentPage = "DOCUMENTARY";
                StatusText.Text = "TWEEST DOCUMENTARY - Documentari su YouTube";
                this.Title = "TWEEST DOCUMENTARY";
                
                // 🎨 CAMBIA COLORE BARRE IN ORO (DOCUMENTARI)
                TitleBar.Background = new SolidColorBrush(Color.FromRgb(255, 215, 0)); // Oro
                StatusBarGrid.Background = new SolidColorBrush(Color.FromRgb(255, 215, 0));
                
                DebugWindow.AddDebugMessage("📚 [MainWindow] TWEEST DOCUMENTARY mostrato con successo");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore ShowTweestDocumentaryPage: {ex.Message}");
                ShowNotification($"❌ Errore apertura TWEEST DOCUMENTARY: {ex.Message}", NotificationType.Error);
            }
        }

        public void ShowAndroidAppsPage()
        {
            try
            {
                // DISATTIVA MODALITÀ IMMERSIVA quando si va ad Android Apps
                DisableImmersiveMode();
                
                // Nasconde tutte le altre pagine
                HomePageControl.Visibility = Visibility.Collapsed;
                Browser.Visibility = Visibility.Collapsed;
                
                // Nasconde TWEEST se presente
                if (_tweestPage != null)
                {
                    _tweestPage.Visibility = Visibility.Collapsed;
                }
                
                if (_tweest3Page != null)
                {
                    _tweest3Page.Visibility = Visibility.Collapsed;
                }
                
                // Gestisce IPTVPage
                if (_iptvPage != null)
                {
                    _iptvPage.Visibility = Visibility.Collapsed;
                }
                
                // Rimuovi FullscreenAndroidPage se presente
                if (_fullscreenAndroidPage != null)
                {
                    ContentGrid.Children.Remove(_fullscreenAndroidPage);
                    _fullscreenAndroidPage = null;
                    DebugWindow.AddDebugMessage("🗑️ [MainWindow] FullscreenAndroidPage rimossa");
                }
                
                // Crea o mostra la pagina Android Apps
                if (_androidAppsPage == null)
                {
                    _androidAppsPage = new AndroidAppsPage(this);
                    
                    // Aggiunge la pagina al grid principale
                    ContentGrid.Children.Add(_androidAppsPage);
                    
                    DebugWindow.AddDebugMessage("🤖 [MainWindow] Android Apps creato e aggiunto");
                }
                
                _androidAppsPage.Visibility = Visibility.Visible;
                StatusText.Text = "Android Apps";
                this.Title = "Android Apps"; // ✅ Aggiorna titolo finestra
                
                DebugWindow.AddDebugMessage("🤖 [MainWindow] Android Apps mostrato");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore Android Apps: {ex.Message}");
                StatusText.Text = $"Errore: {ex.Message}";
            }
        }

        public void ShowFullscreenAndroid(string packageName, string appName)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🚀 [MainWindow] Avvio fullscreen Android: {appName}");
                
                // Ottieni l'AndroidEmulatorManager dalla AndroidAppsPage
                if (_androidAppsPage == null)
                {
                    DebugWindow.AddDebugMessage("❌ [MainWindow] AndroidAppsPage non inizializzata");
                    ShowNotification("❌ Errore: Android non inizializzato", NotificationType.Error);
                    return;
                }
                
                var androidManager = _androidAppsPage.GetEmulatorManager();
                
                // Nasconde tutte le altre pagine
                HomePageControl.Visibility = Visibility.Collapsed;
                Browser.Visibility = Visibility.Collapsed;
                
                if (_tweestPage != null)
                {
                    _tweestPage.Visibility = Visibility.Collapsed;
                }
                
                
                if (_iptvPage != null)
                {
                    _iptvPage.Visibility = Visibility.Collapsed;
                }
                
                if (_androidAppsPage != null)
                {
                    _androidAppsPage.Visibility = Visibility.Collapsed;
                }
                
                // Rimuovi vecchia fullscreen page se esiste
                if (_fullscreenAndroidPage != null)
                {
                    ContentGrid.Children.Remove(_fullscreenAndroidPage);
                    _fullscreenAndroidPage = null;
                }
                
                // Crea nuova pagina fullscreen Android con scrcpy
                _fullscreenAndroidPage = new FullscreenAndroidPage(androidManager, packageName, appName);
                ContentGrid.Children.Add(_fullscreenAndroidPage);
                _fullscreenAndroidPage.Visibility = Visibility.Visible;
                
                StatusText.Text = $"▶ {appName}";
                
                DebugWindow.AddDebugMessage($"✅ [MainWindow] Fullscreen Android mostrato: {appName}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore fullscreen Android: {ex.Message}");
                ShowNotification($"❌ Errore avvio {appName}", NotificationType.Error);
            }
        }

        private void IPTVPage_NavigateRequested(object? sender, string destination)
        {
            if (destination == "home")
            {
                NavigateHome();
            }
            else
            {
                Navigate(destination);
            }
        }

        private void ShowAddIPTVDialog()
        {
            ShowWebView();
            if (_webViewReady && Browser.CoreWebView2 != null)
            {
                string html = GenerateAddIPTVHTML();
                Browser.NavigateToString(html);
                StatusText.Text = "Aggiungi Lista IPTV";
            }
        }

        private void NavigateHome()
        {
            // Show homepage instead of navigating to a website
            ShowHomePage();
        }
        public async void ShowHomePage()
        {
            DebugWindow.AddDebugMessage("🏠 [MainWindow] ShowHomePage() chiamato");
            
            // DISATTIVA MODALITÀ IMMERSIVA quando si torna alla Home
            DisableImmersiveMode();
            
            // NASCONDI TOGGLE STREAMING ESTERNO
            HideExternalStreamingToggle();
            
            // RIMUOVI WebView2 dal ContentGrid se presente (da TWEEST fullscreen)
            var sharedWebView = await SharedPlayerManager.Instance.GetSharedWebView();
            if (sharedWebView != null && ContentGrid.Children.Contains(sharedWebView))
            {
                // STOP VIDEO prima di rimuovere (come Netflix)
                try
                {
                    if (sharedWebView.CoreWebView2 != null)
                    {
                        await sharedWebView.CoreWebView2.ExecuteScriptAsync("window.location.href = 'about:blank';");
                        DebugWindow.AddDebugMessage("⏹️ [MainWindow] Video stoppato (about:blank)");
                    }
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [MainWindow] Errore stop video: {ex.Message}");
                }
                
                ContentGrid.Children.Remove(sharedWebView);
                DebugWindow.AddDebugMessage("🗑️ [MainWindow] WebView2 rimosso da ContentGrid");
            }
            
            // Assegna homePage se non già fatto
            if (homePage == null)
            {
                homePage = HomePageControl;
            }
            
            HomePageControl.Visibility = Visibility.Visible;
            Browser.Visibility = Visibility.Hidden;
            
            // CONTINUITÀ VIDEO UNIVERSALE: Sposta WebView2 alla HomePage (IPTV o app esterna)
            if (_iptvPage != null)
            {
                DebugWindow.AddDebugMessage("📺 [MainWindow] IPTVPage trovata, nascondo e sposto player...");
                _iptvPage.Visibility = Visibility.Hidden;
            }
            
            // NASCONDE TWEEST quando si torna alla Home
            if (_tweestPage != null)
            {
                DebugWindow.AddDebugMessage("🎬 [MainWindow] TweestPage trovata, nascondo...");
                _tweestPage.Visibility = Visibility.Hidden;
            }
            
            // NASCONDE TWEEST 3 quando si torna alla Home
            if (_tweest3Page != null)
            {
                DebugWindow.AddDebugMessage("🎬 [MainWindow] Tweest3Page trovata, nascondo...");
                _tweest3Page.Visibility = Visibility.Hidden;
            }
            
            // NASCONDE ANDROID APPS quando si torna alla Home
            if (_androidAppsPage != null)
            {
                DebugWindow.AddDebugMessage("🤖 [MainWindow] AndroidAppsPage trovata, nascondo...");
                _androidAppsPage.Visibility = Visibility.Hidden;
            }
            
            // NASCONDE TWEEST SPORT quando si torna alla Home
            if (_tweestSportPage != null)
            {
                DebugWindow.AddDebugMessage("🏆 [MainWindow] TweestSportPage trovata, nascondo...");
                _tweestSportPage.Visibility = Visibility.Hidden;
            }
            
            // NASCONDE TWEEST DOCUMENTARY quando si torna alla Home
            if (_tweestDocumentaryPage != null)
            {
                DebugWindow.AddDebugMessage("📚 [MainWindow] TweestDocumentaryPage trovata, nascondo...");
                _tweestDocumentaryPage.Visibility = Visibility.Hidden;
            }
            
            // Sposta SEMPRE il WebView2 alla home per l'anteprima (IPTV o Netflix o altro)
            await MovePlayerToHomePreview();
            
            _currentPage = "Home"; // Traccia pagina corrente
            StatusText.Text = "SKY Emulator";
            this.Title = "SKY Emulator"; // ✅ Aggiorna titolo finestra
            
            // 🎨 RIPRISTINA COLORE BLU BARRE
            TitleBar.Background = (SolidColorBrush)Application.Current.FindResource("BrushSkyMid");
            StatusBarGrid.Background = (SolidColorBrush)Application.Current.FindResource("BrushSkyMid");
            DebugWindow.AddDebugMessage("🎨 [MainWindow] Barre ripristinate in blu SKY");
            
            // Notifica alla HomePage che siamo tornati (per continuità video)
            if (HomePageControl != null)
            {
                HomePageControl.OnNavigatedTo();
                // Imposta riferimento MainWindow per Cinema AI
                HomePageControl.SetMainWindowReference(this);
            }
            
            // RIPRISTINA PLAY SE ERA STATO MESSO IN PAUSA DA NAVIGAZIONE
            var sharedPlayer = SharedPlayerManager.Instance;
            await sharedPlayer.ResumeIfPausedByNavigation();
            DebugWindow.AddDebugMessage("🔄 [MainWindow] Verifica ripristino player completata");
            
            // Collega l'evento NavigateRequested
            HomePageControl.NavigateRequested += (s, url) => {
                if (url.StartsWith("iptv://"))
                {
                    HandleIPTVNavigation(url);
                }
                else
                {
                    Navigate(url);
                }
            };
            
            // Aggiorna la sidebar IPTV
            HomePageControl.UpdateIPTVSidebar();
        }

        public void RefreshHomePage()
        {
            // Ricarica le app nella HomePage
            if (HomePageControl != null)
            {
                HomePageControl.LoadApps();
                DebugWindow.AddDebugMessage("🔄 [MainWindow] HomePage apps ricaricate");
            }
        }

        private void ShowWebView()
        {
            HomePageControl.Visibility = Visibility.Collapsed;
            Browser.Visibility = Visibility.Visible;
            
            // Nasconde anche l'IPTVPage quando si apre un'app esterna
            if (_iptvPage != null)
            {
                _iptvPage.Visibility = Visibility.Collapsed;
            }
        }

        // HomePage event handler
        private void HomePage_NavigateRequested(object? sender, string url)
        {
            Navigate(url);
        }

        // 📰 TOGGLE NEWS SIDEBAR (TELEGIORNALE)
        private void BtnToggleNews_Click(object sender, RoutedEventArgs e)
        {
            ToggleNewsSidebar();
        }
        
        // Home button in title bar
        private void BtnHome_Click(object sender, RoutedEventArgs e)
        {
            // Aggiorna titolo
            this.Title = "SKY Emulator";
            
            // Nascondi pulsante "← TWEEST" quando torni alla home di SKY
            BtnBackToTweest.Visibility = Visibility.Collapsed;
            
            ShowHomePage();
        }

        // METODO OBSOLETO - Ora usiamo solo IPTVPage (UNICO PLAYER)
        private string GenerateIPTVPlayerHTML()
        {
            // Questo metodo non è più utilizzato
            // Ora usiamo IPTVPage.xaml come unico player
            return "";
        }
        
        // CONTINUITÀ VIDEO UNIVERSALE: Sposta il WebView2 condiviso all'IPTVPage (da HomePage o da app esterna)
        private async Task MovePlayerToIPTVPage()
        {
            try
            {
                var sharedWebView = await SharedPlayerManager.Instance.GetSharedWebView();
                
                // Rimuovi da qualsiasi parent corrente
                if (sharedWebView.Parent is Panel oldParent)
                {
                    oldParent.Children.Remove(sharedWebView);
                    DebugWindow.AddDebugMessage($"🔄 [MainWindow] WebView2 rimosso da: {oldParent.GetType().Name}");
                }
                
                // Rimuovi dalla HomePage se presente e ripristina controlli
                if (HomePageControl != null)
                {
                    // Ripristina i controlli video prima di spostare al player
                    await HomePageControl.ShowVideoControlsInPlayer(sharedWebView);
                    HomePageControl.RemoveSharedPlayer();
                }
                
                // Aggiungi all'IPTVPage
                if (_iptvPage != null)
                {
                    await _iptvPage.AttachSharedPlayer(sharedWebView);
                }
                
                DebugWindow.AddDebugMessage("🔄 [MainWindow] WebView2 spostato alla IPTVPage per continuità video");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore spostamento player a IPTV: {ex.Message}");
            }
        }
        
        // CONTINUITÀ VIDEO: Sposta il WebView2 condiviso alla HomePage (anteprima UNIVERSALE)
        private async Task MovePlayerToHomePreview()
        {
            try
            {
                var currentChannel = SharedPlayerManager.Instance.CurrentChannel;
                var currentExternalUrl = SharedPlayerManager.Instance.CurrentExternalUrl;
                
                // Verifica se c'è qualcosa da mostrare (IPTV o app esterna)
                if (currentChannel == null && string.IsNullOrEmpty(currentExternalUrl))
                {
                    DebugWindow.AddDebugMessage("⚠️ [MainWindow] Nessun contenuto attivo, skip spostamento anteprima");
                    return;
                }
                
                string contentName = currentChannel?.Name ?? "App esterna";
                DebugWindow.AddDebugMessage($"🔄 [MainWindow] Inizio spostamento WebView2 per: {contentName}");
                
                var sharedWebView = await SharedPlayerManager.Instance.GetSharedWebView();
                if (sharedWebView == null)
                {
                    DebugWindow.AddDebugMessage("❌ [MainWindow] SharedWebView è null!");
                    return;
                }
                
                DebugWindow.AddDebugMessage($"✅ [MainWindow] SharedWebView ottenuto, Parent attuale: {sharedWebView.Parent?.GetType().Name ?? "null"}");
                
                // Rimuovi da qualsiasi parent corrente (IPTVPage, ContentGrid, ecc.)
                if (sharedWebView.Parent is Panel oldParent)
                {
                    oldParent.Children.Remove(sharedWebView);
                    DebugWindow.AddDebugMessage($"🗑️ [MainWindow] WebView2 rimosso da: {oldParent.GetType().Name}");
                }
                
                // Rimuovi dall'IPTVPage se presente
                if (_iptvPage != null)
                {
                    DebugWindow.AddDebugMessage("🗑️ [MainWindow] Rimozione WebView2 da IPTVPage...");
                    _iptvPage.DetachSharedPlayer();
                }
                
                // Aggiungi alla HomePage per l'anteprima UNIVERSALE (IPTV o app esterna)
                if (HomePageControl != null)
                {
                    DebugWindow.AddDebugMessage("📺 [MainWindow] Collegamento WebView2 alla HomePage per anteprima...");
                    await HomePageControl.AttachSharedPlayerPreview(sharedWebView);
                }
                else
                {
                    DebugWindow.AddDebugMessage("❌ [MainWindow] HomePageControl è null!");
                }
                
                DebugWindow.AddDebugMessage("🔄 [MainWindow] WebView2 spostato alla HomePage per anteprima continua");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore spostamento player a Home: {ex.Message}");
            }
        }

        // CONTINUITÀ VIDEO UNIVERSALE: Sposta il WebView2 condiviso a TWEEST (da HomePage o IPTVPage)
        private async Task MovePlayerToTweest()
        {
            try
            {
                var sharedWebView = await SharedPlayerManager.Instance.GetSharedWebView();
                
                // Rimuovi da qualsiasi parent corrente
                if (sharedWebView.Parent is Panel oldParent)
                {
                    oldParent.Children.Remove(sharedWebView);
                    DebugWindow.AddDebugMessage($"🔄 [MainWindow] WebView2 rimosso da: {oldParent.GetType().Name}");
                }
                
                // Rimuovi dalla HomePage se presente e ripristina controlli
                if (HomePageControl != null)
                {
                    // Ripristina i controlli video prima di spostare a TWEEST
                    await HomePageControl.ShowVideoControlsInPlayer(sharedWebView);
                    HomePageControl.RemoveSharedPlayer();
                }
                
                // Rimuovi da IPTVPage se presente
                if (_iptvPage != null)
                {
                    DebugWindow.AddDebugMessage("🗑️ [MainWindow] Rimozione WebView2 da IPTVPage...");
                    _iptvPage.DetachSharedPlayer();
                }
                
                // Aggiungi a TWEEST
                if (_tweestPage != null)
                {
                    await _tweestPage.AttachSharedPlayer(sharedWebView);
                }
                
                DebugWindow.AddDebugMessage("🎬 [MainWindow] WebView2 spostato a TWEEST per continuità video");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore spostamento player a TWEEST: {ex.Message}");
            }
        }

        
        // SISTEMA NOTIFICHE INTEGRATE: Sostituisce i MessageBox con notifiche nella status bar
        public void ShowNotification(string message, NotificationType type = NotificationType.Info, int durationMs = 5000)
        {
            try
            {
                // Aggiorna la status bar con il messaggio
                StatusText.Text = GetNotificationIcon(type) + " " + message;
                
                // Cambia colore in base al tipo
                StatusText.Foreground = GetNotificationBrush(type);
                
                DebugWindow.AddDebugMessage($"📢 [Notification] {type}: {message}");
                
                // Auto-clear dopo il timeout
                if (durationMs > 0)
                {
                    var timer = new System.Windows.Threading.DispatcherTimer();
                    timer.Interval = TimeSpan.FromMilliseconds(durationMs);
                    timer.Tick += (s, e) => {
                        timer.Stop();
                        
                        // NON resettare il testo se siamo in modalità immersiva (testo scorrevole attivo)
                        if (_isImmersiveMode)
                        {
                            DebugWindow.AddDebugMessage("⚠️ [Notification] Skip reset testo - Modalità immersiva attiva");
                            return;
                        }
                        
                        // Ripristina testo in base alla pagina corrente
                        StatusText.Text = _currentPage == "TWEEST3" ? "SKY Emulator - TWEEST 3" : "SKY Emulator - Le Mie App";
                        StatusText.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Gray);
                    };
                    timer.Start();
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Notification] Errore: {ex.Message}");
            }
        }
        
        private string GetNotificationIcon(NotificationType type)
        {
            return type switch
            {
                NotificationType.Success => "✅",
                NotificationType.Warning => "⚠️",
                NotificationType.Error => "❌",
                NotificationType.Info => "ℹ️",
                NotificationType.Loading => "⏳",
                _ => "ℹ️"
            };
        }
        
        private System.Windows.Media.Brush GetNotificationBrush(NotificationType type)
        {
            return type switch
            {
                NotificationType.Success => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.LimeGreen),
                NotificationType.Warning => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Orange),
                NotificationType.Error => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Red),
                NotificationType.Info => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.SkyBlue),
                NotificationType.Loading => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Yellow),
                _ => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Gray)
            };
        }
        
        // AUTO-INIZIALIZZAZIONE: Assicura che il WebView2 condiviso sia pronto al primo avvio
        public async Task EnsureSharedWebViewInitialized()
        {
            try
            {
                DebugWindow.AddDebugMessage("🔧 [MainWindow] Verifica inizializzazione WebView2 condiviso...");
                
                // Verifica se il WebView2 condiviso è già inizializzato
                var sharedWebView = await SharedPlayerManager.Instance.GetSharedWebView();
                if (sharedWebView != null && sharedWebView.CoreWebView2 != null)
                {
                    DebugWindow.AddDebugMessage("✅ [MainWindow] WebView2 condiviso già inizializzato");
                    return;
                }
                
                DebugWindow.AddDebugMessage("🚀 [MainWindow] PRIMO AVVIO: Inizializzazione automatica WebView2...");
                
                // Crea temporaneamente l'IPTVPage per inizializzare il WebView2 condiviso
                if (_iptvPage == null)
                {
                    DebugWindow.AddDebugMessage("📺 [MainWindow] Creazione IPTVPage per inizializzazione...");
                    _iptvPage = new IPTVPage();
                    _iptvPage.NavigateRequested += IPTVPage_NavigateRequested;
                    
                    // Aggiunge la pagina al grid principale (nascosta)
                    ContentGrid.Children.Add(_iptvPage);
                    _iptvPage.Visibility = Visibility.Hidden;
                    
                    // Forza refresh dell'IPTVPage con l'IPTVManager
                    _iptvPage.RefreshWithIPTVManager(_iptvManager);
                }
                
                // Attende che il WebView2 condiviso sia completamente inizializzato
                int attempts = 0;
                while (attempts < 10) // Max 5 secondi di attesa
                {
                    sharedWebView = await SharedPlayerManager.Instance.GetSharedWebView();
                    if (sharedWebView != null && sharedWebView.CoreWebView2 != null)
                    {
                        DebugWindow.AddDebugMessage("✅ [MainWindow] WebView2 condiviso inizializzato con successo!");
                        break;
                    }
                    
                    DebugWindow.AddDebugMessage($"⏳ [MainWindow] Attesa inizializzazione... tentativo {attempts + 1}/10");
                    await Task.Delay(500);
                    attempts++;
                }
                
                if (sharedWebView == null || sharedWebView.CoreWebView2 == null)
                {
                    DebugWindow.AddDebugMessage("❌ [MainWindow] ERRORE: WebView2 condiviso non inizializzato dopo 5 secondi");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore inizializzazione WebView2: {ex.Message}");
            }
        }

        // ACCESSO PUBBLICO AL WEBVIEW2 CONDIVISO per TWEEST 2.0
        public async Task<Microsoft.Web.WebView2.Wpf.WebView2?> GetSharedWebView()
        {
            try
            {
                await EnsureSharedWebViewInitialized();
                return await SharedPlayerManager.Instance.GetSharedWebView();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore accesso WebView2 condiviso: {ex.Message}");
                return null;
            }
        }
        
        private async void HandleWebMessage(string message)
        {
            try
            {
                // Parse JSON message from WebView2
                if (message.Contains("add_iptv"))
                {
                    ShowAddIPTVDialog();
                }
                else if (message.Contains("go_home"))
                {
                    ShowHomePage();
                }
                else if (message.Contains("save_iptv") && _iptvManager != null)
                {
                    await HandleSaveIPTV(message);
                }
                else if (message.Contains("play_channel"))
                {
                    HandlePlayChannel(message);
                }
                else if (message.Contains("iptv_player"))
                {
                    ShowIPTVPage();
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Errore messaggio: {ex.Message}";
            }
        }

        private async Task HandleSaveIPTV(string message)
        {
            try
            {
                // Extract name and URL from message (simple parsing)
                var parts = message.Split('|');
                if (parts.Length >= 3 && _iptvManager != null)
                {
                    var name = parts[1];
                    var url = parts[2];
                    
                    StatusText.Text = "Caricamento lista IPTV...";
                    ShowNotification("⏳ Caricamento lista IPTV...", NotificationType.Loading);
                    
                    var success = await _iptvManager.AddPlaylistAsync(name, url);
                    
                    if (success)
                    {
                        StatusText.Text = $"Lista '{name}' aggiunta con successo!";
                        ShowNotification($"✅ Lista '{name}' salvata! Ora disponibile in IPTV Manager", NotificationType.Success);
                        HomePageControl.UpdateIPTVSidebar(); // Aggiorna sidebar
                        ShowIPTVPage(); // Refresh IPTV page (UNICO PLAYER)
                        DebugWindow.AddDebugMessage($"✅ [MainWindow] Lista manuale '{name}' salvata: {url}");
                    }
                    else
                    {
                        StatusText.Text = "Errore durante il caricamento della lista IPTV";
                        ShowNotification("❌ Errore durante il caricamento della lista", NotificationType.Error);
                        DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore salvataggio lista '{name}'");
                    }
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Errore salvataggio IPTV: {ex.Message}";
            }
        }

        private void HandlePlayChannel(string message)
        {
            try
            {
                // Extract channel URL from message
                var parts = message.Split('|');
                if (parts.Length >= 2)
                {
                    var channelUrl = parts[1];
                    
                    if (_webViewReady && Browser.CoreWebView2 != null)
                    {
                        var html = GenerateChannelPlayerHTML(channelUrl);
                        Browser.NavigateToString(html);
                        StatusText.Text = "Riproduzione canale IPTV";
                    }
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Errore riproduzione: {ex.Message}";
            }
        }

        private string GenerateAddIPTVHTML()
        {
            return @"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <title>Aggiungi Lista IPTV</title>
    <style>
        body { margin:0; background:#0A0A0A; color:#fff; font-family:'Segoe UI',Arial,sans-serif; }
        .container { padding:40px; max-width:800px; margin:auto; }
        .card { background:#10233F; border:1px solid #0B2B5E; border-radius:16px; padding:30px; }
        h1 { color:#0EA5FF; margin:0 0 20px 0; }
        .form-group { margin-bottom:20px; }
        label { display:block; margin-bottom:8px; color:#d0d0d0; }
        input[type=text], input[type=url] { width:100%; padding:12px; background:#1a2332; border:1px solid #2a3441; border-radius:8px; color:#fff; font-size:14px; }
        input:focus { border-color:#0EA5FF; outline:none; }
        .btn { background:#0EA5FF; color:#001527; border:none; border-radius:8px; padding:12px 20px; cursor:pointer; margin:10px 10px 10px 0; }
        .btn:hover { background:#0c94e6; }
        .btn-secondary { background:#666; color:#fff; }
        .btn-secondary:hover { background:#555; }
        .examples { background:#1a2332; padding:15px; border-radius:8px; margin-top:20px; }
        .examples h3 { color:#0EA5FF; margin:0 0 10px 0; font-size:16px; }
        .examples p { margin:5px 0; font-size:12px; color:#888; }
    </style>
</head>
<body>
    <div class='container'>
        <div class='card'>
            <h1>➕ Aggiungi Lista IPTV</h1>
            <form id='iptvForm'>
                <div class='form-group'>
                    <label for='name'>Nome Lista:</label>
                    <input type='text' id='name' placeholder='Es: Canali Italiani' required>
                </div>
                <div class='form-group'>
                    <label for='url'>URL Lista M3U:</label>
                    <input type='url' id='url' placeholder='http://esempio.com/playlist.m3u' required>
                </div>
                <button type='submit' class='btn'>💾 Salva Lista</button>
                <button type='button' class='btn btn-secondary' onclick='goBack()'>❌ Annulla</button>
            </form>
            <div class='examples'>
                <h3>💡 Formati supportati:</h3>
                <p>• File M3U locali: file:///C:/path/playlist.m3u</p>
                <p>• URL remoti: http://provider.com/playlist.m3u</p>
                <p>• Compatibile con liste VLC e Kodi</p>
            </div>
        </div>
    </div>
    <script>
        document.getElementById('iptvForm').addEventListener('submit', function(e) {
            e.preventDefault();
            const name = document.getElementById('name').value;
            const url = document.getElementById('url').value;
            window.chrome.webview.postMessage('save_iptv|' + name + '|' + url);
        });
        
        function goBack() {
            window.chrome.webview.postMessage('go_home');
        }
    </script>
</body>
</html>";
        }

        // Window controls
        private void BtnMin_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void BtnMax_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private async void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            await CleanupAsync();
            Close();
        }

        private async Task CleanupAsync()
        {
            if (_remoteServer != null)
            {
                await _remoteServer.StopAsync();
            }
            
            _iptvManager?.Dispose();
        }

        private string GenerateChannelPlayerHTML(string channelUrl)
        {
            return $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <title>IPTV Channel Player</title>
    <style>
        body {{ margin:0; background:#0A0A0A; color:#fff; font-family:'Segoe UI',Arial,sans-serif; }}
        .container {{ padding:20px; }}
        .player-container {{ text-align:center; margin-bottom:20px; }}
        .video-player {{ width:100%; max-width:800px; height:450px; background:#000; border-radius:8px; }}
        .controls {{ text-align:center; }}
        .btn {{ background:#0EA5FF; color:white; border:none; border-radius:8px; padding:10px 20px; margin:5px; cursor:pointer; }}
        .btn:hover {{ background:#0c94e6; }}
        .info {{ text-align:center; color:#888; margin:20px 0; }}
    </style>
</head>
<body>
    <div class='container'>
        <div class='player-container'>
            <video class='video-player' controls autoplay>
                <source src='{channelUrl}' type='application/x-mpegURL'>
                <source src='{channelUrl}' type='video/mp4'>
                Il tuo browser non supporta la riproduzione video.
            </video>
        </div>
        
        <div class='controls'>
            <button class='btn' onclick='goBack()'>⬅️ Torna ai Canali</button>
            <button class='btn' onclick='goHome()'>🏠 Home</button>
        </div>
        
        <div class='info'>
            <p>📡 Streaming: {channelUrl}</p>
            <p>💡 Suggerimento: Usa i controlli del video per regolare volume e qualità</p>
        </div>
    </div>
    
    <script>
        function goBack() {{
            window.chrome.webview.postMessage('iptv_player');
        }}
        
        function goHome() {{
            window.chrome.webview.postMessage('go_home');
        }}
        
        // Handle video errors
        document.querySelector('.video-player').addEventListener('error', function(e) {{
            console.log('Video error:', e);
            document.querySelector('.info').innerHTML = '<p style=""color:#ff6b6b"">❌ Errore durante la riproduzione del canale</p>';
        }});
    </script>
</body>
</html>";
        }

        protected override async void OnClosed(EventArgs e)
        {
            // Assicurati che la taskbar sia ripristinata
            if (_isInTrueFullscreen)
            {
                ShowTaskbar();
            }
            
            await CleanupAsync();
            base.OnClosed(e);
        }

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                BtnMax_Click(sender!, e);
                return;
            }
            try { DragMove(); } catch { }
        }

        private void BtnMixdropPopupKiller_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            try
            {
                BtnMixdropPopupKiller.IsChecked = !(BtnMixdropPopupKiller.IsChecked ?? false);
            }
            catch
            {
            }
        }

        private async void BtnMixdropPopupKiller_Checked(object sender, RoutedEventArgs e)
        {
            if (_isUpdatingMixdropPopupKillerToggle)
                return;

            BtnMixdropPopupKiller.Content = "PopupKiller: ON";
            await SharedPlayerManager.Instance.SetMixdropPopupKillerEnabledAsync(true);
        }

        private async void BtnMixdropPopupKiller_Unchecked(object sender, RoutedEventArgs e)
        {
            if (_isUpdatingMixdropPopupKillerToggle)
                return;

            BtnMixdropPopupKiller.Content = "PopupKiller: OFF";
            await SharedPlayerManager.Instance.SetMixdropPopupKillerEnabledAsync(false);
        }

        // =====================================================
        // 🎬 TOGGLE STREAMING ESTERNO
        // =====================================================
        
        private void BtnExternalStreaming_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            try
            {
                BtnExternalStreaming.IsChecked = !(BtnExternalStreaming.IsChecked ?? false);
            }
            catch
            {
            }
        }

        private void BtnExternalStreaming_Checked(object sender, RoutedEventArgs e)
        {
            if (_isUpdatingExternalStreamingToggle)
                return;

            Properties.Settings.Default.ExternalStreamingEnabled = true;
            Properties.Settings.Default.Save();
            BtnExternalStreaming.Content = "🎬 Streaming: ON";
            BtnExternalStreaming.BorderBrush = new SolidColorBrush(Color.FromRgb(0x00, 0x64, 0x00)); // Verde scuro (DarkGreen)
            BtnExternalStreaming.Background = new SolidColorBrush(Color.FromArgb(0x25, 0x00, 0x64, 0x00)); // Sfondo verde scuro
            DebugWindow.AddDebugMessage("🎬 [Streaming] Streaming esterno ABILITATO");
            ShowNotification("✅ Streaming esterno abilitato!", NotificationType.Success);
        }

        private void BtnExternalStreaming_Unchecked(object sender, RoutedEventArgs e)
        {
            if (_isUpdatingExternalStreamingToggle)
                return;

            Properties.Settings.Default.ExternalStreamingEnabled = false;
            Properties.Settings.Default.Save();
            BtnExternalStreaming.Content = "🎬 Streaming: OFF";
            BtnExternalStreaming.BorderBrush = new SolidColorBrush(Color.FromRgb(0x8B, 0x00, 0x00)); // Rosso scuro (DarkRed)
            BtnExternalStreaming.Background = new SolidColorBrush(Color.FromArgb(0x15, 0xFF, 0xFF, 0xFF)); // Sfondo neutro
            DebugWindow.AddDebugMessage("🎬 [Streaming] Streaming esterno DISABILITATO");
            ShowNotification("⚠️ Streaming esterno disabilitato", NotificationType.Warning);
        }

        public void UpdateExternalStreamingToggleUI(string page)
        {
            try
            {
                if (BtnExternalStreaming == null)
                    return;

                _currentStreamingPage = page;
                var isStreamingPage = page == "TWEEST3" || page == "TWEESTSPORT";
                var isEnabled = Properties.Settings.Default.ExternalStreamingEnabled;

                _isUpdatingExternalStreamingToggle = true;

                BtnExternalStreaming.Visibility = isStreamingPage ? Visibility.Visible : Visibility.Collapsed;
                BtnExternalStreaming.IsChecked = isEnabled;
                BtnExternalStreaming.Content = isEnabled ? "🎬 Streaming: ON" : "🎬 Streaming: OFF";
                BtnExternalStreaming.BorderBrush = isEnabled 
                    ? new SolidColorBrush(Color.FromRgb(0x00, 0x64, 0x00)) // Verde scuro (DarkGreen)
                    : new SolidColorBrush(Color.FromRgb(0x8B, 0x00, 0x00)); // Rosso scuro (DarkRed)
                BtnExternalStreaming.Background = isEnabled
                    ? new SolidColorBrush(Color.FromArgb(0x25, 0x00, 0x64, 0x00)) // Sfondo verde scuro
                    : new SolidColorBrush(Color.FromArgb(0x15, 0xFF, 0xFF, 0xFF)); // Sfondo neutro

                if (isStreamingPage)
                {
                    DebugWindow.AddDebugMessage($"🎬 [Streaming UI] Toggle VISIBILE per {page} - stato: {(isEnabled ? "ON" : "OFF")}");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [Streaming UI] Errore: {ex.Message}");
            }
            finally
            {
                _isUpdatingExternalStreamingToggle = false;
            }
        }

        public void HideExternalStreamingToggle()
        {
            if (BtnExternalStreaming != null)
            {
                BtnExternalStreaming.Visibility = Visibility.Collapsed;
            }
            _currentStreamingPage = "";
        }

        public bool IsExternalStreamingEnabled()
        {
            return Properties.Settings.Default.ExternalStreamingEnabled;
        }

        private void Browser_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            // Handled via CoreWebView2 event hookup
        }
        
        // FULLSCREEN VERO CON NASCONDIMENTO TASKBAR
        public void EnterTrueFullscreen()
        {
            try
            {
                if (_isInTrueFullscreen) return;
                
                DebugWindow.AddDebugMessage("🖥️ [MainWindow] Entrata in fullscreen vero...");
                
                // Salva stato corrente
                _previousWindowState = WindowState;
                _previousWindowStyle = WindowStyle;
                
                // Nascondi taskbar di Windows
                HideTaskbar();
                
                // Imposta finestra a schermo intero
                WindowStyle = WindowStyle.None;
                WindowState = WindowState.Maximized;
                Topmost = true;
                
                // Nascondi barra del titolo personalizzata
                if (TitleBar != null)
                {
                    TitleBar.Visibility = Visibility.Collapsed;
                }
                
                _isInTrueFullscreen = true;
                
                DebugWindow.AddDebugMessage("✅ [MainWindow] Fullscreen vero attivato!");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore fullscreen vero: {ex.Message}");
            }
        }
        
        public void ExitTrueFullscreen()
        {
            try
            {
                if (!_isInTrueFullscreen) return;
                
                DebugWindow.AddDebugMessage("🖥️ [MainWindow] Uscita da fullscreen vero...");
                
                // Mostra taskbar di Windows
                ShowTaskbar();
                
                // Ripristina stato precedente
                WindowStyle = _previousWindowStyle;
                WindowState = _previousWindowState;
                Topmost = false;
                
                // Mostra barra del titolo personalizzata
                if (TitleBar != null)
                {
                    TitleBar.Visibility = Visibility.Visible;
                }
                
                _isInTrueFullscreen = false;
                
                DebugWindow.AddDebugMessage("✅ [MainWindow] Fullscreen vero disattivato!");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore uscita fullscreen: {ex.Message}");
            }
        }
        
        private void HideTaskbar()
        {
            try
            {
                int hwnd = FindWindow("Shell_TrayWnd", null);
                if (hwnd > 0)
                {
                    ShowWindow(hwnd, SW_HIDE);
                    DebugWindow.AddDebugMessage("👻 [MainWindow] Taskbar nascosta");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [MainWindow] Impossibile nascondere taskbar: {ex.Message}");
            }
        }
        
        private void ShowTaskbar()
        {
            try
            {
                int hwnd = FindWindow("Shell_TrayWnd", null);
                if (hwnd > 0)
                {
                    ShowWindow(hwnd, SW_SHOW);
                    DebugWindow.AddDebugMessage("👁️ [MainWindow] Taskbar ripristinata");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [MainWindow] Impossibile mostrare taskbar: {ex.Message}");
            }
        }

        // =====================================================
        // FULLSCREEN IMMERSIVO PER APP ESTERNE
        // =====================================================
        
        private bool _isImmersiveMode = false;
        private DispatcherTimer? _hideBarTimer;
        private bool _isUpdatingMixdropPopupKillerToggle = false;
        private bool _isUpdatingExternalStreamingToggle = false;
        private string _currentStreamingPage = ""; // "TWEEST3" o "TWEESTSPORT"

        private void UpdateMixdropPopupKillerToggleUI()
        {
            try
            {
                if (BtnMixdropPopupKiller == null)
                    return;

                var currentProvider = SharedPlayerManager.Instance.CurrentWebPlaybackProvider;
                var isMixdropProviderActive = _isImmersiveMode && SharedPlayerManager.Instance.IsMixdropOrStayonlineProviderActive();
                var isEnabled = SharedPlayerManager.Instance.IsMixdropPopupKillerEnabled;

                DebugWindow.AddDebugMessage($"🛡️ [Toggle UI] immersive={_isImmersiveMode} provider='{currentProvider}' isMixdrop={isMixdropProviderActive} enabled={isEnabled}");

                _isUpdatingMixdropPopupKillerToggle = true;

                BtnMixdropPopupKiller.Visibility = isMixdropProviderActive ? Visibility.Visible : Visibility.Collapsed;
                BtnMixdropPopupKiller.IsChecked = isMixdropProviderActive && isEnabled;
                BtnMixdropPopupKiller.Content = (isMixdropProviderActive && isEnabled) ? "🛡️ PopupKiller: ON" : "🛡️ PopupKiller: OFF";
                
                if (isMixdropProviderActive)
                {
                    DebugWindow.AddDebugMessage($"🛡️ [Toggle UI] Toggle VISIBILE - stato: {(isEnabled ? "ON" : "OFF")}");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [Toggle UI] Errore: {ex.Message}");
            }
            finally
            {
                _isUpdatingMixdropPopupKillerToggle = false;
            }
        }
        
        public void EnableImmersiveMode(bool showNewsButton = false)
        {
            if (_isImmersiveMode) return;
            
            _isImmersiveMode = true;
            DebugWindow.AddDebugMessage("🎬 [MainWindow] Modalità immersiva attivata");
            
            // 📰 MOSTRA PULSANTE NEWS SIDEBAR (solo in modalità immersiva TWEEST)
            BtnToggleNews.Visibility = showNewsButton ? Visibility.Visible : Visibility.Collapsed;
            
            // Nascondi le barre immediatamente senza animazione per l'avvio
            HideBarsImmediatelyOnStart();
            
            // Nascondi pulsanti episodi all'inizio (verranno mostrati dopo NavigationCompleted)
            BtnPrevEpisode.Visibility = Visibility.Collapsed;
            BtnNextEpisode.Visibility = Visibility.Collapsed;
            
            if (_currentEpisodes != null && _currentEpisodes.Any())
            {
                DebugWindow.AddDebugMessage($"📺 [Immersive] Episodi pronti ({_currentEpisodes.Count}), verranno mostrati dopo caricamento video");
            }
            else
            {
                DebugWindow.AddDebugMessage($"⚠️ [Immersive] Nessun episodio disponibile");
            }
            
            // Setup timer per nascondere le barre dopo mouse leave
            _hideBarTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(3)
            };
            _hideBarTimer.Tick += (s, e) =>
            {
                _hideBarTimer.Stop();
                HideBarsImmersive();
            };
            
            // Aggiungi event handler per mouse movement e mouse leave
            this.MouseMove += MainWindow_MouseMove_Immersive;
            this.MouseLeave += MainWindow_MouseLeave_Immersive;

            UpdateMixdropPopupKillerToggleUI();
        }
        
        private void DisableImmersiveMode()
        {
            if (!_isImmersiveMode) return;
            
            _isImmersiveMode = false;
            DebugWindow.AddDebugMessage("🎬 [MainWindow] Modalità immersiva disattivata");

            SharedPlayerManager.Instance.ClearWebPlaybackProvider();

            UpdateMixdropPopupKillerToggleUI();
            
            // 📰 NASCONDI PULSANTE NEWS SIDEBAR (solo in modalità immersiva)
            BtnToggleNews.Visibility = Visibility.Collapsed;
            
            // 📰 NASCONDI NEWS SIDEBAR se era visibile
            if (_isNewsSidebarVisible)
            {
                _ = HideNewsSidebar();
                DebugWindow.AddDebugMessage("📰 [MainWindow] News sidebar nascosta (uscita modalità immersiva)");
            }
            
            // Nascondi pulsanti episodi nella StatusBar
            BtnPrevEpisode.Visibility = Visibility.Collapsed;
            BtnNextEpisode.Visibility = Visibility.Collapsed;
            
            // Reset dati episodi
            _currentEpisodes = null;
            _currentEpisodeIndex = -1;
            _onEpisodeChange = null;
            
            // 🎬 Ferma testo scorrevole
            StopStreamingStatusText();
            
            // Ripristina le dimensioni normali del contenuto
            RestoreContentNormalSize();
            
            // Mostra le barre
            TitleBar.Visibility = Visibility.Visible;
            FindAndShowStatusBarImmediate();
            
            // Cleanup timer e event handler
            _hideBarTimer?.Stop();
            _hideBarTimer = null;
            this.MouseMove -= MainWindow_MouseMove_Immersive;
            this.MouseLeave -= MainWindow_MouseLeave_Immersive;
        }
        
        private void FindAndShowStatusBarImmediate()
        {
            if (this.Content is Border border && border.Child is Grid mainGrid)
            {
                foreach (var child in mainGrid.Children)
                {
                    if (child is Grid childGrid)
                    {
                        foreach (var grandChild in childGrid.Children)
                        {
                            if (grandChild is Grid statusGrid)
                            {
                                foreach (var statusChild in statusGrid.Children)
                                {
                                    if (statusChild is TextBlock textBlock && textBlock.Name == "StatusText")
                                    {
                                        statusGrid.Visibility = Visibility.Visible;
                                        statusGrid.Opacity = 1;
                                        DebugWindow.AddDebugMessage("🔧 [MainWindow] StatusBar ripristinata immediatamente");
                                        return;
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
        
        private void MainWindow_MouseMove_Immersive(object sender, MouseEventArgs e)
        {
            if (!_isImmersiveMode) return;
            
            var mousePosition = e.GetPosition(this);
            var windowHeight = this.ActualHeight;
            
            // Se il mouse è nei primi 80px dall'alto O negli ultimi 50px dal basso, mostra le barre
            if (mousePosition.Y <= 80 || mousePosition.Y >= windowHeight - 50)
            {
                ShowBarsImmersive();
                
                // FERMA il timer - le barre rimangono visibili finché il mouse è sopra
                _hideBarTimer?.Stop();
            }
            else
            {
                // Se il mouse è fuori dall'area barre, avvia il timer per nascondere dopo 3 secondi
                if (_hideBarTimer != null && !_hideBarTimer.IsEnabled)
                {
                    _hideBarTimer.Start();
                }
            }
        }
        
        private void MainWindow_MouseLeave_Immersive(object sender, MouseEventArgs e)
        {
            if (!_isImmersiveMode) return;
            
            // Quando il mouse esce dalla finestra, avvia il timer per nascondere le barre
            _hideBarTimer?.Stop();
            _hideBarTimer?.Start();
            
            DebugWindow.AddDebugMessage("🖱️ [MainWindow] Mouse uscito - Timer nascondere barre avviato");
        }
        
        private void HideBarsImmediatelyOnStart()
        {
            if (!_isImmersiveMode) return;
            
            // NASCONDI LE BARRE
            TitleBar.Visibility = Visibility.Collapsed;
            DebugWindow.AddDebugMessage("🔧 [MainWindow] TitleBar nascosta immediatamente");
            
            // Trova e nascondi StatusBar
            FindAndHideStatusBar();
            
            // ESPANDI IL VIDEO PER OCCUPARE TUTTO LO SPAZIO
            ExpandContentToFullscreen();
            
            DebugWindow.AddDebugMessage("🫥 [MainWindow] Barre nascoste + VIDEO ESPANSO - FULLSCREEN COMPLETO!");
        }
        
        private void ExpandContentToFullscreen()
        {
            // Il ContentGrid deve espandersi per occupare anche lo spazio di TitleBar e StatusBar
            if (ContentGrid != null)
            {
                // Espandi il ContentGrid per coprire tutta la finestra
                ContentGrid.Margin = new Thickness(-10, -40, -10, -30); // Compensa TitleBar (40px) e StatusBar (30px)
                DebugWindow.AddDebugMessage("🎬 [MainWindow] ContentGrid espanso per fullscreen completo");
            }
        }
        
        private void RestoreContentNormalSize()
        {
            // Ripristina il ContentGrid alle dimensioni normali
            if (ContentGrid != null)
            {
                ContentGrid.Margin = new Thickness(0); // Margin normale
                DebugWindow.AddDebugMessage("🎬 [MainWindow] ContentGrid ripristinato a dimensioni normali");
            }
        }
        
        private void HideBarsImmersive()
        {
            if (!_isImmersiveMode) return;
            
            // METODO SEMPLICE: Usa Visibility con animazione Opacity
            var hideAnimation = new DoubleAnimation
            {
                To = 0,
                Duration = TimeSpan.FromMilliseconds(300),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            
            hideAnimation.Completed += (s, e) =>
            {
                TitleBar.Visibility = Visibility.Collapsed;
                // Trova e nascondi StatusBar
                FindAndHideStatusBar();
                // ESPANDI IL VIDEO
                ExpandContentToFullscreen();
            };
            
            TitleBar.BeginAnimation(UIElement.OpacityProperty, hideAnimation);
            
            // 📰 NASCONDI ANCHE NEWS SIDEBAR (se attiva)
            if (_isNewsSidebarVisible)
            {
                var newsSidebarHideAnimation = new DoubleAnimation
                {
                    To = 0,
                    Duration = TimeSpan.FromMilliseconds(300),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                newsSidebarHideAnimation.Completed += (s, e) =>
                {
                    NewsSidebar.Visibility = Visibility.Collapsed;
                };
                NewsSidebar.BeginAnimation(UIElement.OpacityProperty, newsSidebarHideAnimation);
            }
            
            DebugWindow.AddDebugMessage("🫥 [MainWindow] Barre nascoste con animazione - VERO FULLSCREEN!");
        }
        
        private void FindAndHideStatusBar()
        {
            if (this.Content is Border border && border.Child is Grid mainGrid)
            {
                foreach (var child in mainGrid.Children)
                {
                    if (child is Grid childGrid)
                    {
                        foreach (var grandChild in childGrid.Children)
                        {
                            if (grandChild is Grid statusGrid)
                            {
                                foreach (var statusChild in statusGrid.Children)
                                {
                                    if (statusChild is TextBlock textBlock && textBlock.Name == "StatusText")
                                    {
                                        statusGrid.Visibility = Visibility.Collapsed;
                                        DebugWindow.AddDebugMessage("🔧 [MainWindow] StatusBar nascosta");
                                        return;
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
        
        private void ShowBarsImmersive()
        {
            if (!_isImmersiveMode) return;
            
            // RIPRISTINA IL CONTENUTO ALLE DIMENSIONI NORMALI PRIMA
            RestoreContentNormalSize();
            
            // METODO SEMPLICE: Mostra con Visibility e anima Opacity
            TitleBar.Visibility = Visibility.Visible;
            TitleBar.Opacity = 0;
            
            // Trova e mostra StatusBar
            FindAndShowStatusBar();
            
            var showAnimation = new DoubleAnimation
            {
                To = 1,
                Duration = TimeSpan.FromMilliseconds(300),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            
            TitleBar.BeginAnimation(UIElement.OpacityProperty, showAnimation);
            
            // 📰 MOSTRA ANCHE NEWS SIDEBAR (se attiva)
            if (_isNewsSidebarVisible)
            {
                NewsSidebar.Visibility = Visibility.Visible;
                NewsSidebar.Opacity = 0;
                
                var newsSidebarShowAnimation = new DoubleAnimation
                {
                    To = 1,
                    Duration = TimeSpan.FromMilliseconds(300),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                NewsSidebar.BeginAnimation(UIElement.OpacityProperty, newsSidebarShowAnimation);
            }
            
            DebugWindow.AddDebugMessage("👁️ [MainWindow] Barre mostrate + VIDEO RIPRISTINATO (mouse hover)");
        }
        
        private void FindAndShowStatusBar()
        {
            if (this.Content is Border border && border.Child is Grid mainGrid)
            {
                foreach (var child in mainGrid.Children)
                {
                    if (child is Grid childGrid)
                    {
                        foreach (var grandChild in childGrid.Children)
                        {
                            if (grandChild is Grid statusGrid)
                            {
                                foreach (var statusChild in statusGrid.Children)
                                {
                                    if (statusChild is TextBlock textBlock && textBlock.Name == "StatusText")
                                    {
                                        statusGrid.Visibility = Visibility.Visible;
                                        statusGrid.Opacity = 0;
                                        
                                        var showAnimation = new DoubleAnimation
                                        {
                                            To = 1,
                                            Duration = TimeSpan.FromMilliseconds(300),
                                            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                                        };
                                        
                                        statusGrid.BeginAnimation(UIElement.OpacityProperty, showAnimation);
                                        DebugWindow.AddDebugMessage("🔧 [MainWindow] StatusBar mostrata");
                                        return;
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
        
        // 🔙 TORNA ALLA HOME DI TWEEST (dal player)
        private async void BtnBackToTweest_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                DebugWindow.AddDebugMessage("🔙 [MainWindow] Torna alla home di TWEEST");
                
                // DISABILITA MODALITÀ IMMERSIVA (ripristina barre sistema)
                DisableImmersiveMode();
                
                // NASCONDI/FERMA PLAYER
                var sharedWebView = await SharedPlayerManager.Instance.GetSharedWebView();
                if (sharedWebView != null)
                {
                    // Ferma video
                    sharedWebView.NavigateToString("<html><body style='background:#000'></body></html>");
                    
                    // Rimuovi dal ContentGrid
                    if (ContentGrid.Children.Contains(sharedWebView))
                    {
                        ContentGrid.Children.Remove(sharedWebView);
                    }
                    
                    sharedWebView.Visibility = Visibility.Collapsed;
                }
                
                // Nascondi pulsante "← TWEEST"
                BtnBackToTweest.Visibility = Visibility.Collapsed;
                
                // 🎯 TORNA ALLA PAGINA SORGENTE (TWEEST3, TWEESTSPORT o DOCUMENTARY)
                DebugWindow.AddDebugMessage($"🎯 [MainWindow] Tornando a: {_immersiveSourcePage}");
                await NavigateAsync(_immersiveSourcePage);
                
                // 💾 Riapri dialog se era aperto (SOLO PER TWEEST3)
                if (_shouldReopenDialog && _lastOpenedContent != null && _tweest3Page != null && _immersiveSourcePage == "TWEEST3")
                {
                    await Task.Delay(500); // Attendi che TWEEST3 sia caricato
                    _tweest3Page.ReopenLastDialog(_lastOpenedContent);
                    _shouldReopenDialog = false;
                    DebugWindow.AddDebugMessage("📺 [MainWindow] Dialog riaperto automaticamente");
                }
                
                string pageName;
                if (_immersiveSourcePage == "TWEEST3")
                {
                    pageName = "TWEEST";
                }
                else if (_immersiveSourcePage == "TWEESTSPORT")
                {
                    pageName = "TWEEST SPORT";
                }
                else if (_immersiveSourcePage == "DOCUMENTARY")
                {
                    pageName = "TWEEST DOCUMENTARY";
                }
                else
                {
                    pageName = "Home";
                }

                ShowNotification($"🔙 Tornato a {pageName}", NotificationType.Success);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore tornando a TWEEST: {ex.Message}");
            }
        }
        
        // 📺 DATI EPISODI PER NAVIGAZIONE
        private List<DialogEpisode>? _currentEpisodes;
        private int _currentEpisodeIndex = -1;
        private Action<DialogEpisode>? _onEpisodeChange;
        
        // 💾 STATO DIALOG PER RIAPERTURA
        private HybridContent? _lastOpenedContent;
        private bool _shouldReopenDialog = false;
        
        // 📺 INFO STREAMING PER STATUSBAR
        private string _currentStreamingTitle = "";
        private string _currentStreamingDescription = "";
        
        // 🎯 TRACKING SORGENTE MODALITÀ IMMERSIVA
        private string _immersiveSourcePage = "TWEEST3"; // "TWEEST3" o "TWEESTSPORT"
        
        // 🎬 TWEEST FULLSCREEN PLAYER
        public async void ShowTweestFullscreen(string videoUrl, string title, List<DialogEpisode>? episodes = null, int currentEpisodeIndex = -1, Action<DialogEpisode>? onEpisodeChange = null, HybridContent? sourceContent = null, string sourcePage = "TWEEST3")
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [MainWindow] Apertura TWEEST fullscreen: {title}");

                // 🛡️ SAFEGUARD: Imposta provider solo se non già impostato (evita sovrascrittura da PlayDialogContentWithProvider)
                var currentProvider = SharedPlayerManager.Instance.CurrentWebPlaybackProvider;
                if (string.IsNullOrWhiteSpace(currentProvider))
                {
                    var urlLower = (videoUrl ?? "").ToLowerInvariant();
                    if (urlLower.Contains("mixdrop") || urlLower.Contains("stayonline"))
                    {
                        SharedPlayerManager.Instance.SetWebPlaybackProvider("Mixdrop");
                        DebugWindow.AddDebugMessage($"🎬 [MainWindow] Provider inferito da URL: Mixdrop");
                    }
                    else if (urlLower.Contains("maxstream") || urlLower.Contains("uprot") || urlLower.Contains("maxmon") || urlLower.Contains("mz2v"))
                    {
                        SharedPlayerManager.Instance.SetWebPlaybackProvider("Maxstream");
                        DebugWindow.AddDebugMessage($"🎬 [MainWindow] Provider inferito da URL: Maxstream");
                    }
                }
                else
                {
                    DebugWindow.AddDebugMessage($"🎬 [MainWindow] Provider già impostato: {currentProvider}");
                }
                
                // 🎯 SALVA SORGENTE MODALITÀ IMMERSIVA
                _immersiveSourcePage = sourcePage;
                DebugWindow.AddDebugMessage($"🎯 [MainWindow] Sorgente immersiva: {_immersiveSourcePage}");
                
                // Salva dati episodi se forniti
                _currentEpisodes = episodes;
                _currentEpisodeIndex = currentEpisodeIndex;
                _onEpisodeChange = onEpisodeChange;
                
                // 💾 Salva contenuto per riapertura dialog
                _lastOpenedContent = sourceContent;
                _shouldReopenDialog = true;
                
                // 📺 Salva info streaming per StatusBar
                _currentStreamingTitle = title;
                _currentStreamingDescription = sourceContent?.Description ?? "";
                
                if (episodes != null && episodes.Any())
                {
                    DebugWindow.AddDebugMessage($"📺 [MainWindow] Episodi impostati: {episodes.Count}, Corrente: {currentEpisodeIndex + 1}");
                }
                
                // AUTO-INIZIALIZZAZIONE: Assicura che il WebView2 condiviso sia pronto
                await EnsureSharedWebViewInitialized();
                
                // USA IL WEBVIEW2 CONDIVISO
                var sharedWebView = await SharedPlayerManager.Instance.GetSharedWebView();
                if (sharedWebView == null || sharedWebView.CoreWebView2 == null)
                {
                    DebugWindow.AddDebugMessage("❌ [MainWindow] WebView2 condiviso non pronto");
                    ShowNotification("❌ Player non disponibile", NotificationType.Error);
                    return;
                }
                
                // Nascondi tutte le pagine
                HomePageControl.Visibility = Visibility.Collapsed;
                if (_tweestPage != null) _tweestPage.Visibility = Visibility.Collapsed;
                if (_tweest3Page != null) _tweest3Page.Visibility = Visibility.Collapsed;
                if (_iptvPage != null)
                {
                    _iptvPage.DetachSharedPlayer();
                    _iptvPage.Visibility = Visibility.Collapsed;
                }
                
                // Sposta WebView2 condiviso al ContentGrid
                if (sharedWebView.Parent is Panel oldParent)
                {
                    oldParent.Children.Remove(sharedWebView);
                }
                
                if (!ContentGrid.Children.Contains(sharedWebView))
                {
                    ContentGrid.Children.Add(sharedWebView);
                    Grid.SetRow(sharedWebView, 0);
                    Grid.SetColumn(sharedWebView, 0);
                    Panel.SetZIndex(sharedWebView, 1); // SOTTO i pulsanti episodi (ZIndex 10000)
                }
                
                sharedWebView.Visibility = Visibility.Visible;
                Panel.SetZIndex(sharedWebView, 1); // Assicura che sia sempre sotto
                
                // MOSTRA PULSANTE "← TWEEST"
                BtnBackToTweest.Visibility = Visibility.Visible;
                
                // ATTIVA FULLSCREEN IMMERSIVO (con pulsante news per TWEEST)
                EnableImmersiveMode(showNewsButton: true);

                UpdateMixdropPopupKillerToggleUI();
                
                // HANDLER NAVIGAZIONE COMPLETATA: Mostra pulsanti episodi nella StatusBar quando video è caricato
                void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
                {
                    if (e.IsSuccess && _isImmersiveMode && _currentEpisodes != null && _currentEpisodes.Any())
                    {
                        Dispatcher.Invoke(() =>
                        {
                            UpdateEpisodeButtons();
                            DebugWindow.AddDebugMessage($"📺 [Immersive] Pulsanti episodi StatusBar attivati DOPO caricamento video ({_currentEpisodes.Count} episodi)");
                        });
                    }
                    
                    // Rimuovi handler dopo primo caricamento
                    if (sharedWebView.CoreWebView2 != null)
                    {
                        sharedWebView.CoreWebView2.NavigationCompleted -= OnNavigationCompleted;
                    }
                }
                
                // Registra handler PRIMA della navigazione
                if (sharedWebView.CoreWebView2 != null)
                {
                    sharedWebView.CoreWebView2.NavigationCompleted += OnNavigationCompleted;
                }
                
                // ✅ CARICA DIRETTAMENTE L'URL DEL PLAYER (senza iframe wrapper)
                // Questo permette ai controlli del player (fullscreen, play, etc.) di funzionare correttamente
                DebugWindow.AddDebugMessage($"🎬 [MainWindow] Navigazione diretta a: {videoUrl}");
                sharedWebView.Source = new Uri(videoUrl);
                
                // 🎬 TESTO STATUSBAR SCORREVOLE CON INFO STREAMING (con delay per calcolo larghezza)
                await Task.Delay(100); // Attendi rendering StatusBar
                StartStreamingStatusText();
                DebugWindow.AddDebugMessage($"✅ [MainWindow] TWEEST fullscreen attivato: {title}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [MainWindow] Errore TWEEST fullscreen: {ex.Message}");
                ShowNotification("❌ Errore apertura player", NotificationType.Error);
            }
        }
        
        // 📺 GESTIONE PULSANTI EPISODI (INTEGRATI NELLA STATUSBAR)
        private void UpdateEpisodeButtons()
        {
            if (_currentEpisodes == null || !_currentEpisodes.Any())
            {
                BtnPrevEpisode.Visibility = Visibility.Collapsed;
                BtnNextEpisode.Visibility = Visibility.Collapsed;
                return;
            }
            
            // Mostra i pulsanti nella StatusBar
            BtnPrevEpisode.Visibility = Visibility.Visible;
            BtnNextEpisode.Visibility = Visibility.Visible;
            
            // Disabilita "Precedente" se siamo al primo episodio
            BtnPrevEpisode.IsEnabled = _currentEpisodeIndex > 0;
            BtnPrevEpisode.Opacity = _currentEpisodeIndex > 0 ? 1.0 : 0.5;
            
            // Disabilita "Successivo" se siamo all'ultimo episodio
            BtnNextEpisode.IsEnabled = _currentEpisodeIndex < _currentEpisodes.Count - 1;
            BtnNextEpisode.Opacity = _currentEpisodeIndex < _currentEpisodes.Count - 1 ? 1.0 : 0.5;
            
            DebugWindow.AddDebugMessage($" [Episodes] Pulsanti StatusBar aggiornati: Prev={BtnPrevEpisode.IsEnabled}, Next={BtnNextEpisode.IsEnabled}");
        }
        
        //  TIMER SCORRIMENTO STATUSBAR
        private DispatcherTimer? _scrollTimer;
        private double _scrollOffset = 0;
        
        // 📰 NEWS SIDEBAR (INTEGRATA NELLA STRUTTURA PRINCIPALE)
        private DispatcherTimer? _newsScrollTimer;
        private double _newsScrollOffset = 0;
        private bool _isNewsSidebarVisible = false;
        
        // Helper per aggiungere testo colorato con TWEEST 3 (ROSSO), TWEEST SPORT (VERDE) o TWEEST DOCUMENTARY (ORO)
        private void AddColoredText(string fullText)
        {
            // 🎯 DETERMINA COLORE E TESTO BASATO SULLA SORGENTE
            string tweestText;
            Color tweestColor;
            string emoji;
            Color remainingColor;

            if (_immersiveSourcePage == "TWEESTSPORT")
            {
                tweestText = "TWEEST SPORT";
                tweestColor = Color.FromRgb(0, 200, 83);   // Verde sportivo
                emoji = "🏆";
                remainingColor = Color.FromRgb(255, 140, 0); // Arancione come prima
            }
            else if (_immersiveSourcePage == "DOCUMENTARY")
            {
                tweestText = "TWEEST DOCUMENTARY";
                // Sfondo StatusBar per Documentary è oro → usa testo quasi nero per massima leggibilità
                tweestColor = Color.FromRgb(10, 10, 10);
                emoji = "📚";
                remainingColor = Color.FromRgb(10, 10, 10);
            }
            else
            {
                tweestText = "TWEEST 3";
                tweestColor = Color.FromRgb(229, 9, 20);   // Rosso Netflix
                emoji = "🎬";
                remainingColor = Color.FromRgb(255, 140, 0); // Arancione come prima
            }
            
            // Emoji
            StatusText.Inlines.Add(new Run($"{emoji} ") 
            { 
                Foreground = new SolidColorBrush(Color.FromRgb(255, 140, 0)),
                FontWeight = FontWeights.Bold 
            });
            
            // Nome app (TWEEST 3, TWEEST SPORT, TWEEST DOCUMENTARY)
            StatusText.Inlines.Add(new Run(tweestText) 
            { 
                Foreground = new SolidColorBrush(tweestColor),
                FontWeight = FontWeights.Bold 
            });
            
            // Resto del testo (rimuovi emoji + nome app dall'inizio)
            string remainingText = fullText.Replace($"{emoji} {tweestText}", "");
            StatusText.Inlines.Add(new Run(remainingText) 
            { 
                Foreground = new SolidColorBrush(remainingColor),
                FontWeight = FontWeights.Bold 
            });
        }
        
        private void StartStreamingStatusText()
        {
            try
            {
                // Ferma timer precedente se esiste
                _scrollTimer?.Stop();
                
                // 🎯 TESTO DINAMICO BASATO SULLA SORGENTE
                string prefix;
                if (_immersiveSourcePage == "TWEESTSPORT")
                {
                    prefix = "🏆 TWEEST SPORT STA STRIMMANDO";
                }
                else if (_immersiveSourcePage == "DOCUMENTARY")
                {
                    prefix = "📚 TWEEST DOCUMENTARY STA STRIMMANDO";
                }
                else
                {
                    prefix = "🎬 TWEEST 3 STA STRIMMANDO";
                }
                
                // Crea testo completo con info streaming (DESCRIZIONE COMPLETA, NO TRONCAMENTO)
                string fullText = $"{prefix}: {_currentStreamingTitle}";
                if (!string.IsNullOrEmpty(_currentStreamingDescription))
                {
                    // Usa descrizione COMPLETA (no troncamento)
                    fullText += $" - {_currentStreamingDescription}";
                }
                
                // DUPLICA il testo per loop continuo senza pause (testo + spazio + testo)
                string scrollingText = fullText + "     •••     " + fullText;
                
                DebugWindow.AddDebugMessage($"🎬 [StatusBar] Testo completo ({fullText.Length} caratteri): {fullText.Substring(0, Math.Min(100, fullText.Length))}...");
                
                // Imposta testo DUPLICATO con TWEEST 3 in ROSSO
                StatusText.Inlines.Clear();
                
                // PRIMA COPIA DEL TESTO
                AddColoredText(fullText);
                
                // SEPARATORE
                StatusText.Inlines.Add(new Run("     •••     ") 
                { 
                    Foreground = new SolidColorBrush(Color.FromRgb(255, 140, 0)),
                    FontWeight = FontWeights.Bold 
                });
                
                // SECONDA COPIA DEL TESTO (per loop continuo)
                AddColoredText(fullText);
                
                // Reset offset e posizione iniziale
                _scrollOffset = 0;
                Canvas.SetLeft(StatusText, 0);
                Canvas.SetTop(StatusText, 5);
                
                string colorName;
                string appName;
                if (_immersiveSourcePage == "TWEESTSPORT")
                {
                    colorName = "VERDE";
                    appName = "TWEEST SPORT";
                }
                else if (_immersiveSourcePage == "DOCUMENTARY")
                {
                    colorName = "ORO";
                    appName = "TWEEST DOCUMENTARY";
                }
                else
                {
                    colorName = "ROSSO";
                    appName = "TWEEST 3";
                }
                DebugWindow.AddDebugMessage($"🎬 [StatusBar] Testo DUPLICATO impostato con {appName} in {colorName}, StatusBarGrid.ActualWidth: {StatusBarGrid.ActualWidth}");
            
            // Timer per scorrimento fluido (ogni 50ms)
            _scrollTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(50)
            };
            
            _scrollTimer.Tick += (s, e) =>
            {
                try
                {
                    // Calcola larghezza testo COMPLETO (con duplicato) - SENZA LIMITI
                    StatusText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    double fullTextWidth = StatusText.DesiredSize.Width;
                    
                    // Larghezza di UNA SINGOLA copia (metà del totale, circa)
                    double singleTextWidth = fullTextWidth / 2;
                    
                    // Incrementa offset per scorrimento da destra a sinistra
                    _scrollOffset += 1.5;
                    
                    // Reset quando la PRIMA copia è completamente uscita a SINISTRA
                    // A questo punto la SECONDA copia è già visibile → loop seamless
                    if (_scrollOffset >= singleTextWidth)
                    {
                        _scrollOffset = 0; // Reset: ricomincia con la prima copia
                        DebugWindow.AddDebugMessage($"🔄 [StatusBar] Loop seamless - singleTextWidth: {singleTextWidth:F0}");
                    }
                    
                    // Usa Canvas.SetLeft per posizionamento assoluto (NO LIMITI DI CONTAINER)
                    // Il Canvas permette al testo di estendersi oltre i suoi bordi
                    Canvas.SetLeft(StatusText, -_scrollOffset);
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"❌ [StatusBar] Errore tick: {ex.Message}");
                }
            };
            
                _scrollTimer.Start();
                DebugWindow.AddDebugMessage("🎬 [StatusBar] Timer avviato");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [StatusBar] Errore scorrimento: {ex.Message}");
            }
        }
        
        private void StopStreamingStatusText()
        {
            _scrollTimer?.Stop();
            _scrollTimer = null;
            _scrollOffset = 0;
            StatusText.RenderTransform = null;
            StatusText.FontWeight = FontWeights.Normal;
            StatusText.Foreground = new SolidColorBrush(Color.FromRgb(180, 180, 180)); // Grigio normale
            StatusText.HorizontalAlignment = HorizontalAlignment.Center; // Torna al centro
            StatusText.Text = "Benvenuto in SKY Emulator"; // Ripristina testo normale
        }
        
        // 🎬 CLICK EPISODIO PRECEDENTE
        private void BtnPrevEpisode_Click(object sender, RoutedEventArgs e)
        {
            if (_currentEpisodes == null || _currentEpisodeIndex <= 0) return;
            
            _currentEpisodeIndex--;
            var prevEpisode = _currentEpisodes[_currentEpisodeIndex];
            
            DebugWindow.AddDebugMessage($"⏮️ [Episodes] Episodio precedente: S{prevEpisode.Season}E{prevEpisode.Episode}");
            
            // Notifica cambio episodio
            _onEpisodeChange?.Invoke(prevEpisode);
            
            // Aggiorna stato pulsanti
            UpdateEpisodeButtons();
        }
        
        // 🎬 CLICK PROSSIMO EPISODIO
        private void BtnNextEpisode_Click(object sender, RoutedEventArgs e)
        {
            if (_currentEpisodes == null || _currentEpisodeIndex >= _currentEpisodes.Count - 1) return;
            
            _currentEpisodeIndex++;
            var nextEpisode = _currentEpisodes[_currentEpisodeIndex];
            
            DebugWindow.AddDebugMessage($"⏭️ [Episodes] Prossimo episodio: S{nextEpisode.Season}E{nextEpisode.Episode}");
            
            // Notifica cambio episodio
            _onEpisodeChange?.Invoke(nextEpisode);
            
            // Aggiorna stato pulsanti
            UpdateEpisodeButtons();
        }
        
        // 📰 MOSTRA/NASCONDI NEWS SIDEBAR (TELEGIORNALE)
        public async void ToggleNewsSidebar()
        {
            _isNewsSidebarVisible = !_isNewsSidebarVisible;
            
            if (_isNewsSidebarVisible)
            {
                await ShowNewsSidebar();
            }
            else
            {
                await HideNewsSidebar();
            }
        }
        
        // 📰 MOSTRA NEWS SIDEBAR (INTEGRATA NELLA STRUTTURA PRINCIPALE)
        private async Task ShowNewsSidebar()
        {
            try
            {
                // 📰 CARICA DATI CORRENTI DEL VIDEO IN RIPRODUZIONE
                // 🎯 TESTO DINAMICO BASATO SULLA SORGENTE (TWEEST 3 / SPORT / DOCUMENTARY)
                string baseText;
                if (_immersiveSourcePage == "TWEESTSPORT")
                {
                    baseText = "🏆 TWEEST SPORT";
                }
                else if (_immersiveSourcePage == "DOCUMENTARY")
                {
                    baseText = "📚 TWEEST DOCUMENTARY";
                }
                else
                {
                    baseText = "🎬 TWEEST 3";
                }
                
                string newsText = baseText;
                
                if (!string.IsNullOrEmpty(_currentStreamingTitle))
                {
                    newsText = $"{baseText} - ORA IN RIPRODUZIONE: {_currentStreamingTitle}";
                    
                    // Aggiungi descrizione se disponibile
                    if (!string.IsNullOrEmpty(_currentStreamingDescription))
                    {
                        // Limita descrizione a 200 caratteri per leggibilità
                        string shortDescription = _currentStreamingDescription.Length > 200 
                            ? _currentStreamingDescription.Substring(0, 200) + "..." 
                            : _currentStreamingDescription;
                        newsText += $" • {shortDescription}";
                    }
                }
                
                // Mostra sidebar XAML
                NewsSidebar.Visibility = Visibility.Visible;
                _isNewsSidebarVisible = true;
                
                // Avvia scorrimento
                StartNewsScrolling(newsText);
                
                DebugWindow.AddDebugMessage($"📰 [NewsSidebar] Mostrata (integrata): {newsText.Substring(0, Math.Min(50, newsText.Length))}...");
                
                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [NewsSidebar] Errore mostra: {ex.Message}");
            }
        }
        
        // 📰 NASCONDI NEWS SIDEBAR
        private async Task HideNewsSidebar()
        {
            try
            {
                // Nascondi sidebar XAML
                NewsSidebar.Visibility = Visibility.Collapsed;
                _isNewsSidebarVisible = false;
                
                // Ferma scorrimento
                _newsScrollTimer?.Stop();
                
                DebugWindow.AddDebugMessage("📰 [NewsSidebar] Nascosta");
                
                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [NewsSidebar] Errore nascondi: {ex.Message}");
            }
        }
        
        // 📰 AVVIA SCORRIMENTO NEWS
        private void StartNewsScrolling(string newsText)
        {
            try
            {
                // Ferma timer precedente
                _newsScrollTimer?.Stop();
                
                // DUPLICA il testo per loop continuo
                NewsScrollingText.Text = newsText + "     •••     " + newsText;
                
                // Reset offset
                _newsScrollOffset = 0;
                Canvas.SetLeft(NewsScrollingText, 0);
                
                // Timer per scorrimento fluido (ogni 50ms)
                _newsScrollTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(50)
                };
                
                _newsScrollTimer.Tick += (s, e) =>
                {
                    try
                    {
                        // Calcola larghezza testo COMPLETO (con duplicato)
                        NewsScrollingText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                        double fullTextWidth = NewsScrollingText.DesiredSize.Width;
                        
                        // Larghezza di UNA SINGOLA copia (metà del totale)
                        double singleTextWidth = fullTextWidth / 2;
                        
                        // Incrementa offset per scorrimento da destra a sinistra
                        _newsScrollOffset += 2.0; // Velocità scorrimento
                        
                        // Reset quando la PRIMA copia è completamente uscita a SINISTRA
                        if (_newsScrollOffset >= singleTextWidth)
                        {
                            _newsScrollOffset = 0; // Reset seamless
                        }
                        
                        // Applica trasformazione
                        Canvas.SetLeft(NewsScrollingText, -_newsScrollOffset);
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"❌ [NewsScroll] Errore tick: {ex.Message}");
                    }
                };
                
                _newsScrollTimer.Start();
                DebugWindow.AddDebugMessage("📰 [NewsSidebar] Scorrimento avviato");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [NewsSidebar] Errore avvio scorrimento: {ex.Message}");
            }
        }
        
        // 📰 AGGIORNA TESTO NEWS SIDEBAR
        public void UpdateNewsText(string title, string description = "")
        {
            try
            {
                _currentStreamingTitle = title;
                _currentStreamingDescription = description;
                
                // Aggiorna testo se sidebar è visibile
                if (_isNewsSidebarVisible)
                {
                    string newsText = $"🎬 TWEEST 3 - ORA IN RIPRODUZIONE: {title}";
                    if (!string.IsNullOrEmpty(description))
                    {
                        string shortDescription = description.Length > 200 
                            ? description.Substring(0, 200) + "..." 
                            : description;
                        newsText += $" • {shortDescription}";
                    }
                    
                    StartNewsScrolling(newsText);
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [NewsSidebar] Errore aggiorna testo: {ex.Message}");
            }
        }
    }
}
