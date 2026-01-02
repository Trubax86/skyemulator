using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HtmlAgilityPack;

namespace SKYEmulator
{
    /// <summary>
    /// Scraper per quote scommesse da FlashScore.com
    /// Supporta tutti gli sport: calcio, basket, tennis, hockey, etc.
    /// </summary>
    public class FlashScoreScraper
    {
        private static readonly HttpClient httpClient = new HttpClient();
        private static readonly Dictionary<string, MatchOdds> oddsCache = new Dictionary<string, MatchOdds>();
        private static readonly Dictionary<string, DateTime> oddsCacheTimestamp = new Dictionary<string, DateTime>();
        private static readonly TimeSpan CACHE_DURATION = TimeSpan.FromMinutes(10); // Cache 10 minuti
        
        static FlashScoreScraper()
        {
            httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
            httpClient.Timeout = TimeSpan.FromSeconds(10);
        }
        
        /// <summary>
        /// Ottiene quote per un match sportivo
        /// </summary>
        public static async Task<MatchOdds> GetOdds(string sport, string team1, string team2)
        {
            try
            {
                // CACHE INTELLIGENTE CON TIMESTAMP (10 minuti)
                var cacheKey = $"{sport}_{team1}_{team2}";
                
                // Controlla se esiste in cache E se è ancora valida
                if (oddsCache.TryGetValue(cacheKey, out var cachedOdds) && 
                    oddsCacheTimestamp.TryGetValue(cacheKey, out var cacheTime))
                {
                    var cacheAge = DateTime.Now - cacheTime;
                    if (cacheAge < CACHE_DURATION)
                    {
                        // Cache valida! Ritorna senza fare richieste API
                        var minutesLeft = (int)(CACHE_DURATION - cacheAge).TotalMinutes;
                        DebugWindow.AddDebugMessage($"💾 [CACHE HIT] {team1} vs {team2} (valida {minutesLeft}min)");
                        return cachedOdds;
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage($"⏰ [CACHE EXPIRED] {team1} vs {team2} - Aggiorno...");
                    }
                }
                
                // USA SOLO THE ODDS API (unica fonte funzionante)
                // OddsPortal e OddsChecker hanno protezioni anti-bot
                MatchOdds odds = null;
                
                try
                {
                    odds = await ScrapeFromAPIFootball(sport, team1, team2);
                    if (odds != null && odds.HasOdds)
                    {
                        DebugWindow.AddDebugMessage($"✅ [THE ODDS API] {team1} vs {team2}: {odds.GetOddsDescription()}");
                        return SaveToCache(odds);
                    }
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [THE ODDS API] Errore: {ex.Message}");
                }
                
                // NESSUNA QUOTA DISPONIBILE - RITORNA NULL (N/D)
                DebugWindow.AddDebugMessage($"⚠️ [ODDS] {team1} vs {team2} → Nessuna quota disponibile (N/D)");
                return null;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [ODDS FATAL] {ex.Message}");
                return new MatchOdds { Team1 = team1, Team2 = team2, Sport = sport, HasOdds = false };
            }
        }
        
        /// <summary>
        /// Salva quote in cache con timestamp
        /// </summary>
        private static MatchOdds SaveToCache(MatchOdds odds)
        {
            var cacheKey = $"{odds.Sport}_{odds.Team1}_{odds.Team2}";
            oddsCache[cacheKey] = odds;
            oddsCacheTimestamp[cacheKey] = DateTime.Now;
            return odds;
        }
        
        // ❌ QUOTE MOCK DISABILITATE
        // Per le schedine servono SOLO quote reali, i mock sono inutili
        // Se non ci sono quote disponibili, mostra "N/D" nelle card
        
