using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HtmlAgilityPack;

namespace SKYEmulator
{
    public class RojadirectaScraper
    {
        private static readonly HttpClient httpClient = new HttpClient();
        private const string ROJADIRECTA_BASE_URL = "http://www.rojadirecta.eu";
        
        // DOMINI STREAMING RICONOSCIUTI DA ROJADIRECTA (21 servizi principali)
        private static readonly HashSet<string> TRUSTED_STREAMING_DOMAINS = new HashSet<string>
        {
            "shazysport.xyz",
            "thegamesurf.com",
            "surfg.org",
            "futbolandres.eu",
            "sebnsc.dad",
            "triipplestreams.xyz",
            "gomstreams.online",
            "ziggo-gratis.com",
            "sports-streaming.site",
            "liveruparojs.icu",
            "livestreamtvv.site",
            "daddylivestream.online",
            "evfancy.link",
            "e1link.link",
            "xrivonet.info",
            "elgoles.biz",
            "fitforcedaily.com",
            "soclive.site",
            "bedsport.live",
            "elrincondelhinchatv.blogspot.com",
            "to.xrivonet.info"
        };

        static RojadirectaScraper()
        {
            httpClient.DefaultRequestHeaders.Clear();
            httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
            httpClient.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
            httpClient.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
        }

