using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HtmlAgilityPack;

namespace SKYEmulator
{
    /// <summary>
    /// Scraper per Diretta.it - Risultati in tempo reale
    /// </summary>
    public class DirettaScraper
    {
        private static readonly HttpClient httpClient = new HttpClient();
        private static readonly HttpClient sofascoreClient = new HttpClient();
        private static readonly HttpClient apifootballClient = new HttpClient();
        private readonly JavaScriptReverseEngine reverseEngine = new JavaScriptReverseEngine();
        private readonly DirettaLiveScoreEngine direttaEngine = new DirettaLiveScoreEngine();
        private readonly DirettaGraphQLClient graphqlClient = new DirettaGraphQLClient(); // 🔥 NUOVO CLIENT GRAPHQL
        
        // SofaScore API (PRIMARIO - Gratis, nessun limite)
        private const string SOFASCORE_API_URL = "https://api.sofascore.com/api/v1/sport/football/events/live";
        private const string SOFASCORE_BASE_URL = "https://www.sofascore.com";
        
        // API-Football (FALLBACK - 100 req/giorno)
        private const string API_FOOTBALL_URL = "https://api-football-v1.p.rapidapi.com/v3/fixtures/live";
        private const string RAPIDAPI_KEY = "67cdd74770msh1d0bef8fc04bbd1p1b53aejsn95cb1493a9c8";

        public DirettaScraper()
        {
            // 🎭 BROWSER SPOOFING COMPLETO - Facciamo finta di essere Chrome
            
            // Setup SofaScore client (SIMULA CHROME REALE)
            sofascoreClient.DefaultRequestHeaders.Clear();
            sofascoreClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            sofascoreClient.DefaultRequestHeaders.Add("Accept", "application/json, text/plain, */*");
            sofascoreClient.DefaultRequestHeaders.Add("Accept-Language", "it-IT,it;q=0.9,en-US;q=0.8,en;q=0.7");
            sofascoreClient.DefaultRequestHeaders.Add("Accept-Encoding", "gzip, deflate, br");
            sofascoreClient.DefaultRequestHeaders.Add("Origin", "https://www.sofascore.com");
            sofascoreClient.DefaultRequestHeaders.Add("Referer", "https://www.sofascore.com/");
            sofascoreClient.DefaultRequestHeaders.Add("sec-ch-ua", "\"Not_A Brand\";v=\"8\", \"Chromium\";v=\"120\", \"Google Chrome\";v=\"120\"");
            sofascoreClient.DefaultRequestHeaders.Add("sec-ch-ua-mobile", "?0");
            sofascoreClient.DefaultRequestHeaders.Add("sec-ch-ua-platform", "\"Windows\"");
            sofascoreClient.DefaultRequestHeaders.Add("sec-fetch-dest", "empty");
            sofascoreClient.DefaultRequestHeaders.Add("sec-fetch-mode", "cors");
            sofascoreClient.DefaultRequestHeaders.Add("sec-fetch-site", "same-origin");
            sofascoreClient.DefaultRequestHeaders.Add("DNT", "1");
            
            // Setup API-Football client (SIMULA CHROME REALE)
            apifootballClient.DefaultRequestHeaders.Clear();
            apifootballClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            apifootballClient.DefaultRequestHeaders.Add("Accept", "application/json, text/plain, */*");
            apifootballClient.DefaultRequestHeaders.Add("Accept-Language", "it-IT,it;q=0.9,en-US;q=0.8,en;q=0.7");
            apifootballClient.DefaultRequestHeaders.Add("Accept-Encoding", "gzip, deflate, br");
            apifootballClient.DefaultRequestHeaders.Add("X-RapidAPI-Key", RAPIDAPI_KEY);
            apifootballClient.DefaultRequestHeaders.Add("X-RapidAPI-Host", "api-football-v1.p.rapidapi.com");
            apifootballClient.DefaultRequestHeaders.Add("sec-ch-ua", "\"Not_A Brand\";v=\"8\", \"Chromium\";v=\"120\", \"Google Chrome\";v=\"120\"");
            apifootballClient.DefaultRequestHeaders.Add("sec-ch-ua-mobile", "?0");
            apifootballClient.DefaultRequestHeaders.Add("sec-ch-ua-platform", "\"Windows\"");
            apifootballClient.DefaultRequestHeaders.Add("sec-fetch-dest", "empty");
            apifootballClient.DefaultRequestHeaders.Add("sec-fetch-mode", "cors");
            apifootballClient.DefaultRequestHeaders.Add("sec-fetch-site", "cross-site");
            apifootballClient.DefaultRequestHeaders.Add("DNT", "1");
        }

