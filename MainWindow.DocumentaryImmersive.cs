using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace SKYEmulator
{
    public partial class MainWindow : Window
    {
        /// <summary>
        /// Riproduce un documentario (file video locale scaricato da YouTube) nella modalità immersiva condivisa.
        /// Usa il WebView2 condiviso di SharedPlayerManager e lascia invariata la UI della modalità immersiva.
        /// </summary>
        /// <param name="localFilePath">Percorso completo del file video locale (.mp4)</param>
        /// <param name="title">Titolo del documentario</param>
        /// <param name="channel">Nome del canale YouTube</param>
        public async Task PlayDocumentaryImmersiveAsync(string localFilePath, string title, string channel)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [Immersive] Richiesta play documentario locale: {title} ({localFilePath})");

                // Assicura che il WebView2 condiviso sia pronto
                await EnsureSharedWebViewInitialized();

                var sharedWebView = await SharedPlayerManager.Instance.GetSharedWebView();
                if (sharedWebView == null || sharedWebView.CoreWebView2 == null)
                {
                    DebugWindow.AddDebugMessage("❌ [Immersive] WebView2 condiviso non pronto");
                    ShowNotification("❌ Player non disponibile", NotificationType.Error);
                    return;
                }

                // Nascondi tutte le altre pagine
                HomePageControl.Visibility = Visibility.Collapsed;
                if (_tweestPage != null) _tweestPage.Visibility = Visibility.Collapsed;
                if (_tweest3Page != null) _tweest3Page.Visibility = Visibility.Collapsed;
                if (_tweestSportPage != null) _tweestSportPage.Visibility = Visibility.Collapsed;
                if (_iptvPage != null)
                {
                    _iptvPage.DetachSharedPlayer();
                    _iptvPage.Visibility = Visibility.Collapsed;
                }

                // Sposta il WebView2 condiviso nel ContentGrid principale
                if (sharedWebView.Parent is Panel oldParent)
                {
                    oldParent.Children.Remove(sharedWebView);
                }

                if (!ContentGrid.Children.Contains(sharedWebView))
                {
                    ContentGrid.Children.Add(sharedWebView);
                    Grid.SetRow(sharedWebView, 0);
                    Grid.SetColumn(sharedWebView, 0);
                    Panel.SetZIndex(sharedWebView, 1); // sotto eventuali overlay
                }

                sharedWebView.Visibility = Visibility.Visible;
                Panel.SetZIndex(sharedWebView, 1);

                // Per Documentary MOSTRIAMO il pulsante "indietro" per tornare a TWEEST DOCUMENTARY
                BtnBackToTweest.Visibility = Visibility.Visible;

                // Imposta sorgente immersiva / info streaming per riusare la StatusBar scrollante
                _immersiveSourcePage = "DOCUMENTARY";
                _currentStreamingTitle = title;
                _currentStreamingDescription = $"Canale: {channel}";

                // 🎨 Assicura TEMA ORO già al PRIMO ingresso in immersiva Documentary
                // (evita che le barre restino blu SKY al primo avvio)
                TitleBar.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 215, 0)); // Oro
                StatusBarGrid.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 215, 0));

                // Attiva modalità immersiva con NewsButton attivo (stessa UX di TWEEST fullscreen).
                // L'ingresso in immersiva è quindi sincronizzato con OnPlayReady (5%/cache) del YouTubeDownloadManager.
                EnableImmersiveMode(showNewsButton: true);

                // Naviga DIRETTAMENTE al file MP4 locale (stesso approccio del vecchio YouTubePlayerWindow)
                var fileUri = new Uri(localFilePath).AbsoluteUri;

                DebugWindow.AddDebugMessage($"📍 [Immersive] Navigazione video documentario: {fileUri}");

                // Handler locale per forzare il play del <video> incorporato DOPO che la pagina predefinita di Edge è caricata
                void OnNavigationCompleted(object? s, Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs e)
                {
                    try
                    {
                        if (!e.IsSuccess || sharedWebView.CoreWebView2 == null)
                        {
                            DebugWindow.AddDebugMessage("❌ [Immersive] Navigazione video Documentary fallita o CoreWebView2 null");
                            return;
                        }

                        // Script di autoplay/gating preso dal vecchio YouTubePlayerWindow.LoadVideoInWebView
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

                                    // Fallback: dopo 8 secondi considera comunque lo stato
                                    setTimeout(function() {
                                        if (!video.paused && !video.ended) {
                                            done('timeout-playing');
                                        } else {
                                            done('timeout-no-play');
                                        }
                                    }, 8000);
                                });
                            })();";

                        var _ = sharedWebView.CoreWebView2.ExecuteScriptAsync(script);
                        DebugWindow.AddDebugMessage("▶️ [Immersive] Script autoplay Documentary eseguito dopo NavigationCompleted");
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [Immersive] Errore script autoplay Documentary: {ex.Message}");
                    }
                    finally
                    {
                        // Rimuovi handler per evitare chiamate multiple
                        if (sharedWebView.CoreWebView2 != null)
                        {
                            sharedWebView.CoreWebView2.NavigationCompleted -= OnNavigationCompleted;
                        }
                    }
                }

                if (sharedWebView.CoreWebView2 != null)
                {
                    sharedWebView.CoreWebView2.NavigationCompleted += OnNavigationCompleted;
                    sharedWebView.CoreWebView2.Navigate(fileUri);
                }
                else
                {
                    DebugWindow.AddDebugMessage("❌ [Immersive] CoreWebView2 null durante navigazione Documentary");
                }

                // Aggiorna stato corrente nel SharedPlayerManager (per continuità)
                SharedPlayerManager.Instance.CurrentExternalUrl = fileUri;

                // Avvia testo scorrevole StatusBar con info documentario
                await Task.Delay(100);
                StartStreamingStatusText();

                DebugWindow.AddDebugMessage($"✅ [Immersive] Documentario avviato in modalità immersiva: {title}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Immersive] Errore PlayDocumentaryImmersiveAsync: {ex.Message}");
                ShowNotification($"❌ Errore avvio documentario: {ex.Message}", NotificationType.Error);
            }
        }
    }
}
