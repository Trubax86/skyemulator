using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace SKYEmulator
{
    public class TheSportsDBManager
    {
        private static readonly HttpClient httpClient = new HttpClient();
        private const string API_KEY = "3"; // Free tier API key
        private const string BASE_URL = "https://www.thesportsdb.com/api/v1/json";

        public async Task<string> GetTeamLogo(string teamName)
        {
            try
            {
                var url = $"{BASE_URL}/{API_KEY}/searchteams.php?t={Uri.EscapeDataString(teamName)}";
                var response = await httpClient.GetStringAsync(url);
                var json = JObject.Parse(response);

                var teams = json["teams"];
                if (teams != null && teams.HasValues)
                {
                    var team = teams.First;
                    var badge = team["strTeamBadge"]?.ToString();
                    
                    if (!string.IsNullOrEmpty(badge))
                    {
                        DebugWindow.AddDebugMessage($"✅ [TheSportsDB] Logo trovato per {teamName}");
                        return badge;
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TheSportsDB] Errore ricerca logo {teamName}: {ex.Message}");
            }

            return GetDefaultSportImage("Calcio");
        }

        public async Task<string> GetLeagueLogo(string leagueName)
        {
            try
            {
                var url = $"{BASE_URL}/{API_KEY}/search_all_leagues.php?s={Uri.EscapeDataString(leagueName)}";
                var response = await httpClient.GetStringAsync(url);
                var json = JObject.Parse(response);

                var leagues = json["countries"];
                if (leagues != null && leagues.HasValues)
                {
                    var league = leagues.First;
                    var badge = league["strBadge"]?.ToString();
                    
                    if (!string.IsNullOrEmpty(badge))
                    {
                        return badge;
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TheSportsDB] Errore ricerca campionato {leagueName}: {ex.Message}");
            }

            return "";
        }

        public string GetDefaultSportImage(string sport)
        {
            // Placeholder immagini sportive con colori
            var sportColors = new Dictionary<string, string>
            {
                { "Calcio", "00C853" },      // Verde
                { "Basket", "FF6F00" },      // Arancione
                { "Formula 1", "D50000" },   // Rosso
                { "Tennis", "FFD600" },      // Giallo
                { "Rugby", "6200EA" },       // Viola
                { "MotoGP", "0091EA" },      // Blu
                { "Pallavolo", "00B8D4" },   // Ciano
                { "Hockey", "AA00FF" },      // Viola scuro
                { "Baseball", "FF3D00" }     // Rosso-arancio
            };

            var color = sportColors.ContainsKey(sport) ? sportColors[sport] : "00C853";
            var emoji = GetSportEmoji(sport);
            
            return $"https://via.placeholder.com/400x300/{color}/FFFFFF?text={emoji}+{Uri.EscapeDataString(sport)}";
        }

        public string GetSportEmoji(string sport)
        {
            return sport switch
            {
                "Calcio" => "⚽",
                "Basket" => "🏀",
                "Formula 1" => "🏎️",
                "Tennis" => "🎾",
                "Rugby" => "🏉",
                "MotoGP" => "🏍️",
                "Pallavolo" => "🏐",
                "Hockey" => "🏒",
                "Baseball" => "⚾",
                _ => "🏆"
            };
        }

        public async Task<SportEventWithImages> EnrichEventWithImages(SportEvent sportEvent)
        {
            var enriched = new SportEventWithImages
            {
                Title = sportEvent.Title,
                Sport = sportEvent.Sport,
                Time = sportEvent.Time,
                League = sportEvent.League,
                IsLive = sportEvent.IsLive,
                StreamLinks = sportEvent.StreamLinks,
                Team1 = sportEvent.Team1,
                Team2 = sportEvent.Team2
            };

            try
            {
                // Estrai nomi squadre dal titolo se non già presenti
                if (string.IsNullOrEmpty(enriched.Team1))
                {
                    var teams = sportEvent.Title.Split(new[] { " vs ", " v/s ", " - " }, StringSplitOptions.RemoveEmptyEntries);
                    if (teams.Length >= 2)
                    {
                        enriched.Team1 = teams[0].Trim();
                        enriched.Team2 = teams[1].Trim();
                    }
                }

                // Cerca logo squadra 1
                if (!string.IsNullOrEmpty(enriched.Team1))
                {
                    enriched.Team1Logo = await GetTeamLogo(enriched.Team1);
                }

                // Cerca logo squadra 2
                if (!string.IsNullOrEmpty(enriched.Team2))
                {
                    enriched.Team2Logo = await GetTeamLogo(enriched.Team2);
                }

                // Cerca logo campionato
                if (!string.IsNullOrEmpty(enriched.League))
                {
                    enriched.LeagueLogo = await GetLeagueLogo(enriched.League);
                }

                // Immagine principale: usa logo campionato o placeholder sportivo
                if (!string.IsNullOrEmpty(enriched.LeagueLogo))
                {
                    enriched.ImageUrl = enriched.LeagueLogo;
                }
                else if (!string.IsNullOrEmpty(enriched.Team1Logo))
                {
                    enriched.ImageUrl = enriched.Team1Logo;
                }
                else
                {
                    enriched.ImageUrl = GetDefaultSportImage(enriched.Sport);
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TheSportsDB] Errore enrichment: {ex.Message}");
                enriched.ImageUrl = GetDefaultSportImage(enriched.Sport);
            }

            return enriched;
        }
    }

    public class SportEventWithImages : SportEvent
    {
        public string Team1Logo { get; set; } = "";
        public string Team2Logo { get; set; } = "";
        public string LeagueLogo { get; set; } = "";
    }
}