        /// <summary>
        /// Ottiene tutti i match live con fallback automatico
        /// PRIMARIO: ✅ ROJADIRECTA (FUNZIONANTE) → Diretta.it (SPA) → SofaScore → API-Football
        /// </summary>
        public async Task<List<LiveMatch>> GetLiveMatches()
        {
            // ⚠️ DIRETTA.IT DISABILITATO - USA SPA (Single Page Application)
            // I dati live vengono caricati dinamicamente via GraphQL/WebSocket
            // NON sono embedded nell'HTML iniziale
            // Necessario reverse engineering dell'API GraphQL: https://400.ds.lsapp.eu/pq_graphql
            
            /* DIRETTA.IT ENGINE - DISABILITATO (SPA)
            try
            {
                DebugWindow.AddDebugMessage("🔥 [DIRETTA.IT ENGINE] Estrazione dati live real-time...");
                
                var matches = await direttaEngine.ExtractAllLiveMatches();
                
                if (matches.Count > 0)
                {
                    DebugWindow.AddDebugMessage($"✅ [DIRETTA.IT ENGINE] Estratti {matches.Count} match LIVE con punteggi e minuti!");
                    return matches;
                }
                
                DebugWindow.AddDebugMessage("⚠️ [DIRETTA.IT ENGINE] Nessun match live, provo SofaScore...");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [DIRETTA.IT ENGINE] Errore: {ex.Message}");
                DebugWindow.AddDebugMessage("🔄 [Fallback] Provo SofaScore API...");
            }
            */
            
            // TENTATIVO 2: SofaScore API (FALLBACK) con Browser Spoofing
            try
            {
                DebugWindow.AddDebugMessage("🔄 [SofaScore API] Caricamento match live (Browser Spoofing)...");
                
                var apiData = await sofascoreClient.GetStringAsync(SOFASCORE_API_URL);
                
                var matches = ParseSofaScoreResponse(apiData);
                
                if (matches.Count > 0)
                {
                    DebugWindow.AddDebugMessage($"✅ [SofaScore API] Trovati {matches.Count} match live!");
                    return matches;
                }
                
                DebugWindow.AddDebugMessage("⚠️ [SofaScore API] Nessun match trovato, provo API-Football...");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [SofaScore API] Errore: {ex.Message}");
                DebugWindow.AddDebugMessage("🔄 [Fallback] Provo API-Football...");
            }
            
            // TENTATIVO 3: API-Football (FALLBACK FINALE) con Browser Spoofing
            try
            {
                if (RAPIDAPI_KEY == "YOUR_API_KEY_HERE")
                {
                    DebugWindow.AddDebugMessage("⚠️ [API-Football] API Key non configurata (opzionale)");
                    return new List<LiveMatch>();
                }
                
                DebugWindow.AddDebugMessage("🔄 [API-Football] Caricamento match live (Browser Spoofing)...");
                
                var apiData = await apifootballClient.GetStringAsync(API_FOOTBALL_URL);
                
                // DEBUG: Salva risposta
                try
                {
                    var debugPath = System.IO.Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                        "api_football_debug.json"
                    );
                    System.IO.File.WriteAllText(debugPath, apiData);
                    DebugWindow.AddDebugMessage($"💾 [API-Football] Risposta salvata in: {debugPath}");
                }
                catch { }

                var matches = ParseApiFootballResponse(apiData);
                
                DebugWindow.AddDebugMessage($"✅ [API-Football] Trovati {matches.Count} match live con dati real-time!");
                return matches;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [API-Football] Errore: {ex.Message}");
                return new List<LiveMatch>();
            }
        }

