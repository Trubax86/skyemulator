using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace SKYEmulator
{
    /// <summary>
    /// Manager per The Odds API - Quote REALI da 100+ bookmaker
    /// FREE: 500 richieste/mese
    /// </summary>
    public class TheOddsAPIManager
    {
        // ⚠️ REGISTRATI SU: https://the-odds-api.com/
        // Piano FREE: 500 richieste/mese
        private const string API_KEY = "3c71f1b2cfbcbfb548b1c8231cdfe953"; // ✅ API KEY CONFIGURATA
        private const string API_BASE_URL = "https://api.the-odds-api.com/v4";
        
        private static readonly HttpClient httpClient = new HttpClient();
        private static int requestsThisMonth = 0;
        private static DateTime lastResetDate = DateTime.Now;

        public TheOddsAPIManager()
        {
            httpClient.DefaultRequestHeaders.Clear();
        }

        /// <summary>
        /// Ottiene sport disponibili
        /// </summary>
        public async Task<List<OddsSport>> GetAvailableSports()
        {
            if (!CanMakeRequest())
            {
                DebugWindow.AddDebugMessage($"⚠️ [The Odds API] Limite mensile raggiunto ({requestsThisMonth}/500)");
                return new List<OddsSport>();
            }

            try
            {
                var url = $"{API_BASE_URL}/sports?apiKey={API_KEY}";
                var response = await httpClient.GetAsync(url);
                
                IncrementRequestCount();

                if (!response.IsSuccessStatusCode)
                {
                    DebugWindow.AddDebugMessage($"❌ [The Odds API] Errore: {response.StatusCode}");
                    return new List<OddsSport>();
                }

                var content = await response.Content.ReadAsStringAsync();
                var sports = JsonSerializer.Deserialize<List<OddsSport>>(content) ?? new List<OddsSport>();

                DebugWindow.AddDebugMessage($"✅ [The Odds API] {sports.Count} sport disponibili ({requestsThisMonth}/500)");
                return sports;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [The Odds API] Errore: {ex.Message}");
                return new List<OddsSport>();
            }
        }

        /// <summary>
        /// Ottiene quote REALI per uno sport specifico
        /// </summary>
        public async Task<List<OddsEvent>> GetOdds(string sportKey, string regions = "eu,uk", string markets = "h2h")
        {
            if (!CanMakeRequest())
            {
                DebugWindow.AddDebugMessage($"⚠️ [The Odds API] Limite mensile raggiunto ({requestsThisMonth}/500)");
                return new List<OddsEvent>();
            }

            try
            {
                var url = $"{API_BASE_URL}/sports/{sportKey}/odds?apiKey={API_KEY}&regions={regions}&markets={markets}&oddsFormat=decimal";
                var response = await httpClient.GetAsync(url);
                
                IncrementRequestCount();

                if (!response.IsSuccessStatusCode)
                {
                    DebugWindow.AddDebugMessage($"❌ [The Odds API] Errore: {response.StatusCode}");
                    return new List<OddsEvent>();
                }

                var content = await response.Content.ReadAsStringAsync();
                var events = JsonSerializer.Deserialize<List<OddsEvent>>(content) ?? new List<OddsEvent>();

                DebugWindow.AddDebugMessage($"✅ [The Odds API] {events.Count} eventi con quote per {sportKey} ({requestsThisMonth}/500)");
                return events;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [The Odds API] Errore: {ex.Message}");
                return new List<OddsEvent>();
            }
        }

        /// <summary>
        /// Cerca quote per una partita specifica (match intelligente)
        /// </summary>
        public async Task<OddsEvent?> FindMatchOdds(string homeTeam, string awayTeam, string sportKey = "soccer_italy_serie_a")
        {
            try
            {
                var events = await GetOdds(sportKey);
                
                // Match intelligente con normalizzazione nomi
                var match = events.FirstOrDefault(e => 
                    NormalizeTeamName(e.home_team).Contains(NormalizeTeamName(homeTeam), StringComparison.OrdinalIgnoreCase) &&
                    NormalizeTeamName(e.away_team).Contains(NormalizeTeamName(awayTeam), StringComparison.OrdinalIgnoreCase)
                );

                if (match != null)
                {
                    DebugWindow.AddDebugMessage($"✅ [The Odds API] Quote trovate per {homeTeam} vs {awayTeam}");
                }
                else
                {
                    DebugWindow.AddDebugMessage($"⚠️ [The Odds API] Nessuna quota trovata per {homeTeam} vs {awayTeam}");
                }

                return match;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [The Odds API] Errore ricerca: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Ottiene migliori quote aggregate da tutti i bookmaker
        /// </summary>
        public BestOdds? GetBestOdds(OddsEvent oddsEvent)
        {
            if (oddsEvent.bookmakers == null || !oddsEvent.bookmakers.Any())
                return null;

            var bestOdds = new BestOdds
            {
                HomeTeam = oddsEvent.home_team,
                AwayTeam = oddsEvent.away_team,
                CommenceTime = oddsEvent.commence_time
            };

            // Trova migliori quote per ogni outcome
            foreach (var bookmaker in oddsEvent.bookmakers)
            {
                var h2hMarket = bookmaker.markets?.FirstOrDefault(m => m.key == "h2h");
                if (h2hMarket?.outcomes == null) continue;

                foreach (var outcome in h2hMarket.outcomes)
                {
                    if (outcome.name == oddsEvent.home_team && outcome.price > bestOdds.BestHome)
                    {
                        bestOdds.BestHome = outcome.price;
                        bestOdds.BestHomeBookmaker = bookmaker.title;
                    }
                    else if (outcome.name == oddsEvent.away_team && outcome.price > bestOdds.BestAway)
                    {
                        bestOdds.BestAway = outcome.price;
                        bestOdds.BestAwayBookmaker = bookmaker.title;
                    }
                    else if (outcome.name == "Draw" && outcome.price > bestOdds.BestDraw)
                    {
                        bestOdds.BestDraw = outcome.price;
                        bestOdds.BestDrawBookmaker = bookmaker.title;
                    }
                }
            }

            return bestOdds;
        }

        /// <summary>
        /// Mappa lega + sport Rojadirecta → The Odds API (PRECISO)
        /// </summary>
        public string MapLeagueToOddsAPI(string league, string sport)
        {
            // Mapping PRECISO basato sulla lega
            var leagueMapping = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // CALCIO - Leghe Europee
                { "Italy Serie A", "soccer_italy_serie_a" },
                { "Spain Primera Division", "soccer_spain_la_liga" },
                { "Spain LaLiga", "soccer_spain_la_liga" },
                { "Spain LaLiga2", "soccer_spain_segunda_division" },
                { "German Bundesliga", "soccer_germany_bundesliga" },
                { "France Ligue 1", "soccer_france_ligue_one" },
                { "Premier League", "soccer_epl" },
                { "England Premier League", "soccer_epl" },
                { "Netherlands Eredivisie", "soccer_netherlands_eredivisie" },
                { "Portugal Primeira Liga", "soccer_portugal_primeira_liga" },
                { "Belgium Pro League", "soccer_belgium_first_div" },
                { "Greece Super League", "soccer_greece_super_league" },
                
                // CALCIO - Coppe
                { "Champions League", "soccer_uefa_champs_league" },
                { "UEFA Champions League", "soccer_uefa_champs_league" },
                { "Europa League", "soccer_uefa_europa_league" },
                { "UEFA Europa League", "soccer_uefa_europa_league" },
                
                // CALCIO - Altre Nazioni
                { "Argentina Superliga", "soccer_argentina_primera_division" },
                { "Brazil Série A", "soccer_brazil_campeonato" },
                { "MLS", "soccer_usa_mls" },
                { "Liga MX", "soccer_mexico_ligamx" },
                { "Chile Primera Division", "soccer_chile_campeonato" },
                { "Colombia Primera Division", "soccer_colombia_primera_a" },
                
                // BASKET
                { "NBA", "basketball_nba" },
                { "Euroleague", "basketball_euroleague" },
                { "NCAA", "basketball_ncaab" },
                
                // FOOTBALL AMERICANO
                { "NFL", "americanfootball_nfl" },
                
                // HOCKEY
                { "NHL", "icehockey_nhl" },
                
                // TENNIS
                { "ATP Turin Finals", "tennis_atp_french_open" },
                { "ATP", "tennis_atp_french_open" },
                { "WTA", "tennis_wta_french_open" }
            };

            // Cerca prima per lega specifica
            if (leagueMapping.ContainsKey(league))
            {
                return leagueMapping[league];
            }

            // Fallback: usa sport generico
            return MapSportToOddsAPI(sport);
        }

        /// <summary>
        /// Mappa sport Rojadirecta → The Odds API (FALLBACK)
        /// </summary>
        public string MapSportToOddsAPI(string rojadirectaSport)
        {
            var mapping = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // Calcio
                { "Calcio", "soccer_italy_serie_a" },
                { "Soccer", "soccer_epl" },
                { "Champions League", "soccer_uefa_champs_league" },
                { "Europa League", "soccer_uefa_europa_league" },
                { "Premier League", "soccer_epl" },
                { "La Liga", "soccer_spain_la_liga" },
                { "Bundesliga", "soccer_germany_bundesliga" },
                { "Ligue 1", "soccer_france_ligue_one" },
                
                // Basket
                { "Basket", "basketball_nba" },
                { "Basketball", "basketball_nba" },
                { "NBA", "basketball_nba" },
                { "Euroleague", "basketball_euroleague" },
                
                // Football Americano
                { "Football", "americanfootball_nfl" },
                { "NFL", "americanfootball_nfl" },
                
                // Baseball
                { "Baseball", "baseball_mlb" },
                { "MLB", "baseball_mlb" },
                
                // Hockey
                { "Hockey", "icehockey_nhl" },
                { "NHL", "icehockey_nhl" },
                
                // Tennis
                { "Tennis", "tennis_atp_french_open" },
                
                // MMA
                { "MMA", "mma_mixed_martial_arts" },
                { "UFC", "mma_mixed_martial_arts" },
                
                // Rugby
                { "Rugby", "rugbyleague_nrl" }
            };

            return mapping.ContainsKey(rojadirectaSport) ? mapping[rojadirectaSport] : "soccer_italy_serie_a";
        }

        /// <summary>
        /// Normalizza nome squadra per matching
        /// </summary>
        private string NormalizeTeamName(string teamName)
        {
            return teamName
                .Replace("FC", "")
                .Replace("AC", "")
                .Replace("AS", "")
                .Replace("SS", "")
                .Replace("US", "")
                .Trim();
        }

        /// <summary>
        /// Verifica se possiamo fare una richiesta
        /// </summary>
        private bool CanMakeRequest()
        {
            // Reset contatore se è un nuovo mese
            if (DateTime.Now.Month != lastResetDate.Month || DateTime.Now.Year != lastResetDate.Year)
            {
                requestsThisMonth = 0;
                lastResetDate = DateTime.Now;
            }

            return requestsThisMonth < 500;
        }

        /// <summary>
        /// Incrementa il contatore richieste
        /// </summary>
        private void IncrementRequestCount()
        {
            requestsThisMonth++;
        }

        /// <summary>
        /// Ottiene il numero di richieste rimanenti questo mese
        /// </summary>
        public int GetRemainingRequests()
        {
            if (DateTime.Now.Month != lastResetDate.Month || DateTime.Now.Year != lastResetDate.Year)
            {
                requestsThisMonth = 0;
                lastResetDate = DateTime.Now;
            }

            return Math.Max(0, 500 - requestsThisMonth);
        }
    }

    // ========================================
    // CLASSI DATI THE ODDS API
    // ========================================

    public class OddsSport
    {
        public string key { get; set; } = "";
        public string group { get; set; } = "";
        public string title { get; set; } = "";
        public string description { get; set; } = "";
        public bool active { get; set; }
        public bool has_outrights { get; set; }
    }

    public class OddsEvent
    {
        public string id { get; set; } = "";
        public string sport_key { get; set; } = "";
        public string sport_title { get; set; } = "";
        public DateTime commence_time { get; set; }
        public string home_team { get; set; } = "";
        public string away_team { get; set; } = "";
        public List<Bookmaker>? bookmakers { get; set; }
    }

    public class Bookmaker
    {
        public string key { get; set; } = "";
        public string title { get; set; } = "";
        public DateTime last_update { get; set; }
        public List<Market>? markets { get; set; }
    }

    public class Market
    {
        public string key { get; set; } = "";
        public DateTime last_update { get; set; }
        public List<Outcome>? outcomes { get; set; }
    }

    public class Outcome
    {
        public string name { get; set; } = "";
        public double price { get; set; }
    }

    public class BestOdds
    {
        public string HomeTeam { get; set; } = "";
        public string AwayTeam { get; set; } = "";
        public DateTime CommenceTime { get; set; }
        public double BestHome { get; set; }
        public string BestHomeBookmaker { get; set; } = "";
        public double BestDraw { get; set; }
        public string BestDrawBookmaker { get; set; } = "";
        public double BestAway { get; set; }
        public string BestAwayBookmaker { get; set; } = "";
    }
}
