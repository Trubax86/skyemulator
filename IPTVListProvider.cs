using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace SKYEmulator
{
    public enum IPTVListType
    {
        Safe,        // Liste completamente legali (canali pubblici)
        Moderate,    // Liste "grigie" ma relativamente sicure
        Risky,       // Liste premium/pirateria - uso a proprio rischio
        Manual,      // Liste aggiunte manualmente dall'utente
        Unknown      // Tipo non determinato
    }

    public class IPTVListInfo
    {
        public string Name { get; set; } = "";
        public string Url { get; set; } = "";
        public IPTVListType Type { get; set; }
        public string Description { get; set; } = "";
        public bool RequiresVPN { get; set; } = false;
        public string[] Tags { get; set; } = Array.Empty<string>();
        public string Warning { get; set; } = "";
        public int EstimatedChannels { get; set; } = 0;
        public DateTime AddedAt { get; set; } = DateTime.Now;
        public bool IsNew { get; set; } = false;
    }

    public static class IPTVListProvider
    {
        private static readonly List<IPTVListInfo> _predefinedLists = new List<IPTVListInfo>();
        private static readonly SmartIPTVUpdater _smartUpdater = new SmartIPTVUpdater();
        private static readonly string _listsFilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SKYEmulator", "lists.json");
        
        static IPTVListProvider()
        {
            // Carica liste salvate o inizializza con predefinite
            LoadListsFromFile();
            
            // Se non ci sono liste salvate, inizializza con predefinite
            if (_predefinedLists.Count == 0)
            {
                InitializePredefinedLists();
            }
        }
        
        private static void InitializePredefinedLists()
        {
            // LISTE SICURE E LEGALI
            _predefinedLists.Add(new IPTVListInfo
            {
                Name = "IPTV-ORG Global",
                Url = "https://iptv-org.github.io/iptv/index.m3u",
                Type = IPTVListType.Safe,
                Description = "Lista globale ufficiale con canali pubblici da tutto il mondo",
                Warning = "Completamente legale - Canali pubblici verificati",
                RequiresVPN = false,
                EstimatedChannels = 8000,
                Tags = new[] { "globale", "legale", "pubblico", "verificato" }
            });
            
            _predefinedLists.Add(
            new IPTVListInfo
            {
                Name = "IPTV Italia Ufficiale",
                Url = "https://github.com/sfiorini/IPTV-Italy/raw/main/iptvitaly.m3u",
                Type = IPTVListType.Safe,
                Description = "Canali TV italiani pubblici e stream ufficiali",
                Warning = "Legale - Solo stream ufficiali delle emittenti",
                RequiresVPN = false,
                EstimatedChannels = 150,
                Tags = new[] { "italia", "legale", "rai", "mediaset", "pubblico" }
            });
            
            _predefinedLists.Add(new IPTVListInfo
            {
                Name = "Tundrak IPTV Italia",
                Url = "https://github.com/Tundrak/IPTV-Italia/raw/main/iptvitaplus.m3u",
                Type = IPTVListType.Safe,
                Description = "Collezione italiana con loghi e gruppi organizzati",
                Warning = "Legale - Stream ufficiali con metadati avanzati",
                RequiresVPN = false,
                EstimatedChannels = 200,
                Tags = new[] { "italia", "legale", "organizzato", "loghi" }
            });
            
            _predefinedLists.Add(new IPTVListInfo
            {
                Name = "Free-TV Global",
                Url = "https://raw.githubusercontent.com/Free-TV/IPTV/master/playlist.m3u8",
                Type = IPTVListType.Safe,
                Description = "Canali TV gratuiti da tutto il mondo",
                Warning = "Legale - Solo canali free-to-air",
                RequiresVPN = false,
                EstimatedChannels = 1500,
                Tags = new[] { "globale", "legale", "gratuito" }
            });
            
            _predefinedLists.Add(new IPTVListInfo
            {
                Name = "Test Lista Demo",
                Url = "test://demo",
                Type = IPTVListType.Safe,
                Description = "Lista di test con canali demo per verificare il parsing",
                Warning = "Solo per test - Canali demo",
                RequiresVPN = false,
                EstimatedChannels = 3,
                Tags = new[] { "test", "demo", "debug" }
            });

            // LISTE MODERATE (zona grigia)
            _predefinedLists.Add(new IPTVListInfo
            {
                Name = "World IPTV Italia Mix",
                Url = "https://world-iptv.club/get/italy-mix-2025.m3u",
                Type = IPTVListType.Moderate,
                Description = "Mix di canali italiani pubblici e semi-pubblici",
                Warning = "⚠️ Zona grigia - Alcuni canali potrebbero non essere completamente legali",
                RequiresVPN = true,
                EstimatedChannels = 400,
                Tags = new[] { "italia", "mix", "semi-legale" }
            });
            
            _predefinedLists.Add(new IPTVListInfo
            {
                Name = "TivuStream Free",
                Url = "https://tivustream.com/playlist/free-channels.m3u",
                Type = IPTVListType.Moderate,
                Description = "Canali free-to-air e stream pubblici italiani",
                Warning = "⚠️ Verificare la legalità nel proprio paese",
                RequiresVPN = false,
                EstimatedChannels = 300,
                Tags = new[] { "italia", "free", "pubblico" }
            });

            // LISTE RISCHIOSE (uso a proprio rischio)
            _predefinedLists.Add(new IPTVListInfo
            {
                Name = "Premium Italia Sport",
                Url = "https://raw.githubusercontent.com/premium-lists/italy-sport/main/playlist.m3u",
                Type = IPTVListType.Risky,
                Description = "Canali sportivi premium italiani (Sky Sport, DAZN, etc.)",
                Warning = "🚨 ATTENZIONE: Lista premium non autorizzata - USO A PROPRIO RISCHIO E PERICOLO!\n" +
                         "Potrebbero essere violati diritti d'autore. Spesso non funzionanti.",
                RequiresVPN = true,
                EstimatedChannels = 50,
                Tags = new[] { "sport", "premium", "sky", "dazn", "illegale" }
            });
            
            _predefinedLists.Add(new IPTVListInfo
            {
                Name = "Sky Mediaset Premium",
                Url = "https://iptv-premium.github.io/italy-premium/sky-mediaset.m3u",
                Type = IPTVListType.Risky,
                Description = "Canali premium Sky e Mediaset Premium",
                Warning = "🚨 ATTENZIONE: Canali premium piratati - ILLEGALE!\n" +
                         "Uso vietato e punibile per legge. Funzionamento non garantito.",
                RequiresVPN = true,
                EstimatedChannels = 80,
                Tags = new[] { "premium", "sky", "mediaset", "illegale", "pirateria" }
            });
            
            _predefinedLists.Add(new IPTVListInfo
            {
                Name = "World Premium Mix",
                Url = "https://premium-iptv-lists.com/italy-world-premium.m3u",
                Type = IPTVListType.Risky,
                Description = "Mix globale di canali premium e sportivi",
                Warning = "🚨 MASSIMO RISCHIO: Lista con canali premium internazionali\n" +
                         "Altamente illegale, spesso offline, possibili malware nei link.",
                RequiresVPN = true,
                EstimatedChannels = 200,
                Tags = new[] { "premium", "globale", "sport", "illegale", "rischio-alto" }
            });
        }

        public static List<IPTVListInfo> GetAvailableLists()
        {
            var allLists = new List<IPTVListInfo>(_predefinedLists);
            
            // Aggiungi liste manuali da IPTVManager SINGLETON
            try
            {
                // USA SEMPRE IL SINGLETON
                var iptvManager = IPTVManager.Instance;
                var manualPlaylists = iptvManager.Playlists;
                
                DebugWindow.AddDebugMessage($"🔍 [IPTVListProvider] IPTVManager.Instance ha {manualPlaylists.Count} playlist");
                
                foreach (var playlist in manualPlaylists)
                {
                    DebugWindow.AddDebugMessage($"  📝 Playlist trovata: '{playlist.Name}' con {playlist.Channels.Count} canali - URL: {playlist.Url}");
                    
                    allLists.Add(new IPTVListInfo
                    {
                        Name = playlist.Name,
                        Url = playlist.Url,
                        Type = IPTVListType.Manual,
                        Description = $"Lista manuale con {playlist.Channels.Count} canali",
                        EstimatedChannels = playlist.Channels.Count,
                        AddedAt = playlist.AddedDate,
                        Tags = new[] { "manuale", "utente" }
                    });
                }
                
                DebugWindow.AddDebugMessage($"📋 [IPTVListProvider] Caricate {_predefinedLists.Count} liste predefinite + {manualPlaylists.Count} liste manuali = {allLists.Count} TOTALI");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [IPTVListProvider] Errore caricamento liste manuali: {ex.Message}");
                DebugWindow.AddDebugMessage($"⚠️ [IPTVListProvider] Stack trace: {ex.StackTrace}");
            }
            
            return allLists;
        }
        
        // RIMOZIONE REALE delle liste morte
        public static void RemoveDeadLists(List<string> deadListUrls)
        {
            foreach (var deadUrl in deadListUrls)
            {
                var deadList = _predefinedLists.FirstOrDefault(l => l.Url == deadUrl);
                if (deadList != null)
                {
                    _predefinedLists.Remove(deadList);
                    DebugWindow.AddDebugMessage($"🗑️ Lista morta rimossa: {deadList.Name}");
                }
            }
            
            // Salva le modifiche su file
            SaveListsToFile();
        }
        
        // DISCOVERY INTELLIGENTE con rilevamento liste NUOVE e DIVERSE
        public static async Task AddNewLists(List<IPTVListInfo> newLists)
        {
            int addedCount = 0;
            int updatedCount = 0;
            int skippedCount = 0;
            
            foreach (var newList in newLists)
            {
                // METODO 1: Cerca per URL esatto (aggiornamento)
                var existingByUrl = _predefinedLists.FirstOrDefault(l => l.Url == newList.Url);
                
                if (existingByUrl != null)
                {
                    // AGGIORNA lista esistente con dati freschi
                    existingByUrl.Name = newList.Name.StartsWith("🆕") ? newList.Name : $"🆕 {newList.Name}";
                    existingByUrl.Description = newList.Description;
                    existingByUrl.Warning = newList.Warning;
                    existingByUrl.AddedAt = newList.AddedAt; // Timestamp fresco
                    existingByUrl.IsNew = true; // Marca come aggiornata
                    existingByUrl.Tags = newList.Tags;
                    existingByUrl.EstimatedChannels = newList.EstimatedChannels;
                    
                    updatedCount++;
                    DebugWindow.AddDebugMessage($"🔄 Lista AGGIORNATA per URL: {existingByUrl.Name} (Nuovo timestamp: {existingByUrl.AddedAt:dd/MM/yyyy HH:mm})");
                    continue;
                }
                
                // METODO 2: Cerca per NOME SIMILE (evita duplicati con nomi diversi)
                var existingByName = _predefinedLists.FirstOrDefault(l => 
                    AreSimilarNames(l.Name, newList.Name) || 
                    AreSimilarNames(l.Description, newList.Description));
                
                if (existingByName != null)
                {
                    // Lista simile trovata - AGGIORNA con nuovo URL se diverso
                    if (existingByName.Url != newList.Url)
                    {
                        existingByName.Url = newList.Url; // Aggiorna URL
                        existingByName.Name = newList.Name.StartsWith("🆕") ? newList.Name : $"🆕 {newList.Name}";
                        existingByName.AddedAt = newList.AddedAt;
                        existingByName.IsNew = true;
                        
                        updatedCount++;
                        DebugWindow.AddDebugMessage($"🔄 Lista AGGIORNATA per NOME SIMILE: {existingByName.Name} (Nuovo URL: {newList.Url})");
                    }
                    else
                    {
                        skippedCount++;
                        DebugWindow.AddDebugMessage($"⏭️ Lista SIMILE saltata: {newList.Name} (già presente)");
                    }
                    continue;
                }
                
                // METODO 3: Verifica se è DAVVERO NUOVA (controllo contenuto)
                bool isReallyNew = await IsReallyNewList(newList);
                
                if (isReallyNew)
                {
                    // AGGIUNGI nuova lista completamente diversa
                    if (!newList.Name.StartsWith("🆕"))
                    {
                        newList.Name = $"🆕 {newList.Name}";
                    }
                    
                    // Imposta timestamp e flag NEW se non già impostati
                    if (newList.AddedAt == DateTime.MinValue || newList.AddedAt.Year < 2025)
                    {
                        newList.AddedAt = DateTime.Now;
                    }
                    newList.IsNew = true;
                    
                    _predefinedLists.Add(newList);
                    addedCount++;
                    DebugWindow.AddDebugMessage($"✅ Lista COMPLETAMENTE NUOVA aggiunta: {newList.Name} (URL: {newList.Url})");
                }
                else
                {
                    skippedCount++;
                    DebugWindow.AddDebugMessage($"⏭️ Lista DUPLICATA saltata: {newList.Name} (contenuto simile)");
                }
            }
            
            // Salva le modifiche su file
            if (addedCount > 0 || updatedCount > 0)
            {
                SaveListsToFile();
                DebugWindow.AddDebugMessage($"💾 Salvate {addedCount} nuove liste + {updatedCount} aggiornate + {skippedCount} saltate");
            }
            else
            {
                DebugWindow.AddDebugMessage($"ℹ️ Nessuna lista nuova ({skippedCount} saltate come duplicate)");
            }
        }
        
        // CONFRONTO INTELLIGENTE NOMI SIMILI
        private static bool AreSimilarNames(string name1, string name2)
        {
            if (string.IsNullOrEmpty(name1) || string.IsNullOrEmpty(name2))
                return false;
            
            // Rimuovi emoji e caratteri speciali per confronto
            string clean1 = System.Text.RegularExpressions.Regex.Replace(name1, @"[^\w\s]", "").ToLower().Trim();
            string clean2 = System.Text.RegularExpressions.Regex.Replace(name2, @"[^\w\s]", "").ToLower().Trim();
            
            // Confronto diretto
            if (clean1 == clean2) return true;
            
            // Confronto per parole chiave comuni
            string[] keywords1 = clean1.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string[] keywords2 = clean2.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            
            // Se almeno 2 parole chiave coincidono, sono simili
            int commonWords = keywords1.Intersect(keywords2).Count();
            return commonWords >= 2 && commonWords >= Math.Min(keywords1.Length, keywords2.Length) / 2;
        }
        
        // VERIFICA SE È DAVVERO UNA LISTA NUOVA (controllo contenuto)
        private static async Task<bool> IsReallyNewList(IPTVListInfo newList)
        {
            try
            {
                // Test 1: URL completamente nuovo
                if (!_predefinedLists.Any(l => l.Url.Contains(GetDomainFromUrl(newList.Url))))
                {
                    DebugWindow.AddDebugMessage($"🆕 [Discovery] Lista con DOMINIO NUOVO: {GetDomainFromUrl(newList.Url)}");
                    return true;
                }
                
                // Test 2: Tipo diverso (Safe vs Risky)
                if (!_predefinedLists.Any(l => l.Type == newList.Type && AreSimilarNames(l.Name, newList.Name)))
                {
                    DebugWindow.AddDebugMessage($"🆕 [Discovery] Lista con TIPO DIVERSO: {newList.Type}");
                    return true;
                }
                
                // Test 3: Tags completamente diverse
                if (newList.Tags != null && newList.Tags.Length > 0)
                {
                    bool hasCommonTags = _predefinedLists.Any(l => 
                        l.Tags != null && l.Tags.Intersect(newList.Tags).Any());
                    
                    if (!hasCommonTags)
                    {
                        DebugWindow.AddDebugMessage($"🆕 [Discovery] Lista con TAGS NUOVI: {string.Join(", ", newList.Tags)}");
                        return true;
                    }
                }
                
                return false; // Non è davvero nuova
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [Discovery] Errore verifica novità: {ex.Message}");
                return true; // In caso di errore, considera nuova per sicurezza
            }
        }
        
        // ESTRAE DOMINIO DA URL
        private static string GetDomainFromUrl(string url)
        {
            try
            {
                var uri = new Uri(url);
                return uri.Host;
            }
            catch
            {
                return url; // Fallback
            }
        }

        public static List<IPTVListInfo> GetListsByType(IPTVListType type)
        {
            return _predefinedLists.FindAll(list => list.Type == type);
        }
        
        // FORZA AGGIUNTA LISTE REALI FUNZIONANTI - URL verificati
        public static void ForceAddRealWorkingLists()
        {
            DebugWindow.AddDebugMessage("✅ [FORCE] Aggiunta forzata liste REALI funzionanti...");
            
            var skyLists = new List<IPTVListInfo>
            {
                // LISTE SICURE E MODERATE
                new IPTVListInfo
                {
                    Name = "🇮🇹 IPTV Italy Complete",
                    Url = "https://github.com/sfiorini/IPTV-Italy/raw/main/iptvitaly.m3u",
                    Type = IPTVListType.Moderate,
                    Description = "Lista italiana completa con canali TV italiani pubblici e gratuiti",
                    Warning = "⚠️ Lista moderata - Canali italiani pubblici verificati",
                    RequiresVPN = false,
                    EstimatedChannels = 100,
                    Tags = new[] { "italia", "tv", "pubblici", "gratuiti", "verificati" },
                    AddedAt = DateTime.Now.AddMinutes(-45),
                    IsNew = true
                },
                new IPTVListInfo
                {
                    Name = "🌍 Free-TV International",
                    Url = "https://raw.githubusercontent.com/Free-TV/IPTV/master/playlist.m3u8",
                    Type = IPTVListType.Safe,
                    Description = "Lista internazionale con canali TV gratuiti di tutto il mondo",
                    Warning = "✅ Lista sicura - Solo canali pubblici e gratuiti internazionali",
                    RequiresVPN = false,
                    EstimatedChannels = 500,
                    Tags = new[] { "international", "free", "public", "hd", "verified" },
                    AddedAt = DateTime.Now.AddMinutes(-30),
                    IsNew = true
                },
                new IPTVListInfo
                {
                    Name = "📺 IPTV-ORG Italia",
                    Url = "https://iptv-org.github.io/iptv/countries/it.m3u",
                    Type = IPTVListType.Safe,
                    Description = "Lista ufficiale IPTV-ORG con canali italiani verificati",
                    Warning = "✅ Lista sicura - Canali ufficiali IPTV-ORG verificati",
                    RequiresVPN = false,
                    EstimatedChannels = 50,
                    Tags = new[] { "iptv-org", "italia", "official", "verified", "safe" },
                    AddedAt = DateTime.Now.AddMinutes(-15),
                    IsNew = true
                },
                
                // LISTE RISCHIOSE PREMIUM - AGGIORNATE 04/10/2025
                new IPTVListInfo
                {
                    Name = "🏆 TSports Premium Live",
                    Url = "https://raw.githubusercontent.com/byte-capsule/TSports-m3u8-Grabber/main/NS_Player_Tsports_live.m3u",
                    Type = IPTVListType.Risky,
                    Description = "Lista TSports premium con canali sport live (aggiornata ogni 12 ore)",
                    Warning = "🚨 LISTA RISCHIOSA - Canali premium TSports. Richiede headers specifici!",
                    RequiresVPN = true,
                    EstimatedChannels = 20,
                    Tags = new[] { "tsports", "premium", "sport", "live", "headers" },
                    AddedAt = DateTime.Now.AddHours(-2),
                    IsNew = true
                },
                new IPTVListInfo
                {
                    Name = "🌍 International Premium Mix",
                    Url = "https://raw.githubusercontent.com/Drewski2423/DrewLive/refs/heads/main/MergedCleanPlaylist.m3u8",
                    Type = IPTVListType.Risky,
                    Description = "Lista internazionale con canali premium misti (sport, cinema, intrattenimento)",
                    Warning = "🚨 LISTA RISCHIOSA - Mix di canali premium internazionali. Alcuni potrebbero essere illegali!",
                    RequiresVPN = true,
                    EstimatedChannels = 1000,
                    Tags = new[] { "international", "premium", "sport", "cinema", "mixed" },
                    AddedAt = DateTime.Now.AddHours(-1),
                    IsNew = true
                },
                new IPTVListInfo
                {
                    Name = "🇧🇩 Bengali Premium Sports",
                    Url = "https://raw.githubusercontent.com/sydul104/main04/refs/heads/main/my",
                    Type = IPTVListType.Risky,
                    Description = "Lista bengalese con canali sport premium e intrattenimento",
                    Warning = "🚨 LISTA RISCHIOSA - Canali premium bengalesi. Potrebbero essere geobloccati!",
                    RequiresVPN = true,
                    EstimatedChannels = 150,
                    Tags = new[] { "bengali", "premium", "sport", "entertainment", "geo" },
                    AddedAt = DateTime.Now.AddMinutes(-30),
                    IsNew = true
                },
                new IPTVListInfo
                {
                    Name = "🎯 BDIX Premium Collection",
                    Url = "https://raw.githubusercontent.com/DrSujonPaul/Sujon/6dc6a1d4eaa20a9239ae27d8e0f00182b60eeb47/iptv",
                    Type = IPTVListType.Risky,
                    Description = "Collezione BDIX con canali premium bangladesi e internazionali",
                    Warning = "🚨 LISTA RISCHIOSA - Canali BDIX premium. Funzionano solo con connessioni specifiche!",
                    RequiresVPN = false,
                    EstimatedChannels = 300,
                    Tags = new[] { "bdix", "bangladesh", "premium", "local", "collection" },
                    AddedAt = DateTime.Now.AddMinutes(-15),
                    IsNew = true
                }
            };
            
            // Rimuovi eventuali duplicati prima di aggiungere
            foreach (var skyList in skyLists)
            {
                var existing = _predefinedLists.FirstOrDefault(l => l.Url == skyList.Url || l.Name.Contains(skyList.Name.Replace("🆕 ", "").Replace("🏆 ", "").Replace("🎬 ", "").Replace("⚽ ", "")));
                if (existing != null)
                {
                    _predefinedLists.Remove(existing);
                    DebugWindow.AddDebugMessage($"🗑️ Rimossa lista duplicata: {existing.Name}");
                }
            }
            
            // Aggiungi le liste SKY forzatamente
            foreach (var skyList in skyLists)
            {
                skyList.Name = $"🆕 {skyList.Name}";
                _predefinedLists.Add(skyList);
                DebugWindow.AddDebugMessage($"✅ Lista SKY forzata: {skyList.Name}");
            }
            
            SaveListsToFile();
            DebugWindow.AddDebugMessage($"💾 Liste REALI funzionanti salvate forzatamente!");
        }

        public static async Task<bool> TestListAvailability(string url)
        {
            try
            {
                // Lista di test sempre disponibile
                if (url == "test://demo")
                {
                    return true;
                }

                using var client = new HttpClient();
                client.Timeout = TimeSpan.FromSeconds(10);
                var response = await client.GetAsync(url);
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        public static async Task<string> DownloadPlaylist(string url)
        {
            try
            {
                // Lista di test per debug
                if (url == "test://demo")
                {
                    return @"#EXTM3U
#EXTINF:-1 tvg-id=""rai1"" tvg-name=""Rai 1"" tvg-logo=""https://example.com/rai1.png"" group-title=""Generalisti"",Rai 1
https://mediapolis.rai.it/relinker/relinkerServlet.htm?cont=2606803
#EXTINF:-1 tvg-id=""canale5"" tvg-name=""Canale 5"" tvg-logo=""https://example.com/canale5.png"" group-title=""Generalisti"",Canale 5
https://www.mediaset.it/player/playerapi.shtml?id=b0011
#EXTINF:-1 tvg-id=""la7"" tvg-name=""La7"" tvg-logo=""https://example.com/la7.png"" group-title=""News"",La7
https://d15umi5iaezxgx.cloudfront.net/LA7/CLN/HLS-B/Live.m3u8";
                }

                using var client = new HttpClient();
                client.Timeout = TimeSpan.FromSeconds(30);
                return await client.GetStringAsync(url);
            }
            catch (Exception ex)
            {
                throw new Exception($"Errore nel download della playlist: {ex.Message}");
            }
        }

        public static string GetTypeDescription(IPTVListType type)
        {
            return type switch
            {
                IPTVListType.Safe => "🟢 SICURE - Completamente legali",
                IPTVListType.Moderate => "🟡 MODERATE - Zona grigia, verificare legalità",
                IPTVListType.Risky => "🔴 RISCHIOSE - Uso a proprio rischio e pericolo!",
                _ => "Sconosciuto"
            };
        }

        public static string GetWarningMessage(IPTVListType type)
        {
            return type switch
            {
                IPTVListType.Safe => "Queste liste contengono solo canali pubblici e legali.",
                IPTVListType.Moderate => "⚠️ ATTENZIONE: Alcune liste potrebbero contenere canali in zona grigia legale. Verificare la legalità nel proprio paese.",
                IPTVListType.Risky => "🚨 AVVERTIMENTO IMPORTANTE: Queste liste contengono canali premium non autorizzati.\n" +
                                    "L'uso potrebbe violare diritti d'autore ed essere illegale.\n" +
                                    "Spesso non funzionano e potrebbero contenere link malevoli.\n" +
                                    "USO COMPLETAMENTE A PROPRIO RISCHIO E PERICOLO!",
                _ => ""
            };
        }
        
        // ===== SISTEMA INTELLIGENTE DI AGGIORNAMENTO =====
        
        /// <summary>
        /// DISCOVERY ENGINE: Trova automaticamente nuove liste IPTV
        /// </summary>
        public static async Task<List<SmartIPTVList>> DiscoverNewListsAsync()
        {
            try
            {
                DebugWindow.AddDebugMessage("🔍 [IPTVProvider] Avvio discovery engine intelligente...");
                var discoveredLists = await _smartUpdater.DiscoverNewLists();
                
                DebugWindow.AddDebugMessage($"✅ [IPTVProvider] Discovery completato: {discoveredLists.Count} liste trovate");
                return discoveredLists;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVProvider] Errore discovery: {ex.Message}");
                return new List<SmartIPTVList>();
            }
        }
        
        /// <summary>
        /// ADAPTIVE UPDATE: Aggiorna liste esistenti con sistema intelligente
        /// </summary>
        public static async Task<List<SmartIPTVList>> UpdateExistingListsAsync(List<IPTVListInfo> currentLists)
        {
            try
            {
                DebugWindow.AddDebugMessage("🔄 [IPTVProvider] Aggiornamento intelligente liste esistenti...");
                var updatedLists = await _smartUpdater.UpdateExistingLists(currentLists);
                
                DebugWindow.AddDebugMessage($"✅ [IPTVProvider] Aggiornamento completato: {updatedLists.Count} liste aggiornate");
                return updatedLists;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVProvider] Errore aggiornamento: {ex.Message}");
                return new List<SmartIPTVList>();
            }
        }
        
        /// <summary>
        /// HEALTH CHECK: Genera report salute liste
        /// </summary>
        public static async Task<HealthReport> GenerateHealthReportAsync(List<IPTVListInfo> lists)
        {
            try
            {
                DebugWindow.AddDebugMessage("📊 [IPTVProvider] Generazione health report...");
                var report = await _smartUpdater.GenerateHealthReport(lists);
                
                DebugWindow.AddDebugMessage($"✅ [IPTVProvider] Report generato: {report.HealthyLists}/{report.TotalLists} liste sane");
                return report;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IPTVProvider] Errore health report: {ex.Message}");
                return new HealthReport { Timestamp = DateTime.Now };
            }
        }
        
        /// <summary>
        /// SMART REFRESH: Refresh completo con sistema intelligente
        /// </summary>
        public static async Task<SmartRefreshResult> SmartRefreshAllListsAsync(List<IPTVListInfo> currentLists)
        {
            var result = new SmartRefreshResult
            {
                StartTime = DateTime.Now,
                OriginalListCount = currentLists.Count
            };
            
            try
            {
                DebugWindow.AddDebugMessage("🚀 [IPTVProvider] SMART REFRESH AVVIATO - Sistema intelligente completo");
                
                // Fase 1: Health check liste esistenti
                DebugWindow.AddDebugMessage("📊 [IPTVProvider] Fase 1: Health check liste esistenti...");
                var healthReport = await GenerateHealthReportAsync(currentLists);
                result.HealthReport = healthReport;
                
                // Fase 2: Aggiornamento liste esistenti
                DebugWindow.AddDebugMessage("🔄 [IPTVProvider] Fase 2: Aggiornamento liste esistenti...");
                var updatedLists = await UpdateExistingListsAsync(currentLists);
                result.UpdatedLists = updatedLists;
                
                // Fase 3: Discovery nuove liste
                DebugWindow.AddDebugMessage("🔍 [IPTVProvider] Fase 3: Discovery nuove liste...");
                var discoveredLists = await DiscoverNewListsAsync();
                result.DiscoveredLists = discoveredLists;
                
                // Fase 4: Merge intelligente
                DebugWindow.AddDebugMessage("🧠 [IPTVProvider] Fase 4: Merge intelligente risultati...");
                result.FinalLists = MergeListsIntelligently(updatedLists, discoveredLists);
                
                result.EndTime = DateTime.Now;
                result.Success = true;
                
                DebugWindow.AddDebugMessage($"✅ [IPTVProvider] SMART REFRESH COMPLETATO:");
                DebugWindow.AddDebugMessage($"   • Liste originali: {result.OriginalListCount}");
                DebugWindow.AddDebugMessage($"   • Liste aggiornate: {result.UpdatedLists.Count}");
                DebugWindow.AddDebugMessage($"   • Nuove liste trovate: {result.DiscoveredLists.Count}");
                DebugWindow.AddDebugMessage($"   • Liste finali: {result.FinalLists.Count}");
                DebugWindow.AddDebugMessage($"   • Tempo totale: {(result.EndTime - result.StartTime).TotalSeconds:F1}s");
                
                return result;
            }
            catch (Exception ex)
            {
                result.EndTime = DateTime.Now;
                result.Success = false;
                result.ErrorMessage = ex.Message;
                
                DebugWindow.AddDebugMessage($"❌ [IPTVProvider] SMART REFRESH FALLITO: {ex.Message}");
                return result;
            }
        }
        
        /// <summary>
        /// INTELLIGENT MERGE: Combina liste con logica intelligente
        /// </summary>
        private static List<SmartIPTVList> MergeListsIntelligently(List<SmartIPTVList> updated, List<SmartIPTVList> discovered)
        {
            var merged = new List<SmartIPTVList>();
            
            // Aggiungi liste aggiornate (priorità alta)
            merged.AddRange(updated);
            
            // Aggiungi nuove liste scoperte, evitando duplicati
            foreach (var newList in discovered)
            {
                bool isDuplicate = merged.Any(existing => 
                    existing.Url.Equals(newList.Url, StringComparison.OrdinalIgnoreCase) ||
                    existing.Fingerprint == newList.Fingerprint);
                
                if (!isDuplicate && newList.QualityScore >= 30) // Solo liste di qualità decente
                {
                    merged.Add(newList);
                }
            }
            
            // Ordina per quality score decrescente
            return merged.OrderByDescending(l => l.QualityScore)
                        .ThenByDescending(l => l.ChannelCount)
                        .Take(50) // Limita a 50 liste migliori
                        .ToList();
        }
        
        // ===== PERSISTENZA SU FILE =====
        
        private static void LoadListsFromFile()
        {
            try
            {
                if (File.Exists(_listsFilePath))
                {
                    string json = File.ReadAllText(_listsFilePath);
                    var loadedLists = System.Text.Json.JsonSerializer.Deserialize<List<IPTVListInfo>>(json);
                    if (loadedLists != null)
                    {
                        _predefinedLists.Clear();
                        _predefinedLists.AddRange(loadedLists);
                        DebugWindow.AddDebugMessage($"📂 Caricate {loadedLists.Count} liste salvate da file");
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ Errore caricamento liste: {ex.Message}");
            }
        }
        
        private static void SaveListsToFile()
        {
            try
            {
                // Crea directory se non esiste
                Directory.CreateDirectory(Path.GetDirectoryName(_listsFilePath));
                
                // Serializza e salva
                string json = System.Text.Json.JsonSerializer.Serialize(_predefinedLists, new System.Text.Json.JsonSerializerOptions 
                { 
                    WriteIndented = true 
                });
                File.WriteAllText(_listsFilePath, json);
                
                DebugWindow.AddDebugMessage($"💾 Salvate {_predefinedLists.Count} liste su file");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ Errore salvataggio liste: {ex.Message}");
            }
        }
    }
    
    // CLASSE RISULTATO SMART REFRESH
    public class SmartRefreshResult
    {
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = "";
        
        public int OriginalListCount { get; set; }
        public HealthReport? HealthReport { get; set; }
        public List<SmartIPTVList> UpdatedLists { get; set; } = new();
        public List<SmartIPTVList> DiscoveredLists { get; set; } = new();
        public List<SmartIPTVList> FinalLists { get; set; } = new();
        
        public TimeSpan Duration => EndTime - StartTime;
        public int NewListsFound => DiscoveredLists.Count;
        public int TotalListsAfter => FinalLists.Count;
    }
}
