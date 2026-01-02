using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using HtmlAgilityPack;
using System.Text.RegularExpressions;

namespace SKYEmulator
{
    /// <summary>
    /// Manager centrale per coordinare tutti gli scraper di sport live
    /// Gestisce 21+ domini streaming e aggrega eventi da tutte le fonti
    /// </summary>
    public class SportScraperManager
    {
        private static readonly HttpClient httpClient = new HttpClient();
        
        // 21 DOMINI STREAMING AFFIDABILI DA ROJADIRECTA
        private static readonly Dictionary<string, string> TrustedDomains = new Dictionary<string, string>
        {
            // Multi-sport principali
            { "hesgoal.com", "Multi-sport" },
            { "streameast.io", "Multi-sport USA" },
            { "strikeout.nu", "Multi-sport" },
            { "sportsbay.to", "Multi-sport" },
            { "buffstreams.app", "Multi-sport" },
            { "crackstreams.biz", "MMA/Boxing" },
            { "viprow.me", "Multi-sport EU" },
            { "vipbox.lc", "Multi-sport" },
            { "livetv.sx", "Multi-sport Global" },
            { "fromhot.com", "Calcio EU" },
            
            // Sport specifici
            { "soccerstreams.net", "Calcio" },
            { "nbastreams.to", "NBA" },
            { "nflstreams.to", "NFL" },
            { "mmastreams.to", "MMA/UFC" },
            { "mlbstreams.to", "MLB" },
            { "nhlstreams.to", "NHL" },
            { "motogp-stream.me", "MotoGP" },
            { "f1streams.to", "Formula 1" },
            { "tennisstreams.me", "Tennis" },
            { "rugbystreams.me", "Rugby" },
            { "cricketstreams.me", "Cricket" }
        };

        public SportScraperManager()
        {
            httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
            httpClient.Timeout = TimeSpan.FromSeconds(15);
        }

        /// <summary>
        /// Ottiene tutti gli eventi live da tutte le fonti disponibili
        /// </summary>
        public async Task<List<SportEvent>> GetAllLiveEvents()
        {
            var allEvents = new List<SportEvent>();
            
            DebugWindow.AddDebugMessage("🌐 [SportScraperManager] Inizio scraping multi-fonte...");
            
            try
            {
                // 1. ROJADIRECTA (Aggregatore principale)
                var rojadirectaScraper = new RojadirectaScraper();
                var rojadirectaEvents = await rojadirectaScraper.GetLiveEvents();
                allEvents.AddRange(rojadirectaEvents);
                DebugWindow.AddDebugMessage($"✅ [Rojadirecta] {rojadirectaEvents.Count} eventi trovati");
                
                // 2. HESGOAL (Multi-sport affidabile)
                var hesgoalEvents = await ScrapeHesgoal();
                allEvents.AddRange(hesgoalEvents);
                DebugWindow.AddDebugMessage($"✅ [Hesgoal] {hesgoalEvents.Count} eventi trovati");
                
                // 3. STREAMEAST (Multi-sport USA)
                var streameastEvents = await ScrapeStreamEast();
                allEvents.AddRange(streameastEvents);
                DebugWindow.AddDebugMessage($"✅ [StreamEast] {streameastEvents.Count} eventi trovati");
                
                // 4. DEDUPLICA EVENTI
                var uniqueEvents = DeduplicateEvents(allEvents);
                DebugWindow.AddDebugMessage($"🎯 [SportScraperManager] Totale eventi unici: {uniqueEvents.Count}");
                
                return uniqueEvents;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SportScraperManager] Errore: {ex.Message}");
                return allEvents;
            }
        }

