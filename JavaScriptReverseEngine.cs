using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Jint;
using Newtonsoft.Json;

namespace SKYEmulator
{
    /// <summary>
    /// 🔥 REVERSE ENGINEERING JAVASCRIPT ULTRA-AVANZATO
    /// Scarica JavaScript da siti web ed esegue il codice per estrarre dati live!
    /// </summary>
    public class JavaScriptReverseEngine
    {
        private static readonly HttpClient httpClient = new HttpClient();
        private readonly Engine jsEngine;

        public JavaScriptReverseEngine()
        {
            // 🎭 BROWSER SPOOFING COMPLETO
            httpClient.DefaultRequestHeaders.Clear();
            httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            httpClient.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8");
            httpClient.DefaultRequestHeaders.Add("Accept-Language", "it-IT,it;q=0.9,en-US;q=0.8,en;q=0.7");
            httpClient.DefaultRequestHeaders.Add("Accept-Encoding", "gzip, deflate, br");
            httpClient.DefaultRequestHeaders.Add("sec-ch-ua", "\"Not_A Brand\";v=\"8\", \"Chromium\";v=\"120\", \"Google Chrome\";v=\"120\"");
            httpClient.DefaultRequestHeaders.Add("sec-ch-ua-mobile", "?0");
            httpClient.DefaultRequestHeaders.Add("sec-ch-ua-platform", "\"Windows\"");
            httpClient.DefaultRequestHeaders.Add("sec-fetch-dest", "document");
            httpClient.DefaultRequestHeaders.Add("sec-fetch-mode", "navigate");
            httpClient.DefaultRequestHeaders.Add("sec-fetch-site", "none");
            httpClient.DefaultRequestHeaders.Add("DNT", "1");

            // Inizializza JavaScript Engine
            jsEngine = new Engine();
            
            // Aggiungi funzioni helper JavaScript
            SetupJavaScriptEnvironment();
        }

