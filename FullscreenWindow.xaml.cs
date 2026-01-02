using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Wpf;

namespace SKYEmulator
{
    public partial class FullscreenWindow : Window
    {
        private WebView2? _webView;
        private Panel? _originalParent;
        private string _channelName = "";
        private FullscreenChannelSidebar? _channelSidebar;
        private DispatcherTimer? _sidebarHideTimer;
        
        // 📺 NAVIGAZIONE EPISODI SERIE TV
        private List<DialogEpisode>? _episodesList;
        private int _currentEpisodeIndex = -1;
        private Action<DialogEpisode>? _onEpisodeChange;
        
        // ✅ SISTEMA AUTO-HIDE BARRE COME TWEEST IMMERSIVO
        private DispatcherTimer? _hideControlsTimer;
        private bool _controlsVisible = true;
        private bool _isExiting = false;

        public FullscreenWindow()
        {
            InitializeComponent();
            
            // DEBUG: Verifica che il pulsante sidebar sia creato
            DebugWindow.AddDebugMessage("🔧 [FullscreenWindow] Inizializzazione...");
            
            // RINFORZA: Abilita intercettazione tasti
            KeyDown += FullscreenWindow_KeyDown;
            Focusable = true;
            
            // ✅ SISTEMA AUTO-HIDE BARRE
            MouseMove += FullscreenWindow_MouseMove;
            MouseLeave += FullscreenWindow_MouseLeave;
            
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
                DebugWindow.AddDebugMessage("✅ [Fullscreen] Controlli mostrati inizialmente");
            };
            
            // DEBUG: Verifica pulsante sidebar dopo InitializeComponent
            Loaded += (s, e) => {
                if (BtnSidebarFixed != null)
                {
                    DebugWindow.AddDebugMessage($"✅ [FullscreenWindow] Pulsante sidebar trovato! Visibilità: {BtnSidebarFixed.Visibility}, Opacity: {BtnSidebarFixed.Opacity}");
                    DebugWindow.AddDebugMessage($"📍 [FullscreenWindow] Posizione pulsante: Margin={BtnSidebarFixed.Margin}, Width={BtnSidebarFixed.Width}, Height={BtnSidebarFixed.Height}");
                }
                else
                {
                    DebugWindow.AddDebugMessage("❌ [FullscreenWindow] ERRORE: Pulsante sidebar NON trovato!");
                }
            };
            
            // Nascondi hint ESC dopo 3 secondi
            var timer = new System.Windows.Threading.DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(3);
            timer.Tick += (s, e) => {
                EscHint.Opacity = 0;
                timer.Stop();
            };
            timer.Start();
            
            // Mostra controlli al movimento mouse
            MouseMove += (s, e) => ShowControls();
            
            // Rimuovo intercettazione mouse per evitare interferenze
            
            // Inizializza sidebar canali
            InitializeChannelSidebar();
            
            // Nascondi controlli dopo 3 secondi di inattività
            var hideTimer = new System.Windows.Threading.DispatcherTimer();
            hideTimer.Interval = TimeSpan.FromSeconds(3);
            hideTimer.Tick += (s, e) => {
                ControlsOverlay.Opacity = 0;
                CloseButtonOverlay.Opacity = 0; // Nascondi anche pulsante chiudi
                hideTimer.Stop();
            };
            
            MouseMove += (s, e) => {
                hideTimer.Stop();
                hideTimer.Start();
                
                // Mostra anche pulsanti episodi se disponibili
                ShowEpisodeButtons();
            };
            
            // Nascondi anche pulsanti episodi dopo inattività
            hideTimer.Tick += (s, e) => {
                PrevEpisodeOverlay.Opacity = 0;
                NextEpisodeOverlay.Opacity = 0;
            };
        }
        
        // 📺 IMPOSTA EPISODI SERIE TV PER NAVIGAZIONE
        public void SetEpisodes(List<DialogEpisode> episodes, int currentIndex, Action<DialogEpisode> onEpisodeChange)
        {
            _episodesList = episodes;
            _currentEpisodeIndex = currentIndex;
            _onEpisodeChange = onEpisodeChange;
            
            DebugWindow.AddDebugMessage($"📺 [Fullscreen] Episodi impostati: {episodes.Count}, Corrente: {currentIndex + 1}");
            
            // Mostra pulsanti se ci sono episodi
            if (episodes.Any())
            {
                PrevEpisodeOverlay.Visibility = Visibility.Visible;
                NextEpisodeOverlay.Visibility = Visibility.Visible;
                
                // Aggiorna stato pulsanti
                UpdateEpisodeButtons();
            }
        }
        