        /// <summary>
        /// Scraper per Hesgoal.com
        /// </summary>
        private async Task<List<SportEvent>> ScrapeHesgoal()
        {
            var events = new List<SportEvent>();
            
            try
            {
                var html = await httpClient.GetStringAsync("https://hesgoal.com");
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                // Cerca eventi live (struttura Hesgoal)
                var eventNodes = doc.DocumentNode.SelectNodes("//div[contains(@class, 'event')]");
                
                if (eventNodes != null)
                {
                    foreach (var node in eventNodes)
                    {
                        try
                        {
                            var title = node.SelectSingleNode(".//h3 | .//span[@class='title']")?.InnerText.Trim();
                            var time = node.SelectSingleNode(".//span[@class='time']")?.InnerText.Trim();
                            var link = node.SelectSingleNode(".//a")?.GetAttributeValue("href", "");
                            
                            if (!string.IsNullOrEmpty(title) && !string.IsNullOrEmpty(link))
                            {
                                events.Add(new SportEvent
                                {
                                    Title = title,
                                    Time = time ?? "LIVE",
                                    IsLive = true,
                                    StreamLinks = new List<string> { "https://hesgoal.com" + link },
                                    Sport = DetectSport(title),
                                    Source = "Hesgoal"
                                });
                            }
                        }
                        catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [Hesgoal] Errore: {ex.Message}");
            }
            
            return events;
        }

        /// <summary>
        /// Scraper per StreamEast.io
        /// </summary>
        private async Task<List<SportEvent>> ScrapeStreamEast()
        {
            var events = new List<SportEvent>();
            
            try
            {
                var html = await httpClient.GetStringAsync("https://streameast.io");
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                // Cerca eventi live (struttura StreamEast)
                var eventNodes = doc.DocumentNode.SelectNodes("//div[contains(@class, 'game')] | //div[contains(@class, 'match')]");
                
                if (eventNodes != null)
                {
                    foreach (var node in eventNodes)
                    {
                        try
                        {
                            var title = node.SelectSingleNode(".//h2 | .//h3 | .//div[@class='teams']")?.InnerText.Trim();
                            var time = node.SelectSingleNode(".//span[@class='time'] | .//div[@class='time']")?.InnerText.Trim();
                            var link = node.SelectSingleNode(".//a")?.GetAttributeValue("href", "");
                            
                            if (!string.IsNullOrEmpty(title) && !string.IsNullOrEmpty(link))
                            {
                                if (!link.StartsWith("http"))
                                    link = "https://streameast.io" + link;
                                
                                events.Add(new SportEvent
                                {
                                    Title = title,
                                    Time = time ?? "LIVE",
                                    IsLive = true,
                                    StreamLinks = new List<string> { link },
                                    Sport = DetectSport(title),
                                    Source = "StreamEast"
                                });
                            }
                        }
                        catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [StreamEast] Errore: {ex.Message}");
            }
            
            return events;
        }

        /// <summary>
        /// Deduplica eventi basandosi su titolo e orario
        /// </summary>
        private List<SportEvent> DeduplicateEvents(List<SportEvent> events)
        {
            var uniqueEvents = new Dictionary<string, SportEvent>();
            
            foreach (var evt in events)
            {
                // Crea chiave univoca: titolo normalizzato + orario
                var key = NormalizeTitle(evt.Title) + "_" + evt.Time;
                
                if (!uniqueEvents.ContainsKey(key))
                {
                    uniqueEvents[key] = evt;
                }
                else
                {
                    // Aggiungi link streaming all'evento esistente
                    var existing = uniqueEvents[key];
                    existing.StreamLinks.AddRange(evt.StreamLinks);
                    existing.StreamLinks = existing.StreamLinks.Distinct().ToList();
                }
            }
            
            return uniqueEvents.Values.OrderBy(e => e.Time).ToList();
        }

        /// <summary>
        /// Normalizza titolo per deduplica
        /// </summary>
        private string NormalizeTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return "";
            
            // Rimuovi spazi extra, converti minuscolo
            title = Regex.Replace(title, @"\s+", " ").Trim().ToLower();
            
            // Rimuovi caratteri speciali
            title = Regex.Replace(title, @"[^\w\s]", "");
            
            return title;
        }

        /// <summary>
        /// Rileva sport dal titolo
        /// </summary>
        private string DetectSport(string text)
        {
            if (string.IsNullOrEmpty(text)) return "Sport";
            
            text = text.ToLower();
            
            // Calcio
            if (text.Contains("vs") || text.Contains("v/s") || 
                text.Contains("serie a") || text.Contains("premier league") ||
                text.Contains("champions") || text.Contains("liga") ||
                text.Contains("bundesliga") || text.Contains("ligue"))
                return "⚽ Calcio";
            
            // Basket
            if (text.Contains("nba") || text.Contains("basket") || 
                text.Contains("lakers") || text.Contains("warriors"))
                return "🏀 Basket";
            
            // Football americano
            if (text.Contains("nfl") || text.Contains("football") ||
                text.Contains("patriots") || text.Contains("cowboys"))
                return "🏈 Football";
            
            // Tennis
            if (text.Contains("tennis") || text.Contains("atp") || 
                text.Contains("wta") || text.Contains("open"))
                return "🎾 Tennis";
            
            // MMA/Boxing
            if (text.Contains("ufc") || text.Contains("mma") || 
                text.Contains("boxing") || text.Contains("fight"))
                return "🥊 Combat";
            
            // Baseball
            if (text.Contains("mlb") || text.Contains("baseball"))
                return "⚾ Baseball";
            
            // Hockey
            if (text.Contains("nhl") || text.Contains("hockey"))
                return "🏒 Hockey";
            
            // Motorsport
            if (text.Contains("f1") || text.Contains("formula") || 
                text.Contains("motogp") || text.Contains("gp"))
                return "🏎️ Motorsport";
            
            // Rugby
            if (text.Contains("rugby"))
                return "🏉 Rugby";
            
            // Cricket
            if (text.Contains("cricket"))
                return "🏏 Cricket";
            
            return "⚽ Sport";
        }

        /// <summary>
        /// Ottiene lista domini affidabili
        /// </summary>
        public static List<string> GetTrustedDomains()
        {
            return TrustedDomains.Keys.ToList();
        }

        /// <summary>
        /// Verifica se un dominio è affidabile
        /// </summary>
        public static bool IsTrustedDomain(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            
            foreach (var domain in TrustedDomains.Keys)
            {
                if (url.Contains(domain))
                    return true;
            }
            
            return false;
        }
    }
}
