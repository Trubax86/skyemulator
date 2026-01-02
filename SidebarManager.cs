using System;
using System.Windows.Threading;

namespace SKYEmulator
{
    public class SidebarManager
    {
        private static SidebarManager? _instance;
        public static SidebarManager Instance => _instance ??= new SidebarManager();
        
        private SidebarWindow? _sidebarWindow;
        private TriggerWindow? _triggerWindow;
        private bool _isActive = false;
        private DispatcherTimer? _keepAliveTimer;
        
        public void StartSidebar()
        {
            if (_isActive) return;
            
            try
            {
                DebugWindow.AddDebugMessage("🚀 [SidebarManager] Avvio sidebar SEMPLICE...");
                
                // Crea finestra sidebar
                _sidebarWindow = new SidebarWindow();
                _sidebarWindow.ChannelSelected += OnChannelSelected;
                
                // Crea finestra trigger
                _triggerWindow = new TriggerWindow();
                _triggerWindow.TriggerActivated += OnTriggerActivated;
                _triggerWindow.Show();
                
                // ✅ TIMER KEEP-ALIVE per mantenere trigger sempre attivo
                _keepAliveTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromSeconds(2)
                };
                _keepAliveTimer.Tick += (s, e) =>
                {
                    if (_triggerWindow != null && _triggerWindow.IsLoaded)
                    {
                        // Toggle Topmost per mantenere in primo piano
                        _triggerWindow.Topmost = false;
                        _triggerWindow.Topmost = true;
                        _triggerWindow.Activate();
                    }
                };
                _keepAliveTimer.Start();
                
                _isActive = true;
                DebugWindow.AddDebugMessage("✅ [SidebarManager] Sidebar SEMPLICE attiva con keep-alive");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarManager] Errore avvio sidebar: {ex.Message}");
            }
        }
        
        public void StopSidebar()
        {
            if (!_isActive) return;
            
            try
            {
                DebugWindow.AddDebugMessage("🛑 [SidebarManager] Arresto sidebar...");
                
                // Ferma timer keep-alive
                _keepAliveTimer?.Stop();
                _keepAliveTimer = null;
                
                _sidebarWindow?.Close();
                _sidebarWindow = null;
                
                _triggerWindow?.Close();
                _triggerWindow = null;
                
                _isActive = false;
                DebugWindow.AddDebugMessage("✅ [SidebarManager] Sidebar arrestata");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarManager] Errore arresto sidebar: {ex.Message}");
            }
        }
        
        private void OnTriggerActivated()
        {
            try
            {
                DebugWindow.AddDebugMessage("🎯 [SidebarManager] Trigger attivato - Mostro sidebar");
                
                // Aggiorna il canale corrente prima di mostrare la sidebar
                _sidebarWindow?.ForceRefreshCurrentChannel();
                _sidebarWindow?.ShowSidebar();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarManager] Errore trigger: {ex.Message}");
            }
        }
        
        private async void OnChannelSelected(IPTVChannel channel)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📺 [SidebarManager] Canale selezionato: {channel.Name}");
                
                // Cambia canale nel player CON AUTOPLAY
                var playerManager = SharedPlayerManager.Instance;
                await playerManager?.LoadChannel(channel, autoplay: true);
                
                DebugWindow.AddDebugMessage("✅ [SidebarManager] Canale cambiato con autoplay");
                
                // ✅ FORZA AUTOPLAY AGGIUNTIVO (come in IPTVPage)
                await System.Threading.Tasks.Task.Delay(800);
                
                var webView = await playerManager.GetSharedWebView();
                if (webView?.CoreWebView2 != null)
                {
                    var autoplayScript = @"
                        (function() {
                            const video = document.querySelector('video');
                            if (video && video.paused) {
                                video.muted = true;
                                video.play().then(() => {
                                    setTimeout(() => { video.muted = false; }, 1000);
                                }).catch(e => console.log('Autoplay fallito:', e));
                            }
                        })();
                    ";
                    await webView.CoreWebView2.ExecuteScriptAsync(autoplayScript);
                    DebugWindow.AddDebugMessage("🎬 [SidebarManager] Autoplay forzato eseguito");
                }
                
                // ✅ RIATTIVA IL TRIGGER WINDOW per mantenere funzionalità sidebar
                System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    try
                    {
                        if (_triggerWindow != null)
                        {
                            // Forza il trigger window in primo piano
                            _triggerWindow.Topmost = false;
                            _triggerWindow.Topmost = true;
                            _triggerWindow.Activate();
                            DebugWindow.AddDebugMessage("🔄 [SidebarManager] Trigger window riattivato");
                        }
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [SidebarManager] Errore riattivazione trigger: {ex.Message}");
                    }
                }, System.Windows.Threading.DispatcherPriority.Background);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarManager] Errore cambio canale: {ex.Message}");
            }
        }
        
        public void RefreshChannels()
        {
            _sidebarWindow?.RefreshChannels();
        }
        
        public void SetCurrentChannel(IPTVChannel channel)
        {
            _sidebarWindow?.SetCurrentChannel(channel);
        }
        
        // Metodo di emergenza SEMPLICE
        public void EmergencyActivateSidebar()
        {
            try
            {
                DebugWindow.AddDebugMessage("🚨 [SidebarManager] EMERGENZA: Attivazione sidebar");
                
                if (!_isActive)
                {
                    StartSidebar();
                    return;
                }
                
                // Attiva la sidebar se esiste
                if (_sidebarWindow != null)
                {
                    _sidebarWindow.ForceRefreshCurrentChannel();
                    _sidebarWindow.ShowSidebar();
                }
                else
                {
                    // Ricrea tutto se necessario
                    StartSidebar();
                    _sidebarWindow?.ForceRefreshCurrentChannel();
                    _sidebarWindow?.ShowSidebar();
                }
                
                DebugWindow.AddDebugMessage("✅ [SidebarManager] EMERGENZA: Sidebar attivata");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarManager] Errore emergenza: {ex.Message}");
            }
        }
    }
}