        // 🔄 AGGIORNA STATO PULSANTI EPISODI
        private void UpdateEpisodeButtons()
        {
            if (_episodesList == null || !_episodesList.Any())
            {
                PrevEpisodeOverlay.Visibility = Visibility.Collapsed;
                NextEpisodeOverlay.Visibility = Visibility.Collapsed;
                return;
            }
            
            // Disabilita "Precedente" se siamo al primo episodio
            BtnPrevEpisode.IsEnabled = _currentEpisodeIndex > 0;
            BtnPrevEpisode.Opacity = _currentEpisodeIndex > 0 ? 1.0 : 0.5;
            
            // Disabilita "Successivo" se siamo all'ultimo episodio
            BtnNextEpisode.IsEnabled = _currentEpisodeIndex < _episodesList.Count - 1;
            BtnNextEpisode.Opacity = _currentEpisodeIndex < _episodesList.Count - 1 ? 1.0 : 0.5;
            
            DebugWindow.AddDebugMessage($"🔄 [Fullscreen] Pulsanti aggiornati: Prev={BtnPrevEpisode.IsEnabled}, Next={BtnNextEpisode.IsEnabled}");
        }
        
        // 👁️ MOSTRA PULSANTI EPISODI
        private void ShowEpisodeButtons()
        {
            if (_episodesList != null && _episodesList.Any())
            {
                PrevEpisodeOverlay.Opacity = 0.9;
                NextEpisodeOverlay.Opacity = 0.9;
            }
        }
        
        // 🎬 CLICK EPISODIO PRECEDENTE
        private void BtnPrevEpisode_Click(object sender, RoutedEventArgs e)
        {
            if (_episodesList == null || _currentEpisodeIndex <= 0) return;
            
            _currentEpisodeIndex--;
            var prevEpisode = _episodesList[_currentEpisodeIndex];
            
            DebugWindow.AddDebugMessage($"⏮️ [Fullscreen] Episodio precedente: S{prevEpisode.Season}E{prevEpisode.Episode}");
            
            // Notifica cambio episodio
            _onEpisodeChange?.Invoke(prevEpisode);
            
            // Aggiorna stato pulsanti
            UpdateEpisodeButtons();
        }
        
        // 🎬 CLICK PROSSIMO EPISODIO
        private void BtnNextEpisode_Click(object sender, RoutedEventArgs e)
        {
            if (_episodesList == null || _currentEpisodeIndex >= _episodesList.Count - 1) return;
            
            _currentEpisodeIndex++;
            var nextEpisode = _episodesList[_currentEpisodeIndex];
            
            DebugWindow.AddDebugMessage($"⏭️ [Fullscreen] Prossimo episodio: S{nextEpisode.Season}E{nextEpisode.Episode}");
            
            // Notifica cambio episodio
            _onEpisodeChange?.Invoke(nextEpisode);
            
            // Aggiorna stato pulsanti
            UpdateEpisodeButtons();
        }

        public void AttachWebView(WebView2 webView, Panel originalParent, string channelName)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🖥️ [Fullscreen] Collegamento WebView per: {channelName}");
                
                _webView = webView;
                _originalParent = originalParent;
                _channelName = channelName;
                
                // Aggiorna info canale
                ChannelInfo.Text = $"🔴 LIVE • {channelName}";
                
                // Rimuovi WebView dal parent originale
                if (webView.Parent is Panel parent)
                {
                    parent.Children.Remove(webView);
                }
                
                // Aggiungi al container fullscreen
                FullscreenContainer.Children.Insert(0, webView);
                
