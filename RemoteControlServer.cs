using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
namespace SKYEmulator
{
    public class RemoteControlServer
    {
        private IHost? _host;
        private readonly int _port;
        private readonly MainWindow _mainWindow;
        
        // STATO IPTV PER SINCRONIZZAZIONE BIDIREZIONALE
        private string? _currentChannelName;
        private string? _currentCategory;
        private bool _isPlaying;

        public event EventHandler<string>? NavigationRequested;
        public event EventHandler? HomeRequested;

        public RemoteControlServer(MainWindow mainWindow)
        {
            _mainWindow = mainWindow;
            _port = 8080; // Porta predefinita
        }

        public async Task StartAsync()
        {
            try
            {
                var builder = WebApplication.CreateBuilder();
                builder.Services.AddCors(options =>
                {
                    options.AddDefaultPolicy(policy =>
                    {
                        policy.AllowAnyOrigin()
                              .AllowAnyMethod()
                              .AllowAnyHeader();
                    });
                });

                builder.WebHost.UseUrls($"http://*:{_port}");

                var app = builder.Build();
                app.UseCors();

                // API Endpoints
                app.MapGet("/", HandleRoot);
                app.MapGet("/api/status", HandleStatus);
                app.MapPost("/api/navigate", HandleNavigate);
                app.MapPost("/api/home", HandleHome);
                app.MapGet("/api/apps", HandleGetApps);
                app.MapGet("/assets/{filename}", HandleAssets);
                app.MapGet("/api/iptv/lists", HandleGetIPTVLists);
                app.MapPost("/api/iptv/load", HandleLoadIPTVList);
                app.MapGet("/api/iptv/channels", HandleGetIPTVChannels);
                app.MapPost("/api/iptv/switch", HandleSwitchChannel);
                app.MapPost("/api/iptv/sync", HandleSyncChannelWithSidebar);
                app.MapGet("/api/iptv/status", HandleGetIPTVStatus);
                app.MapPost("/api/iptv/notify", HandleNotifyChannelChange);
                app.MapPost("/api/iptv/control", HandleIPTVControl);

                _host = app;
                await app.StartAsync();

                var localIP = GetLocalIPAddress();
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    _mainWindow.UpdateServerStatus($"Server attivo su http://{localIP}:{_port}");
                });
            }
            catch (Exception ex)
            {
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    _mainWindow.UpdateServerStatus($"Errore server: {ex.Message}");
                });
            }
        }

        public async Task StopAsync()
        {
            if (_host != null)
            {
                await _host.StopAsync();
                _host.Dispose();
                _host = null;
            }
        }

        // 📺 METODO PUBBLICO PER NOTIFICARE CAMBI DI CANALE
        public void NotifyChannelChanged(string channelName, string category = "all", bool isPlaying = true)
        {
            _currentChannelName = channelName;
            _currentCategory = category;
            _isPlaying = isPlaying;
        }

        private async Task HandleRoot(HttpContext context)
        {
            var html = GenerateRemoteControlHTML();
            context.Response.ContentType = "text/html; charset=utf-8";
            await context.Response.WriteAsync(html);
        }

        private async Task HandleStatus(HttpContext context)
        {
            var status = new
            {
                status = "online",
                app = "SKY Emulator",
                version = "2.0",
                timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            };

            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(status));
        }

        private async Task HandleNavigate(HttpContext context)
        {
            try
            {
                var body = await new StreamReader(context.Request.Body).ReadToEndAsync();
                var request = JsonSerializer.Deserialize<NavigateRequest>(body);

                if (request?.Url != null)
                {
                    System.Windows.Application.Current.Dispatcher.Invoke(() =>
                    {
                        NavigationRequested?.Invoke(this, request.Url);
                    });

                    await context.Response.WriteAsync(JsonSerializer.Serialize(new { success = true }));
                }
                else
                {
                    context.Response.StatusCode = 400;
                    await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = "URL mancante" }));
                }
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = 500;
                await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = ex.Message }));
            }
        }

        private async Task HandleHome(HttpContext context)
        {
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                HomeRequested?.Invoke(this, EventArgs.Empty);
            });

            await context.Response.WriteAsync(JsonSerializer.Serialize(new { success = true }));
        }

        private async Task HandleGetApps(HttpContext context)
        {
            var localIP = GetLocalIPAddress();
            var apps = new[]
            {
                new { id = "tweest", name = "TWEEST", url = "TWEEST", color = "#6B46C1", icon = "🎬", image = $"http://{localIP}:8080/assets/icon.png" },
                new { id = "netflix", name = "Netflix", url = "https://www.netflix.com/browse", color = "#E50914", icon = "📺", image = $"http://{localIP}:8080/assets/netflix.png" },
                new { id = "prime", name = "Prime Video", url = "https://www.primevideo.com/", color = "#00A8E1", icon = "📦", image = $"http://{localIP}:8080/assets/prime%20video.png" },
                new { id = "disney", name = "Disney+", url = "https://www.disneyplus.com/", color = "#0EA5FF", icon = "🏰", image = $"http://{localIP}:8080/assets/disneyplus.jpg" },
                new { id = "raiplay", name = "RaiPlay", url = "https://www.raiplay.it/", color = "#0066CC", icon = "📻", image = $"http://{localIP}:8080/assets/raiplay.jpg" },
                new { id = "mediaset", name = "Mediaset Infinity", url = "https://www.mediasetinfinity.mediaset.it/", color = "#FF6600", icon = "📡", image = $"http://{localIP}:8080/assets/infinity%20mediaset.png" },
                new { id = "discovery", name = "Discovery+", url = "https://www.discoveryplus.com/", color = "#27FF9D", icon = "🔍", image = $"http://{localIP}:8080/assets/discovery.jpg" },
                new { id = "paramount", name = "Paramount+", url = "https://www.paramountplus.com/", color = "#0073E6", icon = "⭐", image = $"http://{localIP}:8080/assets/paramount.jpg" },
                new { id = "now", name = "NOW TV", url = "https://www.nowtv.it/", color = "#9C27B0", icon = "📺", image = $"http://{localIP}:8080/assets/nowtv.png" },
                new { id = "dazn", name = "DAZN", url = "https://www.dazn.com/", color = "#FF6600", icon = "⚽", image = $"http://{localIP}:8080/assets/DAzn.png" },
                new { id = "skygo", name = "Sky Go", url = "https://skygo.sky.it/", color = "#0EA5FF", icon = "🛰️", image = $"http://{localIP}:8080/assets/skygo.jpg" },
                new { id = "iptv", name = "IPTV Player", url = "iptv://player", color = "#FFC107", icon = "📹", image = "" },
                new { id = "iptv_add", name = "Aggiungi Lista IPTV", url = "iptv://add", color = "#4CAF50", icon = "➕", image = "" }
            };

            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(apps));
        }


        private async Task HandleAssets(HttpContext context)
        {
            try
            {
                var filename = context.Request.RouteValues["filename"]?.ToString();
                if (string.IsNullOrEmpty(filename))
                {
                    context.Response.StatusCode = 404;
                    return;
                }

                // Decodifica URL per gestire spazi nei nomi file
                filename = Uri.UnescapeDataString(filename);
                
                var assetsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", filename);
                
                if (File.Exists(assetsPath))
                {
                    var extension = Path.GetExtension(filename).ToLower();
                    var contentType = extension switch
                    {
                        ".png" => "image/png",
                        ".jpg" or ".jpeg" => "image/jpeg",
                        ".gif" => "image/gif",
                        _ => "application/octet-stream"
                    };
                    
                    context.Response.ContentType = contentType;
                    await context.Response.SendFileAsync(assetsPath);
                }
                else
                {
                    context.Response.StatusCode = 404;
                    await context.Response.WriteAsync("File not found");
                }
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = 500;
                await context.Response.WriteAsync($"Error: {ex.Message}");
            }
        }

        private async Task HandleGetIPTVLists(HttpContext context)
        {
            try
            {
                var lists = IPTVListProvider.GetAvailableLists();
                var listsData = lists.Select(list => new
                {
                    name = list.Name,
                    url = list.Url,
                    type = list.Type.ToString(),
                    description = list.Description,
                    requiresVPN = list.RequiresVPN,
                    tags = list.Tags,
                    warning = list.Warning,
                    estimatedChannels = list.EstimatedChannels,
                    addedAt = list.AddedAt.ToString("yyyy-MM-dd HH:mm:ss"),
                    isNew = list.IsNew
                });

                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync(JsonSerializer.Serialize(listsData));
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = 500;
                await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = ex.Message }));
            }
        }

        private async Task HandleLoadIPTVList(HttpContext context)
        {
            try
            {
                var body = await new StreamReader(context.Request.Body).ReadToEndAsync();
                var request = JsonSerializer.Deserialize<IPTVLoadRequest>(body);

                if (request?.Url != null)
                {
                    await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
                    {
                        // Carica playlist tramite IPTVManager
                        var iptvManager = _mainWindow.GetIPTVManager();
                        if (iptvManager != null)
                        {
                            await iptvManager.AddPlaylistAsync("Lista da Remote", request.Url);
                        }
                    });

                    await context.Response.WriteAsync(JsonSerializer.Serialize(new { success = true, message = "Lista IPTV caricata" }));
                }
                else
                {
                    context.Response.StatusCode = 400;
                    await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = "URL mancante" }));
                }
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = 500;
                await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = ex.Message }));
            }
        }

        private async Task HandleGetIPTVChannels(HttpContext context)
        {
            try
            {
                var channels = new List<object>();
                
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    // Ottieni canali dalla sidebar manager
                    var sidebarManager = SidebarManager.Instance;
                    if (sidebarManager != null)
                    {
                        var iptvManager = _mainWindow.GetIPTVManager();
                        if (iptvManager != null)
                        {
                            // Ottieni tutti i canali organizzati per gruppo (come IPTVPage)
                            foreach (var playlist in iptvManager.Playlists)
                            {
                                var categoryChannels = playlist.Channels.Select(channel => new
                                {
                                    id = channel.Name, // Usa Name come ID
                                    name = channel.Name,
                                    url = channel.Url,
                                    category = channel.Group ?? "Generale", // Usa Group come categoria
                                    logo = channel.Logo ?? "",
                                    group = channel.Group ?? "Generale",
                                    playlist = playlist.Name
                                }).ToList();
                                
                                channels.AddRange(categoryChannels);
                            }
                        }
                    }
                });

                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync(JsonSerializer.Serialize(channels));
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = 500;
                await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = ex.Message }));
            }
        }

        private async Task HandleSwitchChannel(HttpContext context)
        {
            try
            {
                var body = await new StreamReader(context.Request.Body).ReadToEndAsync();
                var request = JsonSerializer.Deserialize<ChannelSwitchRequest>(body);

                if (request?.ChannelId != null)
                {
                    System.Windows.Application.Current.Dispatcher.Invoke(async () =>
                    {
                        // Trova il canale per nome e caricalo
                        var iptvManager = _mainWindow.GetIPTVManager();
                        if (iptvManager != null)
                        {
                            foreach (var playlist in iptvManager.Playlists)
                            {
                                var channel = playlist.Channels.FirstOrDefault(c => c.Name == request.ChannelId);
                                if (channel != null)
                                {
                                    // Carica il canale tramite SharedPlayerManager
                                    var playerManager = SharedPlayerManager.Instance;
                                    await playerManager?.LoadChannel(channel);
                                    break;
                                }
                            }
                        }
                    });

                    await context.Response.WriteAsync(JsonSerializer.Serialize(new { success = true, message = "Canale cambiato" }));
                }
                else
                {
                    context.Response.StatusCode = 400;
                    await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = "ChannelId mancante" }));
                }
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = 500;
                await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = ex.Message }));
            }
        }

        private async Task HandleSyncChannelWithSidebar(HttpContext context)
        {
            try
            {
                var body = await new StreamReader(context.Request.Body).ReadToEndAsync();
                var request = JsonSerializer.Deserialize<ChannelSyncRequest>(body);

                if (request?.ChannelId != null)
                {
                    await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
                    {
                        // Trova il canale per nome e caricalo con autoplay
                        var iptvManager = _mainWindow.GetIPTVManager();
                        if (iptvManager != null)
                        {
                            foreach (var playlist in iptvManager.Playlists)
                            {
                                var channel = playlist.Channels.FirstOrDefault(c => c.Name == request.ChannelId);
                                if (channel != null)
                                {
                                    // 1. Carica il canale tramite SharedPlayerManager
                                    var playerManager = SharedPlayerManager.Instance;
                                    await playerManager?.LoadChannel(channel);
                                    
                                    // 2. Sincronizza con sidebar se richiesto
                                    if (request.SyncSidebar)
                                    {
                                        var sidebarManager = SidebarManager.Instance;
                                        sidebarManager?.SetCurrentChannel(channel);
                                        
                                        // Forza refresh della sidebar per aggiornamento visivo
                                        sidebarManager?.RefreshChannels();
                                        
                                        // Notifica IPTVPage del cambio canale
                                        _mainWindow.UpdateCurrentChannelDisplay(channel.Name);
                                    }
                                    
                                    // 3. Autoplay se richiesto
                                    if (request.AutoPlay)
                                    {
                                        // Invia comando JavaScript per autoplay
                                        var webView = await playerManager?.GetSharedWebView();
                                        if (webView != null)
                                        {
                                            await webView.ExecuteScriptAsync("if(document.querySelector('video')) { document.querySelector('video').play(); }");
                                        }
                                    }
                                    
                                    break;
                                }
                            }
                        }
                    });

                    await context.Response.WriteAsync(JsonSerializer.Serialize(new { success = true, message = "Canale sincronizzato con autoplay" }));
                }
                else
                {
                    context.Response.StatusCode = 400;
                    await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = "ChannelId mancante" }));
                }
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = 500;
                await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = ex.Message }));
            }
        }

        private async Task HandleGetIPTVStatus(HttpContext context)
        {
            try
            {
                var status = new
                {
                    currentChannel = _currentChannelName ?? "",
                    currentCategory = _currentCategory ?? "all",
                    isPlaying = _isPlaying,
                    timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                };

                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync(JsonSerializer.Serialize(status));
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = 500;
                await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = ex.Message }));
            }
        }

        private async Task HandleNotifyChannelChange(HttpContext context)
        {
            try
            {
                var body = await new StreamReader(context.Request.Body).ReadToEndAsync();
                var notification = JsonSerializer.Deserialize<ChannelNotification>(body);

                if (notification != null)
                {
                    // Aggiorna lo stato interno
                    _currentChannelName = notification.ChannelName;
                    _currentCategory = notification.Category;
                    _isPlaying = notification.IsPlaying;

                    await context.Response.WriteAsync(JsonSerializer.Serialize(new { success = true, message = "Notifica ricevuta" }));
                }
                else
                {
                    context.Response.StatusCode = 400;
                    await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = "Dati notifica mancanti" }));
                }
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = 500;
                await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = ex.Message }));
            }
        }

        private async Task HandleIPTVControl(HttpContext context)
        {
            try
            {
                var body = await new StreamReader(context.Request.Body).ReadToEndAsync();
                var request = JsonSerializer.Deserialize<IPTVControlRequest>(body);

                if (request?.Command != null)
                {
                    await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
                    {
                        var playerManager = SharedPlayerManager.Instance;
                        if (playerManager != null)
                        {
                            switch (request.Command.ToLower())
                            {
                                case "play":
                                    await ExecuteVideoCommand("document.querySelector('video')?.play();");
                                    break;
                                case "pause":
                                    await ExecuteVideoCommand("document.querySelector('video')?.pause();");
                                    break;
                                case "fullscreen":
                                    // Toggle fullscreen personalizzato SharedPlayerManager
                                    var sharedPlayer = SharedPlayerManager.Instance;
                                    if (sharedPlayer != null)
                                    {
                                        // Verifica se è già in fullscreen e fa toggle
                                        if (sharedPlayer.IsInFullscreen())
                                        {
                                            sharedPlayer.ExitFullscreen();
                                            DebugWindow.AddDebugMessage("🔙 [RemoteControl] Uscita da fullscreen via telecomando");
                                        }
                                        else
                                        {
                                            await sharedPlayer.EnterFullscreen();
                                            DebugWindow.AddDebugMessage("🖥️ [RemoteControl] Ingresso fullscreen via telecomando");
                                        }
                                    }
                                    break;
                                case "volume_up":
                                    await ExecuteVideoCommand(@"
                                        const video = document.querySelector('video');
                                        if (video) {
                                            video.volume = Math.min(1.0, video.volume + 0.1);
                                            console.log('Volume:', video.volume);
                                        }
                                    ");
                                    break;
                                case "volume_down":
                                    await ExecuteVideoCommand(@"
                                        const video = document.querySelector('video');
                                        if (video) {
                                            video.volume = Math.max(0.0, video.volume - 0.1);
                                            console.log('Volume:', video.volume);
                                        }
                                    ");
                                    break;
                                case "rewind":
                                    await ExecuteVideoCommand(@"
                                        const video = document.querySelector('video');
                                        if (video) {
                                            video.currentTime = Math.max(0, video.currentTime - 10);
                                        }
                                    ");
                                    break;
                                case "forward":
                                    await ExecuteVideoCommand(@"
                                        const video = document.querySelector('video');
                                        if (video) {
                                            video.currentTime = video.currentTime + 10;
                                        }
                                    ");
                                    break;
                            }
                        }
                    });

                    await context.Response.WriteAsync(JsonSerializer.Serialize(new { success = true, command = request.Command }));
                }
                else
                {
                    context.Response.StatusCode = 400;
                    await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = "Command mancante" }));
                }
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = 500;
                await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = ex.Message }));
            }
        }

        private async Task ExecuteVideoCommand(string jsCommand)
        {
            try
            {
                var playerManager = SharedPlayerManager.Instance;
                var webView = await playerManager?.GetSharedWebView();
                if (webView != null)
                {
                    await webView.ExecuteScriptAsync(jsCommand);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Errore esecuzione comando video: {ex.Message}");
            }
        }

        private string GetLocalIPAddress()
        {
            try
            {
                var host = Dns.GetHostEntry(Dns.GetHostName());
                foreach (var ip in host.AddressList)
                {
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                    {
                        return ip.ToString();
                    }
                }
            }
            catch { }
            return "localhost";
        }

        private string GenerateRemoteControlHTML()
        {
            return @"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1'>
    <title>SKY Emulator - Controllo Remoto</title>
    <style>
        * { margin:0; padding:0; box-sizing:border-box; }
        body { background:#0A0A0A; color:#fff; font-family:'Segoe UI',Arial,sans-serif; padding:20px; }
        .container { max-width:400px; margin:auto; }
        .header { text-align:center; margin-bottom:30px; }
        .header h1 { color:#0EA5FF; font-size:24px; margin-bottom:10px; }
        .header p { color:#888; font-size:14px; }
        .apps-grid { display:grid; grid-template-columns:1fr 1fr; gap:15px; margin-bottom:30px; }
        .app-btn { background:#10233F; border:1px solid #0B2B5E; border-radius:12px; padding:20px; text-align:center; cursor:pointer; transition:all 0.3s; }
        .app-btn:hover { background:#1a2f4a; border-color:#0EA5FF; transform:scale(1.05); }
        .app-btn:active { transform:scale(0.95); }
        .app-icon { width:40px; height:40px; border-radius:8px; margin:0 auto 10px; display:flex; align-items:center; justify-content:center; font-weight:bold; color:white; }
        .app-name { font-size:12px; color:#fff; }
        .controls { margin-top:20px; }
        .control-btn { width:100%; background:#0EA5FF; color:#001527; border:none; border-radius:8px; padding:15px; font-size:16px; font-weight:bold; cursor:pointer; margin-bottom:10px; }
        .control-btn:hover { background:#0c94e6; }
        .status { text-align:center; color:#888; font-size:12px; margin-top:20px; }
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h1>📱 SKY Remote</h1>
            <p>Controlla SKY Emulator dal tuo telefono</p>
        </div>
        
        <div id='apps-grid' class='apps-grid'>
            <!-- Apps will be loaded here -->
        </div>
        
        <div class='controls'>
            <button class='control-btn' onclick='goHome()'>🏠 Home</button>
        </div>
        
        <div class='status' id='status'>Connesso</div>
    </div>

    <script>
        let apps = [];
        
        async function loadApps() {
            try {
                const response = await fetch('/api/apps');
                apps = await response.json();
                renderApps();
            } catch (error) {
                document.getElementById('status').textContent = 'Errore caricamento app';
            }
        }
        
        function renderApps() {
            const grid = document.getElementById('apps-grid');
            grid.innerHTML = apps.map(app => `
                <div class='app-btn' onclick='openApp(""${app.url}"")'>
                    <div class='app-icon' style='background-color:${app.color}'>
                        ${app.name.charAt(0)}
                    </div>
                    <div class='app-name'>${app.name}</div>
                </div>
            `).join('');
        }
        
        async function openApp(url) {
            try {
                await fetch('/api/navigate', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ url: url })
                });
                document.getElementById('status').textContent = 'Comando inviato';
                setTimeout(() => {
                    document.getElementById('status').textContent = 'Connesso';
                }, 2000);
            } catch (error) {
                document.getElementById('status').textContent = 'Errore invio comando';
            }
        }
        
        async function goHome() {
            try {
                await fetch('/api/home', { method: 'POST' });
                document.getElementById('status').textContent = 'Tornato alla home';
                setTimeout(() => {
                    document.getElementById('status').textContent = 'Connesso';
                }, 2000);
            } catch (error) {
                document.getElementById('status').textContent = 'Errore comando home';
            }
        }
        
        // Load apps on page load
        loadApps();
    </script>
</body>
</html>";
        }
    }

    public class NavigateRequest
    {
        public string? Url { get; set; }
    }

    public class IPTVLoadRequest
    {
        public string? Url { get; set; }
    }

    public class ChannelSwitchRequest
    {
        public string? ChannelId { get; set; }
    }

    public class ChannelSyncRequest
    {
        public string? ChannelId { get; set; }
        public bool AutoPlay { get; set; } = true;
        public bool SyncSidebar { get; set; } = true;
    }

    public class ChannelNotification
    {
        public string? ChannelName { get; set; }
        public string? Category { get; set; }
        public bool IsPlaying { get; set; }
    }

    public class IPTVControlRequest
    {
        public string? Command { get; set; }
    }
}
