using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Wpf;

namespace SKYEmulator
{
    public partial class DocumentaryPlayerWindow : Window
    {
        private DocumentaryItem _documentary;
        private bool _isFullscreen = true; // ✅ PARTE GIÀ IN FULLSCREEN
        
        // ✅ SISTEMA AUTO-HIDE BARRE COME TWEEST IMMERSIVO
        private DispatcherTimer? _hideControlsTimer;
        private bool _controlsVisible = true;
        private Border? _footerBorder; // ✅ RIFERIMENTO AL FOOTER

        public DocumentaryPlayerWindow(DocumentaryItem documentary)
        {
            InitializeComponent();
            _documentary = documentary;
            
            Loaded += DocumentaryPlayerWindow_Loaded;
            
            // ✅ SISTEMA AUTO-HIDE BARRE
            MouseMove += DocumentaryPlayerWindow_MouseMove;
            MouseLeave += DocumentaryPlayerWindow_MouseLeave;
            
            // Timer per nascondere controlli dopo 3 secondi
            _hideControlsTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(3)
            };
            _hideControlsTimer.Tick += (s, e) =>
            {
                HideControls();
                _hideControlsTimer.Stop();
            };
            
            // ✅ MOSTRA CONTROLLI INIZIALMENTE
            Loaded += (s, e) =>
            {
                ShowControls();
                _hideControlsTimer?.Start();
                DebugWindow.AddDebugMessage("✅ [DocumentaryPlayer] Controlli mostrati inizialmente");
            };
        }

        private async void DocumentaryPlayerWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                // Popola le informazioni
                TxtTitle.Text = _documentary.Title;
                TxtChannel.Text = $"Canale: {_documentary.ChannelTitle}";
                TxtDescription.Text = _documentary.Description;
                TxtViewCount.Text = FormatViewCount(_documentary.ViewCount);
                TxtDuration.Text = DocumentarySearchManager.FormatDuration(_documentary.DurationSeconds);
                TxtDate.Text = DocumentarySearchManager.FormatDate(_documentary.PublishedAt);

                // ✅ AGGIORNA PULSANTE FULLSCREEN (già in fullscreen all'apertura)
                BtnFullscreen.Content = "🔙 Esci Fullscreen";
                
                // ✅ SALVA RIFERIMENTO AL FOOTER PER AUTO-HIDE
                _footerBorder = FindFooterBorder();
                if (_footerBorder != null)
                {
                    _footerBorder.Opacity = 1; // Inizialmente visibile
                    DebugWindow.AddDebugMessage("✅ [DocumentaryPlayer] Footer trovato e salvato");
                }
                else
                {
                    DebugWindow.AddDebugMessage("⚠️ [DocumentaryPlayer] Footer NON trovato!");
                }

                // Inizializza WebView2
                await InitializeWebView2();