                DebugWindow.AddDebugMessage("✅ [Fullscreen] WebView collegato alla finestra fullscreen");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Fullscreen] Errore collegamento WebView: {ex.Message}");
            }
        }

        public void DetachWebView()
        {
            try
            {
                if (_webView != null && _originalParent != null)
                {
                    DebugWindow.AddDebugMessage("🔙 [Fullscreen] Ripristino WebView al parent originale");
                    
                    // Rimuovi dal fullscreen
                    FullscreenContainer.Children.Remove(_webView);
                    
                    // Ripristina al parent originale
                    _originalParent.Children.Clear();
                    _originalParent.Children.Add(_webView);
                    
                    DebugWindow.AddDebugMessage("✅ [Fullscreen] WebView ripristinato");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Fullscreen] Errore ripristino WebView: {ex.Message}");
            }
        }

        private void FullscreenWindow_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                ExitFullscreen();
            }
            else if (e.Key == Key.C)
            {
                // Tasto C per sidebar di emergenza
                try
                {
                    DebugWindow.AddDebugMessage("🚨 [FullscreenWindow] Tasto C - Attivazione sidebar emergenza");
                    SidebarManager.Instance.EmergencyActivateSidebar();
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"❌ [FullscreenWindow] Errore tasto C: {ex.Message}");
                }
            }
        }

        private void BtnExitFullscreen_Click(object sender, RoutedEventArgs e)
        {
            ExitFullscreen();
        }
        
        private void BtnCloseFullscreen_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                DebugWindow.AddDebugMessage("✕ [FullscreenWindow] Pulsante chiudi premuto - Torna a TWEEST");
                
                // Chiudi fullscreen e torna a TWEEST
                Close();
                
                // Naviga a TWEEST tramite MainWindow
                var mainWindow = Application.Current.MainWindow as MainWindow;
                if (mainWindow != null)
                {
                    mainWindow.Dispatcher.Invoke(async () => {
                        await mainWindow.NavigateAsync("TWEEST3");
                    });
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [FullscreenWindow] Errore chiusura: {ex.Message}");
            }
        }
        
        private void BtnSidebar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                DebugWindow.AddDebugMessage("📺 [FullscreenWindow] Pulsante sidebar fisico premuto");
                
                // Attiva la sidebar tramite SidebarManager
                SidebarManager.Instance.EmergencyActivateSidebar();
                
                // Feedback visivo del pulsante
                var button = sender as Button;
                if (button != null)
                {
                    // Animazione di feedback
                    var originalOpacity = button.Opacity;
                    button.Opacity = 1.0;
                    
                    var timer = new System.Windows.Threading.DispatcherTimer();
                    timer.Interval = TimeSpan.FromMilliseconds(200);
                    timer.Tick += (s, args) => {
                        button.Opacity = originalOpacity;
                        timer.Stop();
                    };
                    timer.Start();
                }
                
                DebugWindow.AddDebugMessage("✅ [FullscreenWindow] Sidebar attivata da pulsante fisico");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [FullscreenWindow] Errore pulsante sidebar: {ex.Message}");
            }
        }
        
        private void BtnSidebar_MouseEnter(object sender, MouseEventArgs e)
        {
            var button = sender as Button;
            if (button != null)
            {
                button.Opacity = 1.0;
                button.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(25, 118, 210)); // Blu più scuro
            }
        }
        
        private void BtnSidebar_MouseLeave(object sender, MouseEventArgs e)
        {
            var button = sender as Button;
            if (button != null)
            {
                button.Opacity = 0.8;
                button.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(30, 136, 229)); // Blu originale
            }
        }

        private void ExitFullscreen()
        {
            // ✅ PREVIENI CHIAMATE MULTIPLE
            if (_isExiting) return;
            _isExiting = true;
            
            try
            {
                DebugWindow.AddDebugMessage("🔙 [Fullscreen] Uscita da fullscreen richiesta");
                
                // Ferma timer
                _hideControlsTimer?.Stop();
                
                // ✅ CHIUSURA IMMEDIATA
                this.Close();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Fullscreen] Errore uscita fullscreen: {ex.Message}");
                _isExiting = false;
            }
        }
        
        // ✅ SISTEMA AUTO-HIDE BARRE COME TWEEST IMMERSIVO
        private void FullscreenWindow_MouseMove(object sender, MouseEventArgs e)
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
                DebugWindow.AddDebugMessage($"❌ [Fullscreen] Errore MouseMove: {ex.Message}");
            }
        }
        
        private void FullscreenWindow_MouseLeave(object sender, MouseEventArgs e)
        {
            // Quando il mouse esce dalla finestra, avvia il timer per nascondere i controlli
            _hideControlsTimer?.Stop();
            _hideControlsTimer?.Start();
        }
        
        private void ShowControls()
        {
            if (_controlsVisible) return;
            
            _controlsVisible = true;
            
            // Animazione fade-in
            var fadeIn = new DoubleAnimation
            {
                From = 0,
                To = 1,
                Duration = TimeSpan.FromMilliseconds(200)
            };
            
            ControlsPanel.BeginAnimation(OpacityProperty, fadeIn);
            ControlsPanel.Visibility = Visibility.Visible;
            
            // Mostra anche overlay vecchi per compatibilità
            ControlsOverlay.Opacity = 0.9;
            CloseButtonOverlay.Opacity = 1.0;
            
            DebugWindow.AddDebugMessage("👁️ [Fullscreen] Controlli mostrati");
        }
        
        private void HideControls()
        {
            if (!_controlsVisible) return;
            
            _controlsVisible = false;
            
            // Animazione fade-out
            var fadeOut = new DoubleAnimation
            {
                From = 1,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(200)
            };
            
            fadeOut.Completed += (s, e) =>
            {
                ControlsPanel.Visibility = Visibility.Collapsed;
            };
            
            ControlsPanel.BeginAnimation(OpacityProperty, fadeOut);
            
            DebugWindow.AddDebugMessage("🙈 [Fullscreen] Controlli nascosti");
        }
        
        // ✅ FORZA AUTOPLAY COME IN IPTVPAGE
        private async Task ForceAutoplayAfterChannelChange()
        {
            try
            {
                if (_webView?.CoreWebView2 != null)
                {
                    DebugWindow.AddDebugMessage("🎬 [Fullscreen] Forzando autoplay dopo cambio canale...");
                    
                    // Aspetta un attimo che il video si carichi
                    await Task.Delay(500);
                    
                    // JavaScript per forzare autoplay
                    var script = @"
                        (function() {
                            const video = document.querySelector('video');
                            if (video) {
                                console.log('🎬 [Fullscreen] Forzando autoplay...');
                                
                                // Se il video è in pausa, forzalo a partire
                                if (video.paused) {
                                    video.muted = true; // Necessario per autoplay
                                    video.play().then(() => {
                                        console.log('✅ [Fullscreen] Autoplay forzato riuscito');
                                        
                                        // Riattiva audio dopo 1 secondo
                                        setTimeout(() => {
                                            if (!video.paused) {
                                                video.muted = false;
                                                console.log('🔊 [Fullscreen] Audio riattivato');
                                            }
                                        }, 1000);
                                    }).catch(e => {
                                        console.log('❌ [Fullscreen] Autoplay forzato fallito:', e);
                                        
                                        // Retry con click automatico
                                        setTimeout(() => {
                                            video.click();
                                            setTimeout(() => {
                                                video.play().catch(err => console.log('Retry fallito:', err));
                                            }, 100);
                                        }, 500);
                                    });
                                } else {
                                    console.log('✅ [Fullscreen] Video già in riproduzione');
                                }
                            } else {
                                console.log('❌ [Fullscreen] Video element non trovato');
                            }
                        })();
                    ";
                    
                    await _webView.CoreWebView2.ExecuteScriptAsync(script);
                    DebugWindow.AddDebugMessage("✅ [Fullscreen] Script autoplay eseguito");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Fullscreen] Errore autoplay: {ex.Message}");
            }
        }

        private void InitializeChannelSidebar()
        {
            try
            {
                DebugWindow.AddDebugMessage("🔧 [Fullscreen] Inizializzazione sidebar canali...");
                
                _channelSidebar = new FullscreenChannelSidebar();
                DebugWindow.AddDebugMessage("✅ [Fullscreen] FullscreenChannelSidebar creata");
                
                // Aggiungi al canvas
                SidebarCanvas.Children.Add(_channelSidebar);
                DebugWindow.AddDebugMessage($"✅ [Fullscreen] Sidebar aggiunta al Canvas. Children count: {SidebarCanvas.Children.Count}");
                
                // Verifica posizionamento nel Canvas
                DebugWindow.AddDebugMessage($"🎯 [Fullscreen] Canvas info: Width={SidebarCanvas.ActualWidth}, Height={SidebarCanvas.ActualHeight}");
                DebugWindow.AddDebugMessage($"🎯 [Fullscreen] Sidebar nel Canvas: Left={Canvas.GetLeft(_channelSidebar)}, Top={Canvas.GetTop(_channelSidebar)}, ZIndex={Canvas.GetZIndex(_channelSidebar)}");
                
                // Gestisci selezione canale
                _channelSidebar.ChannelSelected += OnChannelSelected;
                DebugWindow.AddDebugMessage("✅ [Fullscreen] Event ChannelSelected collegato");
                
                // Timer per nascondere sidebar automaticamente
                _sidebarHideTimer = new System.Windows.Threading.DispatcherTimer();
                _sidebarHideTimer.Interval = TimeSpan.FromSeconds(3);
                _sidebarHideTimer.Tick += (s, e) => {
                    DebugWindow.AddDebugMessage("⏰ [Fullscreen] Timer scaduto - Nascondo sidebar");
                    _channelSidebar?.HideSidebar();
                    _sidebarHideTimer.Stop();
                };
                
                // Gestisci mouse leave dalla sidebar
                _channelSidebar.MouseLeave += (s, e) => {
                    DebugWindow.AddDebugMessage("🖱️ [Fullscreen] Mouse ESCE dalla sidebar - Avvio timer");
                    _sidebarHideTimer.Start();
                };
                
                _channelSidebar.MouseEnter += (s, e) => {
                    DebugWindow.AddDebugMessage("🖱️ [Fullscreen] Mouse ENTRA nella sidebar - Stop timer");
                    _sidebarHideTimer.Stop();
                };
                
                DebugWindow.AddDebugMessage("✅ [Fullscreen] Sidebar canali inizializzata completamente");
                
                // TEST: Mostra sidebar automaticamente dopo 2 secondi per verificare funzionamento
                var testTimer = new System.Windows.Threading.DispatcherTimer();
                testTimer.Interval = TimeSpan.FromSeconds(2);
                testTimer.Tick += (s, e) => {
                    testTimer.Stop();
                    DebugWindow.AddDebugMessage("🧪 [Fullscreen] TEST: Forzo sidebar visibile dopo 2 secondi");
                    _channelSidebar?.ShowSidebar();
                };
                testTimer.Start();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Fullscreen] Errore inizializzazione sidebar: {ex.Message}");
                DebugWindow.AddDebugMessage($"❌ [Fullscreen] Stack trace: {ex.StackTrace}");
            }
        }
        
        private void LeftTriggerArea_MouseEnter(object sender, MouseEventArgs e)
        {
            try
            {
                DebugWindow.AddDebugMessage("🖱️ [Fullscreen] Mouse ENTRA nell'area trigger");
                DebugWindow.AddDebugMessage($"🎯 [Fullscreen] Area trigger info: Width={LeftTriggerArea.ActualWidth}, Height={LeftTriggerArea.ActualHeight}");
                
                if (_channelSidebar == null)
                {
                    DebugWindow.AddDebugMessage("❌ [Fullscreen] _channelSidebar è NULL!");
                    return;
                }
                
                DebugWindow.AddDebugMessage($"🎯 [Fullscreen] Sidebar info prima: Left={Canvas.GetLeft(_channelSidebar)}, Opacity={_channelSidebar.Opacity}, Visibility={_channelSidebar.Visibility}");
                
                DebugWindow.AddDebugMessage("✅ [Fullscreen] Chiamando ShowSidebar()...");
                _channelSidebar.ShowSidebar();
                _sidebarHideTimer?.Stop();
                
                DebugWindow.AddDebugMessage("👁️ [Fullscreen] Trigger area attivata - Sidebar mostrata");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Fullscreen] Errore trigger sidebar: {ex.Message}");
                DebugWindow.AddDebugMessage($"❌ [Fullscreen] Stack trace: {ex.StackTrace}");
            }
        }
        
        private void LeftTriggerArea_MouseLeave(object sender, MouseEventArgs e)
        {
            try
            {
                DebugWindow.AddDebugMessage("🖱️ [Fullscreen] Mouse ESCE dall'area trigger");
                _sidebarHideTimer?.Start();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Fullscreen] Errore mouse leave: {ex.Message}");
            }
        }
        
        private async void OnChannelSelected(IPTVChannel channel)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📺 [Fullscreen] Cambio canale: {channel.Name}");
                
                // ✅ RESET FLAG EXIT per permettere uscita dopo cambio canale
                _isExiting = false;
                
                // Cambia canale nel SharedPlayerManager
                await SharedPlayerManager.Instance.LoadChannel(channel, autoplay: true);
                
                // Aggiorna info canale
                ChannelInfo.Text = $"🔴 LIVE • {channel.Name}";
                _channelName = channel.Name;
                
                // ✅ MOSTRA CONTROLLI dopo cambio canale
                ShowControls();
                _hideControlsTimer?.Stop();
                _hideControlsTimer?.Start();
                
                DebugWindow.AddDebugMessage($"✅ [Fullscreen] Canale cambiato a: {channel.Name} - Controlli riattivati");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Fullscreen] Errore cambio canale: {ex.Message}");
            }
        }
        
        public void SetCurrentChannel(IPTVChannel? channel)
        {
            try
            {
                _channelSidebar?.SetSelectedChannel(channel);
                
                if (channel != null)
                {
                    ChannelInfo.Text = $"🔴 LIVE • {channel.Name}";
                    _channelName = channel.Name;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Fullscreen] Errore set canale corrente: {ex.Message}");
            }
        }
        
        // ✅ METODO PER OTTENERE IL CANALE CORRENTE DALLA SIDEBAR
        public IPTVChannel? GetCurrentChannel()
        {
            return _channelSidebar?.GetSelectedChannel();
        }

        protected override void OnClosed(EventArgs e)
        {
            // Assicurati che il WebView sia ripristinato
            DetachWebView();
            base.OnClosed(e);
        }
    }
}