        /// <summary>
        /// 🔥 ESTRAE DATI LIVE DA SOFASCORE CON REVERSE ENGINEERING
        /// </summary>
        public async Task<List<LiveMatch>> ExtractSofaScoreLiveData()
        {
            var matches = new List<LiveMatch>();
            
            try
            {
                DebugWindow.AddDebugMessage("🔥 [Reverse Engine] Inizio reverse engineering SofaScore...");
                
                // STEP 1: Scarica la pagina HTML principale
                var html = await httpClient.GetStringAsync("https://www.sofascore.com/");
                
                DebugWindow.AddDebugMessage($"📄 [Reverse Engine] HTML scaricato: {html.Length} caratteri");
                
                // STEP 2: Estrai tutti gli script JavaScript inline
                var scriptMatches = Regex.Matches(html, @"<script[^>]*>(.*?)</script>", RegexOptions.Singleline);
                
                DebugWindow.AddDebugMessage($"📜 [Reverse Engine] Trovati {scriptMatches.Count} script inline");
                
                // STEP 3: Cerca dati JSON embedded nel JavaScript
                foreach (Match scriptMatch in scriptMatches)
                {
                    var scriptContent = scriptMatch.Groups[1].Value;
                    
                    // Cerca pattern comuni di dati embedded
                    var jsonMatches = Regex.Matches(scriptContent, @"window\.__INITIAL_STATE__\s*=\s*({.*?});", RegexOptions.Singleline);
                    
                    if (jsonMatches.Count > 0)
                    {
                        DebugWindow.AddDebugMessage("🎯 [Reverse Engine] Trovato __INITIAL_STATE__!");
                        
                        var jsonData = jsonMatches[0].Groups[1].Value;
                        
                        // Salva per debug
                        try
                        {
                            var debugPath = System.IO.Path.Combine(
                                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                                "sofascore_reverse_debug.json"
                            );
                            System.IO.File.WriteAllText(debugPath, jsonData);
                            DebugWindow.AddDebugMessage($"💾 [Reverse Engine] JSON salvato in: {debugPath}");
                        }
                        catch { }
                        
                        // Parse JSON
                        matches = ParseSofaScoreJSON(jsonData);
                        
                        if (matches.Count > 0)
                        {
                            DebugWindow.AddDebugMessage($"✅ [Reverse Engine] Estratti {matches.Count} match da JSON embedded!");
                            return matches;
                        }
                    }
                }
                
                // STEP 4: Scarica file JavaScript esterni
                DebugWindow.AddDebugMessage("🔄 [Reverse Engine] Cerco file JavaScript esterni...");
                
                var externalScripts = Regex.Matches(html, @"<script[^>]*src=[""']([^""']+)[""']", RegexOptions.IgnoreCase);
                
                foreach (Match scriptMatch in externalScripts)
                {
                    var scriptUrl = scriptMatch.Groups[1].Value;
                    
                    // Cerca solo script che potrebbero contenere dati live
                    if (scriptUrl.Contains("main") || scriptUrl.Contains("app") || scriptUrl.Contains("chunk"))
                    {
                        try
                        {
                            // Costruisci URL completo
                            if (!scriptUrl.StartsWith("http"))
                            {
                                scriptUrl = "https://www.sofascore.com" + (scriptUrl.StartsWith("/") ? "" : "/") + scriptUrl;
                            }
                            
                            DebugWindow.AddDebugMessage($"📥 [Reverse Engine] Scarico: {scriptUrl}");
                            
                            var jsContent = await httpClient.GetStringAsync(scriptUrl);
                            
                            // Cerca API endpoints nel JavaScript
                            var apiMatches = Regex.Matches(jsContent, @"""(/api/v1/[^""]+)""");
                            
                            foreach (Match apiMatch in apiMatches)
                            {
                                var endpoint = apiMatch.Groups[1].Value;
                                
                                if (endpoint.Contains("live") || endpoint.Contains("events"))
                                {
                                    DebugWindow.AddDebugMessage($"🎯 [Reverse Engine] Trovato endpoint: {endpoint}");
                                    
                                    // Prova a chiamare l'endpoint
                                    try
                                    {
                                        var apiUrl = "https://api.sofascore.com" + endpoint;
                                        var apiData = await httpClient.GetStringAsync(apiUrl);
                                        
                                        matches = ParseSofaScoreJSON(apiData);
                                        
                                        if (matches.Count > 0)
                                        {
                                            DebugWindow.AddDebugMessage($"✅ [Reverse Engine] Estratti {matches.Count} match da endpoint reverse!");
                                            return matches;
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        DebugWindow.AddDebugMessage($"⚠️ [Reverse Engine] Endpoint fallito: {ex.Message}");
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            DebugWindow.AddDebugMessage($"⚠️ [Reverse Engine] Errore script esterno: {ex.Message}");
                        }
                    }
                }
                
                DebugWindow.AddDebugMessage("⚠️ [Reverse Engine] Nessun dato trovato con reverse engineering");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Reverse Engine] Errore: {ex.Message}");
            }
            
            return matches;
        }

        /// <summary>
        /// 🔥 ESEGUE JAVASCRIPT ESTRATTO PER OTTENERE DATI
        /// </summary>
        public dynamic ExecuteJavaScript(string jsCode)
        {
            try
            {
                DebugWindow.AddDebugMessage("⚙️ [JS Engine] Esecuzione JavaScript...");
                
                var result = jsEngine.Evaluate(jsCode);
                
                DebugWindow.AddDebugMessage("✅ [JS Engine] JavaScript eseguito con successo!");
                
                return result;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [JS Engine] Errore esecuzione: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Setup ambiente JavaScript con funzioni helper
        /// </summary>
        private void SetupJavaScriptEnvironment()
        {
            // Aggiungi console.log
            jsEngine.SetValue("console", new
            {
                log = new Action<object>(obj => 
                {
                    DebugWindow.AddDebugMessage($"[JS Console] {obj}");
                })
            });
            
            // Aggiungi fetch simulato
            jsEngine.SetValue("fetch", new Func<string, Task<string>>(async (url) =>
            {
                try
                {
                    return await httpClient.GetStringAsync(url);
                }
                catch
                {
                    return "{}";
                }
            }));
        }

        /// <summary>
        /// Parse JSON SofaScore
        /// </summary>
        private List<LiveMatch> ParseSofaScoreJSON(string jsonData)
        {
            var matches = new List<LiveMatch>();
            
            try
            {
                dynamic json = JsonConvert.DeserializeObject(jsonData);
                
                // Cerca eventi in diverse strutture possibili
                var events = json?.events ?? json?.data?.events ?? json?.liveMatches;
                
                if (events != null)
                {
                    foreach (var evt in events)
                    {
                        try
                        {
                            var match = new LiveMatch
                            {
                                MatchId = evt.id?.ToString() ?? "",
                                HomeTeam = evt.homeTeam?.name?.ToString() ?? "",
                                AwayTeam = evt.awayTeam?.name?.ToString() ?? "",
                                HomeScore = (int?)(evt.homeScore?.current ?? evt.homeScore?.display),
                                AwayScore = (int?)(evt.awayScore?.current ?? evt.awayScore?.display),
                                League = evt.tournament?.name?.ToString() ?? "",
                                Sport = "Calcio",
                                IsLive = true,
                                LastUpdate = DateTime.Now
                            };
                            
                            // Status
                            var status = evt.status;
                            if (status != null)
                            {
                                string statusCode = status.code?.ToString() ?? "";
                                
                                if (statusCode == "inprogress")
                                {
                                    int period = (int?)(status.period ?? 1) ?? 1;
                                    int minute = (int?)(status.time?.minute ?? 0) ?? 0;
                                    
                                    match.Minute = $"{minute}'";
                                    
                                    if (period == 1)
                                        match.Status = $"{minute}' 1T";
                                    else if (period == 2)
                                        match.Status = $"{minute + 45}' 2T";
                                    else
                                        match.Status = $"{minute}'";
                                }
                                else if (statusCode == "halftime")
                                {
                                    match.Status = "HT";
                                    match.Minute = "45'";
                                }
                                else if (statusCode == "finished")
                                {
                                    match.Status = "FT";
                                    match.IsLive = false;
                                }
                            }
                            
                            matches.Add(match);
                            
                            DebugWindow.AddDebugMessage($"⚽ {match.HomeTeam} vs {match.AwayTeam} • {match.Status} • {match.HomeScore}-{match.AwayScore}");
                        }
                        catch (Exception ex)
                        {
                            DebugWindow.AddDebugMessage($"⚠️ [Parse] Errore evento: {ex.Message}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Parse] Errore JSON: {ex.Message}");
            }
            
            return matches;
        }
    }
}
