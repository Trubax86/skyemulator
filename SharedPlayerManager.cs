using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace SKYEmulator
{
    public class SharedPlayerManager
    {
        private static SharedPlayerManager? _instance;
        public static SharedPlayerManager Instance => _instance ??= new SharedPlayerManager();

        private WebView2? _sharedWebView;
        private IPTVChannel? _currentChannel;
        private bool _isInitialized = false;
        private bool _isPlayerActive = false; // Traccia se il player è effettivamente in uso
        private bool _wasPausedByNavigation = false; // Traccia se il player è stato messo in pausa dalla navigazione
        private FullscreenWindow? _fullscreenWindow;
        private Panel? _originalParent;
        private readonly List<WebView2> _mixdropPopupWebViews = new List<WebView2>();
        private string _currentWebPlaybackProvider = "";
        private bool _mixdropPopupKillerEnabled = false;

        public event EventHandler<string>? ChannelChanged;
        public event EventHandler<bool>? PlaybackStateChanged;
        public event EventHandler? FullscreenRequested;

        public IPTVChannel? CurrentChannel => _currentChannel;
        public string? CurrentExternalUrl { get; set; } // URL app esterna (Netflix, Prime, ecc.)
        public bool IsPlaying { get; private set; }
        public bool IsFullscreen => _fullscreenWindow != null;

        public string CurrentWebPlaybackProvider => _currentWebPlaybackProvider;
        public bool IsMixdropPopupKillerEnabled => _mixdropPopupKillerEnabled;

        public bool IsMixdropOrStayonlineProviderActive()
        {
            var provider = _currentWebPlaybackProvider;
            return provider.Contains("mixdrop") || provider.Contains("stayonline");
        }

        public async Task SetMixdropPopupKillerEnabledAsync(bool enabled)
        {
            _mixdropPopupKillerEnabled = enabled;

            try
            {
                if (_sharedWebView?.CoreWebView2 == null)
                {
                    return;
                }

                var currentUrl = _sharedWebView.CoreWebView2.Source?.ToLower() ?? "";
                var provider = _currentWebPlaybackProvider;
                var isMixdropProvider = provider.Contains("mixdrop") || provider.Contains("stayonline");
                var isMixdrop = isMixdropProvider || currentUrl.Contains("mixdrop") || currentUrl.Contains("stayonline");
                if (!isMixdrop)
                {
                    return;
                }

                var toggleScript = $@"
                    (function() {{
                        try {{
                            if (!window.__skyPopupKiller) {{
                                window.__skyPopupKiller = (function() {{
                                    var state = {{ enabled: false }};
                                    var originalOpen = window.open;
                                    state.originalOpen = originalOpen;

                                    function isBadHref(href) {{
                                        if (!href) return false;
                                        href = ('' + href).toLowerCase();
                                        return href.includes('click') || href.includes('redirect') || href.includes('go.php') || href.includes('out.php') || href.includes('promo') || href.includes('offer');
                                    }}

                                    window.open = function() {{
                                        if (state.enabled) {{
                                            console.log('🛡️ Popup bloccato: window.open');
                                            return null;
                                        }}
                                        return state.originalOpen.apply(window, arguments);
                                    }};

                                    document.addEventListener('click', function(e) {{
                                        if (!state.enabled) return;
                                        var target = e.target;
                                        while (target && target !== document) {{
                                            if (target.tagName === 'A') {{
                                                var href = target.getAttribute('href');
                                                var targetAttr = target.getAttribute('target');
                                                if (targetAttr === '_blank' || isBadHref(href)) {{
                                                    e.preventDefault();
                                                    e.stopPropagation();
                                                    console.log('🛡️ Popup bloccato: link');
                                                    return false;
                                                }}
                                            }}
                                            target = target.parentElement;
                                        }}
                                    }}, true);

                                    return {{
                                        setEnabled: function(v) {{
                                            state.enabled = !!v;
                                            console.log('✅ PopupKiller ' + (state.enabled ? 'ON' : 'OFF'));
                                        }},
                                        getEnabled: function() {{ return !!state.enabled; }}
                                    }};
                                }})();
                            }}

                            window.__skyPopupKiller.setEnabled({enabled.ToString().ToLowerInvariant()});
                        }} catch (err) {{
                            console.log('⚠️ PopupKiller toggle error', err);
                        }}
                    }})();
                ";

                await _sharedWebView.CoreWebView2.ExecuteScriptAsync(toggleScript);
                DebugWindow.AddDebugMessage($"🛡️ [SharedPlayer] PopupKiller Mixdrop: {(enabled ? "ON" : "OFF")}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [SharedPlayer] Errore toggle PopupKiller Mixdrop: {ex.Message}");
            }
        }

        public void SetWebPlaybackProvider(string provider)
        {
            var normalized = (provider ?? "").Trim().ToLowerInvariant();
            var isMixdropProvider = normalized.Contains("mixdrop") || normalized.Contains("stayonline");

            _currentWebPlaybackProvider = normalized;

            // 🛡️ SEMPRE reset PopupKiller a OFF quando si imposta Mixdrop (default OFF per ogni nuova sessione)
            if (isMixdropProvider)
            {
                _mixdropPopupKillerEnabled = false;
                DebugWindow.AddDebugMessage($"🛡️ [SharedPlayer] PopupKiller reset a OFF per nuova sessione Mixdrop");
            }
            DebugWindow.AddDebugMessage($"🎬 [SharedPlayer] Provider playback impostato: {_currentWebPlaybackProvider}");
        }

        public void ClearWebPlaybackProvider()
        {
            if (!string.IsNullOrWhiteSpace(_currentWebPlaybackProvider))
            {
                DebugWindow.AddDebugMessage($"🎬 [SharedPlayer] Provider playback reset: {_currentWebPlaybackProvider}");
            }
            _currentWebPlaybackProvider = "";
            _mixdropPopupKillerEnabled = false;
        }
        
        // Verifica se il player IPTV è attualmente in uso
        public bool IsPlayerActive() => _isPlayerActive;
        
        // Resetta lo stato del player (chiamato quando si esce completamente da IPTV)
        public void ResetPlayerState()
        {
            _isPlayerActive = false;
            DebugWindow.AddDebugMessage("🔄 [SharedPlayer] Player state resettato");
        }
        
        // Mette in pausa il player per navigazione (traccia per ripristino)
        public async Task PauseForNavigation()
        {
            try
            {
                if (_sharedWebView?.CoreWebView2 != null)
                {
                    await _sharedWebView.CoreWebView2.ExecuteScriptAsync(
                        "if(document.querySelector('video')) { document.querySelector('video').pause(); }"
                    );
                    _wasPausedByNavigation = true;
                    DebugWindow.AddDebugMessage("⏸️ [SharedPlayer] Player messo in pausa per navigazione");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [SharedPlayer] Errore pausa: {ex.Message}");
            }
        }
        
        // Ripristina il play se era stato messo in pausa dalla navigazione
        public async Task ResumeIfPausedByNavigation()
        {
            try
            {
                if (_wasPausedByNavigation && _sharedWebView?.CoreWebView2 != null)
                {
                    await _sharedWebView.CoreWebView2.ExecuteScriptAsync(
                        "if(document.querySelector('video')) { document.querySelector('video').play(); }"
                    );
                    _wasPausedByNavigation = false;
                    DebugWindow.AddDebugMessage("▶️ [SharedPlayer] Player ripristinato dopo navigazione");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [SharedPlayer] Errore ripristino: {ex.Message}");
            }
        }

        private SharedPlayerManager() { }

        public async Task<WebView2> GetSharedWebView()
        {
            if (_sharedWebView == null)
            {
                _sharedWebView = new WebView2
                {
                    DefaultBackgroundColor = System.Drawing.Color.Black
                };

                await InitializeWebView();
            }

            return _sharedWebView;
        }

        private async Task InitializeWebView()
        {
            if (_sharedWebView == null || _isInitialized) return;

            try
            {
                DebugWindow.AddDebugMessage("🔧 [SharedPlayer] Inizializzazione WebView condiviso...");
                
                await _sharedWebView.EnsureCoreWebView2Async();
                
                _sharedWebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                _sharedWebView.CoreWebView2.Settings.AreDevToolsEnabled = false;
                _sharedWebView.CoreWebView2.Settings.IsGeneralAutofillEnabled = false;
                
                // 🔓 DISABILITA SMARTSCREEN: Permetti navigazione a tutti i siti streaming
                _sharedWebView.CoreWebView2.Settings.IsReputationCheckingRequired = false;
                
                // 🌐 USER-AGENT REALISTICO: Simula Chrome normale per evitare rilevamento adblocker
                _sharedWebView.CoreWebView2.Settings.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";
                
                // 🛡️ BLOCCO POPUP: Impedisci apertura nuove finestre
                _sharedWebView.CoreWebView2.Settings.AreDefaultScriptDialogsEnabled = false;
                _sharedWebView.CoreWebView2.NewWindowRequested += CoreWebView2_NewWindowRequested;
                
                // 🛡️ ADBLOCK NATIVO: Abilita intercettazione richieste web
                _sharedWebView.CoreWebView2.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
                _sharedWebView.CoreWebView2.WebResourceRequested += CoreWebView2_WebResourceRequested;
                
                // Gestione messaggi da JavaScript per fullscreen
                _sharedWebView.CoreWebView2.WebMessageReceived += (s, e) => {
                    var message = e.TryGetWebMessageAsString();
                    if (message == "FULLSCREEN_REQUEST")
                    {
                        DebugWindow.AddDebugMessage("🖥️ [SharedPlayer] Richiesta fullscreen da WebView");
                        System.Windows.Application.Current.Dispatcher.Invoke(async () => {
                            await EnterFullscreen();
                        });
                    }
                    else if (message == "FULLSCREEN_EXIT")
                    {
                        DebugWindow.AddDebugMessage("🔙 [SharedPlayer] Richiesta uscita fullscreen da WebView");
                        System.Windows.Application.Current.Dispatcher.Invoke(() => {
                            ExitFullscreen();
                        });
                    }
                };

                _sharedWebView.CoreWebView2.NavigationCompleted += CoreWebView2_NavigationCompleted;
                
                // 🛡️ INIEZIONE JAVASCRIPT ANTI-POPUP: Blocca tutti i popup alla fonte
                _sharedWebView.CoreWebView2.NavigationCompleted += async (s, e) =>
                {
                    if (e.IsSuccess)
                    {
                        try
                        {
                            var currentUrl = _sharedWebView.CoreWebView2.Source.ToLower();
                            var provider = _currentWebPlaybackProvider;
                            var isMixdropProvider = provider.Contains("mixdrop") || provider.Contains("stayonline");
                            var isMaxstreamProvider = provider.Contains("maxstream");
                            var isMixdrop = isMixdropProvider || currentUrl.Contains("mixdrop") || currentUrl.Contains("stayonline");
                            var isMaxstream = isMaxstreamProvider || currentUrl.Contains("maxstream") || currentUrl.Contains("maxmon") || currentUrl.Contains("mz2v");

                            if (!isMixdrop || _mixdropPopupKillerEnabled)
                            {
                                if (isMixdrop)
                                {
                                    await SetMixdropPopupKillerEnabledAsync(_mixdropPopupKillerEnabled);
                                }
                                else
                                {
                                    // Script che blocca TUTTI i metodi di apertura popup
                                    var antiPopupScript = @"
                                        (function() {
                                            // Blocca window.open
                                            window.open = function() {
                                                console.log('🛡️ Popup bloccato: window.open');
                                                return null;
                                            };
                                            
                                            // Blocca tutti i click che aprono nuove finestre
                                            document.addEventListener('click', function(e) {
                                                var target = e.target;
                                                while (target && target !== document) {
                                                    if (target.tagName === 'A') {
                                                        var href = target.getAttribute('href');
                                                        var targetAttr = target.getAttribute('target');
                                                        
                                                        // Blocca link con target=_blank o che aprono popup
                                                        if (targetAttr === '_blank' || 
                                                            (href && (href.includes('click') || href.includes('redirect') || 
                                                                      href.includes('go.php') || href.includes('out.php') ||
                                                                      href.includes('promo') || href.includes('offer')))) {
                                                            e.preventDefault();
                                                            e.stopPropagation();
                                                            console.log('🛡️ Popup bloccato: link malevolo');
                                                            return false;
                                                        }
                                                    }
                                                    target = target.parentElement;
                                                }
                                            }, true);
                                            
                                            // Blocca addEventListener su click per popup
                                            var originalAddEventListener = EventTarget.prototype.addEventListener;
                                            EventTarget.prototype.addEventListener = function(type, listener, options) {
                                                if (type === 'click' || type === 'mousedown' || type === 'mouseup') {
                                                    var wrappedListener = function(e) {
                                                        // Blocca se cerca di aprire window.open
                                                        var originalOpen = window.open;
                                                        window.open = function() {
                                                            console.log('🛡️ Popup bloccato: addEventListener');
                                                            return null;
                                                        };
                                                        
                                                        try {
                                                            return listener.apply(this, arguments);
                                                        } finally {
                                                            window.open = originalOpen;
                                                        }
                                                    };
                                                    return originalAddEventListener.call(this, type, wrappedListener, options);
                                                }
                                                return originalAddEventListener.call(this, type, listener, options);
                                            };
                                            
                                            console.log('✅ Anti-popup script attivato');
                                        })();
                                    ";
                                    
                                    await _sharedWebView.CoreWebView2.ExecuteScriptAsync(antiPopupScript);
                                    DebugWindow.AddDebugMessage("🛡️ [SharedPlayer] Script anti-popup iniettato");
                                }
                            }
                            else
                            {
                                DebugWindow.AddDebugMessage($"✅ [SharedPlayer] Script anti-popup SKIPPATO (Mixdrop/Stayonline). provider={provider} url={currentUrl}");
                            }

                            // 🎬 AUTOPLAY + FULLSCREEN PER MIXDROP: Bypassa overlay pubblicitari
                            if (isMaxstream)
                            {
                                var autoplayFullscreenScript = @"
                                    (function() {
                                        console.log('🎬 Avvio autoplay + fullscreen per player streaming...');
                                        
                                        // Funzione per trovare e cliccare il video
                                        function findAndPlayVideo() {
                                            // Cerca tag video
                                            var videos = document.querySelectorAll('video');
                                            if (videos.length > 0) {
                                                var video = videos[0];
                                                console.log('✅ Video trovato, avvio play...');
                                                
                                                // Avvia play
                                                video.play().then(function() {
                                                    console.log('✅ Video in play');
                                                    
                                                    // Attendi 1 secondo poi fullscreen
                                                    setTimeout(function() {
                                                        try {
                                                            // Prova tutti i metodi fullscreen
                                                            if (video.requestFullscreen) {
                                                                video.requestFullscreen();
                                                            } else if (video.webkitRequestFullscreen) {
                                                                video.webkitRequestFullscreen();
                                                            } else if (video.mozRequestFullScreen) {
                                                                video.mozRequestFullScreen();
                                                            } else if (video.msRequestFullscreen) {
                                                                video.msRequestFullscreen();
                                                            }
                                                            console.log('✅ Fullscreen attivato');
                                                        } catch (err) {
                                                            console.log('⚠️ Fullscreen fallito:', err);
                                                        }
                                                    }, 1000);
                                                }).catch(function(err) {
                                                    console.log('⚠️ Play fallito:', err);
                                                });
                                                
                                                return true;
                                            }
                                            return false;
                                        }
                                        
                                        // Rimuovi overlay pubblicitari che bloccano i controlli
                                        function removeAdOverlays() {
                                            // Cerca e rimuovi overlay comuni
                                            var overlays = document.querySelectorAll('[id*=""ad""], [class*=""ad""], [id*=""overlay""], [class*=""overlay""]');
                                            overlays.forEach(function(overlay) {
                                                // Verifica se è sopra il video (z-index alto)
                                                var style = window.getComputedStyle(overlay);
                                                var zIndex = parseInt(style.zIndex);
                                                if (zIndex > 100 || style.position === 'absolute' || style.position === 'fixed') {
                                                    console.log('🗑️ Rimosso overlay:', overlay.id || overlay.className);
                                                    overlay.remove();
                                                }
                                            });
                                        }
                                        
                                        // Prova subito
                                        if (!findAndPlayVideo()) {
                                            // Se non trova subito, riprova ogni 500ms per 10 secondi
                                            var attempts = 0;
                                            var maxAttempts = 20;
                                            var interval = setInterval(function() {
                                                attempts++;
                                                removeAdOverlays(); // Rimuovi overlay ad ogni tentativo
                                                
                                                if (findAndPlayVideo() || attempts >= maxAttempts) {
                                                    clearInterval(interval);
                                                    if (attempts >= maxAttempts) {
                                                        console.log('⚠️ Video non trovato dopo ' + attempts + ' tentativi');
                                                    }
                                                }
                                            }, 500);
                                        }
                                        
                                        // Rimuovi overlay subito
                                        removeAdOverlays();
                                        
                                        // Continua a rimuovere overlay ogni 2 secondi
                                        setInterval(removeAdOverlays, 2000);
                                    })();
                                ";
                                
                                await _sharedWebView.CoreWebView2.ExecuteScriptAsync(autoplayFullscreenScript);
                                DebugWindow.AddDebugMessage($"🎬 [SharedPlayer] Script autoplay+fullscreen iniettato per: {currentUrl}");
                            }
                        }
                        catch (Exception ex)
                        {
                            DebugWindow.AddDebugMessage($"⚠️ [SharedPlayer] Errore iniezione script: {ex.Message}");
                        }
                    }
                };
                
                _isInitialized = true;
                DebugWindow.AddDebugMessage("✅ [SharedPlayer] WebView condiviso inizializzato");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SharedPlayer] Errore inizializzazione: {ex.Message}");
            }
        }

        public async Task LoadChannel(IPTVChannel channel, bool autoplay = true)
        {
            try
            {
                if (_sharedWebView == null)
                {
                    await GetSharedWebView();
                }

                // CRITICO: Aspetta che WebView2 sia completamente inizializzato
                if (_sharedWebView?.CoreWebView2 == null)
                {
                    DebugWindow.AddDebugMessage("⏳ [SharedPlayer] WebView2 non ancora inizializzato, attendo...");
                    
                    // Aspetta fino a 5 secondi per l'inizializzazione
                    int attempts = 0;
                    while (_sharedWebView?.CoreWebView2 == null && attempts < 50)
                    {
                        await Task.Delay(100);
                        attempts++;
                    }
                    
                    if (_sharedWebView?.CoreWebView2 == null)
                    {
                        DebugWindow.AddDebugMessage("❌ [SharedPlayer] WebView2 non inizializzato dopo 5 secondi");
                        return;
                    }
                    
                    DebugWindow.AddDebugMessage("✅ [SharedPlayer] WebView2 ora inizializzato, procedo...");
                }

                // Stop del canale precedente se diverso
                if (_currentChannel != null && _currentChannel.Name != channel.Name)
                {
                    DebugWindow.AddDebugMessage($"⏹️ [SharedPlayer] Stop canale precedente: {_currentChannel.Name}");
                    // Ferma il video corrente prima di cambiare canale
                    if (_sharedWebView?.CoreWebView2 != null)
                    {
                        await _sharedWebView.CoreWebView2.ExecuteScriptAsync("if(document.querySelector('video')) document.querySelector('video').pause();");
                    }
                }

                DebugWindow.AddDebugMessage($"🎬 [SharedPlayer] Caricamento canale: {channel.Name}");

                _currentChannel = channel;
                _isPlayerActive = true; // Imposta player come attivo

                // HTML ottimizzato per autoplay e comunicazione WPF
                // ✅ RILEVA STATO FULLSCREEN CORRENTE
                bool isCurrentlyFullscreen = IsFullscreen;
                string initialButtonText = isCurrentlyFullscreen ? "🔙 Esci Fullscreen" : "⛶ Fullscreen";
                
                DebugWindow.AddDebugMessage($"🎬 [SharedPlayer] Caricamento con stato fullscreen: {isCurrentlyFullscreen}");
                
                var htmlContent = $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1'>
    <style>
        * {{ margin: 0; padding: 0; box-sizing: border-box; }}
        html, body {{ 
            width: 100%; 
            height: 100%; 
            background: black; 
            overflow: hidden;
            display: flex;
            align-items: center;
            justify-content: center;
        }}
        video {{ 
            width: 100%; 
            height: 100%; 
            object-fit: contain;
            background: black;
        }}
        .fullscreen-btn {{
            position: absolute;
            top: 10px;
            right: 10px;
            background: rgba(0,0,0,0.7);
            color: white;
            border: none;
            padding: 8px 12px;
            cursor: pointer;
            border-radius: 4px;
            font-size: 14px;
            z-index: 1000;
        }}
        .fullscreen-btn:hover {{
            background: rgba(0,0,0,0.9);
        }}
    </style>
    <script src='https://cdn.jsdelivr.net/npm/hls.js@latest'></script>
</head>
<body>
    <button class='fullscreen-btn' onclick='toggleFullscreen()'>{initialButtonText}</button>
    <video id='video' controls autoplay muted playsinline style='width:100%; height:100%;'></video>
    <script>
        const video = document.getElementById('video');
        const videoSrc = '{channel.Url}';
        let isWPFFullscreen = {isCurrentlyFullscreen.ToString().ToLower()};
        
        // Funzione per toggle fullscreen WPF (coerente con doppio click)
        function toggleFullscreen() {{
            console.log('🖱️ Pulsante fullscreen cliccato, stato attuale isWPFFullscreen:', isWPFFullscreen);
            
            if (isWPFFullscreen) {{
                console.log('🔙 Pulsante in WPF fullscreen → Uscita');
                window.chrome.webview.postMessage('FULLSCREEN_EXIT');
            }} else {{
                console.log('🖥️ Pulsante normale → Entrata fullscreen WPF');
                window.chrome.webview.postMessage('FULLSCREEN_REQUEST');
            }}
        }}
        
        // Gestione corretta del pulsante fullscreen nativo
        let isHandlingFullscreenChange = false;
        
        // Gestione unificata degli eventi fullscreen
        video.addEventListener('fullscreenchange', function() {{
            if (isHandlingFullscreenChange) return;
            
            if (document.fullscreenElement === video) {{
                if (isWPFFullscreen) {{
                    // Se il video è andato in fullscreen HTML5 mentre eravamo già in WPF fullscreen
                    // significa che l'utente ha premuto il pulsante nativo per uscire
                    console.log('🔙 Fullscreen HTML5 durante WPF fullscreen → Uscita da WPF');
                    isHandlingFullscreenChange = true;
                    
                    document.exitFullscreen().then(() => {{
                        window.chrome.webview.postMessage('FULLSCREEN_EXIT');
                        setTimeout(() => {{ isHandlingFullscreenChange = false; }}, 100);
                    }});
                }} else {{
                    // Entrato in fullscreen HTML5 normalmente → Passa a WPF fullscreen
                    console.log('🖥️ Fullscreen HTML5 rilevato, passaggio a WPF...');
                    isHandlingFullscreenChange = true;
                    
                    document.exitFullscreen().then(() => {{
                        window.chrome.webview.postMessage('FULLSCREEN_REQUEST');
                        setTimeout(() => {{ isHandlingFullscreenChange = false; }}, 100);
                    }});
                }}
            }}
        }});
        
        // Intercetta tentativi di fullscreen con preventDefault
        video.addEventListener('keydown', function(e) {{
            if ((e.key === 'f' || e.key === 'F') && isWPFFullscreen) {{
                e.preventDefault();
                console.log('🔙 Tasto F durante WPF fullscreen → Uscita');
                window.chrome.webview.postMessage('FULLSCREEN_EXIT');
            }}
        }});
        
        // Intercetta click sui controlli durante WPF fullscreen
        video.addEventListener('click', function(e) {{
            if (isWPFFullscreen) {{
                // Controlla se il click è nell'area dei controlli
                const rect = video.getBoundingClientRect();
                const clickY = e.clientY - rect.top;
                const clickX = e.clientX - rect.left;
                const videoHeight = rect.height;
                const videoWidth = rect.width;
                
                // Area controlli: ultimi 50px in altezza, ultimi 100px a destra
                if (clickY > videoHeight - 50 && clickX > videoWidth - 100) {{
                    console.log('🔙 Click su controlli durante WPF fullscreen → Uscita');
                    e.preventDefault();
                    e.stopPropagation();
                    window.chrome.webview.postMessage('FULLSCREEN_EXIT');
                }}
            }}
        }}, true); // useCapture = true per intercettare prima
        
        // Intercetta doppio click per fullscreen
        video.addEventListener('dblclick', function(e) {{
            e.preventDefault();
            console.log('🖱️ Doppio click rilevato, stato attuale isWPFFullscreen:', isWPFFullscreen);
            
            if (isWPFFullscreen) {{
                console.log('🔙 Doppio click in WPF fullscreen → Uscita');
                window.chrome.webview.postMessage('FULLSCREEN_EXIT');
            }} else {{
                console.log('🖥️ Doppio click normale → Entrata fullscreen WPF');
                window.chrome.webview.postMessage('FULLSCREEN_REQUEST');
            }}
        }});
        
        // ✅ LOG STATO INIZIALE
        console.log('🎬 Player inizializzato con isWPFFullscreen:', isWPFFullscreen);
        console.log('🔘 Testo pulsante iniziale:', document.querySelector('.fullscreen-btn').textContent);
        
        // Ascolta messaggi da WPF per aggiornare stato
        window.addEventListener('message', function(event) {{
            if (event.data === 'FULLSCREEN_ENTERED') {{
                isWPFFullscreen = true;
                document.querySelector('.fullscreen-btn').textContent = '🔙 Esci Fullscreen';
                console.log('✅ Stato fullscreen aggiornato: ENTERED');
            }} else if (event.data === 'FULLSCREEN_EXITED') {{
                isWPFFullscreen = false;
                document.querySelector('.fullscreen-btn').textContent = '⛶ Fullscreen';
                console.log('✅ Stato fullscreen aggiornato: EXITED');
            }}
        }});
        
        // Autoplay forzato con click automatico
        function forcePlay() {{
            video.muted = true; // Necessario per autoplay
            video.play().then(() => {{
                console.log('✅ Autoplay riuscito');
                
                // SOLUZIONE AUTOPLAY: Click automatico per bypassare restrizioni browser
                setTimeout(() => {{
                    if (video.paused) {{
                        console.log('🖱️ Video in pausa, simulando click automatico...');
                        video.click(); // Simula click utente per sbloccare autoplay
                        
                        // Riprova play dopo click
                        setTimeout(() => {{
                            if (video.paused) {{
                                video.play().catch(e => console.log('Play dopo click fallito:', e));
                            }}
                        }}, 100);
                    }}
                    
                    // Riattiva audio se video sta riproducendo
                    if (!video.paused) {{
                        video.muted = false;
                        console.log('🔊 Audio riattivato');
                    }}
                }}, 1500);
            }}).catch(e => {{
                console.log('❌ Autoplay fallito:', e);
                
                // FALLBACK: Click automatico immediato
                setTimeout(() => {{
                    console.log('🖱️ Fallback: click automatico per sbloccare...');
                    video.click();
                    setTimeout(() => {{
                        video.muted = true;
                        video.play().catch(err => console.log('Retry play fallito:', err));
                    }}, 200);
                }}, 500);
            }});
        }}
        
        // Gestione HLS con autoplay forzato
        if (Hls.isSupported()) {{
            window.hls = new Hls({{
                enableWorker: true,
                lowLatencyMode: true,
                backBufferLength: 90,
                maxBufferLength: 30
            }});
            
            window.hls.loadSource(videoSrc);
            window.hls.attachMedia(video);
            
            window.hls.on(Hls.Events.MANIFEST_PARSED, function() {{
                console.log('🎬 HLS manifest parsed, starting autoplay...');
                forcePlay();
            }});
            
            window.hls.on(Hls.Events.ERROR, function(event, data) {{
                console.error('HLS Error:', data);
                if (data.fatal) {{
                    switch(data.type) {{
                        case Hls.ErrorTypes.NETWORK_ERROR:
                            console.log('🔄 Network error, trying to recover...');
                            window.hls.startLoad();
                            break;
                        case Hls.ErrorTypes.MEDIA_ERROR:
                            console.log('🔄 Media error, trying to recover...');
                            window.hls.recoverMediaError();
                            break;
                        default:
                            console.log('💥 Fatal error, destroying HLS...');
                            window.hls.destroy();
                            break;
                    }}
                }}
            }});
        }} else if (video.canPlayType('application/vnd.apple.mpegurl')) {{
            video.src = videoSrc;
            video.addEventListener('loadedmetadata', function() {{
                console.log('📱 Native HLS, starting autoplay...');
                forcePlay();
            }});
        }}
        
        // Eventi video per debug
        video.addEventListener('play', () => console.log('▶️ Video playing'));
        video.addEventListener('pause', () => console.log('⏸️ Video paused'));
        video.addEventListener('error', (e) => console.error('❌ Video error:', e));
        video.addEventListener('loadstart', () => console.log('🔄 Video loading started'));
        video.addEventListener('canplay', () => console.log('✅ Video can play'));
        
        // 🛡️ BLOCCO REDIRECT E POPUP
        (function() {{
            // Blocca window.open()
            const originalOpen = window.open;
            window.open = function(url, target, features) {{
                console.log('🛡️ Bloccato window.open:', url);
                return null;
            }};
            
            // Blocca redirect automatici
            let isUserAction = false;
            document.addEventListener('click', () => {{ isUserAction = true; setTimeout(() => {{ isUserAction = false; }}, 100); }}, true);
            document.addEventListener('touchstart', () => {{ isUserAction = true; setTimeout(() => {{ isUserAction = false; }}, 100); }}, true);
            
            const originalLocation = window.location.href;
            Object.defineProperty(window, 'location', {{
                get: function() {{ return window.location; }},
                set: function(url) {{
                    if (!isUserAction && url !== originalLocation) {{
                        console.log('🛡️ Bloccato redirect automatico:', url);
                        return;
                    }}
                    window.location.href = url;
                }}
            }});
            
            // Blocca overlay pubblicitari
            setInterval(() => {{
                const overlays = document.querySelectorAll('[id*=""ad""], [class*=""ad""], [id*=""popup""], [class*=""popup""], [id*=""overlay""], [class*=""overlay""]');
                overlays.forEach(el => {{
                    if (el !== video && !video.contains(el)) {{
                        el.remove();
                        console.log('🛡️ Rimosso overlay pubblicitario');
                    }}
                }});
            }}, 1000);
            
            console.log('✅ Protezioni anti-popup attivate');
        }})();
    </script>
</body>
</html>";

                _sharedWebView!.NavigateToString(htmlContent);
                
                // Salva nelle impostazioni per sincronizzazione
                Properties.Settings.Default.LastChannelName = channel.Name;
                Properties.Settings.Default.LastChannelUrl = channel.Url;
                Properties.Settings.Default.Save();

                IsPlaying = autoplay;
                ChannelChanged?.Invoke(this, channel.Name);
                PlaybackStateChanged?.Invoke(this, IsPlaying);

                // 🔄 NOTIFICA SERVER PER SINCRONIZZAZIONE BIDIREZIONALE
                try
                {
                    var remoteServer = MainWindow.GetRemoteControlServer();
                    if (remoteServer != null)
                    {
                        var category = channel.Group ?? "all";
                        remoteServer.NotifyChannelChanged(channel.Name, category, autoplay);
                        DebugWindow.AddDebugMessage($"🔄 [SharedPlayer] Notifica sync inviata: {channel.Name} ({category})");
                    }
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [SharedPlayer] Errore notifica sync: {ex.Message}");
                }

                DebugWindow.AddDebugMessage($"✅ [SharedPlayer] Canale caricato: {channel.Name}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SharedPlayer] Errore caricamento canale: {ex.Message}");
                throw;
            }
        }

        public void AttachToContainer(System.Windows.Controls.Panel container)
        {
            if (_sharedWebView?.Parent is System.Windows.Controls.Panel oldParent)
            {
                oldParent.Children.Remove(_sharedWebView);
            }

            if (_sharedWebView != null)
            {
                container.Children.Clear();
                container.Children.Add(_sharedWebView);
                _originalParent = container; // Salva il parent per fullscreen
                DebugWindow.AddDebugMessage($"🔗 [SharedPlayer] WebView collegato a container");
            }
        }

        public async Task EnterFullscreen()
        {
            try
            {
                if (_sharedWebView == null) 
                {
                    DebugWindow.AddDebugMessage("❌ [SharedPlayer] WebView2 null, impossibile entrare in fullscreen");
                    return;
                }
                
                // CONTROLLO CRITICO: Se già in fullscreen, non creare nuova finestra!
                if (_fullscreenWindow != null)
                {
                    DebugWindow.AddDebugMessage("⚠️ [SharedPlayer] Già in fullscreen, ignoro richiesta");
                    return;
                }
                
                var contentName = _currentChannel?.Name ?? "Contenuto video";
                DebugWindow.AddDebugMessage($"🖥️ [SharedPlayer] Ingresso fullscreen per: {contentName}");
                
                // Salva il parent corrente se non già salvato
                if (_originalParent == null && _sharedWebView.Parent is System.Windows.Controls.Panel parent)
                {
                    _originalParent = parent;
                }
                
                // Crea finestra fullscreen
                _fullscreenWindow = new FullscreenWindow();
                
                // Sposta WebView alla finestra fullscreen
                _fullscreenWindow.AttachWebView(_sharedWebView, _originalParent, contentName);
                
                // Sincronizza canale corrente con sidebar (se disponibile)
                if (_currentChannel != null)
                {
                    _fullscreenWindow.SetCurrentChannel(_currentChannel);
                }
                
                // Gestisci chiusura finestra
                _fullscreenWindow.Closed += (s, e) => {
                    // ✅ SINCRONIZZA CANALE PRIMA DI CHIUDERE
                    var currentChannel = _fullscreenWindow?.GetCurrentChannel();
                    if (currentChannel != null)
                    {
                        _currentChannel = currentChannel;
                        DebugWindow.AddDebugMessage($"🔄 [SharedPlayer] Canale sincronizzato alla chiusura: {currentChannel.Name}");
                        
                        // ✅ AGGIORNA SIDEBAR GLOBALE
                        SidebarManager.Instance.SetCurrentChannel(currentChannel);
                        
                        // ✅ AGGIORNA IPTVPAGE (con delay per assicurare visibilità)
                        System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(async () =>
                        {
                            await Task.Delay(300); // Delay maggiore per assicurare che IPTVPage sia completamente visibile
                            if (System.Windows.Application.Current.MainWindow is MainWindow mainWindow)
                            {
                                mainWindow.UpdateIPTVPageSelectedChannel(currentChannel);
                                DebugWindow.AddDebugMessage($"✅ [SharedPlayer] IPTVPage sincronizzata alla chiusura: {currentChannel.Name}");
                            }
                        }), System.Windows.Threading.DispatcherPriority.Normal);
                    }
                    
                    _fullscreenWindow = null;
                    // Ferma sidebar globale
                    SidebarManager.Instance.StopSidebar();
                    // Notifica JavaScript che il fullscreen è terminato (fire and forget)
                    _ = NotifyJavaScript("FULLSCREEN_EXITED");
                    DebugWindow.AddDebugMessage("✅ [SharedPlayer] Fullscreen terminato");
                };
                
                // Mostra fullscreen
                _fullscreenWindow.Show();
                
                // Avvia sidebar globale
                SidebarManager.Instance.StartSidebar();
                SidebarManager.Instance.SetCurrentChannel(_currentChannel);
                
                // Notifica JavaScript che il fullscreen è attivo (fire and forget)
                _ = NotifyJavaScript("FULLSCREEN_ENTERED");
                
                DebugWindow.AddDebugMessage("✅ [SharedPlayer] Fullscreen attivato con sidebar globale");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SharedPlayer] Errore fullscreen: {ex.Message}");
            }
        }

        public void ExitFullscreen()
        {
            try
            {
                if (_fullscreenWindow != null)
                {
                    DebugWindow.AddDebugMessage("🔙 [SharedPlayer] Uscita da fullscreen");
                    
                    // ✅ SINCRONIZZA CANALE CORRENTE DALLA SIDEBAR FULLSCREEN
                    var currentChannel = _fullscreenWindow.GetCurrentChannel();
                    if (currentChannel != null)
                    {
                        _currentChannel = currentChannel;
                        DebugWindow.AddDebugMessage($"🔄 [SharedPlayer] Canale sincronizzato da fullscreen: {currentChannel.Name}");
                        
                        // ✅ NOTIFICA SIDEBAR MANAGER PER SINCRONIZZARE SIDEBAR FISSA
                        SidebarManager.Instance.SetCurrentChannel(currentChannel);
                        DebugWindow.AddDebugMessage($"✅ [SharedPlayer] Sidebar fissa sincronizzata con: {currentChannel.Name}");
                        
                        // ✅ AGGIORNA ANCHE IPTVPAGE
                        System.Windows.Application.Current.Dispatcher.Invoke(() =>
                        {
                            if (System.Windows.Application.Current.MainWindow is MainWindow mainWindow)
                            {
                                mainWindow.UpdateIPTVPageSelectedChannel(currentChannel);
                                DebugWindow.AddDebugMessage($"✅ [SharedPlayer] IPTVPage sincronizzata con: {currentChannel.Name}");
                            }
                        });
                    }
                    
                    _fullscreenWindow.Close();
                    // _fullscreenWindow sarà impostato a null nel gestore Closed
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SharedPlayer] Errore uscita fullscreen: {ex.Message}");
            }
        }

        // 🔍 VERIFICA SE È IN FULLSCREEN
        public bool IsInFullscreen()
        {
            return _fullscreenWindow != null;
        }

        public void AttachToPreview(System.Windows.Controls.Panel previewContainer, IPTVChannel? currentChannel = null)
        {
            if (_sharedWebView?.Parent is System.Windows.Controls.Panel oldParent)
            {
                oldParent.Children.Remove(_sharedWebView);
            }

            if (_sharedWebView != null)
            {
                previewContainer.Children.Clear();
                
                // Crea container per anteprima con overlay
                var playerContainer = new System.Windows.Controls.Grid();
                
                // Aggiungi WebView
                playerContainer.Children.Add(_sharedWebView);
                
                // Aggiungi overlay se c'è un canale corrente
                if (currentChannel != null || _currentChannel != null)
                {
                    var channel = currentChannel ?? _currentChannel!;
                    var overlay = CreatePreviewOverlay(channel);
                    playerContainer.Children.Add(overlay);
                }
                
                previewContainer.Children.Add(playerContainer);
                DebugWindow.AddDebugMessage($"🔗 [SharedPlayer] WebView collegato ad anteprima");
            }
        }

        private System.Windows.Controls.Border CreatePreviewOverlay(IPTVChannel channel)
        {
            var overlay = new System.Windows.Controls.Border
            {
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(128, 0, 0, 0)),
                VerticalAlignment = System.Windows.VerticalAlignment.Top,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
                CornerRadius = new System.Windows.CornerRadius(8, 8, 0, 0),
                Padding = new System.Windows.Thickness(8, 4, 8, 4)
            };
            
            var overlayPanel = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            overlayPanel.Children.Add(new System.Windows.Controls.TextBlock { Text = "🔴 LIVE", FontSize = 10, Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Red), Margin = new System.Windows.Thickness(0, 0, 8, 0) });
            overlayPanel.Children.Add(new System.Windows.Controls.TextBlock { Text = channel.Name, FontSize = 11, Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.White), FontWeight = System.Windows.FontWeights.SemiBold });
            overlayPanel.Children.Add(new System.Windows.Controls.TextBlock { Text = " • ", FontSize = 10, Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Gray), Margin = new System.Windows.Thickness(4, 0, 4, 0) });
            overlayPanel.Children.Add(new System.Windows.Controls.TextBlock { Text = channel.Group ?? "Senza categoria", FontSize = 10, Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Gray) });
            
            overlay.Child = overlayPanel;
            return overlay;
        }

        public async Task Stop()
        {
            try
            {
                if (_sharedWebView?.CoreWebView2 != null)
                {
                    await _sharedWebView.CoreWebView2.ExecuteScriptAsync("window.location.href = 'about:blank';");
                }
                
                if (_fullscreenWindow != null)
                {
                    _fullscreenWindow.Close();
                    _fullscreenWindow = null;
                }
                
                DebugWindow.AddDebugMessage("🛑 [SharedPlayer] Player fermato");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SharedPlayer] Errore stop: {ex.Message}");
            }
        }

        private async Task NotifyJavaScript(string message)
        {
            try
            {
                if (_sharedWebView?.CoreWebView2 != null)
                {
                    await _sharedWebView.CoreWebView2.ExecuteScriptAsync($"window.dispatchEvent(new MessageEvent('message', {{ data: '{message}' }}));");
                    DebugWindow.AddDebugMessage($"📡 [SharedPlayer] Messaggio inviato a JavaScript: {message}");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SharedPlayer] Errore invio messaggio JavaScript: {ex.Message}");
            }
        }

        private void CoreWebView2_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            if (!e.IsSuccess)
            {
                DebugWindow.AddDebugMessage("❌ [SharedPlayer] Errore navigazione WebView");
            }
            else
            {
                DebugWindow.AddDebugMessage("✅ [SharedPlayer] Navigazione WebView completata");
            }
        }

        // 🛡️ BLOCCO POPUP: Impedisci apertura nuove finestre
        private async void CoreWebView2_NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            CoreWebView2Deferral? deferral = null;
            try
            {
                var currentUrl = _sharedWebView?.CoreWebView2?.Source?.ToLower() ?? "";
                var provider = _currentWebPlaybackProvider;
                var isMixdropProvider = provider.Contains("mixdrop") || provider.Contains("stayonline");
                if (isMixdropProvider || currentUrl.Contains("mixdrop") || currentUrl.Contains("stayonline"))
                {
                    if (_mixdropPopupKillerEnabled)
                    {
                        DebugWindow.AddDebugMessage($"🛡️ [PopupBlock] Popup bloccato (Mixdrop PopupKiller ON): {e.Uri}");
                        e.Handled = true;
                        return;
                    }

                    DebugWindow.AddDebugMessage($"🪟 [PopupBlock] NewWindowRequested (Mixdrop): uri={e.Uri} provider={provider} current={currentUrl}");
                    deferral = e.GetDeferral();

                    var popupWebView = new WebView2
                    {
                        Visibility = Visibility.Collapsed,
                        DefaultBackgroundColor = System.Drawing.Color.Transparent
                    };

                    var env = _sharedWebView?.CoreWebView2?.Environment;
                    if (env != null)
                    {
                        await popupWebView.EnsureCoreWebView2Async(env);
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage("⚠️ [PopupBlock] WebView2 env null, uso EnsureCoreWebView2Async() default (Mixdrop popup)");
                        await popupWebView.EnsureCoreWebView2Async();
                    }

                    if (popupWebView.CoreWebView2 != null)
                    {
                        bool loggedPopupNavStart = false;
                        bool loggedPopupNavCompleted = false;

                        popupWebView.CoreWebView2.NavigationStarting += (s3, e3) =>
                        {
                            try
                            {
                                if (loggedPopupNavStart) return;
                                loggedPopupNavStart = true;
                                DebugWindow.AddDebugMessage($"🪟 [PopupBlock] Popup host navigazione avviata: {e3.Uri}");
                            }
                            catch
                            {
                            }
                        };

                        popupWebView.CoreWebView2.NavigationCompleted += (s3, e3) =>
                        {
                            try
                            {
                                if (loggedPopupNavCompleted) return;
                                loggedPopupNavCompleted = true;
                                DebugWindow.AddDebugMessage($"🪟 [PopupBlock] Popup host navigazione completata: success={e3.IsSuccess}");
                            }
                            catch
                            {
                            }
                        };

                        popupWebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                        popupWebView.CoreWebView2.Settings.AreDevToolsEnabled = false;
                        popupWebView.CoreWebView2.Settings.AreDefaultScriptDialogsEnabled = false;

                        popupWebView.CoreWebView2.NewWindowRequested += (s2, e2) =>
                        {
                            try
                            {
                                e2.Handled = true;
                            }
                            catch
                            {
                            }
                        };
                    }

                    if (_mixdropPopupWebViews.Count >= 8)
                    {
                        var oldPopup = _mixdropPopupWebViews[0];
                        _mixdropPopupWebViews.RemoveAt(0);
                        try
                        {
                            oldPopup.Dispose();
                        }
                        catch
                        {
                        }
                    }

                    _mixdropPopupWebViews.Add(popupWebView);

                    DebugWindow.AddDebugMessage($"🪟 [PopupBlock] Popup host creato (Mixdrop). Tot popup attivi: {_mixdropPopupWebViews.Count}");

                    e.NewWindow = popupWebView.CoreWebView2;
                    e.Handled = true;

                    _ = CleanupMixdropPopupAsync(popupWebView);

                    DebugWindow.AddDebugMessage($"✅ [PopupBlock] Permesso popup (Mixdrop): {e.Uri}");
                    return;
                }

                var uri = (e.Uri ?? "").ToLower();
                
                // ✅ PERMETTI about:blank SOLO su MIXDROP (necessario per fullscreen)
                if (uri == "about:blank")
                {
                    // Verifica URL corrente del WebView
                    currentUrl = _sharedWebView?.CoreWebView2?.Source?.ToLower() ?? "";
                    
                    // SOLO Mixdrop ha bisogno di about:blank per fullscreen
                    if (currentUrl.Contains("mixdrop"))
                    {
                        DebugWindow.AddDebugMessage($"✅ [PopupBlock] Permesso about:blank (Mixdrop fullscreen)");
                        return; // PERMETTI solo su Mixdrop
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage($"🛡️ [PopupBlock] Bloccato about:blank (non Mixdrop: {currentUrl})");
                        e.Handled = true; // BLOCCA su tutti gli altri
                        return;
                    }
                }
                
                // 🚫 BLACKLIST DOMINI SPECIFICI (redirect da Mixdrop about:blank)
                string[] blacklistedDomains = new[]
                {
                    "greatdexchange.com",     // 🎯 DOMINIO INTERMEDIO REDIRECT (jump/next.php)
                    "skinnycrawlinglax.com",  // 🎯 DOMINIO INTERMEDIO REDIRECT
                    "olyjuk.co.in",           // Redirect pubblicitario da Mixdrop
                    "systeme.io",             // youcanwin.systeme.io
                    "aliexpress.com",         // best.aliexpress.com
                    "best.aliexpress",        // Pattern specifico
                    "youcanwin.systeme",      // Pattern specifico
                    "opera.com"               // Redirect Opera browser
                };
                
                foreach (var domain in blacklistedDomains)
                {
                    if (uri.Contains(domain))
                    {
                        DebugWindow.AddDebugMessage($"🛡️ [PopupBlock] Bloccato dominio blacklist: {e.Uri}");
                        e.Handled = true; // BLOCCA!
                        return;
                    }
                }
                
                // 🚫 BLOCCA SEMPRE se contiene pattern pubblicitari (anche se dominio whitelistato)
                string[] adPatterns = new[]
                {
                    "zoneid=", "campid=", "campaign=", "clickid=", "banner=",
                    "request_ab", "madurird.com", "fxx5.com", "bobgames", "prolister",
                    "?b=", "&ba=", "&dm=", "oaid=", "svar=", "redirection_cost=",
                    "click", "redirect", "promo", "offer", "deal", "casino", "betting",
                    ".co.in/",                // Domini indiani sospetti
                    "agxa", "qddvbg"          // Pattern hash nei redirect
                };
                
                foreach (var pattern in adPatterns)
                {
                    if (uri.Contains(pattern))
                    {
                        DebugWindow.AddDebugMessage($"🛡️ [PopupBlock] Bloccato popup pubblicitario: {e.Uri}");
                        e.Handled = true; // BLOCCA!
                        return;
                    }
                }
                
                // Lista player video legittimi permessi (solo se NON contiene pattern pubblicitari)
                string[] allowedPlayers = new[]
                {
                    "maxstream", "mixdrop", "filestore", "streamtape", "supervideo",
                    "stayonline.pro", "uprot.net", "swzz.xyz", "vidsrc", "embedstream",
                    "mz2v.com"
                };
                
                // Verifica se è un player permesso
                bool isAllowedPlayer = false;
                foreach (var player in allowedPlayers)
                {
                    if (uri.Contains(player))
                    {
                        isAllowedPlayer = true;
                        break;
                    }
                }
                
                if (!isAllowedPlayer)
                {
                    DebugWindow.AddDebugMessage($"🛡️ [PopupBlock] Bloccato popup: {e.Uri}");
                    e.Handled = true; // BLOCCA!
                }
                else
                {
                    DebugWindow.AddDebugMessage($"✅ [PopupBlock] Permesso player: {e.Uri}");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [PopupBlock] Errore: {ex.Message}");
                e.Handled = true; // In caso di errore, blocca comunque
            }
            finally
            {
                deferral?.Complete();
            }
        }

        private async Task CleanupMixdropPopupAsync(WebView2 popupWebView)
        {
            try
            {
                // 🧹 AUTO-CLOSE: Chiudi popup dopo 1 secondo (evita che l'utente debba chiuderli manualmente)
                await Task.Delay(1000);

                var dispatcher = System.Windows.Application.Current?.Dispatcher;
                if (dispatcher == null)
                {
                    return;
                }

                dispatcher.Invoke(() =>
                {
                    try
                    {
                        _mixdropPopupWebViews.Remove(popupWebView);
                        popupWebView.Dispose();

                        DebugWindow.AddDebugMessage($"🧹 [PopupBlock] Popup auto-chiuso dopo 1s. Tot popup attivi: {_mixdropPopupWebViews.Count}");
                    }
                    catch
                    {
                    }
                });
            }
            catch
            {
            }
        }

        // 🛡️ ADBLOCK NATIVO: Blocca pubblicità e tracker
        private void CoreWebView2_WebResourceRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            try
            {
                var currentUrl = _sharedWebView?.CoreWebView2?.Source?.ToLower() ?? "";
                var provider = _currentWebPlaybackProvider;
                if (provider.Contains("mixdrop") || provider.Contains("stayonline") || currentUrl.Contains("mixdrop") || currentUrl.Contains("stayonline"))
                {
                    return;
                }

                var uri = e.Request.Uri.ToLower();
                
                // ✅ WHITELIST: NON bloccare richieste dai player streaming (evita rilevamento adblocker)
                string[] playerDomains = new[]
                {
                    "maxstream", "mixdrop", "filestore", "streamtape", "supervideo",
                    "stayonline.pro", "uprot.net", "swzz.xyz", "vidsrc", "embedstream",
                    "maxmon", "maxwe", "watchfree", "embed", "mz2v.com"
                };
                
                foreach (var playerDomain in playerDomains)
                {
                    if (uri.Contains(playerDomain))
                    {
                        // NON bloccare nulla per i player streaming
                        return;
                    }
                }
                
                // Lista domini pubblicitari comuni + popup aggressivi
                string[] adDomains = new[]
                {
                    "doubleclick.net", "googlesyndication.com", "googleadservices.com",
                    "adservice.google.", "google-analytics.com", "googletagmanager.com",
                    "facebook.com/tr", "connect.facebook.net", "ads-twitter.com",
                    "analytics.twitter.com", "ads.linkedin.com", "pixel.adsafeprotected.com",
                    "scorecardresearch.com", "2mdn.net", "adnxs.com", "advertising.com",
                    "adsystem.com", "adtechus.com", "advertising.com", "criteo.com",
                    "outbrain.com", "taboola.com", "zedo.com", "serving-sys.com",
                    "pubmatic.com", "rubiconproject.com", "openx.net", "contextweb.com",
                    "advertising.com", "admob.com", "inmobi.com", "flurry.com",
                    "chartbeat.com", "quantserve.com", "krxd.net", "exelator.com",
                    "bluekai.com", "addthis.com", "sharethis.com", "clicktale.com",
                    "hotjar.com", "mouseflow.com", "luckyorange.com", "inspectlet.com",
                    "popads.net", "popcash.net", "propellerads.com", "adcash.com",
                    "exoclick.com", "juicyads.com", "trafficjunky.com", "ero-advertising.com",
                    "adsterra.com", "hilltopads.com", "clickadu.com", "bidvertiser.com",
                    "revcontent.com", "mgid.com", "contentad.net", "adf.ly",
                    "shorte.st", "bc.vc", "adfoc.us", "linkbucks.com",
                    // Popup aggressivi comuni nei player streaming
                    "go.php", "redirect", "click.php", "out.php", "away.php",
                    "promo", "offer", "deal", "casino", "betting", "dating",
                    "download.php", "install", "setup.exe", "update.exe"
                };
                
                // Blocca se l'URL contiene domini pubblicitari
                foreach (var domain in adDomains)
                {
                    if (uri.Contains(domain))
                    {
                        DebugWindow.AddDebugMessage($"🛡️ [AdBlock] Bloccato: {domain}");
                        e.Response = _sharedWebView!.CoreWebView2.Environment.CreateWebResourceResponse(
                            null, 403, "Blocked", "");
                        return;
                    }
                }
                
                // Blocca script con pattern pubblicitari
                if (uri.Contains("/ads/") || uri.Contains("/ad.") || uri.Contains("/adv") ||
                    uri.Contains("banner") || uri.Contains("popup") || uri.Contains("popunder") ||
                    uri.Contains("tracking") || uri.Contains("analytics") || uri.Contains("tracker"))
                {
                    DebugWindow.AddDebugMessage($"🛡️ [AdBlock] Bloccato pattern: {uri.Substring(uri.LastIndexOf('/') + 1)}");
                    e.Response = _sharedWebView!.CoreWebView2.Environment.CreateWebResourceResponse(
                        null, 403, "Blocked", "");
                    return;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [AdBlock] Errore: {ex.Message}");
            }
        }
    }
}
