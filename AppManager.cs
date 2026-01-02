using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SKYEmulator
{
    public class AppInfo
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string Icon { get; set; } = "";
        public string Category { get; set; } = "";
        public bool IsVisible { get; set; } = true;
        public bool CanBeRemoved { get; set; } = true;
        public string ImagePath { get; set; } = "";
        public int Order { get; set; } = 0;
    }

    public class AppManager
    {
        private static AppManager? _instance;
        public static AppManager Instance => _instance ??= new AppManager();

        private readonly string _settingsPath;
        private List<AppInfo> _allApps;
        private Dictionary<string, bool> _appVisibility;

        private AppManager()
        {
            _settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app_settings.json");
            _allApps = new List<AppInfo>();
            _appVisibility = new Dictionary<string, bool>();
            InitializeApps();
            LoadSettings();
        }

        private void InitializeApps()
        {
            _allApps = new List<AppInfo>
            {
                // APP VISIBILI DI DEFAULT
                new AppInfo { Id = "tweest", Name = "TWEEST", Description = "Streaming film e serie TV", Icon = "🎬", Category = "Streaming", IsVisible = true, CanBeRemoved = false, ImagePath = "assets/icon.png", Order = 1 },
                new AppInfo { Id = "tweestsport", Name = "TWEEST SPORT", Description = "Eventi sportivi live Rojadirecta", Icon = "🏆", Category = "Sport", IsVisible = true, CanBeRemoved = true, ImagePath = "", Order = 2 },
                new AppInfo { Id = "documentary", Name = "TWEEST DOCUMENTARY", Description = "Documentari da YouTube", Icon = "📚", Category = "Documentari", IsVisible = true, CanBeRemoved = true, ImagePath = "", Order = 3 },
                new AppInfo { Id = "iptv", Name = "IPTV Player", Description = "Player IPTV integrato", Icon = "📹", Category = "TV", IsVisible = true, CanBeRemoved = false, ImagePath = "", Order = 4 },
                
                // APP VISIBILI DI DEFAULT
                new AppInfo { Id = "netflix", Name = "Netflix", Description = "Film, serie TV e molto altro", Icon = "📺", Category = "Streaming", IsVisible = true, CanBeRemoved = true, ImagePath = "assets/netflix.png", Order = 5 },
                new AppInfo { Id = "prime", Name = "Prime Video", Description = "Contenuti Amazon Prime", Icon = "📦", Category = "Streaming", IsVisible = true, CanBeRemoved = true, ImagePath = "assets/prime video.png", Order = 6 },
                new AppInfo { Id = "disney", Name = "Disney+", Description = "Disney, Pixar, Marvel, Star Wars", Icon = "🏰", Category = "Streaming", IsVisible = true, CanBeRemoved = true, ImagePath = "assets/disneyplus.jpg", Order = 7 },
                new AppInfo { Id = "mediaset", Name = "Mediaset Infinity", Description = "Programmi TV e film Mediaset", Icon = "📡", Category = "Streaming", IsVisible = true, CanBeRemoved = true, ImagePath = "assets/infinity mediaset.png", Order = 8 },
                new AppInfo { Id = "raiplay", Name = "RaiPlay", Description = "Contenuti RAI on demand", Icon = "📻", Category = "Streaming", IsVisible = true, CanBeRemoved = true, ImagePath = "assets/raiplay.jpg", Order = 9 },
                new AppInfo { Id = "discovery", Name = "Discovery+", Description = "Documentari e reality", Icon = "🔍", Category = "Streaming", IsVisible = true, CanBeRemoved = true, ImagePath = "assets/discovery.jpg", Order = 10 },
                new AppInfo { Id = "paramount", Name = "Paramount+", Description = "Film e serie Paramount", Icon = "⭐", Category = "Streaming", IsVisible = true, CanBeRemoved = true, ImagePath = "assets/paramount.jpg", Order = 11 },
                new AppInfo { Id = "now", Name = "NOW TV", Description = "Intrattenimento Sky", Icon = "📺", Category = "Streaming", IsVisible = true, CanBeRemoved = true, ImagePath = "assets/nowtv.png", Order = 12 },
                new AppInfo { Id = "skygo", Name = "Sky Go", Description = "Sky in streaming", Icon = "🛰️", Category = "Streaming", IsVisible = true, CanBeRemoved = true, ImagePath = "assets/skygo.jpg", Order = 13 },
                new AppInfo { Id = "dazn", Name = "DAZN", Description = "Sport in streaming", Icon = "⚽", Category = "Sport", IsVisible = true, CanBeRemoved = true, ImagePath = "assets/DAzn.png", Order = 14 }
            };
        }

        private void LoadSettings()
        {
            try
            {
                if (File.Exists(_settingsPath))
                {
                    var json = File.ReadAllText(_settingsPath);
                    _appVisibility = JsonSerializer.Deserialize<Dictionary<string, bool>>(json) ?? new Dictionary<string, bool>();
                    
                    // Applica visibilità salvata
                    foreach (var app in _allApps)
                    {
                        if (_appVisibility.ContainsKey(app.Id))
                        {
                            app.IsVisible = _appVisibility[app.Id];
                        }
                    }
                    
                    DebugWindow.AddDebugMessage($"✅ [AppManager] Caricate impostazioni: {_appVisibility.Count} app");
                }
                else
                {
                    DebugWindow.AddDebugMessage("ℹ️ [AppManager] Nessun file impostazioni, uso default");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [AppManager] Errore caricamento: {ex.Message}");
            }
        }

        public void SaveSettings()
        {
            try
            {
                _appVisibility = _allApps.ToDictionary(a => a.Id, a => a.IsVisible);
                var json = JsonSerializer.Serialize(_appVisibility, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_settingsPath, json);
                DebugWindow.AddDebugMessage($"💾 [AppManager] Salvate impostazioni: {_appVisibility.Count} app");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [AppManager] Errore salvataggio: {ex.Message}");
            }
        }

        public List<AppInfo> GetVisibleApps()
        {
            return _allApps.Where(a => a.IsVisible).OrderBy(a => a.Order).ToList();
        }

        public List<AppInfo> GetAllApps()
        {
            return _allApps.OrderBy(a => a.Order).ToList();
        }

        public void SetAppVisibility(string appId, bool isVisible)
        {
            var app = _allApps.FirstOrDefault(a => a.Id == appId);
            if (app != null)
            {
                app.IsVisible = isVisible;
                SaveSettings();
                DebugWindow.AddDebugMessage($"💾 [AppManager] {app.Name} {(isVisible ? "mostrata" : "nascosta")}");
            }
        }

        public void RemoveApp(string appId)
        {
            var app = _allApps.FirstOrDefault(a => a.Id == appId);
            if (app != null && app.CanBeRemoved)
            {
                _allApps.Remove(app);
                SaveSettings();
                DebugWindow.AddDebugMessage($"🗑️ [AppManager] {app.Name} rimossa");
            }
        }

        public AppInfo? GetAppInfo(string appId)
        {
            return _allApps.FirstOrDefault(a => a.Id == appId);
        }

        public void EnableDisclaimerApps()
        {
            var tweest = _allApps.FirstOrDefault(a => a.Id == "tweest");
            var iptv = _allApps.FirstOrDefault(a => a.Id == "iptv");

            if (tweest != null)
            {
                tweest.IsVisible = true;
                tweest.Description = "Streaming film e serie TV";
                DebugWindow.AddDebugMessage("✅ [AppManager] TWEEST abilitato dopo accettazione disclaimer");
            }

            if (iptv != null)
            {
                iptv.IsVisible = true;
                iptv.Description = "Player IPTV integrato";
                DebugWindow.AddDebugMessage("✅ [AppManager] IPTV Player abilitato dopo accettazione disclaimer");
            }

            SaveSettings();
        }
    }
}