        public async Task<List<SportEvent>> GetLiveEvents()
        {
            var events = new List<SportEvent>();
            
            try
            {
                DebugWindow.AddDebugMessage($"🔍 [Rojadirecta] Inizio scraping da {ROJADIRECTA_BASE_URL}");
                
                var html = await httpClient.GetStringAsync(ROJADIRECTA_BASE_URL);
                DebugWindow.AddDebugMessage($"📄 [Rojadirecta] HTML caricato, lunghezza: {html.Length} caratteri");
                
                // DEBUG: Salva HTML completo per analisi
                try
                {
                    var debugPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "rojadirecta_debug.html");
                    File.WriteAllText(debugPath, html);
                    DebugWindow.AddDebugMessage($"💾 [Rojadirecta] HTML salvato in: {debugPath}");
                }
                catch { }
                
                // DEBUG: Salva un campione HTML per analisi
                var htmlSample = html.Length > 2000 ? html.Substring(0, 2000) : html;
                DebugWindow.AddDebugMessage($"📝 [Rojadirecta] Campione HTML:\n{htmlSample}");
                
                // STRATEGIA 1: Cerca tutti gli orari nel formato HH:MM
                var timeMatches = Regex.Matches(html, @"\b(\d{1,2}:\d{2})\b");
                DebugWindow.AddDebugMessage($"⏰ [Rojadirecta] Trovati {timeMatches.Count} orari nel formato HH:MM");
                
                // STRATEGIA 2: Cerca pattern "vs" o "-" tra parole
                var vsMatches = Regex.Matches(html, @"([A-Za-z][A-Za-z0-9\s]{2,30})\s+(?:vs\.?|v/s|-)\s+([A-Za-z][A-Za-z0-9\s]{2,30})", RegexOptions.IgnoreCase);
                DebugWindow.AddDebugMessage($"⚽ [Rojadirecta] Trovati {vsMatches.Count} pattern 'vs' o '-'");
                
                // STRATEGIA 3: Pattern completo "ORARIO SQUADRA vs SQUADRA"
                var fullEventPattern = @"(\d{1,2}:\d{2})\s*[^\n<>]{0,200}?([A-Za-z0-9À-ÿ\s\.'-]+?)\s+(?:vs\.?|v/s|-|–)\s+([A-Za-z0-9À-ÿ\s\.'-]+)";
                var matches = Regex.Matches(html, fullEventPattern, RegexOptions.IgnoreCase);
                
                DebugWindow.AddDebugMessage($"📊 [Rojadirecta] Trovati {matches.Count} pattern eventi completi");
                
                var processedEvents = new HashSet<string>();
                
                foreach (Match match in matches)
                {
                    try
                    {
                        var time = match.Groups[1].Value.Trim();
                        var team1 = CleanTeamName(match.Groups[2].Value.Trim());
                        var team2 = CleanTeamName(match.Groups[3].Value.Trim());
                        
                        // Validazione nomi squadre
                        if (string.IsNullOrEmpty(team1) || string.IsNullOrEmpty(team2)) continue;
                        if (team1.Length < 3 || team2.Length < 3) continue;
                        if (team1.Length > 50 || team2.Length > 50) continue;
                        
                        var title = $"{team1} vs {team2}";
                        if (processedEvents.Contains(title)) continue;
                        processedEvents.Add(title);
                        
                        // Cerca link streaming nel contesto (±500 caratteri)
                        var contextStart = Math.Max(0, match.Index - 500);
                        var contextEnd = Math.Min(html.Length, match.Index + 500);
                        var context = html.Substring(contextStart, contextEnd - contextStart);
                        
                        var contextLinks = Regex.Matches(context, @"href=[""']([^""']+)[""']", RegexOptions.IgnoreCase)
                            .Cast<Match>()
                            .Select(m => m.Groups[1].Value)
                            .Where(url => IsTrustedStreamingDomain(url))
                            .Distinct()
                            .Take(10)
                            .ToList();
                        
                        if (contextLinks.Count == 0) continue;
                        
                        var sportEvent = new SportEvent
                        {
                            Title = title,
                            Team1 = team1,
                            Team2 = team2,
                            Sport = DetectSport(context),
                            Time = time,
                            IsLive = true,
                            StreamLinks = contextLinks,
                            League = ExtractLeague(context),
                            Source = "Rojadirecta"
                        };
                        
                        events.Add(sportEvent);
                        DebugWindow.AddDebugMessage($"✅ [Rojadirecta] {title} ({time}) - {contextLinks.Count} link");
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [Rojadirecta] Errore parsing evento: {ex.Message}");
                    }
                }
                
                // STRATEGIA ALTERNATIVA: Parser tabelle Rojadirecta
                if (events.Count == 0)
                {
                    DebugWindow.AddDebugMessage("🔄 [Rojadirecta] Provo parser tabelle...");
                    
                    var doc = new HtmlDocument();
                    doc.LoadHtml(html);
                    
                    // Cerca TUTTE le righe di tabella
                    var allRows = doc.DocumentNode.SelectNodes("//tr");
                    DebugWindow.AddDebugMessage($"📊 [Rojadirecta] Trovate {allRows?.Count ?? 0} righe tabella");
                    
                    if (allRows != null)
                    {
                        int rowIndex = 0;
                        int debugCount = 0;
                        
                        foreach (var row in allRows)
                        {
                            rowIndex++;
                            try
                            {
                                var rowText = row.InnerText?.Trim() ?? "";
                                if (string.IsNullOrWhiteSpace(rowText)) continue;
                                
                                // PATTERN ROJADIRECTA ESATTO: cerca div class="menutitle"
                                // Struttura: <span class="t">22:00</span> Football (League): <b>Team1 - Team2</b>
                                
                                var divs = row.SelectNodes(".//div[@class='menutitle']");
                                if (divs == null || divs.Count == 0) continue;
                                
                                DebugWindow.AddDebugMessage($"🎯 Riga {rowIndex}: Trovati {divs.Count} div menutitle!");
                                
                                foreach (var div in divs)
                                {
                                    try
                                    {
                                        var divText = div.InnerText?.Trim() ?? "";
                                        if (string.IsNullOrWhiteSpace(divText)) continue;
                                        
                                        // Estrai orario da <span class="t">
                                        var timeSpan = div.SelectSingleNode(".//span[@class='t']");
                                        var time = timeSpan?.InnerText?.Trim() ?? "LIVE";
                                        
                                        // Estrai sport da <span class="en"> o <span class="es">
                                        var sportSpan = div.SelectSingleNode(".//span[@class='en']") ?? div.SelectSingleNode(".//span[@class='es']");
                                        var sportText = sportSpan?.InnerText?.Trim() ?? "";
                                        
                                        // Estrai league da testo tra parentesi
                                        var leagueMatch = Regex.Match(divText, @"\(([^)]+)\):");
                                        var league = leagueMatch.Success ? leagueMatch.Groups[1].Value : "";
                                        
                                        // Estrai squadre da <span itemprop="name">
                                        var nameSpan = div.SelectSingleNode(".//span[@itemprop='name']");
                                        if (nameSpan == null) continue;
                                        
                                        var teamsText = nameSpan.InnerText?.Trim() ?? "";
                                        
                                        // Pattern "TEAM1 - TEAM2"
                                        var teamsPattern = @"([^-]+)\s+-\s+(.+)";
                                        var teamsMatch = Regex.Match(teamsText, teamsPattern);
                                        if (!teamsMatch.Success) continue;
                                        
                                        var team1 = CleanTeamName(teamsMatch.Groups[1].Value);
                                        var team2 = CleanTeamName(teamsMatch.Groups[2].Value);
                                        
                                        if (string.IsNullOrEmpty(team1) || string.IsNullOrEmpty(team2)) continue;
                                        
                                        var title = $"{team1} vs {team2}";
                                        
                                        DebugWindow.AddDebugMessage($"✅ EVENTO: {title} ({time}) - {sportText} - {league}");
                                        
                                        // Deduplica
                                        if (processedEvents.Contains(title)) continue;
                                        processedEvents.Add(title);
                                        
                                        // Cerca link nel <span class="submenu"> associato
                                        var streamLinks = new List<string>();
                                        
                                        // Il div ha onclick="SwitchMenu('sub1')" - estrai l'ID
                                        var onclickAttr = div.GetAttributeValue("onclick", "");
                                        var subIdMatch = Regex.Match(onclickAttr, @"'(sub\d+)'");
                                        
                                        if (subIdMatch.Success)
                                        {
                                            var subId = subIdMatch.Groups[1].Value;
                                            
                                            // Cerca <span class="submenu" id="subX">
                                            var submenu = row.SelectSingleNode($".//span[@class='submenu' and @id='{subId}']");
                                            if (submenu != null)
                                            {
                                                // Cerca tutti i link nella tabella
                                                var submenuLinks = submenu.SelectNodes(".//a[@href]");
                                                if (submenuLinks != null)
                                                {
                                                    foreach (var link in submenuLinks)
                                                    {
                                                        var href = link.GetAttributeValue("href", "");
                                                        if (href.StartsWith("http") && !href.Contains("rojadirecta") && !href.Contains("forum"))
                                                        {
                                                            streamLinks.Add(href);
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                        
                                        if (streamLinks.Count == 0)
                                        {
                                            DebugWindow.AddDebugMessage($"⚠️ Nessun link per: {title}");
                                            continue;
                                        }
                                        
                                        // Limita link e rimuovi duplicati
                                        var finalLinks = streamLinks.Distinct().Take(10).ToList();
                                        
                                        // Determina sport dall'HTML
                                        var sport = sportText.ToLower() switch
                                        {
                                            "football" => "⚽ Calcio",
                                            "basketball" => "🏀 Basket",
                                            "ice hockey" => "🏒 Hockey",
                                            "american football" => "🏈 Football",
                                            "motor sport" => league.Contains("F1") || league.Contains("Formula") ? "🏎️ Formula 1" : "🏍️ MotoGP",
                                            _ => DetectSport(divText)
                                        };
                                        
                                        // Determina se l'evento è live o futuro
                                        bool isLive = IsEventLive(time);
                                        
                                        var sportEvent = new SportEvent
                                        {
                                            Title = title,
                                            Team1 = team1,
                                            Team2 = team2,
                                            Sport = sport,
                                            Time = time,
                                            IsLive = isLive,
                                            StreamLinks = finalLinks,
                                            League = league,
                                            Source = "Rojadirecta"
                                        };
                                        
                                        events.Add(sportEvent);
                                        DebugWindow.AddDebugMessage($"✅ {title} ({time}) - {sport} - {finalLinks.Count} link");
                                    }
                                    catch (Exception ex)
                                    {
                                        // Ignora errori su singoli div
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                // Ignora errori su singole righe
                            }
                        }
                    }
                    
                    DebugWindow.AddDebugMessage($"🎯 [Rojadirecta] Parser tabelle: {events.Count} eventi estratti");
                }
                
                DebugWindow.AddDebugMessage($"✅ [Rojadirecta] Scraping completato: {events.Count} eventi trovati");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Rojadirecta] Errore scraping: {ex.Message}");
            }
            
            return events;
        }
        
        public async Task<List<SportEvent>> GetEventsBySport(string sport)
        {
            var allEvents = await GetLiveEvents();
            return allEvents.Where(e => e.Sport.Equals(sport, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        private bool IsTrustedStreamingDomain(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            if (!url.StartsWith("http")) return false;
            
            try
            {
                var uri = new Uri(url);
                var host = uri.Host.ToLower().Replace("www.", "");
                
                return TRUSTED_STREAMING_DOMAINS.Any(domain => host.Contains(domain));
            }
            catch
            {
                return false;
            }
        }
        
        private string ExtractEventContext(HtmlNode linkNode)
        {
            try
            {
                // Cerca nel parent e nei siblings per trovare informazioni evento
                var parent = linkNode.ParentNode;
                var context = parent?.InnerText ?? "";
                
                // Cerca pattern: SQUADRA1 vs SQUADRA2
                var teamsMatch = Regex.Match(context, @"([A-Za-z][A-Za-z0-9\s\.]{2,30})\s+(?:vs|v/s|-|@)\s+([A-Za-z][A-Za-z0-9\s\.]{2,30})", RegexOptions.IgnoreCase);
                if (teamsMatch.Success)
                {
                    var team1 = CleanTeamName(teamsMatch.Groups[1].Value);
                    var team2 = CleanTeamName(teamsMatch.Groups[2].Value);
                    
                    if (!string.IsNullOrEmpty(team1) && !string.IsNullOrEmpty(team2))
                    {
                        return $"{team1} vs {team2}";
                    }
                }
                
                return "";
            }
            catch
            {
                return "";
            }
        }
        
        private (string time, string teams, string sport) ParseEventTitle(string eventTitle)
        {
            var time = "";
            var teams = eventTitle;
            var sport = "Football";
            
            // Cerca orario
            var timeMatch = Regex.Match(eventTitle, @"\b(\d{1,2}:\d{2})\b");
            if (timeMatch.Success)
            {
                time = timeMatch.Value;
                teams = eventTitle.Replace(time, "").Trim();
            }
            
            // Detect sport
            sport = DetectSport(eventTitle);
            
            return (time, teams, sport);
        }

        private string DetectSport(string text)
        {
            text = text.ToLower();
            
            // CALCIO - PRIORITÀ MASSIMA (controlla per primo!)
            if (text.Contains("serie a") || text.Contains("serie b") || 
                text.Contains("premier league") || text.Contains("la liga") ||
                text.Contains("bundesliga") || text.Contains("ligue 1") ||
                text.Contains("champions") || text.Contains("europa league") ||
                text.Contains("copa") || text.Contains("calcio") || text.Contains("futbol") ||
                text.Contains("football") && !text.Contains("nfl"))
                return "⚽ Calcio";
            
            // Basket
            if (text.Contains("nba") || text.Contains("euroleague") || 
                text.Contains("basketball") || text.Contains("basket"))
                return "🏀 Basket";
            
            // Tennis
            if (text.Contains("tennis") || text.Contains("atp") || text.Contains("wta"))
                return "🎾 Tennis";
            
            // Motorsport (DOPO calcio!)
            if (text.Contains("f1") || text.Contains("formula 1"))
                return "🏎️ Formula 1";
            if (text.Contains("motogp"))
                return "🏍️ MotoGP";
            
            // Rugby
            if (text.Contains("rugby"))
                return "🏉 Rugby";
            
            // Volley
            if (text.Contains("volley") || text.Contains("pallavolo"))
                return "🏐 Volley";
            
            // Hockey
            if (text.Contains("hockey") || text.Contains("nhl"))
                return "🏒 Hockey";
            
            // Baseball
            if (text.Contains("baseball") || text.Contains("mlb"))
                return "⚾ Baseball";
            
            // Football americano
            if (text.Contains("nfl"))
                return "🏈 Football";
            
            // MMA/Boxing
            if (text.Contains("ufc") || text.Contains("mma") || text.Contains("boxing"))
                return "🥊 Combat";
            
            // Calcio (default per squadre con "vs")
            return "⚽ Calcio";
        }
        
        private string CleanTeamName(string teamName)
        {
            if (string.IsNullOrWhiteSpace(teamName)) return "";
            
            // Rimuovi caratteri HTML e spazi multipli
            teamName = Regex.Replace(teamName, @"<[^>]+>", "");
            teamName = Regex.Replace(teamName, @"\s+", " ");
            teamName = teamName.Trim();
            
            // Rimuovi caratteri speciali all'inizio/fine
            teamName = teamName.Trim('.', ',', ':', ';', '-', '_');
            
            return teamName;
        }
        
        private string ExtractLeague(string text)
        {
            // Estrai nome campionato/competizione
            if (text.Contains("Serie A")) return "Serie A";
            if (text.Contains("Premier League")) return "Premier League";
            if (text.Contains("La Liga")) return "La Liga";
            if (text.Contains("Bundesliga")) return "Bundesliga";
            if (text.Contains("Ligue 1")) return "Ligue 1";
            if (text.Contains("Champions League") || text.Contains("UCL")) return "Champions League";
            if (text.Contains("Europa League")) return "Europa League";
            if (text.Contains("NBA")) return "NBA";
            if (text.Contains("Euroleague")) return "Euroleague";
            if (text.Contains("Formula 1") || text.Contains("F1")) return "Formula 1";
            if (text.Contains("MotoGP")) return "MotoGP";
            if (text.Contains("ATP") || text.Contains("WTA")) return "Tennis ATP/WTA";
            
            return "Varie";
        }
        
        // Determina se un evento è live o futuro in base all'orario
        private bool IsEventLive(string time)
        {
            // Se il time è "LIVE" o vuoto, è live
            if (string.IsNullOrEmpty(time) || time.Equals("LIVE", StringComparison.OrdinalIgnoreCase))
                return true;
            
            // Prova a parsare l'orario (formato HH:mm)
            if (TimeSpan.TryParse(time, out TimeSpan eventTime))
            {
                var now = DateTime.Now.TimeOfDay;
                
                // Se l'orario è passato o è entro 15 minuti dall'inizio, è live
                // Altrimenti è futuro
                var timeDiff = eventTime - now;
                
                // Live se: orario passato O mancano meno di 15 minuti
                return timeDiff.TotalMinutes <= 15;
            }
            
            // Default: considera live se non riesci a parsare
            return true;
        }

        public List<string> GetAvailableSports()
        {
            return new List<string>
            {
                "Tutti",
                "Calcio",
                "Basket",
                "Formula 1",
                "Tennis",
                "Rugby",
                "MotoGP",
                "Pallavolo",
                "Hockey",
                "Baseball"
            };
        }
    }

    public class SportEvent
    {
        public string Title { get; set; } = "";
        public string Sport { get; set; } = "";
        public string Time { get; set; } = "";
        public string League { get; set; } = "";
        public bool IsLive { get; set; }
        public List<string> StreamLinks { get; set; } = new List<string>();
        public string Team1 { get; set; } = "";
        public string Team2 { get; set; } = "";
        public string ImageUrl { get; set; } = "";
        public string Source { get; set; } = "";
        public string RealOdds { get; set; } = ""; // Quote REALI da The Odds API
        
        public string GetTeams()
        {
            if (!string.IsNullOrEmpty(Team1) && !string.IsNullOrEmpty(Team2))
                return $"{Team1} vs {Team2}";
            
            return Title;
        }
    }
}
