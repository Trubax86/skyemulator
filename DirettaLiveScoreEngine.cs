using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HtmlAgilityPack;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SKYEmulator
{
    /// <summary>
    /// 🔥 REVERSE ENGINEERING DIRETTA.IT (LIVESCORE)
    /// Estrae dati live real-time con punteggi, minuti, eventi!
    /// </summary>
    public class DirettaLiveScoreEngine
    {
        private static readonly HttpClient httpClient;
        private static bool isInitialized = false;
        private static readonly object lockObject = new object();
        
        // 🔥 API GraphQL Diretta.it (FlashScore)
        private const string DIRETTA_API = "https://400.ds.lsapp.eu/pq_graphql";
        
        // URL Diretta.it per sport diversi (fallback HTML)
        private const string DIRETTA_CALCIO = "https://www.diretta.it/calcio/";
        private const string DIRETTA_BASKET = "https://www.diretta.it/basket/";
        private const string DIRETTA_TENNIS = "https://www.diretta.it/tennis/";
        private const string DIRETTA_HOCKEY = "https://www.diretta.it/hockey/";
        
        static DirettaLiveScoreEngine()
        {
            // 🔥 DECOMPRESSIONE AUTOMATICA GZIP/DEFLATE
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate
            };
            
            httpClient = new HttpClient(handler);
            
            // 🎭 BROWSER SPOOFING COMPLETO - Configurato UNA VOLTA
            // ⚠️ NON impostare Accept-Encoding manualmente - gestito da AutomaticDecompression
            httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            httpClient.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8");
            httpClient.DefaultRequestHeaders.Add("Accept-Language", "it-IT,it;q=0.9,en-US;q=0.8,en;q=0.7");
            httpClient.DefaultRequestHeaders.Add("Referer", "https://www.diretta.it/");
            httpClient.DefaultRequestHeaders.Add("sec-ch-ua", "\"Not_A Brand\";v=\"8\", \"Chromium\";v=\"120\", \"Google Chrome\";v=\"120\"");
            httpClient.DefaultRequestHeaders.Add("sec-ch-ua-mobile", "?0");
            httpClient.DefaultRequestHeaders.Add("sec-ch-ua-platform", "\"Windows\"");
            httpClient.DefaultRequestHeaders.Add("sec-fetch-dest", "document");
            httpClient.DefaultRequestHeaders.Add("sec-fetch-mode", "navigate");
            httpClient.DefaultRequestHeaders.Add("sec-fetch-site", "same-origin");
            httpClient.DefaultRequestHeaders.Add("DNT", "1");
            
            isInitialized = true;
        }
        
        public DirettaLiveScoreEngine()
        {
            // HttpClient già configurato nel costruttore statico
            if (!isInitialized)
            {
                throw new InvalidOperationException("HttpClient non inizializzato correttamente");
            }
        }

        /// <summary>
        /// 🔥 ESTRAE TUTTI I MATCH LIVE DA DIRETTA.IT
        /// </summary>
        public async Task<List<LiveMatch>> ExtractAllLiveMatches()
        {
            var allMatches = new List<LiveMatch>();
            
            try
            {
                DebugWindow.AddDebugMessage("🔥 [Diretta.it Engine] Inizio estrazione dati live...");
                
                // Estrai da tutti gli sport in parallelo
                var tasks = new List<Task<List<LiveMatch>>>
                {
                    ExtractLiveMatchesBySport("Calcio", DIRETTA_CALCIO),
                    ExtractLiveMatchesBySport("Basket", DIRETTA_BASKET),
                    ExtractLiveMatchesBySport("Tennis", DIRETTA_TENNIS),
                    ExtractLiveMatchesBySport("Hockey", DIRETTA_HOCKEY)
                };
                
                var results = await Task.WhenAll(tasks);
                
                // Unisci tutti i risultati
                foreach (var matches in results)
                {
                    allMatches.AddRange(matches);
                }
                
                DebugWindow.AddDebugMessage($"✅ [Diretta.it Engine] Totale {allMatches.Count} match live estratti!");
                
                // Salva debug
                try
                {
                    var debugPath = System.IO.Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                        "diretta_live_debug.json"
                    );
                    var json = JsonConvert.SerializeObject(allMatches, Formatting.Indented);
                    System.IO.File.WriteAllText(debugPath, json);
                    DebugWindow.AddDebugMessage($"💾 [Diretta.it Engine] Debug salvato: {debugPath}");
                }
                catch { }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Diretta.it Engine] Errore: {ex.Message}");
            }
            
            return allMatches;
        }

        /// <summary>
        /// Estrae match live per uno sport specifico
        /// </summary>
        private async Task<List<LiveMatch>> ExtractLiveMatchesBySport(string sport, string url)
        {
            var matches = new List<LiveMatch>();
            
            try
            {
                DebugWindow.AddDebugMessage($"🔄 [Diretta.it {sport}] Scarico pagina...");
                
                var html = await httpClient.GetStringAsync(url);
                
                DebugWindow.AddDebugMessage($"📄 [Diretta.it {sport}] HTML: {html.Length} caratteri - ✅ DECOMPRESSO!");
                
                // SALVA HTML PER DEBUG
                try
                {
                    var htmlDebugPath = System.IO.Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                        $"diretta_{sport.ToLower()}_raw.html"
                    );
                    System.IO.File.WriteAllText(htmlDebugPath, html);
                    DebugWindow.AddDebugMessage($"💾 [Diretta.it {sport}] HTML salvato: {htmlDebugPath}");
                }
                catch { }
                
                // ⚠️ DIRETTA.IT USA SPA (Single Page Application)
                // I dati live vengono caricati dinamicamente via JavaScript/WebSocket
                // NON sono embedded nell'HTML iniziale!
                DebugWindow.AddDebugMessage($"⚠️ [Diretta.it {sport}] SPA detected - dati caricati dinamicamente");
                DebugWindow.AddDebugMessage($"💡 [Diretta.it] Necessario intercettare API GraphQL o WebSocket");
                
                // STEP 1: Cerca JSON embedded nel JavaScript (PATTERN MULTIPLI)
                // Prova diversi pattern comuni
                var patterns = new[]
                {
                    @"window\.coreData\s*=\s*({.*?});",
                    @"window\.__INITIAL_STATE__\s*=\s*({.*?});",
                    @"window\.initialData\s*=\s*({.*?});",
                    @"var\s+coreData\s*=\s*({.*?});",
                    @"INITIAL_DATA\s*=\s*({.*?});",
                    @"__NUXT__\s*=\s*({.*?});",
                    @"window\.data\s*=\s*({.*?});"
                };
                
                MatchCollection jsonMatches = null;
                string matchedPattern = "";
                
                foreach (var pattern in patterns)
                {
                    jsonMatches = Regex.Matches(html, pattern, RegexOptions.Singleline);
                    if (jsonMatches.Count > 0)
                    {
                        matchedPattern = pattern;
                        DebugWindow.AddDebugMessage($"🎯 [Diretta.it {sport}] Trovato JSON con pattern: {pattern}");
                        break;
                    }
                }
                
                if (jsonMatches.Count > 0)
                {
                    DebugWindow.AddDebugMessage($"🎯 [Diretta.it {sport}] Trovato coreData JSON!");
                    
                    var jsonData = jsonMatches[0].Groups[1].Value;
                    
                    // Salva debug per sport
                    try
                    {
                        var debugPath = System.IO.Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                            $"diretta_{sport.ToLower()}_debug.json"
                        );
                        System.IO.File.WriteAllText(debugPath, jsonData);
                        DebugWindow.AddDebugMessage($"💾 [Diretta.it {sport}] JSON salvato: {debugPath}");
                    }
                    catch { }
                    
                    // Parse JSON
                    matches = ParseDirettaJSON(jsonData, sport);
                    
                    if (matches.Count > 0)
                    {
                        DebugWindow.AddDebugMessage($"✅ [Diretta.it {sport}] Estratti {matches.Count} match live!");
                        return matches;
                    }
                }
                
                // STEP 2: Fallback - Parse HTML diretto
                DebugWindow.AddDebugMessage($"🔄 [Diretta.it {sport}] Provo parsing HTML...");
                
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                // Cerca div con classe match live
                var matchNodes = doc.DocumentNode.SelectNodes("//div[contains(@class, 'event__match')]");
                
                if (matchNodes != null)
                {
                    DebugWindow.AddDebugMessage($"📊 [Diretta.it {sport}] Trovati {matchNodes.Count} match nel DOM");
                    
                    foreach (var node in matchNodes)
                    {
                        try
                        {
                            var match = ParseMatchNode(node, sport);
                            if (match != null)
                            {
                                matches.Add(match);
                            }
                        }
                        catch (Exception ex)
                        {
                            DebugWindow.AddDebugMessage($"⚠️ [Parse Node] Errore: {ex.Message}");
                        }
                    }
                    
                    DebugWindow.AddDebugMessage($"✅ [Diretta.it {sport}] Estratti {matches.Count} match da HTML!");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Diretta.it {sport}] Errore: {ex.Message}");
            }
            
            return matches;
        }

        /// <summary>
        /// Parse JSON di Diretta.it
        /// </summary>
        private List<LiveMatch> ParseDirettaJSON(string jsonData, string sport)
        {
            var matches = new List<LiveMatch>();
            
            try
            {
                var json = JObject.Parse(jsonData);
                
                // Cerca eventi in diverse strutture possibili
                var events = json["events"] ?? json["data"]?["events"] ?? json["liveMatches"];
                
                if (events != null)
                {
                    foreach (var evt in events)
                    {
                        try
                        {
                            // Verifica se è live
                            var statusCode = evt["statusCode"]?.ToString() ?? "";
                            
                            if (statusCode != "inprogress" && statusCode != "1st_half" && statusCode != "2nd_half")
                            {
                                continue; // Salta se non è live
                            }
                            
                            var match = new LiveMatch
                            {
                                MatchId = evt["id"]?.ToString() ?? Guid.NewGuid().ToString(),
                                HomeTeam = evt["homeTeam"]?["name"]?.ToString() ?? "",
                                AwayTeam = evt["awayTeam"]?["name"]?.ToString() ?? "",
                                HomeScore = (int?)(evt["homeScore"]?["current"] ?? evt["homeScore"]?["display"]) ?? 0,
                                AwayScore = (int?)(evt["awayScore"]?["current"] ?? evt["awayScore"]?["display"]) ?? 0,
                                League = evt["tournament"]?["name"]?.ToString() ?? "",
                                Sport = sport,
                                IsLive = true,
                                LastUpdate = DateTime.Now
                            };
                            
                            // Estrai minuto e status
                            var time = evt["time"];
                            if (time != null)
                            {
                                int minute = (int?)(time["currentPeriodStartTimestamp"]) ?? 0;
                                int period = (int?)(time["period"]) ?? 1;
                                
                                if (sport == "Calcio")
                                {
                                    if (period == 1)
                                        match.Status = $"{minute}' 1T";
                                    else if (period == 2)
                                        match.Status = $"{minute + 45}' 2T";
                                    else
                                        match.Status = $"{minute}'";
                                    
                                    match.Minute = $"{minute}'";
                                }
                                else if (sport == "Basket")
                                {
                                    match.Status = $"Q{period}";
                                    match.Minute = $"Q{period}";
                                }
                                else
                                {
                                    match.Status = "LIVE";
                                    match.Minute = "LIVE";
                                }
                            }
                            
                            matches.Add(match);
                            
                            DebugWindow.AddDebugMessage($"⚽ {match.HomeTeam} {match.HomeScore}-{match.AwayScore} {match.AwayTeam} • {match.Status}");
                        }
                        catch (Exception ex)
                        {
                            DebugWindow.AddDebugMessage($"⚠️ [Parse Event] Errore: {ex.Message}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Parse JSON] Errore: {ex.Message}");
            }
            
            return matches;
        }

        /// <summary>
        /// Parse singolo nodo HTML match
        /// </summary>
        private LiveMatch ParseMatchNode(HtmlNode node, string sport)
        {
            try
            {
                var homeTeam = node.SelectSingleNode(".//div[contains(@class, 'event__participant--home')]")?.InnerText?.Trim() ?? "";
                var awayTeam = node.SelectSingleNode(".//div[contains(@class, 'event__participant--away')]")?.InnerText?.Trim() ?? "";
                
                var homeScoreNode = node.SelectSingleNode(".//div[contains(@class, 'event__score--home')]");
                var awayScoreNode = node.SelectSingleNode(".//div[contains(@class, 'event__score--away')]");
                
                int homeScore = 0;
                int awayScore = 0;
                
                if (homeScoreNode != null)
                    int.TryParse(homeScoreNode.InnerText.Trim(), out homeScore);
                
                if (awayScoreNode != null)
                    int.TryParse(awayScoreNode.InnerText.Trim(), out awayScore);
                
                var timeNode = node.SelectSingleNode(".//div[contains(@class, 'event__time')]");
                var status = timeNode?.InnerText?.Trim() ?? "LIVE";
                
                return new LiveMatch
                {
                    MatchId = Guid.NewGuid().ToString(),
                    HomeTeam = homeTeam,
                    AwayTeam = awayTeam,
                    HomeScore = homeScore,
                    AwayScore = awayScore,
                    Status = status,
                    Minute = status,
                    Sport = sport,
                    League = "",
                    IsLive = true,
                    LastUpdate = DateTime.Now
                };
            }
            catch
            {
                return null;
            }
        }
    }
}
