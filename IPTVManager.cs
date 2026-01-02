using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SKYEmulator
{
    public class IPTVManager
    {
        private static IPTVManager? _instance;
        private static readonly object _lock = new object();
        
        private readonly string _configPath;
        private readonly HttpClient _httpClient;

        public ObservableCollection<IPTVPlaylist> Playlists { get; }
        public ObservableCollection<IPTVChannel> AllChannels { get; }

        // Singleton instance
        public static IPTVManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (_lock)
                    {
                        if (_instance == null)
                        {
                            _instance = new IPTVManager();
                        }
                    }
                }
                return _instance;
            }
        }

        public IPTVManager()
        {
            _configPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SKYEmulator",
                "iptv_config.json");

            _httpClient = new HttpClient();
            Playlists = new ObservableCollection<IPTVPlaylist>();
            AllChannels = new ObservableCollection<IPTVChannel>();

            _ = LoadConfiguration();
        }

        private async Task LoadConfiguration()
        {
            try
            {
                // Carica configurazione salvata (se esiste)
                if (File.Exists(_configPath))
                {
                    var json = await File.ReadAllTextAsync(_configPath);
                    var config = JsonSerializer.Deserialize<IPTVConfiguration>(json);
                    
                    if (config != null && config.Playlists != null)
                    {
                        Playlists.Clear();
                        AllChannels.Clear();
                        
                        foreach (var playlist in config.Playlists)
                        {
                            Playlists.Add(playlist);
                            
                            foreach (var channel in playlist.Channels)
                            {
                                AllChannels.Add(channel);
                            }
                        }
                        
                        DebugWindow.AddDebugMessage($"✅ [IPTVManager] Caricate {Playlists.Count} playlist salvate ({AllChannels.Count} canali totali)");
                    }
                }
                else
                {
                    DebugWindow.AddDebugMessage("ℹ️ [IPTVManager] Nessuna configurazione salvata trovata");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVManager] Errore caricamento configurazione: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"Errore caricamento configurazione: {ex.Message}");
            }
        }

        public async Task<bool> AddPlaylistAsync(string name, string url)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📥 [IPTVManager] Inizio aggiunta playlist '{name}' da {url}");
                
                var playlist = new IPTVPlaylist
                {
                    Id = Guid.NewGuid().ToString(),
                    Name = name,
                    Url = url,
                    AddedDate = DateTime.Now
                };

                DebugWindow.AddDebugMessage($"🔄 [IPTVManager] Parsing M3U...");
                var channels = await ParseM3UAsync(url);
                playlist.Channels = channels;
                
                DebugWindow.AddDebugMessage($"✅ [IPTVManager] Parsati {channels.Count} canali");

                Playlists.Add(playlist);
                DebugWindow.AddDebugMessage($"📋 [IPTVManager] Playlist aggiunta alla collection. Totale playlist: {Playlists.Count}");
                
                foreach (var channel in channels)
                {
                    AllChannels.Add(channel);
                }

                DebugWindow.AddDebugMessage($"💾 [IPTVManager] Salvataggio configurazione in: {_configPath}");
                await SaveConfigurationAsync();
                DebugWindow.AddDebugMessage($"✅ [IPTVManager] Configurazione salvata con successo!");
                
                return true;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVManager] Errore aggiunta playlist: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"Error adding playlist: {ex.Message}");
                return false;
            }
        }

        public async Task<List<IPTVChannel>> ParseM3UAsync(string source)
        {
            var channels = new List<IPTVChannel>();
            string content;

            try
            {
                if (source.StartsWith("http://") || source.StartsWith("https://"))
                {
                    content = await _httpClient.GetStringAsync(source);
                }
                else if (File.Exists(source))
                {
                    content = await File.ReadAllTextAsync(source);
                }
                else
                {
                    throw new ArgumentException("Invalid M3U source");
                }

                var lines = content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                IPTVChannel? currentChannel = null;

                foreach (var line in lines)
                {
                    var trimmedLine = line.Trim();

                    if (trimmedLine.StartsWith("#EXTM3U"))
                    {
                        continue; // Header
                    }
                    else if (trimmedLine.StartsWith("#EXTINF:"))
                    {
                        currentChannel = ParseExtInf(trimmedLine);
                    }
                    else if (trimmedLine.StartsWith("#EXTGRP:"))
                    {
                        if (currentChannel != null)
                        {
                            currentChannel.Group = trimmedLine.Substring(8);
                        }
                    }
                    else if (trimmedLine.StartsWith("#EXTVLCOPT:"))
                    {
                        // VLC options - can be ignored or stored
                        continue;
                    }
                    else if (!trimmedLine.StartsWith("#") && currentChannel != null)
                    {
                        // This is the stream URL
                        currentChannel.Url = trimmedLine;
                        channels.Add(currentChannel);
                        currentChannel = null;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error parsing M3U: {ex.Message}");
                throw;
            }

            return channels;
        }


        public void RemovePlaylist(string playlistId)
        {
            var playlist = Playlists.FirstOrDefault(p => p.Id == playlistId);
            if (playlist != null)
            {
                // Remove channels from AllChannels
                foreach (var channel in playlist.Channels)
                {
                    AllChannels.Remove(channel);
                }

                Playlists.Remove(playlist);
                _ = SaveConfigurationAsync();
            }
        }

        public List<string> GetGroups()
        {
            return AllChannels
                .Where(c => !string.IsNullOrEmpty(c.Group))
                .Select(c => c.Group!)
                .Distinct()
                .OrderBy(g => g)
                .ToList();
        }

        public List<IPTVChannel> GetChannelsByGroup(string group)
        {
            return AllChannels
                .Where(c => c.Group == group)
                .OrderBy(c => c.Name)
                .ToList();
        }

        private IPTVChannel? ParseExtInf(string line)
        {
            try
            {
                // Format: #EXTINF:duration,title
                // Può anche avere attributi come: #EXTINF:-1 tvg-id="..." group-title="..." tvg-logo="...",Title
                
                var withoutPrefix = line.Substring(8); // Remove "#EXTINF:"
                var commaIndex = withoutPrefix.LastIndexOf(','); // Trova l'ultima virgola
                
                if (commaIndex > 0)
                {
                    var attributes = withoutPrefix.Substring(0, commaIndex);
                    var title = withoutPrefix.Substring(commaIndex + 1).Trim();
                    
                    // Se il titolo è vuoto, prova a usare tvg-name
                    if (string.IsNullOrWhiteSpace(title))
                    {
                        var nameMatch = System.Text.RegularExpressions.Regex.Match(attributes, @"tvg-name=""([^""]*)""");
                        if (nameMatch.Success)
                        {
                            title = nameMatch.Groups[1].Value;
                        }
                    }
                    
                    // Se ancora vuoto, usa un nome generico
                    if (string.IsNullOrWhiteSpace(title))
                    {
                        title = "Canale Sconosciuto";
                    }
                    
                    // Extract group from attributes
                    string? group = null;
                    var groupMatch = System.Text.RegularExpressions.Regex.Match(attributes, @"group-title=""([^""]*)""");
                    if (groupMatch.Success)
                    {
                        group = groupMatch.Groups[1].Value;
                    }

                    DebugWindow.AddDebugMessage($"✅ Canale trovato: '{title}' (Gruppo: {group ?? "Nessuno"})");

                    return new IPTVChannel
                    {
                        Name = title,
                        Group = group
                    };
                }
                else
                {
                    DebugWindow.AddDebugMessage($"❌ EXTINF malformato: {line}");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ Errore parsing EXTINF: {ex.Message}");
            }
            return null;
        }

        private async Task SaveConfigurationAsync()
        {
            try
            {
                var config = new IPTVConfiguration
                {
                    Playlists = Playlists.ToList()
                };

                DebugWindow.AddDebugMessage($"💾 [IPTVManager] Preparazione salvataggio: {config.Playlists.Count} playlist");
                foreach (var p in config.Playlists)
                {
                    DebugWindow.AddDebugMessage($"  📝 '{p.Name}' - {p.Channels.Count} canali - URL: {p.Url}");
                }

                var directory = Path.GetDirectoryName(_configPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    DebugWindow.AddDebugMessage($"📁 [IPTVManager] Creazione directory: {directory}");
                    Directory.CreateDirectory(directory);
                }

                var json = JsonSerializer.Serialize(config, new JsonSerializerOptions
                {
                    WriteIndented = true
                });

                DebugWindow.AddDebugMessage($"💾 [IPTVManager] Scrittura file: {_configPath}");
                DebugWindow.AddDebugMessage($"📄 [IPTVManager] Dimensione JSON: {json.Length} caratteri");
                
                await File.WriteAllTextAsync(_configPath, json);
                
                DebugWindow.AddDebugMessage($"✅ [IPTVManager] File salvato con successo!");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVManager] Errore salvataggio: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"Error saving IPTV config: {ex.Message}");
            }
        }

        public void LoadFromContent(string content, string playlistName)
        {
            try
            {
                var channels = ParseM3UContent(content);
                
                var playlist = new IPTVPlaylist
                {
                    Id = Guid.NewGuid().ToString(),
                    Name = playlistName,
                    Url = "auto-loaded", // Indica che è stata caricata automaticamente
                    AddedDate = DateTime.Now,
                    Channels = channels
                };

                // Rimuovi eventuali playlist esistenti con lo stesso nome
                var existingPlaylist = Playlists.FirstOrDefault(p => p.Name == playlistName);
                if (existingPlaylist != null)
                {
                    // Rimuovi i canali dalla cache
                    foreach (var channel in existingPlaylist.Channels)
                    {
                        AllChannels.Remove(channel);
                    }
                    Playlists.Remove(existingPlaylist);
                }
                
                // Aggiungi la nuova playlist
                Playlists.Add(playlist);
                
                // Aggiungi i canali alla cache
                foreach (var channel in channels)
                {
                    AllChannels.Add(channel);
                }
                
                // Salva la configurazione
                _ = SaveConfigurationAsync();
            }
            catch (Exception ex)
            {
                throw new Exception($"Errore nel caricamento della lista: {ex.Message}");
            }
        }

        public List<IPTVChannel> ParseM3UContent(string content)
        {
            var channels = new List<IPTVChannel>();
            var lines = content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            IPTVChannel? currentChannel = null;

            DebugWindow.AddDebugMessage($"🔍 Parsing M3U: {lines.Length} righe totali");
            
            // Debug: mostra le prime 10 righe per capire il formato
            DebugWindow.AddDebugMessage("📋 Prime 10 righe del file M3U:");
            for (int i = 0; i < Math.Min(10, lines.Length); i++)
            {
                DebugWindow.AddDebugMessage($"  [{i+1}] {lines[i].Trim()}");
            }

            foreach (var line in lines)
            {
                var trimmedLine = line.Trim();

                if (trimmedLine.StartsWith("#EXTM3U"))
                {
                    System.Diagnostics.Debug.WriteLine("Trovato header M3U");
                    continue; // Header
                }
                else if (trimmedLine.StartsWith("#EXTINF:"))
                {
                    currentChannel = ParseExtInf(trimmedLine);
                }
                else if (trimmedLine.StartsWith("#EXTGRP:"))
                {
                    if (currentChannel != null)
                    {
                        currentChannel.Group = trimmedLine.Substring(8);
                        DebugWindow.AddDebugMessage($"📁 Gruppo assegnato: {currentChannel.Group}");
                    }
                }
                else if (trimmedLine.StartsWith("#EXTVLCOPT:") || trimmedLine.StartsWith("#EXT"))
                {
                    // Ignora altre direttive EXT
                    continue;
                }
                else if (!trimmedLine.StartsWith("#") && !string.IsNullOrWhiteSpace(trimmedLine))
                {
                    // This should be a URL
                    if (currentChannel != null)
                    {
                        // Verifica che sia un URL valido
                        if (trimmedLine.StartsWith("http://") || trimmedLine.StartsWith("https://") || 
                            trimmedLine.StartsWith("rtmp://") || trimmedLine.StartsWith("rtsp://"))
                        {
                            currentChannel.Url = trimmedLine;
                            channels.Add(currentChannel);
                            DebugWindow.AddDebugMessage($"🎯 Canale aggiunto: {currentChannel.Name}");
                        }
                        else
                        {
                            DebugWindow.AddDebugMessage($"⚠️ URL non valido ignorato: {trimmedLine}");
                        }
                        currentChannel = null;
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage($"⚠️ URL senza EXTINF ignorato: {trimmedLine}");
                    }
                }
            }

            DebugWindow.AddDebugMessage($"🏁 Parsing completato: {channels.Count} canali trovati");
            return channels;
        }

        public void Dispose()
        {
            _httpClient?.Dispose();
        }
    }

    public class IPTVConfiguration
    {
        public List<IPTVPlaylist> Playlists { get; set; } = new();
    }

    public class IPTVPlaylist
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public DateTime AddedDate { get; set; }
        public List<IPTVChannel> Channels { get; set; } = new();
    }

    public class IPTVChannel
    {
        public string Name { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string? Group { get; set; }
        public string? Logo { get; set; }
        public string? TvgId { get; set; }
        public string? TvgName { get; set; }
        public double Duration { get; set; } = -1;
    }
}
