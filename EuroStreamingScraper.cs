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
    /// 🎬 EURO-STREAMING SCRAPER
    /// Estrae serie TV da https://euro-streaming.uno/
    /// Fallback quando CB01 non funziona
    /// </summary>
    public class EuroStreamingScraper
    {
        private static readonly HttpClient httpClient;
        private const string BASE_URL = "https://euro-streaming.uno";
        
        static EuroStreamingScraper()
        {
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate,
                ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true // ✅ BYPASS SSL
            };
            
            httpClient = new HttpClient(handler);
            httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
            httpClient.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8");
            httpClient.DefaultRequestHeaders.Add("Accept-Language", "it-IT,it;q=0.9,en-US;q=0.8,en;q=0.7");
            httpClient.DefaultRequestHeaders.Add("Referer", BASE_URL);
        }
        
        /// <summary>
        /// 📺 Carica serie TV dalla homepage
        /// </summary>
        public async Task<List<CB01Content>> LoadSeriesFromHome(int limit = 30)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📺 [EuroStreaming] Caricamento {limit} serie dalla home...");
                
                var html = await httpClient.GetStringAsync(BASE_URL);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                var series = new List<CB01Content>();
                
                // Trova tutti i link alle serie (pattern: /stream/{id}-{titolo}-streaming.html)
                var links = doc.DocumentNode.SelectNodes("//a[contains(@href, '/stream/')]");
                
                if (links == null || !links.Any())
                {
                    DebugWindow.AddDebugMessage($"⚠️ [EuroStreaming] Nessun link trovato");
                    return series;
                }
                
                var uniqueUrls = new HashSet<string>();
                
                foreach (var link in links.Take(limit * 2)) // Prendi più link per compensare duplicati
                {
                    try
                    {
                        var href = link.GetAttributeValue("href", "");
                        if (string.IsNullOrEmpty(href) || !href.Contains("/stream/"))
                            continue;
                        
                        // URL completo
                        var url = href.StartsWith("http") ? href : BASE_URL + href;
                        
                        // Evita duplicati
                        if (uniqueUrls.Contains(url))
                            continue;
                        
                        uniqueUrls.Add(url);
                        
                        // Estrai titolo dal link
                        var title = link.InnerText.Trim();
                        if (string.IsNullOrEmpty(title))
                        {
                            // Estrai titolo dall'URL
                            var match = Regex.Match(href, @"/stream/\d+-(.+?)-streaming");
                            if (match.Success)
                            {
                                title = match.Groups[1].Value.Replace("-", " ");
                                title = System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(title);
                            }
                        }
                        
                        if (string.IsNullOrEmpty(title))
                            continue;
                        
                        // Cerca thumbnail (se presente)
                        var imgNode = link.SelectSingleNode(".//img");
                        var thumbnail = imgNode?.GetAttributeValue("src", "") ?? "";
                        if (!string.IsNullOrEmpty(thumbnail) && !thumbnail.StartsWith("http"))
                        {
                            thumbnail = BASE_URL + thumbnail;
                        }
                        
                        var content = new CB01Content
                        {
                            Title = CleanTitle(title),
                            Url = url,
                            Thumbnail = thumbnail,
                            Source = "EuroStreaming",
                            Description = $"Serie TV da EuroStreaming"
                        };
                        
                        series.Add(content);
                        DebugWindow.AddDebugMessage($"📌 [EuroStreaming] Trovato: {content.Title}");
                        
                        if (series.Count >= limit)
                            break;
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [EuroStreaming] Errore parsing link: {ex.Message}");
                    }
                }
                
                DebugWindow.AddDebugMessage($"✅ [EuroStreaming] Caricate {series.Count} serie uniche");
                return series;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [EuroStreaming] Errore: {ex.Message}");
                return new List<CB01Content>();
            }
        }
        
        /// <summary>
        /// 🔍 Ricerca serie TV
        /// </summary>
        public async Task<List<CB01Content>> SearchSeries(string query)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🔍 [EuroStreaming] Ricerca: {query}");
                
                var searchUrl = $"{BASE_URL}/?s={Uri.EscapeDataString(query)}";
                var html = await httpClient.GetStringAsync(searchUrl);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                var results = new List<CB01Content>();
                
                // Trova risultati ricerca
                var links = doc.DocumentNode.SelectNodes("//a[contains(@href, '/stream/')]");
                
                if (links == null || !links.Any())
                {
                    DebugWindow.AddDebugMessage($"⚠️ [EuroStreaming] Nessun risultato per '{query}'");
                    return results;
                }
                
                var uniqueUrls = new HashSet<string>();
                
                foreach (var link in links)
                {
                    try
                    {
                        var href = link.GetAttributeValue("href", "");
                        if (string.IsNullOrEmpty(href) || !href.Contains("/stream/"))
                            continue;
                        
                        var url = href.StartsWith("http") ? href : BASE_URL + href;
                        
                        if (uniqueUrls.Contains(url))
                            continue;
                        
                        uniqueUrls.Add(url);
                        
                        var title = link.InnerText.Trim();
                        if (string.IsNullOrEmpty(title))
                        {
                            var match = Regex.Match(href, @"/stream/\d+-(.+?)-streaming");
                            if (match.Success)
                            {
                                title = match.Groups[1].Value.Replace("-", " ");
                                title = System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(title);
                            }
                        }
                        
                        if (string.IsNullOrEmpty(title))
                            continue;
                        
                        var imgNode = link.SelectSingleNode(".//img");
                        var thumbnail = imgNode?.GetAttributeValue("src", "") ?? "";
                        if (!string.IsNullOrEmpty(thumbnail) && !thumbnail.StartsWith("http"))
                        {
                            thumbnail = BASE_URL + thumbnail;
                        }
                        
                        var content = new CB01Content
                        {
                            Title = CleanTitle(title),
                            Url = url,
                            Thumbnail = thumbnail,
                            Source = "EuroStreaming",
                            Description = $"Serie TV da EuroStreaming"
                        };
                        
                        results.Add(content);
                        DebugWindow.AddDebugMessage($"📌 [EuroStreaming] Trovato: {content.Title}");
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [EuroStreaming] Errore parsing risultato: {ex.Message}");
                    }
                }
                
                DebugWindow.AddDebugMessage($"✅ [EuroStreaming] Trovati {results.Count} risultati");
                return results;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [EuroStreaming] Errore ricerca: {ex.Message}");
                return new List<CB01Content>();
            }
        }
        
        /// <summary>
        /// 🧹 Pulisce il titolo da caratteri HTML e formattazione
        /// </summary>
        private string CleanTitle(string title)
        {
            if (string.IsNullOrEmpty(title))
                return "";
            
            // Decodifica entità HTML
            title = System.Net.WebUtility.HtmlDecode(title);
            
            // Rimuovi spazi multipli
            title = Regex.Replace(title, @"\s+", " ");
            
            return title.Trim();
        }
    }
}