        /// <summary>
        /// Parse risposta SofaScore API (JSON)
        /// </summary>
        private List<LiveMatch> ParseSofaScoreResponse(string jsonData)
        {
            var matches = new List<LiveMatch>();
            
            try
            {
                dynamic json = Newtonsoft.Json.JsonConvert.DeserializeObject(jsonData);
                
                if (json?.events == null)
                {
                    DebugWindow.AddDebugMessage("⚠️ [SofaScore] Nessun evento nella risposta");
                    return matches;
                }
                
                foreach (var evt in json.events)
                {
                    try
                    {
                        var match = new LiveMatch
                        {
                            MatchId = evt.id.ToString(),
                            HomeTeam = evt.homeTeam.name.ToString(),
                            AwayTeam = evt.awayTeam.name.ToString(),
                            HomeScore = (int?)evt.homeScore?.current,
                            AwayScore = (int?)evt.awayScore?.current,
                            League = evt.tournament?.name?.ToString() ?? "Unknown",
                            Sport = "Calcio",
                            IsLive = true,
                            LastUpdate = DateTime.Now
                        };
                        
                        // Status dettagliato da SofaScore
                        var status = evt.status;
                        if (status != null)
                        {
                            string statusCode = status.code?.ToString() ?? "";
                            string statusType = status.type?.ToString() ?? "";
                            
                            // Determina tempo e minuto
                            if (statusCode == "inprogress")
                            {
                                // Periodo corrente (1=1T, 2=2T, etc.)
                                int period = (int?)status.period ?? 1;
                                
                                // Minuto di gioco
                                int minute = 0;
                                if (status.time != null)
                                {
                                    minute = (int?)status.time.currentPeriodStartTimestamp != null 
                                        ? (int)((DateTime.Now - DateTime.UnixEpoch).TotalSeconds - (long)status.time.currentPeriodStartTimestamp) / 60
                                        : 0;
                                }
                                
                                match.Minute = $"{minute}'";
                                
                                // Formatta status con tempo
                                if (period == 1)
                                    match.Status = $"{minute}' 1T";
                                else if (period == 2)
                                    match.Status = $"{minute + 45}' 2T";
                                else if (period == 3)
                                    match.Status = $"{minute}' TS1"; // Primo tempo supplementare
                                else if (period == 4)
                                    match.Status = $"{minute}' TS2"; // Secondo tempo supplementare
                                else
                                    match.Status = $"{minute}'";
                            }
                            else if (statusCode == "halftime")
                            {
                                match.Status = "HT"; // Half Time
                                match.Minute = "45'";
                            }
                            else if (statusCode == "finished")
                            {
                                match.Status = "FT"; // Full Time
                                match.IsLive = false;
                            }
                        }
                        
                        matches.Add(match);
                        
                        DebugWindow.AddDebugMessage($"✅ {match.HomeTeam} vs {match.AwayTeam} • {match.Status} • {match.HomeScore}-{match.AwayScore}");
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [SofaScore] Errore parsing evento: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SofaScore] Errore parsing JSON: {ex.Message}");
            }
            
            return matches;
        }

        /// <summary>
        /// Parse risposta API-Football (JSON)
        /// </summary>
        private List<LiveMatch> ParseApiFootballResponse(string jsonData)
        {
            var matches = new List<LiveMatch>();
            
            try
            {
                // API-Football restituisce JSON standard
                dynamic json = Newtonsoft.Json.JsonConvert.DeserializeObject(jsonData);
                
                if (json?.response == null)
                {
                    DebugWindow.AddDebugMessage("⚠️ [API-Football] Nessun dato nella risposta");
                    return matches;
                }
                
                foreach (var fixture in json.response)
                {
                    try
                    {
                        var match = new LiveMatch
                        {
                            MatchId = fixture.fixture.id.ToString(),
                            HomeTeam = fixture.teams.home.name.ToString(),
                            AwayTeam = fixture.teams.away.name.ToString(),
                            HomeScore = (int?)fixture.goals.home,
                            AwayScore = (int?)fixture.goals.away,
                            League = fixture.league.name.ToString(),
                            Sport = "Calcio",
                            IsLive = true,
                            LastUpdate = DateTime.Now
                        };
                        
                        // Status e minuto
                        string status = fixture.fixture.status.elapsed?.ToString() ?? "";
                        if (!string.IsNullOrEmpty(status))
                        {
                            match.Minute = status + "'";
                            match.Status = status + "'";
                            
                            // Determina tempo (1T/2T)
                            int minute = 0;
                            if (int.TryParse(status, out minute))
                            {
                                if (minute <= 45)
                                    match.Status = $"{minute}' 1T";
                                else if (minute <= 90)
                                    match.Status = $"{minute}' 2T";
                                else
                                    match.Status = $"{minute}' TS"; // Tempi supplementari
                            }
                        }
                        
                        matches.Add(match);
                        
                        DebugWindow.AddDebugMessage($"✅ {match.HomeTeam} vs {match.AwayTeam} • {match.Status} • {match.HomeScore}-{match.AwayScore}");
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [API-Football] Errore parsing match: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [API-Football] Errore parsing JSON: {ex.Message}");
            }
            
            return matches;
        }

        /// <summary>
        /// Parse risposta API Diretta.it (formato speciale FlashScore) - DEPRECATO
        /// </summary>
        private List<LiveMatch> ParseApiResponse(string apiData)
        {
            var matches = new List<LiveMatch>();
            
            try
            {
                // L'API FlashScore usa un formato custom separato da ~
                var lines = apiData.Split(new[] { "¬~" }, StringSplitOptions.RemoveEmptyEntries);
                
                DebugWindow.AddDebugMessage($"🔍 [Diretta.it] Trovate {lines.Length} righe nell'API");
                
                LiveMatch currentMatch = null;
                
                foreach (var line in lines)
                {
                    var parts = line.Split('÷');
                    if (parts.Length < 2) continue;
                    
                    var code = parts[0];
                    var value = parts.Length > 1 ? parts[1] : "";
                    
                    // Codici API FlashScore
                    switch (code)
                    {
                        case "AA": // ID match
                            if (currentMatch != null)
                            {
                                matches.Add(currentMatch);
                            }
                            currentMatch = new LiveMatch { MatchId = value };
                            break;
                            
                        case "AE": // Home team
                            if (currentMatch != null)
                                currentMatch.HomeTeam = value;
                            break;
                            
                        case "AF": // Away team
                            if (currentMatch != null)
                                currentMatch.AwayTeam = value;
                            break;
                            
                        case "AG": // Home score
                            if (currentMatch != null && int.TryParse(value, out int homeScore))
                                currentMatch.HomeScore = homeScore;
                            break;
                            
                        case "AH": // Away score
                            if (currentMatch != null && int.TryParse(value, out int awayScore))
                                currentMatch.AwayScore = awayScore;
                            break;
                            
                        case "AB": // Status/Minute
                            if (currentMatch != null)
                            {
                                currentMatch.Status = value;
                                currentMatch.IsLive = value.Contains("'") || value == "1" || value == "2";
                                if (currentMatch.IsLive)
                                {
                                    currentMatch.Minute = value;
                                }
                            }
                            break;
                            
                        case "ZY": // League name
                            if (currentMatch != null)
                                currentMatch.League = value;
                            break;
                    }
                }
                
                // Aggiungi ultimo match
                if (currentMatch != null && !string.IsNullOrEmpty(currentMatch.HomeTeam))
                {
                    matches.Add(currentMatch);
                }
                
                DebugWindow.AddDebugMessage($"✅ [Diretta.it] Parsati {matches.Count} match dall'API");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Diretta.it] Errore parsing API: {ex.Message}");
            }
            
            return matches;
        }

        /// <summary>
        /// Ottiene match per sport specifico
        /// </summary>
        public async Task<List<LiveMatch>> GetMatchesBySport(string sport)
        {
            try
            {
                var sportUrl = GetSportUrl(sport);
                DebugWindow.AddDebugMessage($"🔄 [Diretta.it] Caricamento {sport}...");
                
                var html = await httpClient.GetStringAsync(sportUrl);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);

                var matches = new List<LiveMatch>();
                var matchNodes = doc.DocumentNode.SelectNodes("//div[contains(@class, 'event')]");
                
                if (matchNodes != null)
                {
                    foreach (var node in matchNodes)
                    {
                        try
                        {
                            var match = ParseMatchNode(node);
                            if (match != null)
                            {
                                match.Sport = sport;
                                matches.Add(match);
                            }
                        }
                        catch { }
                    }
                }

                DebugWindow.AddDebugMessage($"✅ [Diretta.it] Trovati {matches.Count} match {sport}");
                return matches;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Diretta.it] Errore {sport}: {ex.Message}");
                return new List<LiveMatch>();
            }
        }

