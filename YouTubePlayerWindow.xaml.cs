using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace SKYEmulator
{
    public partial class YouTubePlayerWindow : Window
    {
        private string _videoId = "";
        private string _title = "";
        private string _channel = "";
        private bool _isPlaying = false;
        private bool _isFullscreen = false;
        private YouTubeDownloadManager _downloadManager;
        private bool _webViewReady = false;
        private string _pendingVideoPath = "";
        private Process _ytDlpProcess = null;

        // Singleton per evitare download duplicati
        private static YouTubePlayerWindow _currentInstance = null;
        private static string _currentDownloadingVideoId = "";
        
        // ✅ AUTO-HIDE CONTROLLI
        private System.Windows.Threading.DispatcherTimer _hideControlsTimer;
        private System.Windows.Threading.DispatcherTimer _mousePollTimer;
        private bool _controlsVisible = false;
        private Border _controlsFooter;
        private Border _titleOverlay;
        private System.Windows.Point _lastMousePosition;
        private bool _hasLastMousePosition = false;

        // 🎨 DWM: attributi per colorare la barra di titolo (Windows 11+)
        private const int DWMWA_CAPTION_COLOR = 35;
        private const int DWMWA_TEXT_COLOR = 36;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref uint attrValue, int attrSize);

        /// <summary>
        /// Applica un colore arancione alla barra di titolo di sistema, simile a TWEEST DOCUMENTARY.
        /// Funziona solo su Windows che supportano DWMWA_CAPTION_COLOR (best effort, errori ignorati).
        /// </summary>
        private void ApplySystemTitleBarColor()
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;

                // Colore arancione tipo #FFD700 (gold) per la caption
                uint captionColor = 0xFFFFD700; // ARGB
                DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref captionColor, sizeof(uint));

                // Testo bianco per buona leggibilità
                uint textColor = 0xFFFFFFFF;
                DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref textColor, sizeof(uint));
            }
            catch
            {
                // Ignora: se DWM non supporta questi attributi, usiamo i colori di default di sistema
            }
        }

        public YouTubePlayerWindow(string videoId, string title, string channel)
        {
            InitializeComponent();
            _videoId = videoId;
            _title = title;
            _channel = channel;
            
            TxtTitle.Text = title;
            TxtChannel.Text = channel;

            Loaded += YouTubePlayerWindow_Loaded;
            Closing += YouTubePlayerWindow_Closing;
            
            // ✅ SISTEMA AUTO-HIDE BARRE (STILE MODALITÀ IMMERSIVA TWEEST3)
            MouseMove += YouTubePlayerWindow_MouseMove;
            MouseLeave += YouTubePlayerWindow_MouseLeave;

            // ✅ AGGANCIA ANCHE GLI EVENTI DEL WEBVIEW2 (altrimenti il mouse sopra il video non viene rilevato)
            WebViewPlayer.MouseMove += YouTubePlayerWindow_MouseMove;
            WebViewPlayer.MouseLeave += YouTubePlayerWindow_MouseLeave;
            
            // Timer per nascondere controlli dopo 3 secondi
            _hideControlsTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(3)
            };
            _hideControlsTimer.Tick += (s, e) =>
            {
                HideControls();
                _hideControlsTimer.Stop();
            };

            // Timer di polling mouse (serve per intercettare il mouse anche sopra WebView2, come nella modalità fullscreen IPTV)
            _mousePollTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(120)
            };
            _mousePollTimer.Tick += MousePollTimer_Tick;
            _mousePollTimer.Start();
            
            // ✅ MOSTRA CONTROLLI INIZIALMENTE (timer di auto-hide solo in fullscreen)
            Loaded += (s, e) =>
            {
                ShowControls();
                if (_isFullscreen)
                {
                    _hideControlsTimer?.Start();
                }
                DebugWindow.AddDebugMessage("✅ [YouTubePlayer] Controlli mostrati inizialmente");
            };
            
            // Se lo stesso video è già in download, non avviare un nuovo download
            if (_currentDownloadingVideoId == videoId && _currentInstance != null)
            {
                DebugWindow.AddDebugMessage($"⚠️ [YouTubePlayer] Video {videoId} già in download, riutilizzo istanza");
                this.Close();
                _currentInstance.Focus();
                return;
            }
            
            // Chiudi istanza precedente se esiste
            if (_currentInstance != null && _currentInstance != this)
            {
                try
                {
                    _currentInstance.Close();
                }
                catch { }
            }
            
            _currentInstance = this;
            _currentDownloadingVideoId = videoId;
        }

        /// <summary>
        /// Ferma il video quando la finestra si chiude
        /// </summary>
        private void YouTubePlayerWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            try
            {
                DebugWindow.AddDebugMessage($"⏹️ [YouTubePlayer] Chiusura finestra - Stop video");

                // Ferma i timer di auto-hide/polling
                _hideControlsTimer?.Stop();
                _mousePollTimer?.Stop();
                
                // Ferma il video
                if (WebViewPlayer?.CoreWebView2 != null)
                {
                    try
                    {
                        WebViewPlayer.CoreWebView2.ExecuteScriptAsync("document.querySelector('video')?.pause();");
                    }
                    catch { }
                }
                
                // Termina il processo yt-dlp se in corso
                if (_ytDlpProcess != null && !_ytDlpProcess.HasExited)
                {
                    try
                    {
                        DebugWindow.AddDebugMessage($"🔪 [YouTubePlayer] Terminazione processo yt-dlp (PID: {_ytDlpProcess.Id})");
                        _ytDlpProcess.Kill();
                        _ytDlpProcess.WaitForExit(5000);
                        DebugWindow.AddDebugMessage($"✅ [YouTubePlayer] Processo yt-dlp terminato");
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [YouTubePlayer] Errore terminazione yt-dlp: {ex.Message}");
                    }
                }
                
                // Ferma il download se in corso
                if (_downloadManager != null)
                {
                    try
                    {
                        _downloadManager.Cancel();
                        _downloadManager = null;
                    }
                    catch { }
                }
                
                // Pulisci il Singleton per permettere nuovi download
                if (_currentInstance == this)
                {
                    _currentInstance = null;
                    _currentDownloadingVideoId = "";
                    DebugWindow.AddDebugMessage($"🔄 [YouTubePlayer] Singleton resettato - Prossimi video potranno essere caricati");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [YouTubePlayer] Errore chiusura: {ex.Message}");
            }
        }

        // ✅ Pulsanti barra superiore (TitleOverlay)

        private void BtnTopHome_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var mainWindow = Application.Current.MainWindow as MainWindow;
                if (mainWindow != null)
                {
                    DebugWindow.AddDebugMessage("🏠 [YouTubePlayer] Ritorno a TWEEST DOCUMENTARY dalla barra superiore");
                    mainWindow.Navigate("DOCUMENTARY");
                }
                Close();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [YouTubePlayer] Errore BtnTopHome: {ex.Message}");
            }
        }

        private void BtnTopMinimize_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                this.WindowState = WindowState.Minimized;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [YouTubePlayer] Errore minimizza: {ex.Message}");
            }
        }

        private void BtnTopWindowMode_Click(object sender, RoutedEventArgs e)
        {
            // Riusa la stessa logica del pulsante fullscreen in basso
            BtnFullscreen_Click(sender, e);
        }

        private void BtnTopClose_Click(object sender, RoutedEventArgs e)
        {
            BtnClose_Click(sender, e);
        }

        /// <summary>
        /// Entra in fullscreen custom (senza usare WindowState.Maximized)
        /// </summary>
        private void EnterFullscreen()
        {
            try
            {
                var screenWidth = SystemParameters.PrimaryScreenWidth;
                var screenHeight = SystemParameters.PrimaryScreenHeight;

                WindowStyle = WindowStyle.None; // nascondi barra di sistema in fullscreen
                ResizeMode = ResizeMode.NoResize;
                WindowState = WindowState.Normal; // mantieni Normal per avere coordinate mouse stabili
                Left = 0;
                Top = 0;
                Width = screenWidth;
                Height = screenHeight;
                Topmost = true;

                _isFullscreen = true;
                BtnFullscreen.Content = "🔙 Esci Fullscreen";
                DebugWindow.AddDebugMessage("⛶ [YouTubePlayer] Entrato in fullscreen (custom)");

                // In fullscreen partiamo con le barre visibili come in modalità immersiva
                ShowControls();
                _hideControlsTimer?.Stop();
                _hideControlsTimer?.Start();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [YouTubePlayer] Errore EnterFullscreen: {ex.Message}");
            }
        }

        /// <summary>
        /// Esce dal fullscreen custom e torna finestra centrata 1280x720
        /// </summary>
        private void ExitFullscreen()
        {
            try
            {
                Topmost = false;
                ResizeMode = ResizeMode.CanResize;
                WindowStyle = WindowStyle.SingleBorderWindow; // ripristina barra di sistema in modalità finestra
                WindowState = WindowState.Normal;

                Width = 1280;
                Height = 720;

                // Centra manualmente sullo schermo
                var screenWidth = SystemParameters.PrimaryScreenWidth;
                var screenHeight = SystemParameters.PrimaryScreenHeight;
                Left = (screenWidth - Width) / 2;
                Top = (screenHeight - Height) / 2;

                _isFullscreen = false;
                BtnFullscreen.Content = "⛶ Fullscreen";
                DebugWindow.AddDebugMessage("🔙 [YouTubePlayer] Uscito da fullscreen (custom)");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [YouTubePlayer] Errore ExitFullscreen: {ex.Message}");
            }
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            // ✅ SALVA RIFERIMENTO AL FOOTER PER AUTO-HIDE
            _controlsFooter = FindFooterBorder();
            if (_controlsFooter != null)
            {
                _controlsFooter.Opacity = 1; // Inizialmente visibile
                DebugWindow.AddDebugMessage("✅ [YouTubePlayer] Footer trovato e salvato");
            }
            else
            {
                DebugWindow.AddDebugMessage("⚠️ [YouTubePlayer] Footer NON trovato!");
            }

            // ✅ INIZIALIZZA BARRA TITOLO (TitleOverlay)
            _titleOverlay = TitleOverlay;
            if (_titleOverlay != null)
            {
                // In modalità finestra usiamo la barra di sistema; l'overlay verrà usato solo in fullscreen
                _titleOverlay.Opacity = 0;
                _titleOverlay.Visibility = Visibility.Collapsed;
                TxtTitleTop.Text = _title;
                TxtChannelTop.Text = _channel;
                DebugWindow.AddDebugMessage("✅ [YouTubePlayer] TitleOverlay inizializzato");
            }
            else
            {
                DebugWindow.AddDebugMessage("⚠️ [YouTubePlayer] TitleOverlay NON trovato!");
            }

            // Colora la barra di titolo di sistema in modalità finestra (best effort)
            if (!_isFullscreen)
            {
                ApplySystemTitleBarColor();
            }
        }
        
        /// <summary>
        /// Trova il Border del footer (Grid.Row="1")
        /// </summary>
        private Border FindFooterBorder()
        {
            if (this.Content is Grid mainGrid)
            {
                foreach (var child in mainGrid.Children)
                {
                    if (child is Border border && Grid.GetRow(border) == 1)
                    {
                        DebugWindow.AddDebugMessage($"✅ [YouTubePlayer] Footer Border trovato");
                        return border;
                    }
                }
            }
            DebugWindow.AddDebugMessage($"❌ [YouTubePlayer] Footer Border NON trovato nel Grid");
            return null;
        }

        private async void YouTubePlayerWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [YouTubePlayer] Finestra caricata per: {_videoId}");
                
                // Inizializza WebView2 subito
                await WebViewPlayer.EnsureCoreWebView2Async(null);
                _webViewReady = true;
                DebugWindow.AddDebugMessage($"✅ [YouTubePlayer] WebView2 pronto");
                
                // Se c'è un video in sospeso, caricalo ora
                if (!string.IsNullOrEmpty(_pendingVideoPath))
                {
                    DebugWindow.AddDebugMessage($"📂 [YouTubePlayer] Caricamento video in sospeso");
                    LoadVideoInWebView(_pendingVideoPath);
                    _pendingVideoPath = "";
                }
                
                // Inizializza il download
                await InitializeWebView2();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [YouTubePlayer] Errore: {ex.Message}");
                MessageBox.Show($"Errore: {ex.Message}", "YouTube Player", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Inizializza il download e carica il video YouTube
        /// </summary>
        private async Task InitializeWebView2()
        {
            try
            {
                DebugWindow.AddDebugMessage($"📺 [YouTubePlayer] Inizio preparazione video...");
                
                // Crea il download manager
                _downloadManager = new YouTubeDownloadManager(_videoId);
                
                // Sottoscrivi agli eventi
                _downloadManager.OnProgressChanged += (progress) =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        ProgressBar.Value = progress;
                        TxtProgress.Text = $"{progress}%";
                        TxtLoading.Text = $"⏳ Download: {progress}%";
                    });
                };

                _downloadManager.OnStatusChanged += (status) =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        TxtLoading.Text = status;
                        TxtStatus.Text = status;
                    });
                };

                _downloadManager.OnPlayReady += (filePath) =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        DebugWindow.AddDebugMessage($"▶ [YouTubePlayer] Video pronto per la riproduzione locale (download ancora in corso)...");
                        // Salva il processo per terminarlo dopo
                        _ytDlpProcess = _downloadManager.CurrentProcess;

                        // Messaggio chiaro all'utente
                        TxtLoading.Text = "▶ Video pronto, download ancora in corso...";
                        TxtStatus.Text = "▶ Video pronto, download ancora in corso...";
                        
                        // ✅ NON NASCONDERE LOADER QUI - Fallo in LoadVideoInWebView quando il file è veramente caricato
                        LoadVideoInWebView(filePath);
                    });
                };

                _downloadManager.OnError += (ex) =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        DebugWindow.AddDebugMessage($"❌ [YouTubePlayer] Errore download: {ex.Message}");
                        MessageBox.Show($"Errore: {ex.Message}", "YouTube Player", MessageBoxButton.OK, MessageBoxImage.Error);
                    });
                };

                // Avvia il download in background (NON bloccante)
                _ = _downloadManager.DownloadAsync();
                DebugWindow.AddDebugMessage($"🎬 [YouTubePlayer] Download avviato in background");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [YouTubePlayer] Errore: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Carica il video nel WebView2
        /// </summary>
        private async void LoadVideoInWebView(string filePath)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [YouTubePlayer] Caricamento video in WebView2...");
                
                // Se il WebView non è ancora pronto, salva il percorso e aspetta
                if (!_webViewReady)
                {
                    _pendingVideoPath = filePath;
                    DebugWindow.AddDebugMessage($"⏳ [YouTubePlayer] WebView non pronto, salvo percorso in sospeso");
                    return;
                }
                
                // Inizializza WebView2 se necessario
                if (WebViewPlayer.CoreWebView2 == null)
                {
                    await WebViewPlayer.EnsureCoreWebView2Async(null);
                }
                
                // ✅ VERIFICA CHE IL FILE ESISTA E SIA LEGGIBILE
                if (!File.Exists(filePath))
                {
                    DebugWindow.AddDebugMessage($"⏳ [YouTubePlayer] File non ancora creato, aspetto...");
                    // Aspetta fino a 5 secondi che il file sia creato
                    for (int i = 0; i < 50; i++)
                    {
                        if (File.Exists(filePath))
                        {
                            DebugWindow.AddDebugMessage($"✅ [YouTubePlayer] File trovato dopo {i * 100}ms");
                            break;
                        }
                        await Task.Delay(100);
                    }
                }
                
                // Naviga al file locale
                var fileUri = new Uri(filePath).AbsoluteUri;
                DebugWindow.AddDebugMessage($"📍 [YouTubePlayer] Navigazione a: {fileUri}");
                WebViewPlayer.CoreWebView2.Navigate(fileUri);
                
                DebugWindow.AddDebugMessage($"✅ [YouTubePlayer] Video caricato nel WebView");
                
                // ✅ ASPETTA CHE IL VIDEO SIA VERAMENTE CARICATO NEL WEBVIEW (evento playing / readyState)
                try
                {
                    var script = @"
                        (function() {
                            return new Promise(function(resolve) {
                                const video = document.querySelector('video');
                                if (!video) { resolve('no-video'); return; }

                                const done = function(status) { resolve(status); };

                                // Se il video è già in riproduzione e pronto
                                if (!video.paused && !video.ended && video.readyState >= 2) {
                                    done('already-playing');
                                    return;
                                }

                                const onPlaying = function() {
                                    video.removeEventListener('playing', onPlaying);
                                    done('playing');
                                };

                                video.addEventListener('playing', onPlaying);

                                try {
                                    video.play().catch(function(e) {
                                        done('play-error:' + e.message);
                                    });
                                } catch (e) {
                                    done('play-error:' + e.message);
                                }

                                // Fallback: dopo 8 secondi considera comunque pronto
                                setTimeout(function() {
                                    if (!video.paused && !video.ended) {
                                        done('timeout-playing');
                                    } else {
                                        done('timeout-no-play');
                                    }
                                }, 8000);
                            });
                        })();";

                    var result = await WebViewPlayer.CoreWebView2.ExecuteScriptAsync(script);
                    DebugWindow.AddDebugMessage($"▶️ [YouTubePlayer] Risultato autoplay: {result}");
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [YouTubePlayer] Autoplay fallito: {ex.Message}");
                }

                // ✅ NASCONDI IL LOADER SOLO QUANDO IL VIDEO È PRONTO (o abbiamo tentato seriamente di avviare il play)
                LoadingOverlay.Visibility = Visibility.Collapsed;
                BtnPlayPause.IsEnabled = true;
                BtnPlayPause.Content = "⏸ Pausa";
                _isPlaying = true;
                
                DebugWindow.AddDebugMessage($"👁️ [YouTubePlayer] Loader nascosto - Video pronto");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [YouTubePlayer] Errore caricamento: {ex.Message}");
            }
        }

        /// <summary>
        /// Apre il video YouTube nel browser predefinito (fallback)
        /// </summary>
        private void OpenYouTubeVideo()
        {
            try
            {
                var youtubeUrl = $"https://www.youtube.com/watch?v={_videoId}";
                DebugWindow.AddDebugMessage($"🌐 [YouTubePlayer] Apertura YouTube: {youtubeUrl}");
                
                Process.Start(new ProcessStartInfo
                {
                    FileName = youtubeUrl,
                    UseShellExecute = true
                });

                DebugWindow.AddDebugMessage($"✅ [YouTubePlayer] YouTube aperto nel browser");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [YouTubePlayer] Errore apertura YouTube: {ex.Message}");
            }
        }

        private void BtnPlayPause_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_isPlaying)
                {
                    // Pausa il video tramite JavaScript
                    WebViewPlayer.CoreWebView2.ExecuteScriptAsync("document.querySelector('video').pause();");
                    BtnPlayPause.Content = "▶ Play";
                    _isPlaying = false;
                }
                else
                {
                    // Riprendi il video tramite JavaScript
                    WebViewPlayer.CoreWebView2.ExecuteScriptAsync("document.querySelector('video').play();");
                    BtnPlayPause.Content = "⏸ Pausa";
                    _isPlaying = true;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [YouTubePlayer] Errore play/pause: {ex.Message}");
            }
        }

        private void BtnFullscreen_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_isFullscreen)
                {
                    ExitFullscreen();
                }
                else
                {
                    EnterFullscreen();
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [YouTubePlayer] Errore fullscreen: {ex.Message}");
            }
        }

        private void BtnOpenYouTube_Click(object sender, RoutedEventArgs e)
        {
            OpenYouTubeVideo();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Close();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [YouTubePlayer] Errore chiusura: {ex.Message}");
            }
        }
        
        // ✅ AUTO-HIDE CONTROLLI (logica identica alla modalità immersiva di MainWindow)
        private void YouTubePlayerWindow_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            try
            {
                // In modalità finestra non applichiamo auto-hide: barre sempre visibili
                if (!_isFullscreen) return;

                var mousePosition = e.GetPosition(this);
                var windowHeight = this.ActualHeight;

                // Se il mouse è nei primi 80px dall'alto O negli ultimi 50px dal basso, mostra le barre
                if (mousePosition.Y <= 80 || mousePosition.Y >= windowHeight - 50)
                {
                    ShowControls();

                    // FERMA il timer - le barre rimangono visibili finché il mouse è sopra
                    _hideControlsTimer?.Stop();
                }
                else
                {
                    // Se il mouse è fuori dall'area barre, avvia il timer per nascondere dopo 3 secondi
                    if (_hideControlsTimer != null && !_hideControlsTimer.IsEnabled && _controlsVisible)
                    {
                        _hideControlsTimer.Start();
                    }
                }
            }
            catch { }
        }
        
        private void YouTubePlayerWindow_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (!_isFullscreen) return;

            _hideControlsTimer?.Stop();
            _hideControlsTimer?.Start();
        }
        
        private void ShowControls()
        {
            if (_controlsVisible) return;
            
            _controlsVisible = true;
            
            // Animazione fade-in comune
            var fadeIn = new System.Windows.Media.Animation.DoubleAnimation
            {
                From = 0,
                To = 1,
                Duration = TimeSpan.FromMilliseconds(200)
            };

            // Footer controlli in basso
            if (_controlsFooter != null)
            {
                _controlsFooter.Visibility = Visibility.Visible;
                _controlsFooter.BeginAnimation(UIElement.OpacityProperty, fadeIn);
            }

            // Barra titolo in alto (solo in fullscreen, come modalità immersiva)
            if (_titleOverlay != null && _isFullscreen)
            {
                _titleOverlay.Visibility = Visibility.Visible;
                var fadeInTop = new System.Windows.Media.Animation.DoubleAnimation
                {
                    From = 0,
                    To = 1,
                    Duration = TimeSpan.FromMilliseconds(200)
                };
                _titleOverlay.BeginAnimation(UIElement.OpacityProperty, fadeInTop);
            }

            // Riavvia il timer di auto-hide se è fermo, così la barra può tornare a nascondersi
            if (_hideControlsTimer != null && !_hideControlsTimer.IsEnabled)
            {
                _hideControlsTimer.Stop();
                _hideControlsTimer.Start();
            }

            DebugWindow.AddDebugMessage("👁️ [YouTubePlayer] Controlli mostrati");
        }
        
        private void HideControls()
        {
            if (!_controlsVisible) return;
            
            _controlsVisible = false;
            
            // Footer controlli in basso
            if (_controlsFooter != null)
            {
                var fadeOut = new System.Windows.Media.Animation.DoubleAnimation
                {
                    From = 1,
                    To = 0,
                    Duration = TimeSpan.FromMilliseconds(200)
                };
                fadeOut.Completed += (s, e) =>
                {
                    _controlsFooter.Visibility = Visibility.Collapsed;
                };
                _controlsFooter.BeginAnimation(UIElement.OpacityProperty, fadeOut);
            }

            // Barra titolo in alto
            if (_titleOverlay != null)
            {
                var fadeOutTop = new System.Windows.Media.Animation.DoubleAnimation
                {
                    From = 1,
                    To = 0,
                    Duration = TimeSpan.FromMilliseconds(200)
                };
                fadeOutTop.Completed += (s, e) =>
                {
                    _titleOverlay.Visibility = Visibility.Collapsed;
                };
                _titleOverlay.BeginAnimation(UIElement.OpacityProperty, fadeOutTop);
            }

            DebugWindow.AddDebugMessage("🙈 [YouTubePlayer] Controlli nascosti");
        }

        private void MousePollTimer_Tick(object sender, EventArgs e)
        {
            try
            {
                // Auto-hide tramite polling solo in fullscreen
                if (!_isFullscreen) return;

                // Polling posizione mouse rispetto alla finestra (funziona anche sopra WebView2)
                var position = Mouse.GetPosition(this);
                var windowHeight = this.ActualHeight;

                // Se il mouse è fuori dalla finestra, comportati come MouseLeave
                if (position.Y < 0 || position.Y > windowHeight)
                {
                    _hideControlsTimer?.Stop();
                    _hideControlsTimer?.Start();
                    _hasLastMousePosition = false;
                    return;
                }

                // Considera solo i cambi di posizione come "movimento"
                if (_hasLastMousePosition && position == _lastMousePosition)
                {
                    return; // mouse fermo: lascia lavorare il timer di auto-hide
                }

                _hasLastMousePosition = true;
                _lastMousePosition = position;

                // Replica la logica di YouTubePlayerWindow_MouseMove (80px top, 50px bottom)
                if (position.Y <= 80 || position.Y >= windowHeight - 50)
                {
                    ShowControls();

                    // FERMA il timer - le barre rimangono visibili finché il mouse è sopra
                    _hideControlsTimer?.Stop();
                }
                else
                {
                    // Se il mouse è fuori dall'area barre, avvia il timer per nascondere dopo 3 secondi
                    if (_hideControlsTimer != null && !_hideControlsTimer.IsEnabled && _controlsVisible)
                    {
                        _hideControlsTimer.Start();
                    }
                }
            }
            catch
            {
                // Ignora eventuali errori sporadici di polling
            }
        }
    }
}
