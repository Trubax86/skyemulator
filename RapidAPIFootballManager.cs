using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace SKYEmulator
{
    /// <summary>
    /// Manager per RapidAPI Football - Quote e Predizioni
    /// LIMITE: 100 richieste/giorno - Usare SOLO per scommesse IA
    /// </summary>
    public class RapidAPIFootballManager
    {
        private const string API_KEY = "67cdd74770msh1d0bef8fc04bbd1p1b53aejsn95cb1493a9c8";
        private const string API_HOST = "api-football-v1.p.rapidapi.com";
        private const string API_BASE_URL = "https://api-football-v1.p.rapidapi.com/v3";
        
        private static readonly HttpClient httpClient = new HttpClient();
        private static int requestsToday = 0;
        private static DateTime lastResetDate = DateTime.Today;
        
        public RapidAPIFootballManager()
        {
            // Setup headers
            if (!httpClient.DefaultRequestHeaders.Contains("X-RapidAPI-Key"))
            {
                httpClient.DefaultRequestHeaders.Add("X-RapidAPI-Key", API_KEY);
                httpClient.DefaultRequestHeaders.Add("X-RapidAPI-Host", API_HOST);
            }
        }

        /// <summary>
        /// Ottiene le quote per una partita specifica
        /// </summary>
        public async Task<OddsData?> GetMatchOdds(int fixtureId)
        {
            if (!CanMakeRequest())
            {
                DebugWindow.AddDebugMessage($"⚠️ [RapidAPI] Limite giornaliero raggiunto ({requestsToday}/100)");
                return null;
            }

            try
            {
                var url = $"{API_BASE_URL}/odds?fixture={fixtureId}";
                var response = await httpClient.GetAsync(url);
                
                IncrementRequestCount();

                if (!response.IsSuccessStatusCode)
                {
                    DebugWindow.AddDebugMessage($"❌ [RapidAPI] Errore quote: {response.StatusCode}");
                    return null;
                }

                var content = await response.Content.ReadAsStringAsync();
                var oddsResponse = JsonSerializer.Deserialize<RapidAPIResponse<OddsData>>(content);

                DebugWindow.AddDebugMessage($"✅ [RapidAPI] Quote ottenute per fixture {fixtureId} ({requestsToday}/100)");
                return oddsResponse?.response?[0];
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [RapidAPI] Errore: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Ottiene predizioni IA per una partita
        /// </summary>
        public async Task<PredictionData?> GetMatchPrediction(int fixtureId)
        {
            if (!CanMakeRequest())
            {
                DebugWindow.AddDebugMessage($"⚠️ [RapidAPI] Limite giornaliero raggiunto ({requestsToday}/100)");
                return null;
            }

            try
            {
                var url = $"{API_BASE_URL}/predictions?fixture={fixtureId}";
                var response = await httpClient.GetAsync(url);
                
                IncrementRequestCount();

                if (!response.IsSuccessStatusCode)
                {
                    DebugWindow.AddDebugMessage($"❌ [RapidAPI] Errore predizioni: {response.StatusCode}");
                    return null;
                }

                var content = await response.Content.ReadAsStringAsync();
                var predictionResponse = JsonSerializer.Deserialize<RapidAPIResponse<PredictionData>>(content);

                DebugWindow.AddDebugMessage($"✅ [RapidAPI] Predizioni ottenute per fixture {fixtureId} ({requestsToday}/100)");
                return predictionResponse?.response?[0];
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [RapidAPI] Errore: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Cerca partite per squadra
        /// </summary>
        public async Task<List<FixtureData>> SearchFixturesByTeam(string teamName, int season = 2024)
        {
            if (!CanMakeRequest())
            {
                DebugWindow.AddDebugMessage($"⚠️ [RapidAPI] Limite giornaliero raggiunto ({requestsToday}/100)");
                return new List<FixtureData>();
            }

            try
            {
                // Prima cerca l'ID della squadra
                var teamUrl = $"{API_BASE_URL}/teams?search={Uri.EscapeDataString(teamName)}";
                var teamResponse = await httpClient.GetAsync(teamUrl);
                
                IncrementRequestCount();

                if (!teamResponse.IsSuccessStatusCode)
                    return new List<FixtureData>();

                var teamContent = await teamResponse.Content.ReadAsStringAsync();
                var teamData = JsonSerializer.Deserialize<RapidAPIResponse<TeamData>>(teamContent);
                
                if (teamData?.response == null || teamData.response.Length == 0)
                    return new List<FixtureData>();

                var teamId = teamData.response[0].team?.id ?? 0;

                // Poi cerca le partite della squadra
                var fixturesUrl = $"{API_BASE_URL}/fixtures?team={teamId}&season={season}&last=10";
                var fixturesResponse = await httpClient.GetAsync(fixturesUrl);
                
                IncrementRequestCount();

                if (!fixturesResponse.IsSuccessStatusCode)
                    return new List<FixtureData>();

                var fixturesContent = await fixturesResponse.Content.ReadAsStringAsync();
                var fixturesData = JsonSerializer.Deserialize<RapidAPIResponse<FixtureData>>(fixturesContent);

                DebugWindow.AddDebugMessage($"✅ [RapidAPI] Trovate {fixturesData?.response?.Length ?? 0} partite per {teamName}");
                return fixturesData?.response != null ? new List<FixtureData>(fixturesData.response) : new List<FixtureData>();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [RapidAPI] Errore ricerca: {ex.Message}");
                return new List<FixtureData>();
            }
        }

        /// <summary>
        /// Verifica se possiamo fare una richiesta
        /// </summary>
        private bool CanMakeRequest()
        {
            // Reset contatore se è un nuovo giorno
            if (DateTime.Today > lastResetDate)
            {
                requestsToday = 0;
                lastResetDate = DateTime.Today;
            }

            return requestsToday < 100;
        }

        /// <summary>
        /// Incrementa il contatore richieste
        /// </summary>
        private void IncrementRequestCount()
        {
            requestsToday++;
        }

        /// <summary>
        /// Ottiene il numero di richieste rimanenti oggi
        /// </summary>
        public int GetRemainingRequests()
        {
            if (DateTime.Today > lastResetDate)
            {
                requestsToday = 0;
                lastResetDate = DateTime.Today;
            }

            return Math.Max(0, 100 - requestsToday);
        }
    }

    // ========================================
    // CLASSI DATI RAPIDAPI
    // ========================================

    public class RapidAPIResponse<T>
    {
        public T[]? response { get; set; }
    }

    public class OddsData
    {
        public FixtureInfo? fixture { get; set; }
        public BookmakerData[]? bookmakers { get; set; }
    }

    public class FixtureInfo
    {
        public int id { get; set; }
        public string? date { get; set; }
    }

    public class BookmakerData
    {
        public int id { get; set; }
        public string? name { get; set; }
        public BetData[]? bets { get; set; }
    }

    public class BetData
    {
        public int id { get; set; }
        public string? name { get; set; }
        public OddValue[]? values { get; set; }
    }

    public class OddValue
    {
        public string? value { get; set; }
        public string? odd { get; set; }
    }

    public class PredictionData
    {
        public PredictionInfo? predictions { get; set; }
        public TeamPrediction[]? teams { get; set; }
    }

    public class PredictionInfo
    {
        public WinnerInfo? winner { get; set; }
        public string? advice { get; set; }
        public PercentInfo? percent { get; set; }
    }

    public class WinnerInfo
    {
        public int? id { get; set; }
        public string? name { get; set; }
        public string? comment { get; set; }
    }

    public class PercentInfo
    {
        public string? home { get; set; }
        public string? draw { get; set; }
        public string? away { get; set; }
    }

    public class TeamPrediction
    {
        public TeamInfo? team { get; set; }
        public LastMatchesInfo? last_5 { get; set; }
    }

    public class TeamInfo
    {
        public int id { get; set; }
        public string? name { get; set; }
        public string? logo { get; set; }
    }

    public class LastMatchesInfo
    {
        public string? form { get; set; }
        public string? att { get; set; }
        public string? def { get; set; }
    }

    public class FixtureData
    {
        public FixtureDetails? fixture { get; set; }
        public TeamsData? teams { get; set; }
        public GoalsData? goals { get; set; }
    }

    public class FixtureDetails
    {
        public int id { get; set; }
        public string? date { get; set; }
        public StatusData? status { get; set; }
    }

    public class StatusData
    {
        public string? @long { get; set; }
        public string? @short { get; set; }
    }

    public class TeamsData
    {
        public TeamBasicInfo? home { get; set; }
        public TeamBasicInfo? away { get; set; }
    }

    public class TeamBasicInfo
    {
        public int id { get; set; }
        public string? name { get; set; }
        public string? logo { get; set; }
    }

    public class GoalsData
    {
        public int? home { get; set; }
        public int? away { get; set; }
    }

    public class TeamData
    {
        public TeamBasicInfo? team { get; set; }
    }
}