        /// <summary>
        /// Ottiene dettagli match specifico
        /// </summary>
        public async Task<LiveMatchDetails?> GetMatchDetails(string matchId)
        {
            try
            {
                var url = $"{SOFASCORE_BASE_URL}/match/{matchId}";
                var html = await httpClient.GetStringAsync(url);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);

                var details = new LiveMatchDetails
                {
                    MatchId = matchId,
                    Events = ParseMatchEvents(doc),
                    Statistics = ParseMatchStatistics(doc),
                    Lineups = ParseLineups(doc)
                };

                return details;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Diretta.it] Errore dettagli: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Parse nodo match
        /// </summary>
        private LiveMatch? ParseMatchNode(HtmlNode node)
        {
            try
            {
                var match = new LiveMatch();

                // Estrai squadre (pattern comune)
                var homeTeamNode = node.SelectSingleNode(".//div[contains(@class, 'participant--home')]");
                var awayTeamNode = node.SelectSingleNode(".//div[contains(@class, 'participant--away')]");
                
                if (homeTeamNode != null && awayTeamNode != null)
                {
                    match.HomeTeam = CleanText(homeTeamNode.InnerText);
                    match.AwayTeam = CleanText(awayTeamNode.InnerText);
                }
                else
                {
                    return null;
                }

                // Estrai punteggio
                var scoreNode = node.SelectSingleNode(".//div[contains(@class, 'detailScore')]");
                if (scoreNode != null)
                {
                    var scoreText = CleanText(scoreNode.InnerText);
                    var scoreParts = scoreText.Split('-');
                    if (scoreParts.Length == 2)
                    {
                        if (int.TryParse(scoreParts[0].Trim(), out int homeScore))
                            match.HomeScore = homeScore;
                        if (int.TryParse(scoreParts[1].Trim(), out int awayScore))
                            match.AwayScore = awayScore;
                    }
                }

                // Estrai stato match (live, finito, etc.)
                var statusNode = node.SelectSingleNode(".//div[contains(@class, 'eventStatus')]");
                if (statusNode != null)
                {
                    match.Status = CleanText(statusNode.InnerText);
                    match.IsLive = match.Status.Contains("'") || match.Status.ToLower().Contains("live");
                }

                // Estrai minuto
                if (match.IsLive)
                {
                    var minuteMatch = Regex.Match(match.Status, @"(\d+)'");
                    if (minuteMatch.Success)
                    {
                        match.Minute = minuteMatch.Groups[1].Value;
                    }
                }

                // Estrai lega/competizione
                var leagueNode = node.SelectSingleNode(".//div[contains(@class, 'event__title')]");
                if (leagueNode != null)
                {
                    match.League = CleanText(leagueNode.InnerText);
                }

                // Estrai ID match
                var idAttr = node.GetAttributeValue("id", "");
                if (!string.IsNullOrEmpty(idAttr))
                {
                    match.MatchId = idAttr.Replace("g_1_", "");
                }

                // Timestamp
                match.LastUpdate = DateTime.Now;

                return match;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Parse eventi match (goal, cartellini, etc.)
        /// </summary>
        private List<MatchEvent> ParseMatchEvents(HtmlDocument doc)
        {
            var events = new List<MatchEvent>();

            try
            {
                var eventNodes = doc.DocumentNode.SelectNodes("//div[contains(@class, 'smv__incident')]");
                if (eventNodes != null)
                {
                    foreach (var node in eventNodes)
                    {
                        var evt = new MatchEvent();
                        
                        // Tipo evento (goal, cartellino, etc.)
                        var iconNode = node.SelectSingleNode(".//div[contains(@class, 'icon')]");
                        if (iconNode != null)
                        {
                            var iconClass = iconNode.GetAttributeValue("class", "");
                            if (iconClass.Contains("soccer-ball")) evt.Type = "Goal";
                            else if (iconClass.Contains("y-card")) evt.Type = "Cartellino Giallo";
                            else if (iconClass.Contains("r-card")) evt.Type = "Cartellino Rosso";
                            else if (iconClass.Contains("substitution")) evt.Type = "Sostituzione";
                        }

                        // Minuto
                        var minuteNode = node.SelectSingleNode(".//div[contains(@class, 'minute')]");
                        if (minuteNode != null)
                        {
                            evt.Minute = CleanText(minuteNode.InnerText);
                        }

                        // Giocatore
                        var playerNode = node.SelectSingleNode(".//div[contains(@class, 'participant')]");
                        if (playerNode != null)
                        {
                            evt.Player = CleanText(playerNode.InnerText);
                        }

                        events.Add(evt);
                    }
                }
            }
            catch { }

            return events;
        }

        /// <summary>
        /// Parse statistiche match
        /// </summary>
        private MatchStatistics ParseMatchStatistics(HtmlDocument doc)
        {
            var stats = new MatchStatistics();

            try
            {
                var statsNodes = doc.DocumentNode.SelectNodes("//div[contains(@class, 'stat__row')]");
                if (statsNodes != null)
                {
                    foreach (var node in statsNodes)
                    {
                        var categoryNode = node.SelectSingleNode(".//div[contains(@class, 'stat__categoryName')]");
                        var homeValueNode = node.SelectSingleNode(".//div[contains(@class, 'stat__homeValue')]");
                        var awayValueNode = node.SelectSingleNode(".//div[contains(@class, 'stat__awayValue')]");

                        if (categoryNode != null && homeValueNode != null && awayValueNode != null)
                        {
                            var category = CleanText(categoryNode.InnerText);
                            var homeValue = CleanText(homeValueNode.InnerText);
                            var awayValue = CleanText(awayValueNode.InnerText);

                            stats.Stats[category] = new StatValue
                            {
                                Home = homeValue,
                                Away = awayValue
                            };
                        }
                    }
                }
            }
            catch { }

            return stats;
        }

        /// <summary>
        /// Parse formazioni
        /// </summary>
        private MatchLineups ParseLineups(HtmlDocument doc)
        {
            var lineups = new MatchLineups();

            try
            {
                // Parse formazione casa
                var homeLineupNodes = doc.DocumentNode.SelectNodes("//div[contains(@class, 'lf__home')]//div[contains(@class, 'lf__player')]");
                if (homeLineupNodes != null)
                {
                    lineups.HomeLineup = homeLineupNodes.Select(n => CleanText(n.InnerText)).ToList();
                }

                // Parse formazione trasferta
                var awayLineupNodes = doc.DocumentNode.SelectNodes("//div[contains(@class, 'lf__away')]//div[contains(@class, 'lf__player')]");
                if (awayLineupNodes != null)
                {
                    lineups.AwayLineup = awayLineupNodes.Select(n => CleanText(n.InnerText)).ToList();
                }
            }
            catch { }

            return lineups;
        }

        /// <summary>
        /// Ottiene URL per sport specifico
        /// </summary>
        private string GetSportUrl(string sport)
        {
            var sportUrls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Calcio", $"{SOFASCORE_BASE_URL}/football" },
                { "Basket", $"{SOFASCORE_BASE_URL}/basketball" },
                { "Tennis", $"{SOFASCORE_BASE_URL}/tennis" },
                { "Hockey", $"{SOFASCORE_BASE_URL}/hockey" },
                { "Pallavolo", $"{SOFASCORE_BASE_URL}/volleyball" },
                { "Baseball", $"{SOFASCORE_BASE_URL}/baseball" },
                { "Football", $"{SOFASCORE_BASE_URL}/american-football" },
                { "Rugby", $"{SOFASCORE_BASE_URL}/rugby" }
            };

            return sportUrls.ContainsKey(sport) ? sportUrls[sport] : SOFASCORE_BASE_URL;
        }

        /// <summary>
        /// Pulisce testo HTML
        /// </summary>
        private string CleanText(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            
            text = HtmlEntity.DeEntitize(text);
            text = Regex.Replace(text, @"\s+", " ");
            return text.Trim();
        }
        
        /// <summary>
        /// 🔥 TEST GRAPHQL CLIENT - Metodo pubblico per testare
        /// </summary>
        public async Task<string> TestGraphQLConnection()
        {
            return await graphqlClient.TestGraphQLEndpoint();
        }
        
        /// <summary>
        /// 🔥 GET LIVE MATCHES FROM GRAPHQL - Metodo pubblico
        /// </summary>
        public async Task<List<LiveMatch>> GetLiveMatchesFromGraphQL()
        {
            return await graphqlClient.GetLiveMatchesWithEvents();
        }
    }

