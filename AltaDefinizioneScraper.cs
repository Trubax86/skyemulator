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
    /// 🎬 ALTADEFINIZIONE SCRAPER - Fallback per serie TV
    /// </summary>
    public class AltaDefinizioneScraper
    {
        private readonly HttpClient httpClient;
        
        // URL alternativi (AltaDefinizione cambia spesso dominio)
        private static readonly string[] ALTADEF_URLS = new[]
        {
            "https://altadefinizione01.cfd",
            "https://altadefinizione.beauty",
            "https://altadefinizione.media",
            "https://altadefinizione.stream"
        };
        
        private string ALTADEF_BASE_URL = ALTADEF_URLS[0];  // Usa il primo come default
        
        public AltaDefinizioneScraper()
        {
            // Bypass SSL per siti con certificati non validi
            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true
            };
            
            httpClient = new HttpClient(handler);
            httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
            httpClient.Timeout = TimeSpan.FromSeconds(15);
        }

        /// <summary>
        /// 🔍 TROVA URL ALTADEFINIZIONE FUNZIONANTE
        /// </summary>
        private async Task<bool> FindWorkingUrl()
        {
            foreach (var url in ALTADEF_URLS)
            {
                try
                {
                    DebugWindow.AddDebugMessage($"🔍 [AltaDef] Test URL: {url}");
                    var response = await httpClient.GetAsync(url);
                    if (response.IsSuccessStatusCode)
                    {
                        ALTADEF_BASE_URL = url;
                        DebugWindow.AddDebugMessage($"✅ [AltaDef] URL funzionante: {url}");
                        return true;
                    }
                }
                catch
                {
                    DebugWindow.AddDebugMessage($"❌ [AltaDef] URL non raggiungibile: {url}");
                }
            }
            return false;
        }

        /// <summary>
        /// 🔍 CERCA SERIE TV SU ALTADEFINIZIONE
        /// </summary>
        public async Task<string?> SearchSeries(string title)
        {
            try
            {
                // Trova URL funzionante se non già fatto
                if (ALTADEF_BASE_URL == ALTADEF_URLS[0])
                {
                    await FindWorkingUrl();
                }
                
                DebugWindow.AddDebugMessage($"🔍 [AltaDef] Ricerca serie: {title}");
                
                // Pulisci titolo per ricerca
                var cleanTitle = CleanTitleForSearch(title);
                
                // URL ricerca
                var searchUrl = $"{ALTADEF_BASE_URL}/?s={Uri.EscapeDataString(cleanTitle)}";
                DebugWindow.AddDebugMessage($"🔗 [AltaDef] URL ricerca: {searchUrl}");
                
                var html = await httpClient.GetStringAsync(searchUrl);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                // Cerca risultati serie TV
                var seriesLinks = doc.DocumentNode.SelectNodes("//article[contains(@class, 'item')]//a[@href]");
                
                if (seriesLinks != null)
                {
                    foreach (var link in seriesLinks)
                    {
                        var url = link.GetAttributeValue("href", "");
                        var linkTitle = link.GetAttributeValue("title", "") ?? link.InnerText;
                        
                        // Verifica se è una serie TV
                        if (url.Contains("/serie-tv/"))
                        {
                            DebugWindow.AddDebugMessage($"✅ [AltaDef] Trovata serie: {linkTitle}");
                            DebugWindow.AddDebugMessage($"🔗 [AltaDef] URL: {url}");
                            return url;
                        }
                    }
                }
                
                DebugWindow.AddDebugMessage($"⚠️ [AltaDef] Nessuna serie trovata per: {title}");
                return null;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [AltaDef] Errore ricerca: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 📺 OTTIENI EPISODI SERIE TV DA ALTADEFINIZIONE
        /// </summary>
        public async Task<List<SeriesSeason>> GetSeriesEpisodes(string seriesUrl)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📺 [AltaDef] Caricamento episodi da: {seriesUrl}");
                
                var html = await httpClient.GetStringAsync(seriesUrl);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                var seasons = new List<SeriesSeason>();
                
                // METODO 1: Cerca link episodi diretti (pattern 1x01, 1×01, etc.)
                var episodeLinks = doc.DocumentNode.SelectNodes("//a[@href and (contains(text(), 'x') or contains(text(), '×'))]");
                
                if (episodeLinks != null && episodeLinks.Any())
                {
                    DebugWindow.AddDebugMessage($"🔍 [AltaDef] Trovati {episodeLinks.Count} link episodi");
                    
                    foreach (var link in episodeLinks)
                    {
                        var linkText = link.InnerText.Trim();
                        var linkUrl = link.GetAttributeValue("href", "");
                        
                        // Pattern episodio: "1x01", "1×01", "Episodio 1x01"
                        var episodeMatch = Regex.Match(linkText, @"(\d+)[×x](\d+)");
                        if (!episodeMatch.Success) continue;
                        
                        int seasonNum = int.Parse(episodeMatch.Groups[1].Value);
                        int epNum = int.Parse(episodeMatch.Groups[2].Value);
                        
                        // Trova o crea stagione
                        var season = seasons.FirstOrDefault(s => s.SeasonNumber == seasonNum);
                        if (season == null)
                        {
                            season = new SeriesSeason { SeasonNumber = seasonNum };
                            seasons.Add(season);
                        }
                        
                        // Trova o crea episodio
                        var episode = season.Episodes.FirstOrDefault(e => e.EpisodeNumber == epNum);
                        if (episode == null)
                        {
                            episode = new SeriesEpisode
                            {
                                SeasonNumber = seasonNum,
                                EpisodeNumber = epNum
                            };
                            season.Episodes.Add(episode);
                        }
                        
                        episode.Links.Add(new EpisodeLink
                        {
                            Provider = "AltaDefinizione",
                            Url = linkUrl,
                            Quality = "HD"
                        });
                        
                        DebugWindow.AddDebugMessage($"✅ [AltaDef] {seasonNum}×{epNum:D2} → {linkUrl}");
                    }
                }
                
                // METODO 2: Se non trova episodi, cerca iframe player integrato
                if (seasons.Count == 0)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [AltaDef] Nessun episodio trovato, cerco player integrato...");
                    
                    var iframeNodes = doc.DocumentNode.SelectNodes("//iframe[@src]");
                    
                    if (iframeNodes != null && iframeNodes.Any())
                    {
                        var playerUrl = iframeNodes.First().GetAttributeValue("src", "");
                        DebugWindow.AddDebugMessage($"🎬 [AltaDef] Player URL: {playerUrl}");
                        
                        // Crea stagione con player integrato
                        var season = new SeriesSeason { SeasonNumber = 1 };
                        var episode = new SeriesEpisode
                        {
                            SeasonNumber = 1,
                            EpisodeNumber = 0,  // 0 = Serie completa
                            Links = new List<EpisodeLink>
                            {
                                new EpisodeLink
                                {
                                    Provider = "AltaDefinizione Player",
                                    Url = playerUrl,
                                    Quality = "HD"
                                }
                            }
                        };
                        season.Episodes.Add(episode);
                        seasons.Add(season);
                        
                        DebugWindow.AddDebugMessage($"✅ [AltaDef] Player integrato trovato");
                    }
                }
                
                DebugWindow.AddDebugMessage($"✅ [AltaDef] Trovate {seasons.Count} stagioni con {seasons.Sum(s => s.Episodes.Count)} episodi");
                return seasons;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [AltaDef] Errore caricamento episodi: {ex.Message}");
                return new List<SeriesSeason>();
            }
        }

        /// <summary>
        /// 🔍 CERCA FILM SU ALTADEFINIZIONE
        /// </summary>
        public async Task<List<AltaDefContent>> SearchMovies(string query)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🔍 [AltaDef] Ricerca film: {query}");
                
                var cleanQuery = CleanTitleForSearch(query);
                var searchUrl = $"{ALTADEF_BASE_URL}/?s={Uri.EscapeDataString(cleanQuery)}";
                
                var html = await httpClient.GetStringAsync(searchUrl);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                var results = new List<AltaDefContent>();
                
                var articles = doc.DocumentNode.SelectNodes("//article[contains(@class, 'item')]");
                
                if (articles != null)
                {
                    foreach (var article in articles)
                    {
                        var linkNode = article.SelectSingleNode(".//a[@href]");
                        var imgNode = article.SelectSingleNode(".//img");
                        var titleNode = article.SelectSingleNode(".//h3 | .//h2");
                        
                        if (linkNode != null)
                        {
                            var content = new AltaDefContent
                            {
                                Title = titleNode?.InnerText.Trim() ?? linkNode.GetAttributeValue("title", ""),
                                Url = linkNode.GetAttributeValue("href", ""),
                                Thumbnail = imgNode?.GetAttributeValue("src", "") ?? imgNode?.GetAttributeValue("data-src", "") ?? "",
                                Source = "AltaDefinizione"
                            };
                            
                            results.Add(content);
                            DebugWindow.AddDebugMessage($"📌 [AltaDef] Trovato: {content.Title}");
                        }
                    }
                }
                
                DebugWindow.AddDebugMessage($"✅ [AltaDef] Trovati {results.Count} risultati");
                return results;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [AltaDef] Errore ricerca: {ex.Message}");
                return new List<AltaDefContent>();
            }
        }

        /// <summary>
        /// 🧹 PULISCI TITOLO PER RICERCA
        /// </summary>
        private string CleanTitleForSearch(string title)
        {
            // Rimuovi anno, tag, caratteri speciali
            title = Regex.Replace(title, @"\(\d{4}\)", "");
            title = Regex.Replace(title, @"\[.*?\]", "");
            title = Regex.Replace(title, @"[^\w\s]", " ");
            title = Regex.Replace(title, @"\s+", " ");
            return title.Trim();
        }
    }

    /// <summary>
    /// 🎬 CONTENUTO ALTADEFINIZIONE
    /// </summary>
    public class AltaDefContent
    {
        public string Title { get; set; } = "";
        public string Url { get; set; } = "";
        public string Thumbnail { get; set; } = "";
        public string Description { get; set; } = "";
        public string Source { get; set; } = "";
    }
}