        /// <summary>
        /// API REALE da The Odds API (500 richieste/mese GRATIS!)
        /// https://the-odds-api.com/
        /// </summary>
        private static async Task<MatchOdds> ScrapeFromAPIFootball(string sport, string team1, string team2)
        {
            try
            {
                // API KEY - The Odds API (500 richieste/mese GRATIS)
                // https://the-odds-api.com/
                // ⚠️ SOSTITUISCI CON LA TUA API KEY VALIDA!
                const string API_KEY = "YOUR_API_KEY_HERE";
                
                // Verifica API Key valida
                if (API_KEY == "YOUR_API_KEY_HERE")
                {
                    DebugWindow.AddDebugMessage($"❌ [ODDS API] API Key non configurata!");
                    return null;
                }
                
                // STEP 1: Mappa sport al formato The Odds API
                var sportKey = GetTheOddsAPISportKey(sport);
                if (string.IsNullOrEmpty(sportKey))
                {
                    DebugWindow.AddDebugMessage($"⚠️ [ODDS API] Sport non supportato: {sport}");
                    return null;
                }
                
                // STEP 2: Costruisci URL API
                var apiUrl = $"https://api.the-odds-api.com/v4/sports/{sportKey}/odds/?" +
                            $"apiKey={API_KEY}&" +
                            $"regions=eu,uk&" +
                            $"markets=h2h&" +
                            $"oddsFormat=decimal";
                
                DebugWindow.AddDebugMessage($"🔍 [ODDS API] Cerco quote per: {team1} vs {team2}");
                
                // STEP 3: Chiamata API
                var response = await httpClient.GetStringAsync(apiUrl);
                
                // STEP 4: Parse JSON e cerca il match
                var odds = ParseTheOddsAPIResponse(response, sport, team1, team2);
                
                if (odds != null && odds.HasOdds)
                {
                    DebugWindow.AddDebugMessage($"✅ [ODDS API] Quote trovate: 1:{odds.HomeWin} X:{odds.Draw} 2:{odds.AwayWin}");
                }
                else
                {
                    DebugWindow.AddDebugMessage($"⚠️ [ODDS API] Match non trovato per {team1} vs {team2}");
                }
                
                return odds;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [ODDS API] Errore: {ex.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// Mappa sport al formato The Odds API
        /// </summary>
        private static string GetTheOddsAPISportKey(string sport)
        {
            var sportLower = sport.ToLower();
            
            // CALCIO
            if (sportLower.Contains("football") || sportLower.Contains("calcio") || sportLower.Contains("soccer"))
            {
                // The Odds API ha chiavi specifiche per ogni lega
                // Per ora usiamo una chiave generica, poi possiamo raffinare
                if (sportLower.Contains("serie a")) return "soccer_italy_serie_a";
                if (sportLower.Contains("premier")) return "soccer_epl";
                if (sportLower.Contains("bundesliga")) return "soccer_germany_bundesliga";
                if (sportLower.Contains("la liga") || sportLower.Contains("spain")) return "soccer_spain_la_liga";
                if (sportLower.Contains("ligue 1") || sportLower.Contains("france")) return "soccer_france_ligue_one";
                if (sportLower.Contains("champions")) return "soccer_uefa_champs_league";
                if (sportLower.Contains("europa")) return "soccer_uefa_europa_league";
                
                // Default: calcio generico (prende tutte le leghe)
                return "soccer_epl"; // Usa EPL come default
            }
            
            // BASKET
            if (sportLower.Contains("basket") || sportLower.Contains("nba"))
                return "basketball_nba";
            
            // TENNIS
            if (sportLower.Contains("tennis"))
                return "tennis_atp_french_open"; // O altro torneo attivo
            
            // HOCKEY
            if (sportLower.Contains("hockey") || sportLower.Contains("nhl"))
                return "icehockey_nhl";
            
            // FOOTBALL AMERICANO
            if (sportLower.Contains("american") || sportLower.Contains("nfl"))
                return "americanfootball_nfl";
            
            // BASEBALL
            if (sportLower.Contains("baseball") || sportLower.Contains("mlb"))
                return "baseball_mlb";
            
            // RUGBY
            if (sportLower.Contains("rugby"))
                return "rugbyleague_nrl";
            
            // CRICKET
            if (sportLower.Contains("cricket"))
                return "cricket_test_match";
            
            // MMA/BOXING
            if (sportLower.Contains("mma") || sportLower.Contains("ufc") || sportLower.Contains("boxing"))
                return "mma_mixed_martial_arts";
            
            // Default: null (sport non supportato)
            return null;
        }
        
        /// <summary>
        /// Parse risposta JSON da The Odds API
        /// </summary>
        private static MatchOdds ParseTheOddsAPIResponse(string jsonResponse, string sport, string team1, string team2)
        {
            try
            {
                // Parse JSON manuale (senza librerie esterne)
                // Cerca il match con le squadre specificate
                
                var cleanTeam1 = CleanTeamNameForMatching(team1);
                var cleanTeam2 = CleanTeamNameForMatching(team2);
                
                // Cerca pattern nel JSON: "home_team":"Team1","away_team":"Team2"
                var pattern = $@"""home_team""\s*:\s*""([^""]*)""\s*,\s*""away_team""\s*:\s*""([^""]*)""";
                var matches = Regex.Matches(jsonResponse, pattern, RegexOptions.IgnoreCase);
                
                foreach (Match match in matches)
                {
                    var homeTeam = match.Groups[1].Value;
                    var awayTeam = match.Groups[2].Value;
                    
                    var cleanHome = CleanTeamNameForMatching(homeTeam);
                    var cleanAway = CleanTeamNameForMatching(awayTeam);
                    
                    // Check se corrisponde al match cercato
                    if ((cleanHome.Contains(cleanTeam1) || cleanTeam1.Contains(cleanHome)) &&
                        (cleanAway.Contains(cleanTeam2) || cleanTeam2.Contains(cleanAway)))
                    {
                        // Trovato il match! Estrai le quote
                        var matchStartIndex = match.Index;
                        
                        // Cerca le quote nel blocco del match (prossimi 2000 caratteri)
                        var matchBlock = jsonResponse.Substring(matchStartIndex, 
                            Math.Min(2000, jsonResponse.Length - matchStartIndex));
                        
                        // Estrai quote con pattern: "name":"Team","price":2.50
                        var oddsPattern = @"""name""\s*:\s*""([^""]*)""\s*,\s*""price""\s*:\s*(\d+\.?\d*)";
                        var oddsMatches = Regex.Matches(matchBlock, oddsPattern);
                        
                        if (oddsMatches.Count >= 2) // Almeno 2 quote (home/away)
                        {
                            var odds = new MatchOdds
                            {
                                Team1 = team1,
                                Team2 = team2,
                                Sport = sport,
                                Bookmaker = "The Odds API",
                                LastUpdate = DateTime.Now,
                                HasOdds = true
                            };
                            
                            // Assegna quote (ordine: home, draw, away)
                            for (int i = 0; i < oddsMatches.Count && i < 3; i++)
                            {
                                if (decimal.TryParse(oddsMatches[i].Groups[2].Value, 
                                    NumberStyles.Any, CultureInfo.InvariantCulture, out decimal price))
                                {
                                    var teamName = oddsMatches[i].Groups[1].Value.ToLower();
                                    
                                    if (teamName.Contains(cleanHome))
                                        odds.HomeWin = price;
                                    else if (teamName.Contains(cleanAway))
                                        odds.AwayWin = price;
                                    else if (teamName.Contains("draw") || teamName.Contains("tie"))
                                        odds.Draw = price;
                                }
                            }
                            
                            return odds;
                        }
                    }
                }
                
                return null;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [ODDS API PARSE] Errore: {ex.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// Ottiene il path sport per BetExplorer (DEPRECATO)
        /// </summary>
        private static string GetBetExplorerSportPath(string sport)
        {
            var sportLower = sport.ToLower();
            
            // CALCIO (priorità massima)
            if (sportLower.Contains("football") || sportLower.Contains("calcio") || sportLower.Contains("soccer"))
                return "soccer";
            
            // BASKET
            if (sportLower.Contains("basket") || sportLower.Contains("nba"))
                return "basketball";
            
            // TENNIS
            if (sportLower.Contains("tennis"))
                return "tennis";
            
            // HOCKEY SU GHIACCIO
            if (sportLower.Contains("hockey") || sportLower.Contains("nhl") || sportLower.Contains("ice"))
                return "ice-hockey";
            
            // FOOTBALL AMERICANO
            if (sportLower.Contains("american") || sportLower.Contains("nfl"))
                return "american-football";
            
            // BASEBALL
            if (sportLower.Contains("baseball") || sportLower.Contains("mlb"))
                return "baseball";
            
            // RUGBY
            if (sportLower.Contains("rugby"))
                return "rugby-union";
            
            // PALLAVOLO
            if (sportLower.Contains("volleyball") || sportLower.Contains("pallavolo"))
                return "volleyball";
            
            // PALLAMANO
            if (sportLower.Contains("handball") || sportLower.Contains("pallamano"))
                return "handball";
            
            // SPORT DA COMBATTIMENTO
            if (sportLower.Contains("boxing") || sportLower.Contains("mma") || 
                sportLower.Contains("ufc") || sportLower.Contains("martial"))
                return "boxing";
            
            // CRICKET
            if (sportLower.Contains("cricket"))
                return "cricket";
            
            // DARTS
            if (sportLower.Contains("darts") || sportLower.Contains("freccette"))
                return "darts";
            
            // DEFAULT: Calcio
            return "soccer";
        }
        
        /// <summary>
        /// Trova match nell'HTML di BetExplorer
        /// </summary>
        private static string FindMatchInBetExplorer(string html, string team1, string team2)
        {
            try
            {
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                // BetExplorer usa tabelle con classe "table-main"
                // Link match: /soccer/italy/serie-a/juventus-torino/xxx/
                
                // Pulisci nomi squadre per matching
                var cleanTeam1 = CleanTeamNameForMatching(team1);
                var cleanTeam2 = CleanTeamNameForMatching(team2);
                
                DebugWindow.AddDebugMessage($"🔍 [BETEXPLORER] Cerco: '{cleanTeam1}' vs '{cleanTeam2}'");
                
                // METODO 1: Cerca tutti i link <a> con href che contiene entrambe le squadre
                var links = doc.DocumentNode.SelectNodes("//a[@href]");
                if (links != null)
                {
                    foreach (var link in links)
                    {
                        var href = link.GetAttributeValue("href", "");
                        var linkText = link.InnerText.ToLower().Trim();
                        
                        // Check se il testo del link contiene "team1 - team2" o "team1 vs team2"
                        if ((linkText.Contains(cleanTeam1) && linkText.Contains(cleanTeam2)) ||
                            (linkText.Contains(team1.ToLower()) && linkText.Contains(team2.ToLower())))
                        {
                            // Verifica che sia un link match (contiene sport path)
                            if (href.Contains("/soccer/") || href.Contains("/basketball/") || 
                                href.Contains("/ice-hockey/") || href.Contains("/tennis/"))
                            {
                                DebugWindow.AddDebugMessage($"✅ [BETEXPLORER] Match trovato: {href}");
                                return href;
                            }
                        }
                    }
                }
                
                // METODO 2: Cerca nelle righe tabella
                var rows = doc.DocumentNode.SelectNodes("//tr[contains(@class, 'table-main')]");
                if (rows != null)
                {
                    foreach (var row in rows)
                    {
                        var rowText = row.InnerText.ToLower();
                        
                        if ((rowText.Contains(cleanTeam1) && rowText.Contains(cleanTeam2)) ||
                            (rowText.Contains(team1.ToLower()) && rowText.Contains(team2.ToLower())))
                        {
                            var linkNode = row.SelectSingleNode(".//a[@href]");
                            if (linkNode != null)
                            {
                                var href = linkNode.GetAttributeValue("href", "");
                                DebugWindow.AddDebugMessage($"✅ [BETEXPLORER] Match trovato (tabella): {href}");
                                return href;
                            }
                        }
                    }
                }
                
                // METODO 3: Regex fallback - cerca pattern nel HTML grezzo
                var pattern = $@"href=""([^""]*{Regex.Escape(cleanTeam1)}[^""]*{Regex.Escape(cleanTeam2)}[^""]*)""";
                var match = Regex.Match(html, pattern, RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    var url = match.Groups[1].Value;
                    DebugWindow.AddDebugMessage($"✅ [BETEXPLORER] Match trovato (regex): {url}");
                    return url;
                }
                
                return null;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BETEXPLORER FIND] Errore: {ex.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// Pulisce nome squadra per matching flessibile
        /// </summary>
        private static string CleanTeamNameForMatching(string teamName)
        {
            if (string.IsNullOrEmpty(teamName)) return "";
            
            var clean = teamName.ToLower()
                .Replace("'", "")
                .Replace(".", "")
                .Replace("fc", "")
                .Replace("ac", "")
                .Replace("sc", "")
                .Replace("cf", "")
                .Replace("utd", "united")
                .Replace("atl", "atletico")
                .Trim();
            
            return clean;
        }
        
        /// <summary>
        /// Parse quote da BetExplorer HTML
        /// </summary>
        private static MatchOdds ParseBetExplorerOdds(string html, string sport, string team1, string team2)
        {
            try
            {
                var odds = new MatchOdds
                {
                    Team1 = team1,
                    Team2 = team2,
                    Sport = sport,
                    Bookmaker = "BetExplorer",
                    LastUpdate = DateTime.Now,
                    HasOdds = false
                };
                
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                // BetExplorer mostra quote medie in tabella "table-main__detail-odds"
                // Pattern: <td data-odd="2.50">2.50</td>
                
                // METODO 1: Cerca quote con attributo data-odd
                var oddsNodes = doc.DocumentNode.SelectNodes("//td[@data-odd]");
                if (oddsNodes != null && oddsNodes.Count >= 3)
                {
                    // Prendi le prime 3 quote (1 X 2)
                    if (decimal.TryParse(oddsNodes[0].GetAttributeValue("data-odd", ""), 
                        NumberStyles.Any, CultureInfo.InvariantCulture, out decimal home))
                        odds.HomeWin = home;
                    
                    if (decimal.TryParse(oddsNodes[1].GetAttributeValue("data-odd", ""), 
                        NumberStyles.Any, CultureInfo.InvariantCulture, out decimal draw))
                        odds.Draw = draw;
                    
                    if (decimal.TryParse(oddsNodes[2].GetAttributeValue("data-odd", ""), 
                        NumberStyles.Any, CultureInfo.InvariantCulture, out decimal away))
                        odds.AwayWin = away;
                    
                    odds.HasOdds = true;
                    DebugWindow.AddDebugMessage($"✅ [BETEXPLORER] Quote trovate: 1:{home} X:{draw} 2:{away}");
                    return odds;
                }
                
                // METODO 2: Cerca quote nella tabella con classe specifica
                var avgOddsRow = doc.DocumentNode.SelectSingleNode("//tr[contains(@class, 'table-main__detail-odds--average')]");
                if (avgOddsRow != null)
                {
                    var cells = avgOddsRow.SelectNodes(".//td");
                    if (cells != null && cells.Count >= 3)
                    {
                        if (decimal.TryParse(cells[0].InnerText.Trim(), 
                            NumberStyles.Any, CultureInfo.InvariantCulture, out decimal home))
                            odds.HomeWin = home;
                        
                        if (decimal.TryParse(cells[1].InnerText.Trim(), 
                            NumberStyles.Any, CultureInfo.InvariantCulture, out decimal draw))
                            odds.Draw = draw;
                        
                        if (decimal.TryParse(cells[2].InnerText.Trim(), 
                            NumberStyles.Any, CultureInfo.InvariantCulture, out decimal away))
                            odds.AwayWin = away;
                        
                        odds.HasOdds = true;
                        DebugWindow.AddDebugMessage($"✅ [BETEXPLORER] Quote medie: 1:{home} X:{draw} 2:{away}");
                        return odds;
                    }
                }
                
                // METODO 3: Regex per estrarre quote dal HTML
                var oddsPattern = @"data-odd=""(\d+\.\d{2})""";
                var matches = Regex.Matches(html, oddsPattern);
                
                if (matches.Count >= 3)
                {
                    if (decimal.TryParse(matches[0].Groups[1].Value, 
                        NumberStyles.Any, CultureInfo.InvariantCulture, out decimal home))
                        odds.HomeWin = home;
                    
                    if (decimal.TryParse(matches[1].Groups[1].Value, 
                        NumberStyles.Any, CultureInfo.InvariantCulture, out decimal draw))
                        odds.Draw = draw;
                    
                    if (decimal.TryParse(matches[2].Groups[1].Value, 
                        NumberStyles.Any, CultureInfo.InvariantCulture, out decimal away))
                        odds.AwayWin = away;
                    
                    odds.HasOdds = true;
                    DebugWindow.AddDebugMessage($"✅ [BETEXPLORER REGEX] Quote: 1:{home} X:{draw} 2:{away}");
                    return odds;
                }
                
                DebugWindow.AddDebugMessage($"⚠️ [BETEXPLORER] Nessuna quota trovata nel HTML");
                return odds;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BETEXPLORER PARSE] Errore: {ex.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// Ottiene il path sport per Oddsportal (DEPRECATO)
        /// </summary>
        private static string GetOddsportalSportPath(string sport)
        {
            var sportLower = sport.ToLower();
            
            // CALCIO (priorità massima)
            if (sportLower.Contains("football") || sportLower.Contains("calcio") || sportLower.Contains("soccer"))
                return "soccer";
            
            // BASKET
            if (sportLower.Contains("basket") || sportLower.Contains("nba"))
                return "basketball";
            
            // TENNIS
            if (sportLower.Contains("tennis"))
                return "tennis";
            
            // HOCKEY SU GHIACCIO
            if (sportLower.Contains("hockey") || sportLower.Contains("nhl") || sportLower.Contains("ice"))
                return "ice-hockey";
            
            // FOOTBALL AMERICANO
            if (sportLower.Contains("american") || sportLower.Contains("nfl"))
                return "american-football";
            
            // BASEBALL
            if (sportLower.Contains("baseball") || sportLower.Contains("mlb"))
                return "baseball";
            
            // RUGBY
            if (sportLower.Contains("rugby"))
                return "rugby-union";
            
            // PALLAVOLO
            if (sportLower.Contains("volleyball") || sportLower.Contains("pallavolo"))
                return "volleyball";
            
            // PALLAMANO
            if (sportLower.Contains("handball") || sportLower.Contains("pallamano"))
                return "handball";
            
            // SPORT DA COMBATTIMENTO
            if (sportLower.Contains("boxing") || sportLower.Contains("mma") || 
                sportLower.Contains("ufc") || sportLower.Contains("martial"))
                return "boxing";
            
            // CRICKET
            if (sportLower.Contains("cricket"))
                return "cricket";
            
            // MOTORSPORT
            if (sportLower.Contains("motorsport") || sportLower.Contains("f1") || 
                sportLower.Contains("motogp") || sportLower.Contains("formula"))
                return "motorsport";
            
            // GOLF
            if (sportLower.Contains("golf"))
                return "golf";
            
            // DARTS
            if (sportLower.Contains("darts") || sportLower.Contains("freccette"))
                return "darts";
            
            // SNOOKER
            if (sportLower.Contains("snooker") || sportLower.Contains("biliardo"))
                return "snooker";
            
            // E-SPORTS
            if (sportLower.Contains("esport") || sportLower.Contains("e-sport"))
                return "esports";
            
            // DEFAULT: Calcio
            return "soccer";
        }
        
        
        /// <summary>
        /// Ottiene il path sport per FlashScore (DEPRECATO)
        /// </summary>
        private static string GetFlashScoreSportPath(string sport)
        {
            var sportLower = sport.ToLower();
            
            if (sportLower.Contains("basket") || sportLower.Contains("nba"))
                return "basketball";
            if (sportLower.Contains("tennis"))
                return "tennis";
            if (sportLower.Contains("hockey") || sportLower.Contains("nhl"))
                return "hockey";
            if (sportLower.Contains("american") || sportLower.Contains("nfl"))
                return "american-football";
            if (sportLower.Contains("baseball"))
                return "baseball";
            if (sportLower.Contains("rugby"))
                return "rugby-union";
            
            return "football"; // Default calcio
        }
        
        /// <summary>
        /// Trova match ID nel HTML di FlashScore
        /// </summary>
        private static string FindMatchId(string html, string team1, string team2)
        {
            try
            {
                // FlashScore usa pattern: id="g_1_xxx" per i match
                // Cerca pattern con nomi squadre
                var pattern = $@"id=""g_\d_([A-Za-z0-9]+)""[^>]*>{team1}.*?{team2}";
                var match = Regex.Match(html, pattern, RegexOptions.IgnoreCase);
                
                if (match.Success)
                {
                    return match.Groups[1].Value;
                }
                
                // Prova pattern inverso
                pattern = $@"id=""g_\d_([A-Za-z0-9]+)""[^>]*>{team2}.*?{team1}";
                match = Regex.Match(html, pattern, RegexOptions.IgnoreCase);
                
                if (match.Success)
                {
                    return match.Groups[1].Value;
                }
                
                return null;
            }
            catch
            {
                return null;
            }
        }
        
        /// <summary>
        /// Parse quote dal HTML di FlashScore
        /// </summary>
        private static MatchOdds ParseFlashScoreOdds(string html, string sport, string team1, string team2)
        {
            try
            {
                var odds = new MatchOdds
                {
                    Team1 = team1,
                    Team2 = team2,
                    Sport = sport,
                    Bookmaker = "FlashScore",
                    LastUpdate = DateTime.Now,
                    HasOdds = false
                };
                
                // METODO 1: Regex pattern per quote
                var oddsPattern = @"class=""odds-value""[^>]*>([0-9.]+)</";
                var matches = Regex.Matches(html, oddsPattern);
                
                if (matches.Count >= 3)
                {
                    if (decimal.TryParse(matches[0].Groups[1].Value, out decimal home))
                        odds.HomeWin = home;
                    
                    if (decimal.TryParse(matches[1].Groups[1].Value, out decimal draw))
                        odds.Draw = draw;
                    
                    if (decimal.TryParse(matches[2].Groups[1].Value, out decimal away))
                        odds.AwayWin = away;
                    
                    odds.HasOdds = true;
                    DebugWindow.AddDebugMessage($"✅ [FLASHSCORE] Quote trovate: 1:{home} X:{draw} 2:{away}");
                    return odds;
                }
                else if (matches.Count >= 2)
                {
                    // Sport senza pareggio (tennis, basket con spread)
                    if (decimal.TryParse(matches[0].Groups[1].Value, out decimal home))
                        odds.HomeWin = home;
                    
                    if (decimal.TryParse(matches[1].Groups[1].Value, out decimal away))
                        odds.AwayWin = away;
                    
                    odds.HasOdds = true;
                    DebugWindow.AddDebugMessage($"✅ [FLASHSCORE] Quote trovate: 1:{home} 2:{away}");
                    return odds;
                }
                
                // METODO 2: HtmlAgilityPack per parsing più robusto
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                // Cerca nodi con quote
                var oddsNodes = doc.DocumentNode.SelectNodes("//div[contains(@class, 'odds')]//span[contains(@class, 'odds-value')]");
                if (oddsNodes != null && oddsNodes.Count >= 3)
                {
                    if (decimal.TryParse(oddsNodes[0].InnerText, out decimal home))
                        odds.HomeWin = home;
                    
                    if (decimal.TryParse(oddsNodes[1].InnerText, out decimal draw))
                        odds.Draw = draw;
                    
                    if (decimal.TryParse(oddsNodes[2].InnerText, out decimal away))
                        odds.AwayWin = away;
                    
                    odds.HasOdds = true;
                    DebugWindow.AddDebugMessage($"✅ [FLASHSCORE HTML] Quote trovate: 1:{home} X:{draw} 2:{away}");
                    return odds;
                }
                
                // METODO 3: Pattern alternativi per FlashScore
                // Cerca pattern tipo: data-odd="2.50"
                var dataOddPattern = @"data-odd=""([0-9.]+)""";
                var dataMatches = Regex.Matches(html, dataOddPattern);
                
                if (dataMatches.Count >= 3)
                {
                    if (decimal.TryParse(dataMatches[0].Groups[1].Value, out decimal home))
                        odds.HomeWin = home;
                    
                    if (decimal.TryParse(dataMatches[1].Groups[1].Value, out decimal draw))
                        odds.Draw = draw;
                    
                    if (decimal.TryParse(dataMatches[2].Groups[1].Value, out decimal away))
                        odds.AwayWin = away;
                    
                    odds.HasOdds = true;
                    DebugWindow.AddDebugMessage($"✅ [FLASHSCORE DATA] Quote trovate: 1:{home} X:{draw} 2:{away}");
                    return odds;
                }
                
                DebugWindow.AddDebugMessage($"⚠️ [FLASHSCORE] Nessuna quota trovata nel HTML");
                return odds;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [FLASHSCORE PARSE] Errore: {ex.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// PRE-CARICA quote per lista eventi (BATCH con limite API)
        /// Carica solo i primi 20 eventi per non esaurire crediti
        /// </summary>
        public static async Task PreloadOddsForEvents(List<SportEvent> events)
        {
            try
            {
                // Limita a 20 eventi per non esaurire crediti API
                var eventsToLoad = events.Take(20).ToList();
                
                DebugWindow.AddDebugMessage($"📊 [PRELOAD] Carico quote per {eventsToLoad.Count} eventi...");
                
                int loaded = 0;
                int cached = 0;
                
                foreach (var evt in eventsToLoad)
                {
                    // Salta eventi senza squadre
                    if (string.IsNullOrEmpty(evt.Team1) || string.IsNullOrEmpty(evt.Team2))
                        continue;
                    
                    // Controlla se già in cache valida
                    var cacheKey = $"{evt.Sport}_{evt.Team1}_{evt.Team2}";
                    if (oddsCache.ContainsKey(cacheKey) && oddsCacheTimestamp.ContainsKey(cacheKey))
                    {
                        var cacheAge = DateTime.Now - oddsCacheTimestamp[cacheKey];
                        if (cacheAge < CACHE_DURATION)
                        {
                            cached++;
                            continue; // Già in cache, salta
                        }
                    }
                    
                    // Carica quote (usa cache interna)
                    await GetOdds(evt.Sport, evt.Team1, evt.Team2);
                    loaded++;
                    
                    // Piccolo delay per non sovraccaricare API
                    await Task.Delay(100);
                }
                
                DebugWindow.AddDebugMessage($"✅ [PRELOAD] {loaded} nuove, {cached} da cache");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [PRELOAD ERROR] {ex.Message}");
            }
        }
        
        /// <summary>
        /// Pulisce cache quote vecchie
        /// </summary>
        public static void ClearOldCache()
        {
            var keysToRemove = oddsCacheTimestamp
                .Where(x => (DateTime.Now - x.Value) > CACHE_DURATION)
                .Select(x => x.Key)
                .ToList();
            
            foreach (var key in keysToRemove)
            {
                oddsCache.Remove(key);
                oddsCacheTimestamp.Remove(key);
            }
            
            if (keysToRemove.Count > 0)
            {
                DebugWindow.AddDebugMessage($"🧹 [ODDS CACHE] Rimossi {keysToRemove.Count} elementi vecchi");
            }
        }
        
        /// <summary>
        /// SCRAPER ODDSPORTAL.COM (PRIMARIO - GRATUITO)
        /// ⚠️ DISABILITATO: Richiede JavaScript rendering (Cloudflare protection)
        /// </summary>
        private static async Task<MatchOdds> ScrapeFromOddsPortal(string sport, string team1, string team2)
        {
            // ❌ DISABILITATO: OddsPortal usa JavaScript pesante + Cloudflare
            // HttpClient non può scaricare HTML dinamico
            // Serve WebView2 o Selenium per rendering JavaScript
            DebugWindow.AddDebugMessage($"⚠️ [ODDSPORTAL] Disabilitato (richiede JavaScript)");
            return null;
        }
        
        /// <summary>
        /// SCRAPER ODDSCHECKER.COM (SECONDARIO - GRATUITO)
        /// ⚠️ DISABILITATO: 403 Forbidden (Cloudflare protection)
        /// </summary>
        private static async Task<MatchOdds> ScrapeFromOddsChecker(string sport, string team1, string team2)
        {
            // ❌ DISABILITATO: OddsChecker blocca con 403 Forbidden
            // Cloudflare anti-bot protection attiva
            // Serve browser headless con bypass Cloudflare
            DebugWindow.AddDebugMessage($"⚠️ [ODDSCHECKER] Disabilitato (403 Forbidden)");
            return null;
        }
        
        /// <summary>
        /// Mappa sport al path OddsPortal
        /// </summary>
        private static string GetOddsPortalSportPath(string sport)
        {
            var sportLower = sport.ToLower();
            
            if (sportLower.Contains("calcio") || sportLower.Contains("football") || sportLower.Contains("soccer"))
                return "soccer/italy/serie-a"; // Default Serie A
            
            if (sportLower.Contains("basket") || sportLower.Contains("nba"))
                return "basketball/usa/nba";
            
            if (sportLower.Contains("tennis"))
                return "tennis";
            
            if (sportLower.Contains("hockey") || sportLower.Contains("nhl"))
                return "hockey/usa/nhl";
            
            if (sportLower.Contains("baseball") || sportLower.Contains("mlb"))
                return "baseball/usa/mlb";
            
            return "soccer"; // Default
        }
        
        /// <summary>
        /// Mappa sport al path OddsChecker
        /// </summary>
        private static string GetOddsCheckerSportPath(string sport)
        {
            var sportLower = sport.ToLower();
            
            if (sportLower.Contains("calcio") || sportLower.Contains("football") || sportLower.Contains("soccer"))
                return "football/italy/serie-a";
            
            if (sportLower.Contains("basket") || sportLower.Contains("nba"))
                return "basketball/nba";
            
            if (sportLower.Contains("tennis"))
                return "tennis";
            
            if (sportLower.Contains("hockey") || sportLower.Contains("nhl"))
                return "ice-hockey/nhl";
            
            return "football"; // Default
        }
        
        /// <summary>
        /// Pulisce nome squadra per URL
        /// </summary>
        private static string CleanTeamNameForUrl(string teamName)
        {
            if (string.IsNullOrEmpty(teamName))
                return "";
            
            // Rimuovi caratteri speciali e converti in lowercase
            var clean = teamName.ToLower()
                .Replace(" ", "-")
                .Replace(".", "")
                .Replace("'", "")
                .Replace("à", "a")
                .Replace("è", "e")
                .Replace("é", "e")
                .Replace("ì", "i")
                .Replace("ò", "o")
                .Replace("ù", "u");
            
            // Rimuovi caratteri non alfanumerici (tranne -)
            clean = Regex.Replace(clean, @"[^a-z0-9\-]", "");
            
            return clean;
        }
    }
}