    // ========================================
    // CLASSI DATI DIRETTA.IT
    // ========================================

    public class LiveMatch
    {
        public string MatchId { get; set; } = "";
        public string Sport { get; set; } = "";
        public string HomeTeam { get; set; } = "";
        public string AwayTeam { get; set; } = "";
        public int? HomeScore { get; set; }
        public int? AwayScore { get; set; }
        public string Status { get; set; } = "";
        public bool IsLive { get; set; }
        public string Minute { get; set; } = "";
        public string League { get; set; } = "";
        public DateTime LastUpdate { get; set; }
    }

    public class LiveMatchDetails
    {
        public string MatchId { get; set; } = "";
        public List<MatchEvent> Events { get; set; } = new List<MatchEvent>();
        public MatchStatistics Statistics { get; set; } = new MatchStatistics();
        public MatchLineups Lineups { get; set; } = new MatchLineups();
    }

    public class MatchEvent
    {
        public string Type { get; set; } = ""; // Goal, Cartellino, etc.
        public string Minute { get; set; } = "";
        public string Player { get; set; } = "";
        public string Team { get; set; } = "";
    }

    public class MatchStatistics
    {
        public Dictionary<string, StatValue> Stats { get; set; } = new Dictionary<string, StatValue>();
    }

    public class StatValue
    {
        public string Home { get; set; } = "";
        public string Away { get; set; } = "";
    }

    public class MatchLineups
    {
        public List<string> HomeLineup { get; set; } = new List<string>();
        public List<string> AwayLineup { get; set; } = new List<string>();
    }
}