                DebugWindow.AddDebugMessage($"▶ [DocumentaryPlayer] Caricato: {_documentary.Title}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [DocumentaryPlayer] Errore caricamento: {ex.Message}");
                MessageBox.Show($"Errore caricamento player: {ex.Message}", "Documentary Player", 
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// Trova il Border del footer (Grid.Row="2")
        /// </summary>
        private Border? FindFooterBorder()
        {
            if (this.Content is Grid mainGrid)
            {
                foreach (var child in mainGrid.Children)
                {
                    if (child is Border border && Grid.GetRow(border) == 2)
                    {
                        return border;
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Inizializza WebView2 e carica il video YouTube
        /// </summary>
        private async System.Threading.Tasks.Task InitializeWebView2()
        {
            try
            {
                DebugWindow.AddDebugMessage($"📺 [DocumentaryPlayer] Inizio inizializzazione WebView2...");
                
                // Attendi inizializzazione WebView2
                await WebViewPlayer.EnsureCoreWebView2Async(null);
                DebugWindow.AddDebugMessage($"✅ [DocumentaryPlayer] CoreWebView2 inizializzato");

                // Naviga direttamente a YouTube (bypass errore 153)
                var youtubeUrl = $"https://www.youtube.com/embed/{_documentary.VideoId}?autoplay=1&fs=1&modestbranding=1&rel=0";
                DebugWindow.AddDebugMessage($"🔄 [DocumentaryPlayer] Navigazione a YouTube: {youtubeUrl}");
                WebViewPlayer.CoreWebView2.Navigate(youtubeUrl);
                DebugWindow.AddDebugMessage($"✅ [DocumentaryPlayer] Navigazione YouTube completata");

                DebugWindow.AddDebugMessage($"✅ [DocumentaryPlayer] WebView2 inizializzato per: {_documentary.VideoId}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [DocumentaryPlayer] Errore WebView2: {ex.Message}");
                DebugWindow.AddDebugMessage($"❌ [DocumentaryPlayer] Stack trace: {ex.StackTrace}");
                throw;
            }
        }

        /// <summary>
        /// Costruisce HTML per embed YouTube con player responsivo
        /// </summary>
        private string BuildYouTubeEmbed(string videoId)
        {
            DebugWindow.AddDebugMessage($"🎬 [DocumentaryPlayer] BuildYouTubeEmbed chiamato per: {videoId}");
            
            string html = @"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <meta http-equiv='X-UA-Compatible' content='IE=edge'>
    <meta name='referrer' content='no-referrer-when-downgrade'>
    <style>
        * {
            margin: 0;
            padding: 0;
            box-sizing: border-box;
        }
        
        html, body {
            width: 100%;
            height: 100%;
            background: #000;
        }
        
        body {
            display: flex;
            justify-content: center;
            align-items: center;
            font-family: Arial, sans-serif;
        }
        
        .container {
            width: 100%;
            height: 100%;
            display: flex;
            justify-content: center;
            align-items: center;
        }
        
        .video-wrapper {
            width: 100%;
            height: 100%;
            position: relative;
            overflow: hidden;
        }
        
        iframe {
            width: 100%;
            height: 100%;
            border: none;
            display: block;
        }
    </style>
</head>
<body>
    <div class='container'>
        <div class='video-wrapper'>
            <iframe 
                src='https://www.youtube.com/embed/" + videoId + @"?autoplay=1&fs=1&modestbranding=1&rel=0&iv_load_policy=3'
                frameborder='0'
                allowfullscreen='true'
                allow='autoplay; fullscreen; encrypted-media'
                loading='lazy'
                sandbox='allow-same-origin allow-scripts allow-popups allow-presentation'>
            </iframe>
        </div>
    </div>
</body>
</html>";
            return html;
        }

        /// <summary>
        /// Formatta il numero di visualizzazioni
        /// </summary>
        private string FormatViewCount(int views)
        {
            if (views >= 1000000)
                return $"{views / 1000000}M visualizzazioni";
            else if (views >= 1000)
                return $"{views / 1000}K visualizzazioni";
            else
                return $"{views} visualizzazioni";
        }

        /// <summary>
        /// Chiude il player
        /// </summary>
        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        /// <summary>
        /// Gestisce il movimento del mouse per mostrare/nascondere i controlli
        /// </summary>
        private void DocumentaryPlayerWindow_MouseMove(object sender, MouseEventArgs e)
        {
            try
            {
                var mousePosition = e.GetPosition(this);
                var windowHeight = this.ActualHeight;
                
                // Se il mouse è nei primi 80px dall'alto O negli ultimi 80px dal basso, mostra controlli
                if (mousePosition.Y <= 80 || mousePosition.Y >= windowHeight - 80)
                {
                    ShowControls();
                    
                    // FERMA il timer - i controlli rimangono visibili finché il mouse è sopra
                    _hideControlsTimer?.Stop();
                }
                else
                {
                    // Se il mouse è fuori dall'area controlli, avvia il timer per nascondere dopo 3 secondi
                    if (_hideControlsTimer != null && !_hideControlsTimer.IsEnabled && _controlsVisible)
                    {
                        _hideControlsTimer.Start();
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [DocumentaryPlayer] Errore MouseMove: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Gestisce quando il mouse esce dalla finestra
        /// </summary>
        private void DocumentaryPlayerWindow_MouseLeave(object sender, MouseEventArgs e)
        {
            // Quando il mouse esce dalla finestra, avvia il timer per nascondere i controlli
            _hideControlsTimer?.Stop();
            _hideControlsTimer?.Start();
        }
        
        /// <summary>
        /// Mostra i controlli con animazione fade-in
        /// </summary>
        private void ShowControls()
        {
            if (_controlsVisible || _footerBorder == null) return;
            
            _controlsVisible = true;
            
            // Animazione fade-in
            var fadeIn = new System.Windows.Media.Animation.DoubleAnimation
            {
                From = 0,
                To = 1,
                Duration = TimeSpan.FromMilliseconds(200)
            };
            
            // ✅ USA IL RIFERIMENTO SALVATO AL FOOTER
            _footerBorder.BeginAnimation(UIElement.OpacityProperty, fadeIn);
            _footerBorder.Visibility = Visibility.Visible;
            DebugWindow.AddDebugMessage("👁️ [DocumentaryPlayer] Controlli mostrati");
        }
        
        /// <summary>
        /// Nasconde i controlli con animazione fade-out
        /// </summary>
        private void HideControls()
        {
            if (!_controlsVisible || _footerBorder == null) return;
            
            _controlsVisible = false;
            
            // Animazione fade-out
            var fadeOut = new System.Windows.Media.Animation.DoubleAnimation
            {
                From = 1,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(200)
            };
            
            fadeOut.Completed += (s, e) =>
            {
                // ✅ NASCONDI IL FOOTER DOPO L'ANIMAZIONE
                _footerBorder.Visibility = Visibility.Collapsed;
            };
            
            // ✅ USA IL RIFERIMENTO SALVATO AL FOOTER
            _footerBorder.BeginAnimation(UIElement.OpacityProperty, fadeOut);
            DebugWindow.AddDebugMessage("🙈 [DocumentaryPlayer] Controlli nascosti");
        }

        /// <summary>
        /// Apre il video su YouTube
        /// </summary>
        private void BtnOpenYouTube_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var youtubeUrl = $"https://www.youtube.com/watch?v={_documentary.VideoId}";
                Process.Start(new ProcessStartInfo
                {
                    FileName = youtubeUrl,
                    UseShellExecute = true
                });

                DebugWindow.AddDebugMessage($"🔗 [DocumentaryPlayer] Aperto su YouTube: {_documentary.VideoId}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [DocumentaryPlayer] Errore apertura YouTube: {ex.Message}");
                MessageBox.Show($"Errore apertura YouTube: {ex.Message}", "Documentary Player", 
                               MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Attiva/disattiva fullscreen
        /// </summary>
        private void BtnFullscreen_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // ✅ VERIFICA LO STATO ATTUALE DELLA FINESTRA (non il flag)
                bool isCurrentlyFullscreen = (WindowState == WindowState.Maximized);
                
                if (!isCurrentlyFullscreen)
                {
                    // ENTRA IN FULLSCREEN
                    _isFullscreen = true;
                    WindowStyle = WindowStyle.None; // ✅ DEVE RESTARE None (AllowsTransparency=False)
                    WindowState = WindowState.Maximized;
                    BtnFullscreen.Content = "🔙 Esci Fullscreen";
                    DebugWindow.AddDebugMessage($"⛶ [DocumentaryPlayer] Entrato in fullscreen");
                }
                else
                {
                    // ESCI DA FULLSCREEN
                    _isFullscreen = false;
                    // ✅ RIMANE WindowStyle.None (non cambiare!)
                    WindowState = WindowState.Normal;
                    Width = 1280;
                    Height = 720;
                    WindowStartupLocation = WindowStartupLocation.CenterScreen;
                    BtnFullscreen.Content = "⛶ Fullscreen";
                    DebugWindow.AddDebugMessage($"🔙 [DocumentaryPlayer] Uscito da fullscreen");
                }

                DebugWindow.AddDebugMessage($"🖥 [DocumentaryPlayer] Fullscreen: {_isFullscreen}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [DocumentaryPlayer] Errore fullscreen: {ex.Message}");
            }
        }
    }
}
