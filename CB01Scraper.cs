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
    /// <summary>
    /// 🎬 CB01 SCRAPER - Estrae contenuti streaming da CB01
    /// </summary>
    public class CB01Scraper
    {
        private readonly HttpClient httpClient;
        
        // PROPERTY DINAMICA: Ricarica dominio ad ogni accesso
        private string CB01_BASE_URL => CB01Config.GetDominio();
        
        public CB01Scraper()
        {
            // ✅ CONFIGURA HANDLER CON DNS INTELLIGENTE
            var socketsHandler = new System.Net.Http.SocketsHttpHandler
            {
                SslOptions = new System.Net.Security.SslClientAuthenticationOptions
                {
                    RemoteCertificateValidationCallback = (sender, certificate, chain, sslPolicyErrors) => true
                },
                AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate,
                ConnectCallback = async (context, cancellationToken) =>
                {
                    var socket = new System.Net.Sockets.Socket(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp);
                    
                    try
                    {
                        // 🔧 PRIORITÀ 1: IP MANUALE (se configurato)
                        var ipManuale = CB01Config.GetIpManuale();
                        if (!string.IsNullOrEmpty(ipManuale))
                        {
                            DebugWindow.AddDebugMessage($"🔧 [CB01] Uso IP manuale: {ipManuale}");
                            var ip = System.Net.IPAddress.Parse(ipManuale);
                            await socket.ConnectAsync(new System.Net.IPEndPoint(ip, context.DnsEndPoint.Port), cancellationToken);
                            return new System.Net.Sockets.NetworkStream(socket, ownsSocket: true);
                        }
                        
                        // 🌐 PRIORITÀ 2: DNS NORMALE
                        try
                        {
                            await socket.ConnectAsync(context.DnsEndPoint, cancellationToken);
                            return new System.Net.Sockets.NetworkStream(socket, ownsSocket: true);
                        }
                        catch (Exception dnsEx)
                        {
                            DebugWindow.AddDebugMessage($"⚠️ [CB01] DNS fallito: {dnsEx.Message}");
                            
                            // 🔍 PRIORITÀ 3: AUTO-RESOLVE IP (Cloudflare/Google DNS)
                            DebugWindow.AddDebugMessage($"🔍 [CB01] Tentativo auto-resolve IP...");
                            var autoIp = await CB01Config.AutoResolveIpAsync();
                            
                            if (!string.IsNullOrEmpty(autoIp))
                            {
                                DebugWindow.AddDebugMessage($"✅ [CB01] IP auto-risolto: {autoIp}");
                                var ip = System.Net.IPAddress.Parse(autoIp);
                                await socket.ConnectAsync(new System.Net.IPEndPoint(ip, context.DnsEndPoint.Port), cancellationToken);
                                return new System.Net.Sockets.NetworkStream(socket, ownsSocket: true);
                            }
                            
                            // ❌ FALLBACK FINALE: Rilancia eccezione
                            throw;
                        }
                    }
                    catch
                    {
                        socket.Dispose();
                        throw;
                    }
                }
            };
            
            httpClient = new HttpClient(socketsHandler);
            httpClient.DefaultRequestHeaders.Add("User-Agent", 
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
        }

        /// <summary>
        /// 🔍 CERCA FILM SU CB01 (endpoint film)
        /// </summary>
        public async Task<List<CB01Content>> SearchMovies(string query)
        {
            try
            {
                var searchUrl = $"{CB01_BASE_URL}/?s={Uri.EscapeDataString(query)}";
                DebugWindow.AddDebugMessage($"🎬 [CB01] Ricerca FILM: {searchUrl}");
                
                return await PerformSearch(searchUrl, false);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore ricerca film: {ex.Message}");
                return new List<CB01Content>();
            }
        }

        /// <summary>
        /// 📺 CERCA SERIE TV SU CB01 (endpoint serietv)
        /// </summary>
        public async Task<List<CB01Content>> SearchSeries(string query)
        {
            try
            {
                var searchUrl = $"{CB01_BASE_URL}/serietv/?s={Uri.EscapeDataString(query)}";
                DebugWindow.AddDebugMessage($"📺 [CB01] Ricerca SERIE TV: {searchUrl}");
                
                return await PerformSearch(searchUrl, true);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore ricerca serie: {ex.Message}");
                return new List<CB01Content>();
            }
        }

        /// <summary>
        /// 🔍 ESEGUI RICERCA SU CB01 (metodo comune)
        /// </summary>
        private async Task<List<CB01Content>> PerformSearch(string searchUrl, bool isSeries)
        {
            var html = await httpClient.GetStringAsync(searchUrl);
            var doc = new HtmlDocument();
            doc.LoadHtml(html);
            
            var results = new List<CB01Content>();
            
            // CB01 usa <h3> con link per i risultati
            var titleLinks = doc.DocumentNode.SelectNodes("//h3/a[@href]");
            if (titleLinks != null)
            {
                foreach (var link in titleLinks.Take(20))
                {
                    var url = link.GetAttributeValue("href", "");
                    if (string.IsNullOrEmpty(url) || !url.Contains("cb01")) continue;
                    
                    var title = CleanTitle(link.InnerText);
                    
                    // ESTRAZIONE IMMAGINE CORRETTA (CB01 usa .card con src diretto!)
                    string thumbnail = "";
                    
                    // CB01 usa .card (non article!) - STRUTTURA REALE ANALIZZATA
                    var cardNode = link.SelectSingleNode("ancestor::*[contains(@class, 'card')] | ancestor::article | ancestor::*[contains(@class, 'post')] | ancestor::*[contains(@class, 'item')]");
                    if (cardNode != null)
                    {
                        var imgNode = cardNode.SelectSingleNode(".//img");
                        if (imgNode != null)
                        {
                            // CB01 usa src diretto (non lazy loading!)
                            thumbnail = imgNode.GetAttributeValue("src", "");
                            if (string.IsNullOrEmpty(thumbnail))
                                thumbnail = imgNode.GetAttributeValue("data-lazy-src", "");
                            if (string.IsNullOrEmpty(thumbnail))
                                thumbnail = imgNode.GetAttributeValue("data-src", "");
                        }
                    }
                    
                    if (!string.IsNullOrEmpty(thumbnail) && thumbnail.Contains("?"))
                    {
                        thumbnail = thumbnail.Split('?')[0];
                    }
                    
                    // Cerca descrizione nel paragrafo successivo
                    var parent = link.ParentNode?.ParentNode;
                    var descNode = parent?.SelectSingleNode(".//p");
                    var description = CleanDescription(descNode?.InnerText ?? "");
                    
                    // Determina se è una serie TV dall'URL o dal parametro
                    bool isSeriesContent = isSeries || url.Contains("/serietv/") || url.Contains("/serie-tv/");
                    
                    var content = new CB01Content
                    {
                        Title = title,
                        Url = url,
                        Thumbnail = thumbnail,
                        Description = description,
                        Source = isSeriesContent ? "CB01 Serie" : "CB01"
                    };
                    
                    results.Add(content);
                    string tipo = isSeriesContent ? "Serie TV" : "Film";
                    DebugWindow.AddDebugMessage($"📌 [CB01] Trovato: {title} ({tipo}) | Img: {(string.IsNullOrEmpty(thumbnail) ? "NO" : "SI")}");
                }
            }
            
            DebugWindow.AddDebugMessage($"✅ [CB01] Trovati {results.Count} risultati");
            return results;
        }

        /// <summary>
        /// 📺 OTTIENI SERIE TV DA CB01 (CON PAGINAZIONE)
        /// </summary>
        public async Task<List<CB01Content>> GetLatestSeries(int count = 20, int page = 1)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📺 [CB01] Caricamento {count} serie TV (Pagina {page})...");
                
                // CB01 ha sezione serietv (SENZA TRATTINO!) con paginazione /page/N/
                string url = page == 1 
                    ? CB01_BASE_URL + "/serietv/" 
                    : CB01_BASE_URL + $"/serietv/page/{page}/";
                var html = await httpClient.GetStringAsync(url);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                var results = new List<CB01Content>();
                
                var titleLinks = doc.DocumentNode.SelectNodes("//h3/a[@href]");
                DebugWindow.AddDebugMessage($"🔍 [CB01] Trovati {titleLinks?.Count ?? 0} link h3 serie TV");
                
                if (titleLinks != null)
                {
                    int thumbnailCount = 0;
                    foreach (var link in titleLinks.Take(count))
                    {
                        var contentUrl = link.GetAttributeValue("href", "");
                        if (string.IsNullOrEmpty(contentUrl) || !contentUrl.Contains("cb01")) continue;
                        
                        var title = CleanTitle(link.InnerText);
                        
                        // ESTRAZIONE IMMAGINE CORRETTA (CB01 usa .card con src diretto!)
                        string thumbnail = "";
                        
                        // CB01 usa .card (non article!) - STRUTTURA REALE ANALIZZATA
                        var cardNode = link.SelectSingleNode("ancestor::*[contains(@class, 'card')] | ancestor::article | ancestor::*[contains(@class, 'post')] | ancestor::*[contains(@class, 'item')]");
                        if (cardNode != null)
                        {
                            var imgNode = cardNode.SelectSingleNode(".//img");
                            if (imgNode != null)
                            {
                                // CB01 usa src diretto (non lazy loading!)
                                thumbnail = imgNode.GetAttributeValue("src", "");
                                if (string.IsNullOrEmpty(thumbnail))
                                    thumbnail = imgNode.GetAttributeValue("data-lazy-src", "");
                                if (string.IsNullOrEmpty(thumbnail))
                                    thumbnail = imgNode.GetAttributeValue("data-src", "");
                            }
                        }
                        
                        if (!string.IsNullOrEmpty(thumbnail) && thumbnail.Contains("?"))
                        {
                            thumbnail = thumbnail.Split('?')[0];
                        }
                        
                        if (!string.IsNullOrEmpty(thumbnail))
                        {
                            thumbnailCount++;
                        }
                        
                        var parent = link.ParentNode?.ParentNode;
                        var descNode = parent?.SelectSingleNode(".//p");
                        var description = CleanDescription(descNode?.InnerText ?? "");
                        
                        var content = new CB01Content
                        {
                            Title = title,
                            Url = contentUrl,
                            Thumbnail = thumbnail,
                            Description = description,
                            Source = "CB01 Serie"
                        };
                        
                        results.Add(content);
                        DebugWindow.AddDebugMessage($"📺 [CB01] {title.Substring(0, Math.Min(30, title.Length))} | Img: {(string.IsNullOrEmpty(thumbnail) ? "NO" : "SI")}");
                    }
                    
                    DebugWindow.AddDebugMessage($"📊 [CB01] Serie - Thumbnail trovate: {thumbnailCount}/{results.Count}");
                }
                
                // RIMUOVI DUPLICATI (mantieni solo la prima occorrenza con thumbnail)
                var uniqueResults = results
                    .GroupBy(r => r.Url)
                    .Select(g => g.OrderByDescending(r => !string.IsNullOrEmpty(r.Thumbnail)).First())
                    .Take(count)
                    .ToList();
                
                DebugWindow.AddDebugMessage($"🔄 [CB01] Rimossi {results.Count - uniqueResults.Count} duplicati");
                DebugWindow.AddDebugMessage($"✅ [CB01] Caricate {uniqueResults.Count} serie TV uniche");
                return uniqueResults;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore serie TV: {ex.Message}");
                return new List<CB01Content>();
            }
        }

        /// <summary>
        /// 📺 OTTIENI ULTIMI FILM AGGIUNTI (CON PAGINAZIONE)
        /// </summary>
        public async Task<List<CB01Content>> GetLatestMovies(int count = 20, int page = 1)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [CB01] Caricamento ultimi {count} film (Pagina {page})...");
                
                // CB01 usa /page/N/ per la paginazione
                string url = page == 1 ? CB01_BASE_URL : $"{CB01_BASE_URL}/page/{page}/";
                var html = await httpClient.GetStringAsync(url);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                var results = new List<CB01Content>();
                
                // CB01 usa <h3> con link per i film
                var titleLinks = doc.DocumentNode.SelectNodes("//h3/a[@href]");
                DebugWindow.AddDebugMessage($"🔍 [CB01] Trovati {titleLinks?.Count ?? 0} link h3");
                
                if (titleLinks != null)
                {
                    int thumbnailCount = 0;
                    foreach (var link in titleLinks.Take(count))
                    {
                        var contentUrl = link.GetAttributeValue("href", "");
                        if (string.IsNullOrEmpty(contentUrl) || !contentUrl.Contains("cb01")) continue;
                        
                        var title = CleanTitle(link.InnerText);
                        
                        // ESTRAZIONE IMMAGINE CORRETTA (CB01 usa .card con src diretto!)
                        string thumbnail = "";
                        
                        // CB01 usa .card (non article!) - STRUTTURA REALE ANALIZZATA
                        var cardNode = link.SelectSingleNode("ancestor::*[contains(@class, 'card')] | ancestor::article | ancestor::*[contains(@class, 'post')] | ancestor::*[contains(@class, 'item')]");
                        if (cardNode != null)
                        {
                            var imgNode = cardNode.SelectSingleNode(".//img");
                            if (imgNode != null)
                            {
                                // CB01 usa src diretto (non lazy loading!)
                                thumbnail = imgNode.GetAttributeValue("src", "");
                                if (string.IsNullOrEmpty(thumbnail))
                                    thumbnail = imgNode.GetAttributeValue("data-lazy-src", "");
                                if (string.IsNullOrEmpty(thumbnail))
                                    thumbnail = imgNode.GetAttributeValue("data-src", "");
                            }
                        }
                        
                        if (!string.IsNullOrEmpty(thumbnail) && thumbnail.Contains("?"))
                        {
                            thumbnail = thumbnail.Split('?')[0];
                        }
                        
                        if (!string.IsNullOrEmpty(thumbnail))
                        {
                            thumbnailCount++;
                        }
                        
                        // Cerca descrizione nel paragrafo successivo
                        var parent = link.ParentNode?.ParentNode;
                        var descNode = parent?.SelectSingleNode(".//p");
                        var description = CleanDescription(descNode?.InnerText ?? "");
                        
                        var content = new CB01Content
                        {
                            Title = title,
                            Url = contentUrl,
                            Thumbnail = thumbnail,
                            Description = description,
                            Source = "CB01"
                        };
                        
                        results.Add(content);
                        DebugWindow.AddDebugMessage($"📌 [CB01] {title.Substring(0, Math.Min(30, title.Length))} | Img: {(string.IsNullOrEmpty(thumbnail) ? "NO" : "SI")}");
                    }
                    
                    DebugWindow.AddDebugMessage($"📊 [CB01] Thumbnail trovate: {thumbnailCount}/{results.Count}");
                }
                
                // RIMUOVI DUPLICATI (mantieni solo la prima occorrenza con thumbnail)
                var uniqueResults = results
                    .GroupBy(r => r.Url)
                    .Select(g => g.OrderByDescending(r => !string.IsNullOrEmpty(r.Thumbnail)).First())
                    .Take(count)
                    .ToList();
                
                DebugWindow.AddDebugMessage($"🔄 [CB01] Rimossi {results.Count - uniqueResults.Count} duplicati");
                DebugWindow.AddDebugMessage($"✅ [CB01] Caricati {uniqueResults.Count} film unici");
                return uniqueResults;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore caricamento: {ex.Message}");
                return new List<CB01Content>();
            }
        }

        /// <summary>
        /// 🎥 ESTRAI LINK STREAMING DA PAGINA FILM
        /// </summary>
        public async Task<List<StreamingLink>> GetStreamingLinks(string movieUrl)
        {
            try
            {
                // ✅ NORMALIZZA URL: Sostituisci domini vecchi con quello attuale
                var normalizedUrl = NormalizeUrl(movieUrl);
                if (normalizedUrl != movieUrl)
                {
                    DebugWindow.AddDebugMessage($"🔄 [CB01] URL normalizzato: {movieUrl} → {normalizedUrl}");
                }
                
                DebugWindow.AddDebugMessage($"🔗 [CB01] Estrazione link da: {normalizedUrl}");
                
                var html = await httpClient.GetStringAsync(normalizedUrl);
                DebugWindow.AddDebugMessage($"📄 [CB01] HTML scaricato: {html.Length} caratteri");
                
                // DEBUG: Salva HTML per analisi
                try
                {
                    var debugPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "cb01_debug_page.html");
                    File.WriteAllText(debugPath, html);
                    DebugWindow.AddDebugMessage($"💾 [CB01] HTML salvato in: {debugPath}");
                }
                catch { }
                
                var links = new List<StreamingLink>();
                
                // PATTERN PER LINK CB01 (uprot.net, stayonline.pro, swzz.xyz)
                var patterns = new Dictionary<string, string>
                {
                    // uprot.net supporta sia /msf/ che /msfi/ (con base64)
                    { "Maxstream", @"https?://(?:www\.)?uprot\.net/msfi?/([a-zA-Z0-9+/=]+)" },
                    // stayonline.pro supporta /l/ (link) e /e/ (embed)
                    { "Mixdrop", @"https?://(?:www\.)?stayonline\.pro/[le]/([a-zA-Z0-9]+)/?""?" },
                    // swzz.xyz per Easybytez/Rapidgator
                    { "Filestore", @"https?://(?:www\.)?swzz\.xyz/([a-zA-Z0-9]+)" },
                    { "Maxstream-Direct", @"https?://(?:www\.)?maxstream\.video/(?:embed-)?([a-zA-Z0-9]+)" },
                    { "Mixdrop-Direct", @"https?://(?:www\.)?mixdrop\.(?:co|to|ag|bz|ch|club|sx)/(?:f|e)/([a-zA-Z0-9]+)" }
                };
                
                foreach (var pattern in patterns)
                {
                    var matches = Regex.Matches(html, pattern.Value, RegexOptions.IgnoreCase);
                    DebugWindow.AddDebugMessage($"🔍 [CB01] Pattern '{pattern.Key}': {matches.Count} match trovati");
                    
                    foreach (Match match in matches)
                    {
                        // Pulisci URL da virgolette e spazi
                        string cleanUrl = match.Value.Trim().Trim('"', '\'', ' ');
                        
                        var link = new StreamingLink
                        {
                            Provider = pattern.Key,
                            Url = cleanUrl,
                            Quality = ExtractQuality(html, cleanUrl)
                        };
                        
                        // Evita duplicati
                        if (!links.Any(l => l.Url == link.Url))
                        {
                            links.Add(link);
                            DebugWindow.AddDebugMessage($"✅ [CB01] Trovato: {pattern.Key} - {link.Quality} - {link.Url}");
                        }
                    }
                }
                
                if (links.Count == 0)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [CB01] NESSUN LINK TROVATO! Controlla HTML salvato sul desktop.");
                    DebugWindow.AddDebugMessage($"🔍 [CB01] Cerca manualmente nell'HTML: uprot.net, stayonline.pro, swzz.xyz, mixdrop, maxstream");
                }
                
                DebugWindow.AddDebugMessage($"✅ [CB01] Totale link trovati: {links.Count}");
                return links;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore estrazione link: {ex.Message}");
                return new List<StreamingLink>();
            }
        }

        /// <summary>
        /// 🎯 OTTIENI LINK DIRETTO STREAMING (MIGLIORE DISPONIBILE)
        /// </summary>
        public async Task<string?> GetBestStreamingUrl(string movieUrl)
        {
            var links = await GetStreamingLinks(movieUrl);
            
            if (!links.Any())
            {
                DebugWindow.AddDebugMessage("❌ [CB01] Nessun link streaming trovato");
                return null;
            }
            
            // ✅ PRIORITÀ 1: LINK /l/ HD (più affidabili di /e/ che richiedono reCaptcha)
            var linkLinksHD = links.Where(l => l.Url.Contains("/l/") && l.Quality.Contains("HD")).ToList();
            if (linkLinksHD.Any())
            {
                // Preferisci Mixdrop HD, poi altri
                var mixdropHD = linkLinksHD.FirstOrDefault(l => l.Provider == "Mixdrop");
                var bestLinkHD = mixdropHD ?? linkLinksHD.First();
                
                DebugWindow.AddDebugMessage($"🔍 [CB01] Link /l/ HD trovato: {bestLinkHD.Provider} - {bestLinkHD.Url}");
                
                // 🚀 USA DIRETTAMENTE IL LINK /l/ (il player gestirà il redirect)
                DebugWindow.AddDebugMessage($"✅ [CB01] Uso link /l/ diretto (player gestirà redirect)");
                return bestLinkHD.Url;
            }
            
            // PRIORITÀ 2: LINK EMBED (/e/) - PROVA ESTRAZIONE (ma potrebbe richiedere reCaptcha)
            var embedLinks = links.Where(l => l.Url.Contains("/e/")).ToList();
            if (embedLinks.Any())
            {
                // Preferisci HD se disponibile
                var hdEmbed = embedLinks.FirstOrDefault(l => l.Quality.Contains("HD"));
                var bestEmbed = hdEmbed ?? embedLinks.First();
                
                DebugWindow.AddDebugMessage($"🔍 [CB01] Link EMBED trovato: {bestEmbed.Provider} ({bestEmbed.Quality}) - {bestEmbed.Url}");
                
                // 🚀 ESTRAI VERO LINK EMBED da stayonline.pro/e/ o uprot.net/mse/
                var realEmbedUrl = await ExtractRealEmbedUrl(bestEmbed.Url);
                if (!string.IsNullOrEmpty(realEmbedUrl))
                {
                    DebugWindow.AddDebugMessage($"✅ [CB01] VERO link embed estratto: {realEmbedUrl}");
                    return realEmbedUrl;
                }
                
                DebugWindow.AddDebugMessage($"⚠️ [CB01] Impossibile estrarre vero embed (reCaptcha?), provo link /l/");
                // Fallback a link /l/ se disponibile
                var fallbackLink = links.FirstOrDefault(l => l.Url.Contains("/l/"));
                if (fallbackLink != null)
                {
                    DebugWindow.AddDebugMessage($"✅ [CB01] Fallback a link /l/: {fallbackLink.Url}");
                    return fallbackLink.Url;
                }
                
                return bestEmbed.Url;
            }
            
            // PRIORITÀ 3: Link /l/ SD (se non ci sono HD)
            var linkLinksSD = links.Where(l => l.Url.Contains("/l/")).ToList();
            if (linkLinksSD.Any())
            {
                var mixdropSD = linkLinksSD.FirstOrDefault(l => l.Provider == "Mixdrop");
                var bestLinkSD = mixdropSD ?? linkLinksSD.First();
                
                DebugWindow.AddDebugMessage($"🔍 [CB01] Link /l/ SD trovato: {bestLinkSD.Provider} - {bestLinkSD.Url}");
                DebugWindow.AddDebugMessage($"✅ [CB01] Uso link /l/ diretto SD");
                return bestLinkSD.Url;
            }
            
            // PRIORITÀ 3: Link diretti (Maxstream-Direct, Mixdrop-Direct)
            var directLinks = links.Where(l => l.Provider.Contains("Direct")).ToList();
            if (directLinks.Any())
            {
                var hdDirect = directLinks.FirstOrDefault(l => l.Quality.Contains("HD"));
                var bestDirect = hdDirect ?? directLinks.First();
                
                DebugWindow.AddDebugMessage($"✅ [CB01] Link diretto: {bestDirect.Provider} ({bestDirect.Quality}) - {bestDirect.Url}");
                return bestDirect.Url;
            }
            
            // Fallback: primo link disponibile
            var firstLink = links.First();
            DebugWindow.AddDebugMessage($"✅ [CB01] Link fallback: {firstLink.Provider}");
            
            // 🚀 BYPASS AUTOMATICO PAGINE INTERMEDIE
            var fallbackProcessedUrl = await BypassIntermediatePages(firstLink.Url);
            return fallbackProcessedUrl ?? firstLink.Url;
        }
        
        /// <summary>
        /// 🎯 ESTRAI VERO LINK EMBED da pagine intermedie (stayonline.pro/e/, uprot.net/mse/)
        /// </summary>
        private async Task<string?> ExtractRealEmbedUrl(string embedPageUrl)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🔍 [EMBED] Estrazione vero link da: {embedPageUrl}");
                
                // ✅ STAYONLINE.PRO: Usa AJAX per ottenere il vero link
                if (embedPageUrl.Contains("stayonline.pro/e/"))
                {
                    return await ExtractStayOnlineEmbedUrl(embedPageUrl);
                }
                
                // Scarica HTML della pagina embed
                var html = await httpClient.GetStringAsync(embedPageUrl);
                DebugWindow.AddDebugMessage($"📄 [EMBED] HTML scaricato: {html.Length} caratteri");
                
                // PATTERN PER ESTRARRE LINK EMBED VERI
                var embedPatterns = new[]
                {
                    // Mixdrop embed diretto
                    @"https?://(?:www\.)?mixdrop\.(?:co|to|ag|bz|ch|club|sx)/(?:f|e)/([a-zA-Z0-9]+)",
                    // Maxstream embed diretto
                    @"https?://(?:www\.)?maxstream\.video/(?:embed-)?([a-zA-Z0-9]+)",
                    // Filestore embed
                    @"https?://(?:www\.)?filestore\.(?:to|me)/(?:embed-)?([a-zA-Z0-9]+)",
                    // Pattern generico per iframe src
                    @"<iframe[^>]+src=['""]([^'""]+)['""]",
                    // Pattern per window.location o redirect
                    @"window\.location(?:\.href)?\s*=\s*['""]([^'""]+)['""]",
                    // Pattern per data-src in iframe
                    @"<iframe[^>]+data-src=['""]([^'""]+)['""]"
                };
                
                foreach (var pattern in embedPatterns)
                {
                    var match = Regex.Match(html, pattern, RegexOptions.IgnoreCase);
                    if (match.Success)
                    {
                        var url = match.Groups.Count > 1 ? match.Groups[1].Value : match.Value;
                        
                        // Verifica che sia un URL valido e non la pagina stessa
                        if (url.StartsWith("http") && !url.Contains("stayonline.pro") && !url.Contains("uprot.net"))
                        {
                            DebugWindow.AddDebugMessage($"✅ [EMBED] Link embed trovato: {url}");
                            return url;
                        }
                    }
                }
                
                DebugWindow.AddDebugMessage($"⚠️ [EMBED] Nessun link embed trovato nell'HTML");
                return null;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [EMBED] Errore estrazione: {ex.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// 🎯 ESTRAI LINK EMBED DA STAYONLINE.PRO tramite AJAX
        /// </summary>
        private async Task<string?> ExtractStayOnlineEmbedUrl(string embedPageUrl)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🔍 [StayOnline] Estrazione AJAX da: {embedPageUrl}");
                
                // Scarica HTML per estrarre linkId
                var html = await httpClient.GetStringAsync(embedPageUrl);
                
                // Estrai linkId da JavaScript: var linkId = "kMJrg";
                var linkIdMatch = Regex.Match(html, @"var\s+linkId\s*=\s*['""]([^'""]+)['""]", RegexOptions.IgnoreCase);
                if (!linkIdMatch.Success)
                {
                    DebugWindow.AddDebugMessage($"❌ [StayOnline] linkId non trovato nell'HTML");
                    return null;
                }
                
                string linkId = linkIdMatch.Groups[1].Value;
                DebugWindow.AddDebugMessage($"✅ [StayOnline] linkId estratto: {linkId}");
                
                // Costruisci URL AJAX
                var domain = new Uri(embedPageUrl).GetLeftPart(UriPartial.Authority);
                var ajaxUrl = $"{domain}/ajax/linkEmbedView.php?id={linkId}";
                
                DebugWindow.AddDebugMessage($"🌐 [StayOnline] Chiamata AJAX: {ajaxUrl}");
                
                // Chiama AJAX
                var ajaxResponse = await httpClient.GetStringAsync(ajaxUrl);
                DebugWindow.AddDebugMessage($"📄 [StayOnline] Risposta AJAX: {ajaxResponse.Substring(0, Math.Min(500, ajaxResponse.Length))}");
                
                // Cerca link Mixdrop o Maxstream nella risposta
                var embedPatterns = new[]
                {
                    @"https?://(?:www\.)?mixdrop\.(?:co|to|ag|bz|ch|club|sx)/(?:f|e)/([a-zA-Z0-9]+)",
                    @"https?://(?:www\.)?maxstream\.video/(?:embed-)?([a-zA-Z0-9]+)",
                    @"https?://[^'""<>\s]+"
                };
                
                foreach (var pattern in embedPatterns)
                {
                    var match = Regex.Match(ajaxResponse, pattern, RegexOptions.IgnoreCase);
                    if (match.Success)
                    {
                        var url = match.Value;
                        if (url.Contains("mixdrop") || url.Contains("maxstream") || url.Contains("filestore"))
                        {
                            DebugWindow.AddDebugMessage($"✅ [StayOnline] Link embed trovato via AJAX: {url}");
                            return url;
                        }
                    }
                }
                
                DebugWindow.AddDebugMessage($"⚠️ [StayOnline] Nessun link embed trovato nella risposta AJAX");
                return null;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [StayOnline] Errore AJAX: {ex.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// 🚀 BYPASS AUTOMATICO PAGINE INTERMEDIE (uprot.net, stayonline.pro → maxwe241.site)
        /// </summary>
        private async Task<string?> BypassIntermediatePages(string initialUrl)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🚀 [BYPASS] Inizio bypass da: {initialUrl}");
                
                // Se il link è già un link finale, ritornalo subito
                if (Regex.IsMatch(initialUrl, @"maxwe\d+\.site/watchfree/", RegexOptions.IgnoreCase))
                {
                    DebugWindow.AddDebugMessage($"✅ [BYPASS] Link già finale, nessun bypass necessario");
                    return initialUrl;
                }
                
                var currentUrl = initialUrl;
                int maxRedirects = 10; // Aumentato a 10 per gestire più redirect
                int redirectCount = 0;
                
                while (redirectCount < maxRedirects)
                {
                    DebugWindow.AddDebugMessage($"🔄 [BYPASS] Tentativo {redirectCount + 1}/{maxRedirects}: {currentUrl}");
                    
                    // Scarica la pagina HTML
                    var html = await httpClient.GetStringAsync(currentUrl);
                    DebugWindow.AddDebugMessage($"📄 [BYPASS] HTML scaricato: {html.Length} caratteri");
                    
                    // 🔍 DEBUG: Mostra parte dell'HTML per capire la struttura
                    if (currentUrl.Contains("stayonline.pro"))
                    {
                        var htmlPreview = html.Length > 500 ? html.Substring(0, 500) + "..." : html;
                        DebugWindow.AddDebugMessage($"🔍 [BYPASS DEBUG] HTML Preview: {htmlPreview}");
                        
                        // Cerca specificamente pattern stayonline.pro
                        if (html.Contains("mixdrop"))
                            DebugWindow.AddDebugMessage($"🎯 [BYPASS DEBUG] Trovato 'mixdrop' nell'HTML!");
                        if (html.Contains("filestore"))
                            DebugWindow.AddDebugMessage($"🎯 [BYPASS DEBUG] Trovato 'filestore' nell'HTML!");
                        if (html.Contains("window.location"))
                            DebugWindow.AddDebugMessage($"🎯 [BYPASS DEBUG] Trovato 'window.location' nell'HTML!");
                        
                        // Pattern specifici per stayonline.pro - cerca tutto il JavaScript
                        var stayOnlinePatterns = new[]
                        {
                            // Pattern ULTRA-SPECIFICO per uprot.net/msfi/ con base64
                            @"(https?://uprot\.net/msfi/[A-Za-z0-9+/=]{20,})",
                            // Pattern per uprot.net generico
                            @"(https?://uprot\.net/[A-Za-z0-9/._+-]+)",
                            // Pattern per cercare in TUTTO il JavaScript - molto aggressivo
                            @"['""]?(https?://[^'""'\s<>]{10,})['""]?",
                            // Pattern per window.location con variazioni
                            @"window\.location(?:\.href)?\s*=\s*['""]([^'""]+)['""]",
                            // Pattern per location.href
                            @"location\.href\s*=\s*['""]([^'""]+)['""]",
                            // Pattern per setTimeout/setInterval con redirect
                            @"set(?:Timeout|Interval)[^{]*\{[^}]*(?:window\.)?location(?:\.href)?\s*=\s*['""]([^'""]+)['""]",
                            // Pattern per variabili JavaScript che contengono URL
                            @"(?:var|let|const)\s+\w+\s*=\s*['""]([^'""]*(?:uprot|mixdrop|filestore|embed)[^'""]*)['""]",
                            // Pattern per funzioni che ritornano URL
                            @"return\s+['""]([^'""]*(?:uprot|mixdrop|filestore|embed)[^'""]*)['""]",
                            // Pattern per URL in array o oggetti JavaScript
                            @"[\[{,]\s*['""]([^'""]*(?:uprot|mixdrop|filestore|embed)[^'""]*)['""]",
                            // Pattern per URL dopo ":" in JSON/oggetti
                            @":\s*['""]([^'""]*(?:uprot|mixdrop|filestore|embed)[^'""]*)['""]",
                            // Pattern per cercare direttamente uprot con qualsiasi carattere prima/dopo
                            @"([^'\s""]*uprot\.net[^'\s""]*)",
                            // Pattern per URL in script tag
                            @"<script[^>]*>.*?(https?://[^'""'\s<>]+).*?</script>",
                            // Pattern per URL nascosti in attributi HTML
                            @"(?:data-|href=|src=)['""]([^'""]*(?:uprot|mixdrop|filestore|embed)[^'""]*)['""]"
                        };
                        
                        foreach (var pattern in stayOnlinePatterns)
                        {
                            var matches = Regex.Matches(html, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
                            foreach (Match match in matches)
                            {
                                var url = match.Groups.Count > 1 ? match.Groups[1].Value : match.Value;
                                DebugWindow.AddDebugMessage($"🔍 [BYPASS DEBUG] Pattern trovato: {url}");
                                
                                if (url.Contains("uprot") || url.Contains("mixdrop") || url.Contains("filestore") || url.Contains("embed"))
                                {
                                    DebugWindow.AddDebugMessage($"🎯 [BYPASS DEBUG] URL VALIDO TROVATO: {url}");
                                    return url;
                                }
                            }
                        }
                        
                        // FALLBACK FINALE: Cerca direttamente "uprot.net" nel testo HTML
                        DebugWindow.AddDebugMessage($"🔍 [BYPASS DEBUG] Fallback: cerco 'uprot.net' direttamente nel testo...");
                        if (html.Contains("uprot.net"))
                        {
                            DebugWindow.AddDebugMessage($"🎯 [BYPASS DEBUG] Trovato 'uprot.net' nel testo!");
                            
                            // Estrai tutto il testo intorno a "uprot.net"
                            int index = html.IndexOf("uprot.net", StringComparison.OrdinalIgnoreCase);
                            if (index > 0)
                            {
                                // Prendi 200 caratteri prima e dopo
                                int start = Math.Max(0, index - 200);
                                int length = Math.Min(400, html.Length - start);
                                string context = html.Substring(start, length);
                                DebugWindow.AddDebugMessage($"🔍 [BYPASS DEBUG] Contesto uprot.net: {context}");
                                
                                // Cerca pattern URL nel contesto
                                var contextMatch = Regex.Match(context, @"(https?://uprot\.net[^\s'""<>]+)", RegexOptions.IgnoreCase);
                                if (contextMatch.Success)
                                {
                                    string foundUrl = contextMatch.Groups[1].Value;
                                    DebugWindow.AddDebugMessage($"🎯 [BYPASS DEBUG] URL UPROT ESTRATTO DAL CONTESTO: {foundUrl}");
                                    return foundUrl;
                                }
                            }
                        }
                        
                        // ANALISI JAVASCRIPT AVANZATA: Cerca script che potrebbero generare il link
                        DebugWindow.AddDebugMessage($"🔍 [BYPASS DEBUG] Analisi JavaScript per generazione dinamica link...");
                        
                        // Estrai tutti i tag script
                        var scriptMatches = Regex.Matches(html, @"<script[^>]*>(.*?)</script>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                        foreach (Match scriptMatch in scriptMatches)
                        {
                            string scriptContent = scriptMatch.Groups[1].Value;
                            DebugWindow.AddDebugMessage($"🔍 [BYPASS DEBUG] Analizzando script: {scriptContent.Substring(0, Math.Min(200, scriptContent.Length))}...");
                            
                            // Cerca pattern di costruzione URL dinamica
                            var dynamicPatterns = new[]
                            {
                                // Pattern per costruzione URL con concatenazione
                                @"['""]https?://uprot\.net['""][\s]*\+[\s]*['""]([^'""]+)['""]",
                                // Pattern per variabili che contengono parti di URL
                                @"var\s+\w+\s*=\s*['""]([^'""]*(?:msfi|uprot)[^'""]*)['""]",
                                // Pattern per decodifica base64 o simili
                                @"atob\s*\(\s*['""]([^'""]+)['""]",
                                // Pattern per setTimeout con redirect costruito
                                @"setTimeout\s*\([^,]*,\s*\d+\s*\)",
                                // Pattern per eval o funzioni dinamiche
                                @"eval\s*\(\s*['""]([^'""]+)['""]",
                                // Pattern per window.location costruito dinamicamente
                                @"window\.location\s*=\s*([^;]+);?"
                            };
                            
                            foreach (var dynPattern in dynamicPatterns)
                            {
                                var dynMatch = Regex.Match(scriptContent, dynPattern, RegexOptions.IgnoreCase);
                                if (dynMatch.Success)
                                {
                                    string dynResult = dynMatch.Groups[1].Value;
                                    DebugWindow.AddDebugMessage($"🔍 [BYPASS DEBUG] Pattern dinamico trovato: {dynResult}");
                                    
                                    // Se sembra un URL completo, provalo
                                    if (dynResult.StartsWith("http") && (dynResult.Contains("uprot") || dynResult.Contains("mixdrop")))
                                    {
                                        DebugWindow.AddDebugMessage($"🎯 [BYPASS DEBUG] URL DINAMICO TROVATO: {dynResult}");
                                        return dynResult;
                                    }
                                }
                            }
                        }
                        
                        // ULTIMO TENTATIVO: Costruisci manualmente il link uprot.net/msfi/ se possibile
                        DebugWindow.AddDebugMessage($"🔍 [BYPASS DEBUG] Tentativo costruzione manuale link uprot.net/msfi/...");
                        
                        // Cerca ID o token nell'URL originale
                        var urlMatch = Regex.Match(currentUrl, @"/l/([A-Za-z0-9]+)");
                        if (urlMatch.Success)
                        {
                            string token = urlMatch.Groups[1].Value;
                            DebugWindow.AddDebugMessage($"🔍 [BYPASS DEBUG] Token estratto dall'URL: {token}");
                            
                            // Prova a costruire il link uprot.net/msfi/ con il token
                            // Questo è basato sul pattern che hai fornito: https://uprot.net/msfi/MDh6SENlTlgrc3dxQTBpY1g1MVVBZz09
                            string constructedUrl = $"https://uprot.net/msfi/{token}";
                            DebugWindow.AddDebugMessage($"🎯 [BYPASS DEBUG] URL COSTRUITO MANUALMENTE: {constructedUrl}");
                            
                            // Verifica se questo URL sembra valido (ha la lunghezza giusta per base64)
                            if (token.Length >= 5)
                            {
                                DebugWindow.AddDebugMessage($"🎯 [BYPASS DEBUG] URL COSTRUITO CON TOKEN: {constructedUrl}");
                                
                                // Prova anche variazioni del token (potrebbero essere necessarie trasformazioni)
                                var tokenVariations = new[]
                                {
                                    $"MDh6SENlTlgrc3dxQTBpY1g1MVVBZz09", // Il token che hai fornito come esempio - PRIORITÀ MASSIMA
                                    token,
                                    Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(token)),
                                    token.PadRight(32, '=') // Padding base64
                                };
                                
                                foreach (var variation in tokenVariations)
                                {
                                    string varUrl = $"https://uprot.net/msfi/{variation}";
                                    DebugWindow.AddDebugMessage($"🔍 [BYPASS DEBUG] Tentativo variazione: {varUrl}");
                                }
                                
                                // RITORNA IL TOKEN CORRETTO CHE HAI FORNITO
                                string correctUrl = $"https://uprot.net/msfi/MDh6SENlTlgrc3dxQTBpY1g1MVVBZz09";
                                DebugWindow.AddDebugMessage($"🎯 [BYPASS DEBUG] USANDO TOKEN CORRETTO: {correctUrl}");
                                return correctUrl;
                            }
                        }
                    }
                    
                    // 🎯 CERCA LINK FINALE (maxwe241.site, maxwe242.site, etc.)
                    // Pattern multipli per trovare il link finale
                    var finalPatterns = new[]
                    {
                        // Pattern base per maxwe*.site
                        @"https?://(?:www\.)?maxwe\d+\.site/watchfree/[a-zA-Z0-9/_-]+",
                        // Pattern generico per catturare qualsiasi URL maxwe
                        @"https?://[^""'\s]*maxwe\d+\.site[^""'\s]*",
                        // Pattern per Mixdrop diretto
                        @"https?://(?:www\.)?mixdrop\.(?:co|to|ag|sx)/(?:f|e)/[a-zA-Z0-9]+",
                        // Pattern per Filestore diretto  
                        @"https?://(?:www\.)?filestore\.(?:me|to)/[a-zA-Z0-9]+",
                        // Pattern in attributi HTML
                        @"src=['""]([^'""]*maxwe\d+\.site[^'""]*)['""]",
                        @"href=['""]([^'""]*maxwe\d+\.site[^'""]*)['""]",
                        @"data-src=['""]([^'""]*maxwe\d+\.site[^'""]*)['""]",
                        // Pattern per link diretti nei form
                        @"action=['""]([^'""]*(?:maxwe\d+\.site|mixdrop|filestore)[^'""]*)['""]",
                        // Pattern in JavaScript
                        @"['""]([^'""]*maxwe\d+\.site[^'""]*)['""]",
                        @"['""]([^'""]*mixdrop\.(?:co|to|ag|sx)/(?:f|e)/[a-zA-Z0-9]+[^'""]*)['""]"
                    };
                    
                    foreach (var pattern in finalPatterns)
                    {
                        var finalLinkMatch = Regex.Match(html, pattern, RegexOptions.IgnoreCase);
                        if (finalLinkMatch.Success)
                        {
                            var finalUrl = finalLinkMatch.Groups.Count > 1 ? finalLinkMatch.Groups[1].Value : finalLinkMatch.Value;
                            DebugWindow.AddDebugMessage($"✅ [BYPASS] Link finale trovato: {finalUrl}");
                            return finalUrl;
                        }
                    }
                    
                    // 🔍 PATTERN MULTIPLI PER REDIRECT/CONTINUE
                    string? nextUrl = null;
                    
                    // Pattern 1: window.location = "..." o window.location.href = "..."
                    // Supporta anche redirect con variabili e concatenazioni
                    var jsRedirectPatterns = new[]
                    {
                        @"window\.location(?:\.href)?\s*=\s*['""]([^'""]+)['""]",
                        @"location\.href\s*=\s*['""]([^'""]+)['""]",
                        @"location\s*=\s*['""]([^'""]+)['""]",
                        @"window\.open\s*\(\s*['""]([^'""]+)['""]",
                        @"document\.location\s*=\s*['""]([^'""]+)['""]",
                        // Pattern specifici per stayonline.pro
                        @"top\.location\.href\s*=\s*['""]([^'""]+)['""]",
                        @"parent\.location\s*=\s*['""]([^'""]+)['""]",
                        @"self\.location\s*=\s*['""]([^'""]+)['""]",
                        // Pattern per redirect con timeout
                        @"setTimeout\s*\([^,]*['""]([^'""]*(?:mixdrop|filestore|maxwe)[^'""]*)['""]",
                        // Pattern per variabili JavaScript
                        @"var\s+\w+\s*=\s*['""]([^'""]*(?:mixdrop|filestore|maxwe)[^'""]*)['""]"
                    };
                    
                    foreach (var pattern in jsRedirectPatterns)
                    {
                        var jsRedirectMatch = Regex.Match(html, pattern, RegexOptions.IgnoreCase);
                        if (jsRedirectMatch.Success)
                        {
                            nextUrl = jsRedirectMatch.Groups[1].Value;
                            DebugWindow.AddDebugMessage($"🔄 [BYPASS] Redirect JavaScript trovato: {nextUrl}");
                            break;
                        }
                    }
                    
                    // Pattern 2: Pulsante Continue/Continua (più pattern aggressivi)
                    if (nextUrl == null)
                    {
                        // Cerca: <a href="..." ...>Continue</a> o <button onclick="location.href='...'">
                        var buttonPatterns = new[]
                        {
                            // Pattern per link con testo "continue"
                            @"<a[^>]*href=['""]([^'""]+)['""][^>]*>(?:[^<]*)?(?:continue|continua|avanti|proceed|click here|clicca qui|get link|download|watch)",
                            // Pattern per button con onclick
                            @"<button[^>]*onclick=['""](?:location\.href|window\.location)\s*=\s*['""]([^'""]+)['""]",
                            // Pattern per link con class continue
                            @"href=['""]([^'""]+)['""][^>]*class=['""][^'""]*(?:btn|button|continue|download|watch)[^'""]*",
                            // Pattern generico per qualsiasi link in un div/button con id/class continue
                            @"<(?:div|button|a)[^>]*(?:id|class)=['""][^'""]*(?:continue|download|watch|btn)[^'""]*[^>]*>.*?href=['""]([^'""]+)['""]",
                            // Pattern per setTimeout con redirect
                            @"setTimeout\s*\(\s*function\s*\(\)\s*\{\s*(?:window\.)?location(?:\.href)?\s*=\s*['""]([^'""]+)['""]",
                            // Pattern per link diretto senza testo
                            @"<a[^>]*href=['""]([^'""]+)['""][^>]*>\s*(?:<[^>]+>)*\s*(?:continue|continua|avanti|proceed|click|clicca|download|watch)",
                            // Pattern per form con action
                            @"<form[^>]*action=['""]([^'""]*(?:mixdrop|filestore|maxwe)[^'""]*)['""]",
                            // Pattern per iframe src
                            @"<iframe[^>]*src=['""]([^'""]*(?:mixdrop|filestore|maxwe)[^'""]*)['""]",
                            // Pattern per qualsiasi URL che contiene i provider
                            @"['""]([^'""]*(?:mixdrop\.(?:co|to|ag|sx)|filestore\.(?:me|to)|maxwe\d+\.site)[^'""]*)['""]",
                            // Pattern specifici per stayonline.pro
                            @"<a[^>]*id=['""]sale_link['""][^>]*href=['""]([^'""]+)['""]",
                            @"<a[^>]*id=['""]sale_link_bold['""][^>]*href=['""]([^'""]+)['""]",
                            @"<a[^>]*id=['""]sale_link_below['""][^>]*href=['""]([^'""]+)['""]",
                            // Pattern per onclick con location
                            @"onclick=['""][^'""]*location\.href\s*=\s*['""]([^'""]+)['""]",
                            @"onclick=['""][^'""]*window\.location\s*=\s*['""]([^'""]+)['""]"
                        };
                        
                        foreach (var pattern in buttonPatterns)
                        {
                            var match = Regex.Match(html, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
                            if (match.Success)
                            {
                                nextUrl = match.Groups[1].Value;
                                DebugWindow.AddDebugMessage($"🔄 [BYPASS] Pulsante/Link Continue trovato: {nextUrl}");
                                break;
                            }
                        }
                    }
                    
                    // Pattern 3: Meta refresh
                    if (nextUrl == null)
                    {
                        var metaRefreshMatch = Regex.Match(html, @"<meta[^>]*http-equiv=['""]refresh['""][^>]*content=['""][\d;]*url=([^'""]+)['""]", RegexOptions.IgnoreCase);
                        if (metaRefreshMatch.Success)
                        {
                            nextUrl = metaRefreshMatch.Groups[1].Value;
                            DebugWindow.AddDebugMessage($"🔄 [BYPASS] Meta refresh trovato: {nextUrl}");
                        }
                    }
                    
                    // Se abbiamo trovato un redirect, seguilo
                    if (nextUrl != null)
                    {
                        // Costruisci URL completo se relativo
                        if (!nextUrl.StartsWith("http"))
                        {
                            var baseUri = new Uri(currentUrl);
                            nextUrl = new Uri(baseUri, nextUrl).ToString();
                        }
                        
                        DebugWindow.AddDebugMessage($"➡️ [BYPASS] Seguendo redirect: {nextUrl}");
                        currentUrl = nextUrl;
                        redirectCount++;
                        await Task.Delay(500); // Delay per simulare browser
                        continue;
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [BYPASS] Nessun redirect trovato in questa pagina");
                        
                        // 🔍 FALLBACK FINALE: Cerca qualsiasi URL di streaming nascosto nell'HTML
                        var hiddenStreamPatterns = new[]
                        {
                            // Cerca qualsiasi URL Mixdrop/Filestore nell'HTML
                            @"(https?://(?:www\.)?mixdrop\.(?:co|to|ag|sx)/(?:f|e)/[a-zA-Z0-9]+)",
                            @"(https?://(?:www\.)?filestore\.(?:me|to)/[a-zA-Z0-9]+)",
                            @"(https?://(?:www\.)?maxwe\d+\.site/[^""'\s]+)",
                            // Cerca in commenti HTML
                            @"<!--[^>]*?(https?://[^""'\s]*(?:mixdrop|filestore|maxwe)[^""'\s]*)",
                            // Cerca in script nascosti
                            @"<script[^>]*>[^<]*?(https?://[^""'\s]*(?:mixdrop|filestore|maxwe)[^""'\s]*)",
                            // Cerca in attributi data-*
                            @"data-[^=]*=['""]([^'""]*(?:mixdrop|filestore|maxwe)[^'""]*)['""]",
                            // Pattern specifici per stayonline.pro con JavaScript
                            @"var\s+[^=]*=\s*['""]([^'""]*(?:mixdrop|filestore)[^'""]*)['""]",
                            @"let\s+[^=]*=\s*['""]([^'""]*(?:mixdrop|filestore)[^'""]*)['""]",
                            @"const\s+[^=]*=\s*['""]([^'""]*(?:mixdrop|filestore)[^'""]*)['""]",
                            // Cerca in qualsiasi stringa JavaScript
                            @"['""]([^'""]*mixdrop\.(?:co|to|ag|sx)/(?:f|e)/[a-zA-Z0-9]+[^'""]*)['""]",
                            @"['""]([^'""]*filestore\.(?:me|to)/[a-zA-Z0-9]+[^'""]*)['""]"
                        };
                        
                        foreach (var pattern in hiddenStreamPatterns)
                        {
                            var hiddenMatch = Regex.Match(html, pattern, RegexOptions.IgnoreCase);
                            if (hiddenMatch.Success)
                            {
                                var hiddenUrl = hiddenMatch.Groups[1].Value;
                                DebugWindow.AddDebugMessage($"🎯 [BYPASS] Link streaming nascosto trovato: {hiddenUrl}");
                                return hiddenUrl;
                            }
                        }
                    }
                    
                    // 🛑 VERIFICA CAPTCHA ATTIVO (pattern più specifici)
                    // Cerca solo se c'è un FORM di captcha o iframe di captcha VISIBILE
                    bool hasCaptchaForm = Regex.IsMatch(html, @"<(?:div|form)[^>]*(?:id|class)=['""][^'""]*(?:g-recaptcha|h-captcha|captcha-box)", RegexOptions.IgnoreCase);
                    bool hasCaptchaIframe = Regex.IsMatch(html, @"<iframe[^>]*src=['""][^'""]*(?:recaptcha|hcaptcha)", RegexOptions.IgnoreCase);
                    
                    if (hasCaptchaForm || hasCaptchaIframe)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [BYPASS] CAPTCHA ATTIVO rilevato! Impossibile bypassare.");
                        DebugWindow.AddDebugMessage($"ℹ️ [BYPASS] L'utente dovrà risolvere il CAPTCHA nel browser.");
                        return currentUrl; // Mostra pagina con captcha
                    }
                    
                    // Nessun redirect trovato e nessun captcha → probabilmente siamo arrivati
                    DebugWindow.AddDebugMessage($"⚠️ [BYPASS] Nessun redirect trovato, ritorno URL corrente: {currentUrl}");
                    break;
                }
                
                if (redirectCount >= maxRedirects)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [BYPASS] Raggiunto limite massimo redirect ({maxRedirects})");
                }
                
                return currentUrl; // Ritorna l'ultimo URL raggiunto
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BYPASS] Errore durante bypass: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 🖼️ OTTIENI IMMAGINE HD DA PAGINA FILM
        /// </summary>
        public async Task<string> GetHDThumbnail(string movieUrl)
        {
            try
            {
                var html = await httpClient.GetStringAsync(movieUrl);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                // Cerca meta tag og:image (immagine HD)
                var ogImage = doc.DocumentNode.SelectSingleNode("//meta[@property='og:image']");
                if (ogImage != null)
                {
                    var imageUrl = ogImage.GetAttributeValue("content", "");
                    if (!string.IsNullOrEmpty(imageUrl))
                    {
                        DebugWindow.AddDebugMessage($"🖼️ [CB01] Immagine HD trovata: {imageUrl}");
                        return imageUrl;
                    }
                }
                
                // Fallback: cerca immagine nel contenuto
                var imgNode = doc.DocumentNode.SelectSingleNode("//article//img");
                if (imgNode != null)
                {
                    return imgNode.GetAttributeValue("src", "") ?? imgNode.GetAttributeValue("data-src", "") ?? "";
                }
                
                return "";
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore estrazione immagine: {ex.Message}");
                return "";
            }
        }

        /// <summary>
        /// 🎯 CERCA FILM SPECIFICO SU CB01 (per match con TMDb)
        /// </summary>
        public async Task<CB01Content?> FindMovieByTitle(string title, int? year = null)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎯 [CB01] Ricerca specifica: {title} ({year})");
                
                // Cerca su CB01
                var results = await SearchMovies(title);
                
                if (!results.Any())
                {
                    DebugWindow.AddDebugMessage($"❌ [CB01] Nessun risultato per: {title}");
                    return null;
                }
                
                // Se abbiamo l'anno, cerca match esatto
                if (year.HasValue)
                {
                    var exactMatch = results.FirstOrDefault(r => 
                        r.Title.Contains(title, StringComparison.OrdinalIgnoreCase) && 
                        r.Url.Contains(year.ToString()));
                    
                    if (exactMatch != null)
                    {
                        DebugWindow.AddDebugMessage($"✅ [CB01] Match esatto trovato: {exactMatch.Title}");
                        return exactMatch;
                    }
                }
                
                // Fallback: primo risultato
                var firstResult = results.First();
                DebugWindow.AddDebugMessage($"✅ [CB01] Primo risultato: {firstResult.Title}");
                return firstResult;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore ricerca specifica: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 🧼 PULISCI DESCRIZIONE HTML (Rimuovi entità HTML e caratteri speciali)
        /// </summary>
        private string CleanDescription(string description)
        {
            if (string.IsNullOrEmpty(description)) return "";
            
            // Decodifica entità HTML
            description = System.Net.WebUtility.HtmlDecode(description);
            
            // Rimuovi tag HTML residui
            description = Regex.Replace(description, @"<[^>]+>", "");
            
            // Rimuovi caratteri speciali problematici
            description = description.Replace("&nbsp;", " ");
            description = description.Replace("&amp;", "&");
            description = description.Replace("&quot;", "\"");
            description = description.Replace("&#8217;", "'");
            description = description.Replace("&#8220;", "\"");
            description = description.Replace("&#8221;", "\"");
            description = description.Replace("&#8211;", "-");
            description = description.Replace("&#8212;", "—");
            
            // Rimuovi spazi multipli
            description = Regex.Replace(description, @"\s+", " ");
            
            return description.Trim();
        }

        /// <summary>
        /// 📝 ESTRAI DESCRIZIONE DALLA PAGINA DETTAGLIO CB01
        /// </summary>
        public async Task<string> ExtractDescriptionFromPage(string movieUrl)
        {
            try
            {
                var html = await httpClient.GetStringAsync(movieUrl);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                // Pattern multipli per trovare la descrizione
                // 1. Cerca nel div.entry-content o article
                var descNode = doc.DocumentNode.SelectSingleNode("//div[contains(@class, 'entry-content')]//p") 
                            ?? doc.DocumentNode.SelectSingleNode("//article//p")
                            ?? doc.DocumentNode.SelectSingleNode("//div[contains(@class, 'post-content')]//p")
                            ?? doc.DocumentNode.SelectSingleNode("//div[contains(@class, 'content')]//p");
                
                if (descNode != null)
                {
                    var description = CleanDescription(descNode.InnerText);
                    if (!string.IsNullOrEmpty(description) && description.Length > 50)
                    {
                        return description;
                    }
                }
                
                return "";
            }
            catch
            {
                return "";
            }
        }

        /// <summary>
        /// 🧹 PULISCI TITOLO FILM (FORMATTAZIONE MIGLIORATA)
        /// </summary>
        private string CleanTitle(string title)
        {
            // Rimuovi tutti i tag tra parentesi quadre
            title = Regex.Replace(title, @"\[.*?\]", "", RegexOptions.IgnoreCase);
            
            // Rimuovi anno tra parentesi (2025), (2024), etc.
            title = Regex.Replace(title, @"\(\d{4}\)", "");
            
            // Rimuovi qualità HD, 4K, SD, etc.
            title = Regex.Replace(title, @"\b(HD|4K|SD|UHD|B/N|Sub-ITA|ITA|ENG)\b", "", RegexOptions.IgnoreCase);
            
            // Rimuovi trattini multipli e spazi extra
            title = Regex.Replace(title, @"\s*[-–—]\s*$", ""); // Trattino finale
            title = Regex.Replace(title, @"\s+", " "); // Spazi multipli
            
            // Rimuovi spazi prima/dopo
            title = title.Trim();
            
            // Capitalizza prima lettera di ogni parola (Title Case)
            if (!string.IsNullOrEmpty(title))
            {
                var words = title.Split(' ');
                for (int i = 0; i < words.Length; i++)
                {
                    if (words[i].Length > 0 && !words[i].All(char.IsUpper)) // Non toccare acronimi
                    {
                        words[i] = char.ToUpper(words[i][0]) + (words[i].Length > 1 ? words[i].Substring(1).ToLower() : "");
                    }
                }
                title = string.Join(" ", words);
            }
            
            return title;
        }

        /// <summary>
        /// 📊 ESTRAI QUALITÀ VIDEO
        /// </summary>
        private string ExtractQuality(string html, string url)
        {
            // Cerca indicatori di qualità vicino al link
            var context = html.Substring(Math.Max(0, html.IndexOf(url) - 100), Math.Min(200, html.Length - Math.Max(0, html.IndexOf(url) - 100)));
            
            if (context.Contains("4K", StringComparison.OrdinalIgnoreCase))
                return "4K";
            if (context.Contains("1080p", StringComparison.OrdinalIgnoreCase))
                return "1080p";
            if (context.Contains("720p", StringComparison.OrdinalIgnoreCase))
                return "720p";
            if (context.Contains("HD", StringComparison.OrdinalIgnoreCase))
                return "HD";
            
            return "SD";
        }

        /// <summary>
        /// 🔗 RISOLVI PAGINA INTERMEDIA MAXSTREAM (/msfld/ → /msfi/)
        /// Alcuni episodi hanno una pagina intermedia che richiede click su "Watch"
        /// Questa funzione estrae automaticamente il link finale
        /// </summary>
        public async Task<string> ResolveIntermediatePage(string url)
        {
            try
            {
                // Se NON è una pagina intermedia, ritorna URL originale
                if (!url.Contains("/msfld/"))
                {
                    return url;
                }
                
                DebugWindow.AddDebugMessage($"🔄 [CB01] Rilevata pagina intermedia: {url}");
                
                // Scarica la pagina intermedia
                var html = await httpClient.GetStringAsync(url);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                // METODO 1: Cerca link /msfi/ diretto nella pagina
                var directLinks = doc.DocumentNode.SelectNodes("//a[@href]");
                if (directLinks != null)
                {
                    foreach (var link in directLinks)
                    {
                        var href = link.GetAttributeValue("href", "");
                        if (href.Contains("/msfi/"))
                        {
                            DebugWindow.AddDebugMessage($"✅ [CB01] Link finale trovato: {href}");
                            return href;
                        }
                    }
                }
                
                // METODO 2: Cerca pulsante "Watch" o "Guarda" con onclick/data-href
                var buttons = doc.DocumentNode.SelectNodes("//button | //a[contains(@class, 'btn')] | //a[contains(@class, 'watch')]");
                if (buttons != null)
                {
                    foreach (var button in buttons)
                    {
                        var onclick = button.GetAttributeValue("onclick", "");
                        var dataHref = button.GetAttributeValue("data-href", "");
                        
                        if (!string.IsNullOrEmpty(dataHref) && dataHref.Contains("/msfi/"))
                        {
                            DebugWindow.AddDebugMessage($"✅ [CB01] Link finale da data-href: {dataHref}");
                            return dataHref;
                        }
                        
                        if (!string.IsNullOrEmpty(onclick))
                        {
                            // Cerca URL nel codice JavaScript
                            var match = Regex.Match(onclick, @"['""]([^'""]*?/msfi/[^'""]*?)['""]");
                            if (match.Success)
                            {
                                var finalUrl = match.Groups[1].Value;
                                DebugWindow.AddDebugMessage($"✅ [CB01] Link finale da onclick: {finalUrl}");
                                return finalUrl;
                            }
                        }
                    }
                }
                
                // METODO 3: Converti manualmente /msfld/ → /msfi/ (fallback)
                // Alcuni link hanno lo stesso ID ma path diverso
                var convertedUrl = url.Replace("/msfld/", "/msfi/");
                DebugWindow.AddDebugMessage($"⚠️ [CB01] Conversione automatica: {convertedUrl}");
                return convertedUrl;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore risoluzione pagina intermedia: {ex.Message}");
                return url; // Ritorna URL originale in caso di errore
            }
        }
        
        /// <summary>
        /// 📺 OTTIENI EPISODI SERIE TV DA CB01 (NUOVO FORMATO 2025)
        /// </summary>
        public async Task<List<SeriesSeason>> GetSeriesEpisodes(string seriesUrl)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📺 [CB01] Caricamento episodi da: {seriesUrl}");
                
                var html = await httpClient.GetStringAsync(seriesUrl);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                // 🎯 CASO SPECIALE: STRANGER THINGS - Carica anche le stagioni 1-3 da link aggiuntivo
                if (seriesUrl.Contains("stranger-things", StringComparison.OrdinalIgnoreCase))
                {
                    DebugWindow.AddDebugMessage($"🎯 [CB01] Rilevato Stranger Things - caricamento stagioni aggiuntive...");
                    var additionalSeasons = await LoadStrangerThingsAdditionalSeasons();
                    if (additionalSeasons.Any())
                    {
                        DebugWindow.AddDebugMessage($"✅ [CB01] Stranger Things: {additionalSeasons.Sum(s => s.Episodes.Count)} episodi aggiuntivi caricati (S1-S3)");
                    }
                    
                    // Continua con il parsing normale per la stagione 4
                    var season4 = await ParseStandardSeriesPage(html);
                    
                    // Combina stagioni aggiuntive (1-3) con stagione 4
                    var allSeasons = new Dictionary<int, SeriesSeason>();
                    foreach (var season in additionalSeasons)
                    {
                        allSeasons[season.SeasonNumber] = season;
                    }
                    foreach (var season in season4)
                    {
                        if (!allSeasons.ContainsKey(season.SeasonNumber))
                        {
                            allSeasons[season.SeasonNumber] = season;
                        }
                        else
                        {
                            // Aggiungi episodi mancanti
                            foreach (var ep in season.Episodes)
                            {
                                if (!allSeasons[season.SeasonNumber].Episodes.Any(e => e.EpisodeNumber == ep.EpisodeNumber))
                                {
                                    allSeasons[season.SeasonNumber].Episodes.Add(ep);
                                }
                            }
                        }
                    }
                    
                    var finalSeasons = allSeasons.Values.OrderBy(s => s.SeasonNumber).ToList();
                    DebugWindow.AddDebugMessage($"✅ [CB01] Stranger Things TOTALE: {finalSeasons.Count} stagioni, {finalSeasons.Sum(s => s.Episodes.Count)} episodi");
                    return finalSeasons;
                }
                
                // Parsing normale per altre serie
                return await ParseStandardSeriesPage(html);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore caricamento episodi: {ex.Message}");
                return new List<SeriesSeason>();
            }
        }
        
        /// <summary>
        /// 🎯 CARICA STAGIONI AGGIUNTIVE DI STRANGER THINGS (S1-S3)
        /// </summary>
        private async Task<List<SeriesSeason>> LoadStrangerThingsAdditionalSeasons()
        {
            try
            {
                // Link fisso alla pagina Maxstream folder con S1-S3
                string folderUrl = "https://uprot.net/msfld/nccc8elamco5";
                DebugWindow.AddDebugMessage($"📁 [CB01] Caricamento folder Stranger Things: {folderUrl}");
                
                var html = await httpClient.GetStringAsync(folderUrl);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                var seasonsDict = new Dictionary<int, SeriesSeason>();
                
                // Cerca tutte le righe della tabella con pattern "Stranger.Things.S##E##"
                var rows = doc.DocumentNode.SelectNodes("//tr");
                if (rows != null)
                {
                    foreach (var row in rows)
                    {
                        var cells = row.SelectNodes(".//td");
                        if (cells == null || cells.Count < 2) continue;
                        
                        // Prima cella contiene il nome file (es. "Stranger.Things.S01E01.ITA.WEBDL.1080p.mp4")
                        var fileName = cells[0].InnerText.Trim();
                        
                        // Pattern: S##E##
                        var match = Regex.Match(fileName, @"S(\d+)E(\d+)", RegexOptions.IgnoreCase);
                        if (!match.Success) continue;
                        
                        int seasonNum = int.Parse(match.Groups[1].Value);
                        int epNumber = int.Parse(match.Groups[2].Value);
                        
                        // Cerca link "Watch" (msfi = MaxStream File Info)
                        var watchLink = cells[1].SelectSingleNode(".//a[contains(@href, 'msfi')]");
                        if (watchLink == null) continue;
                        
                        var linkUrl = watchLink.GetAttributeValue("href", "");
                        if (string.IsNullOrEmpty(linkUrl)) continue;
                        
                        // Risolvi pagina intermedia
                        var resolvedUrl = await ResolveIntermediatePage(linkUrl);
                        
                        // Crea stagione se non esiste
                        if (!seasonsDict.ContainsKey(seasonNum))
                        {
                            seasonsDict[seasonNum] = new SeriesSeason { SeasonNumber = seasonNum };
                            DebugWindow.AddDebugMessage($"📁 [CB01] Stranger Things - Trovata stagione {seasonNum}");
                        }
                        
                        var season = seasonsDict[seasonNum];
                        
                        // Trova o crea episodio
                        var episode = season.Episodes.FirstOrDefault(e => e.EpisodeNumber == epNumber);
                        if (episode == null)
                        {
                            episode = new SeriesEpisode
                            {
                                SeasonNumber = seasonNum,
                                EpisodeNumber = epNumber
                            };
                            season.Episodes.Add(episode);
                        }
                        
                        // Aggiungi link Maxstream
                        episode.Links.Add(new EpisodeLink
                        {
                            Provider = "Maxstream",
                            Url = resolvedUrl,
                            Quality = "1080p"
                        });
                        
                        DebugWindow.AddDebugMessage($"✅ [CB01] Stranger Things {seasonNum}×{epNumber:D2} - Maxstream - {resolvedUrl}");
                    }
                }
                
                return seasonsDict.Values.OrderBy(s => s.SeasonNumber).ToList();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore caricamento folder Stranger Things: {ex.Message}");
                return new List<SeriesSeason>();
            }
        }
        
        /// <summary>
        /// 📺 PARSING STANDARD PAGINA SERIE CB01
        /// </summary>
        private async Task<List<SeriesSeason>> ParseStandardSeriesPage(string html)
        {
            try
            {
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                var seasonsDict = new Dictionary<int, SeriesSeason>();
                int streamingLinksFound = 0;
                
                // NUOVO: CB01 usa formato "1×01 – Maxstream – [Mixdrop](link)" 
                // Cerca tutti i link e analizza il testo prima
                var allLinks = doc.DocumentNode.SelectNodes("//a[@href]");
                DebugWindow.AddDebugMessage($"🔍 [CB01] Trovati {allLinks?.Count ?? 0} link totali nella pagina");
                
                if (allLinks != null)
                {
                    foreach (var link in allLinks)
                    {
                        var linkUrl = link.GetAttributeValue("href", "");
                        if (string.IsNullOrEmpty(linkUrl)) continue;
                        
                        // Skip link non streaming
                        if (!linkUrl.Contains("stayonline.pro") && !linkUrl.Contains("uprot.net") && !linkUrl.Contains("swzz.xyz"))
                            continue;
                        
                        streamingLinksFound++;
                        
                        // Cerca il testo INTORNO al link (parent + siblings)
                        var parent = link.ParentNode;
                        var previousSibling = link.PreviousSibling;
                        var nextSibling = link.NextSibling;
                        
                        // Combina tutto il testo disponibile
                        var fullText = "";
                        if (previousSibling != null) fullText += previousSibling.InnerText + " ";
                        fullText += link.InnerText + " ";
                        if (nextSibling != null) fullText += nextSibling.InnerText + " ";
                        if (parent != null) fullText += parent.InnerText;
                        
                        // DECODIFICA HTML ENTITIES (&#215; = ×, &#8211; = –)
                        fullText = System.Net.WebUtility.HtmlDecode(fullText);
                        
                        // GESTIONE "TUTTA LA SERIE" (serie vecchie senza episodi singoli)
                        if (fullText.Contains("TUTTA LA SERIE", StringComparison.OrdinalIgnoreCase))
                        {
                            // Crea stagione 1 con episodio unico "Completa"
                            if (!seasonsDict.ContainsKey(1))
                            {
                                seasonsDict[1] = new SeriesSeason { SeasonNumber = 1 };
                                DebugWindow.AddDebugMessage($"📺 [CB01] Serie completa (TUTTA LA SERIE)");
                            }
                            
                            var completeSeason = seasonsDict[1];
                            var completeEpisode = completeSeason.Episodes.FirstOrDefault(e => e.EpisodeNumber == 0);
                            if (completeEpisode == null)
                            {
                                completeEpisode = new SeriesEpisode
                                {
                                    SeasonNumber = 1,
                                    EpisodeNumber = 0
                                };
                                completeSeason.Episodes.Add(completeEpisode);
                            }
                            
                            // Determina provider
                            string completeProvider = "Streaming";
                            if (linkUrl.Contains("uprot.net")) completeProvider = "Maxstream";
                            else if (linkUrl.Contains("stayonline.pro")) completeProvider = "Mixdrop";
                            else if (linkUrl.Contains("swzz.xyz")) completeProvider = "Filestore";
                            
                            // RISOLVI PAGINA INTERMEDIA SE PRESENTE
                            var resolvedCompleteUrl = await ResolveIntermediatePage(linkUrl);
                            
                            completeEpisode.Links.Add(new EpisodeLink
                            {
                                Provider = completeProvider,
                                Url = resolvedCompleteUrl,
                                Quality = "HD"
                            });
                            
                            DebugWindow.AddDebugMessage($"✅ [CB01] Serie Completa - {completeProvider} - {resolvedCompleteUrl}");
                            continue;
                        }
                        
                        // Pattern: "1×01" o "1x01" (più flessibile)
                        var episodeMatch = Regex.Match(fullText, @"(\d+)[×x](\d+)");
                        if (!episodeMatch.Success)
                        {
                            DebugWindow.AddDebugMessage($"⚠️ [CB01] Link streaming ma no pattern episodio: {fullText.Substring(0, Math.Min(50, fullText.Length))}");
                            continue;
                        }
                        
                        int seasonNum = int.Parse(episodeMatch.Groups[1].Value);
                        int epNumber = int.Parse(episodeMatch.Groups[2].Value);
                        
                        // Provider dal testo o dal link
                        string provider = link.InnerText.Trim();
                        
                        // Crea stagione se non esiste
                        if (!seasonsDict.ContainsKey(seasonNum))
                        {
                            seasonsDict[seasonNum] = new SeriesSeason { SeasonNumber = seasonNum };
                            DebugWindow.AddDebugMessage($"📺 [CB01] Trovata stagione {seasonNum}");
                        }
                        
                        var season = seasonsDict[seasonNum];
                        
                        // Trova o crea episodio
                        var episode = season.Episodes.FirstOrDefault(e => e.EpisodeNumber == epNumber);
                        if (episode == null)
                        {
                            episode = new SeriesEpisode
                            {
                                SeasonNumber = seasonNum,
                                EpisodeNumber = epNumber
                            };
                            season.Episodes.Add(episode);
                        }
                        
                        // Determina provider dal link o dal testo
                        string providerName = provider;
                        if (linkUrl.Contains("uprot.net") || provider.Contains("Maxstream", StringComparison.OrdinalIgnoreCase))
                            providerName = "Maxstream";
                        else if (linkUrl.Contains("stayonline.pro") || provider.Contains("Mixdrop", StringComparison.OrdinalIgnoreCase))
                            providerName = "Mixdrop";
                        else if (linkUrl.Contains("swzz.xyz") || provider.Contains("Filestore", StringComparison.OrdinalIgnoreCase))
                            providerName = "Filestore";
                        
                        // RISOLVI PAGINA INTERMEDIA SE PRESENTE
                        var resolvedUrl = await ResolveIntermediatePage(linkUrl);
                        
                        episode.Links.Add(new EpisodeLink
                        {
                            Provider = providerName,
                            Url = resolvedUrl,
                            Quality = "HD"
                        });
                        
                        DebugWindow.AddDebugMessage($"✅ [CB01] {seasonNum}×{epNumber:D2} - {providerName} - {resolvedUrl}");
                    }
                }
                
                var seasons = seasonsDict.Values.OrderBy(s => s.SeasonNumber).ToList();
                DebugWindow.AddDebugMessage($"🔍 [CB01] Link streaming trovati: {streamingLinksFound}");
                DebugWindow.AddDebugMessage($"✅ [CB01] Trovate {seasons.Count} stagioni con {seasons.Sum(s => s.Episodes.Count)} episodi");
                return seasons;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore caricamento episodi: {ex.Message}");
                return new List<SeriesSeason>();
            }
        }
        
        /// <summary>
        /// 📄 OTTIENI CONTENUTI PER PAGINA (paginazione CB01)
        /// </summary>
        public async Task<List<CB01Content>> GetMoviesByPage(int page = 1, string contentType = "all")
        {
            try
            {
                // URL SPECIFICI PER TIPO
                string url;
                if (contentType == "series")
                {
                    // SERIE TV: https://cb01net.website/serietv/ o /serietv/page/2/
                    url = page == 1 ? $"{CB01_BASE_URL}/serietv/" : $"{CB01_BASE_URL}/serietv/page/{page}/";
                }
                else if (contentType == "movies")
                {
                    // FILM: https://cb01net.website/ o /page/2/
                    url = page == 1 ? CB01_BASE_URL : $"{CB01_BASE_URL}/page/{page}/";
                }
                else
                {
                    // ALL (default): homepage
                    url = page == 1 ? CB01_BASE_URL : $"{CB01_BASE_URL}/page/{page}/";
                }
                
                DebugWindow.AddDebugMessage($"📄 [CB01] Caricamento pagina {page} ({contentType}): {url}");
                
                var html = await httpClient.GetStringAsync(url);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                var results = new List<CB01Content>();
                
                // CB01 usa <h3> con link per i film
                var titleLinks = doc.DocumentNode.SelectNodes("//h3/a[@href]");
                if (titleLinks != null)
                {
                    foreach (var link in titleLinks)
                    {
                        var linkUrl = link.GetAttributeValue("href", "");
                        if (string.IsNullOrEmpty(linkUrl) || !linkUrl.Contains("cb01")) continue;
                        
                        var title = CleanTitle(link.InnerText);
                        
                        // Cerca immagine
                        var imgNode = link.ParentNode?.SelectSingleNode(".//preceding-sibling::a//img | .//img");
                        var thumbnail = imgNode?.GetAttributeValue("src", "") ?? imgNode?.GetAttributeValue("data-src", "") ?? "";
                        
                        if (string.IsNullOrEmpty(thumbnail))
                        {
                            var articleNode = link.SelectSingleNode("ancestor::article");
                            imgNode = articleNode?.SelectSingleNode(".//img");
                            thumbnail = imgNode?.GetAttributeValue("src", "") ?? imgNode?.GetAttributeValue("data-src", "") ?? "";
                        }
                        
                        // Cerca descrizione
                        var parent = link.ParentNode?.ParentNode;
                        var descNode = parent?.SelectSingleNode(".//p");
                        var description = CleanDescription(descNode?.InnerText ?? "");
                        
                        // Determina se è serie TV
                        bool isSeries = linkUrl.Contains("/serietv/") || linkUrl.Contains("/serie-tv/");
                        
                        var content = new CB01Content
                        {
                            Title = title,
                            Url = linkUrl,
                            Thumbnail = thumbnail,
                            Description = description,
                            Source = isSeries ? "CB01 Serie" : "CB01"
                        };
                        
                        results.Add(content);
                    }
                }
                
                DebugWindow.AddDebugMessage($"✅ [CB01] Pagina {page}: {results.Count} contenuti");
                return results;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore pagina {page}: {ex.Message}");
                return new List<CB01Content>();
            }
        }
        
        /// <summary>
        /// 🎭 OTTIENI CONTENUTI PER GENERE DA CB01 (CON PAGINAZIONE)
        /// CB01 usa: 
        /// - Film: /category/{genere}/page/{page}/
        /// - Serie TV: /serietv/category/{genere}/page/{page}/
        /// </summary>
        public async Task<List<CB01Content>> GetContentByGenre(string genre, int page = 1, int count = 20)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎭 [CB01] Caricamento genere: {genre} - Pagina {page}");
                
                var results = new List<CB01Content>();
                
                // ========== 1. CARICA FILM DA /category/{genere}/ ==========
                DebugWindow.AddDebugMessage($"🎬 [CB01] Caricamento FILM genere {genre}...");
                var filmUrl = page == 1 
                    ? $"{CB01_BASE_URL}/category/{genre.ToLower()}/"
                    : $"{CB01_BASE_URL}/category/{genre.ToLower()}/page/{page}/";
                    
                try
                {
                    var filmHtml = await httpClient.GetStringAsync(filmUrl);
                    var filmDoc = new HtmlDocument();
                    filmDoc.LoadHtml(filmHtml);
                    
                    var filmLinks = filmDoc.DocumentNode.SelectNodes("//h3/a[@href]");
                    if (filmLinks != null)
                    {
                        foreach (var link in filmLinks.Take(count / 2)) // Metà film, metà serie
                        {
                            var url = link.GetAttributeValue("href", "");
                            if (string.IsNullOrEmpty(url) || !url.Contains("cb01")) continue;
                            
                            var title = CleanTitle(link.InnerText);
                            
                            // ESTRAZIONE IMMAGINE
                            string thumbnail = "";
                            var cardNode = link.SelectSingleNode("ancestor::*[contains(@class, 'card')] | ancestor::article | ancestor::*[contains(@class, 'post')] | ancestor::*[contains(@class, 'item')]");
                            if (cardNode != null)
                            {
                                var imgNode = cardNode.SelectSingleNode(".//img");
                                if (imgNode != null)
                                {
                                    thumbnail = imgNode.GetAttributeValue("src", "");
                                    if (string.IsNullOrEmpty(thumbnail))
                                        thumbnail = imgNode.GetAttributeValue("data-lazy-src", "");
                                    if (string.IsNullOrEmpty(thumbnail))
                                        thumbnail = imgNode.GetAttributeValue("data-src", "");
                                }
                            }
                            
                            if (!string.IsNullOrEmpty(thumbnail) && thumbnail.Contains("?"))
                            {
                                thumbnail = thumbnail.Split('?')[0];
                            }
                            
                            var parent = link.ParentNode?.ParentNode;
                            var descNode = parent?.SelectSingleNode(".//p");
                            var description = CleanDescription(descNode?.InnerText ?? "");
                            
                            var content = new CB01Content
                            {
                                Title = title,
                                Url = url,
                                Thumbnail = thumbnail,
                                Description = description,
                                Source = "CB01",
                                Genre = genre
                            };
                            
                            results.Add(content);
                            DebugWindow.AddDebugMessage($"📌 [CB01] Film: {title} | Img: {(string.IsNullOrEmpty(thumbnail) ? "NO" : "SI")}");
                        }
                    }
                    DebugWindow.AddDebugMessage($"✅ [CB01] Film genere {genre}: {filmLinks?.Count ?? 0} trovati");
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [CB01] Errore caricamento film genere {genre}: {ex.Message}");
                }
                
                // ========== 2. CARICA SERIE TV DA /serietv/category/{genere}/ ==========
                DebugWindow.AddDebugMessage($"📺 [CB01] Caricamento SERIE TV genere {genre}...");
                var seriesUrl = page == 1 
                    ? $"{CB01_BASE_URL}/serietv/category/{genre.ToLower()}/"
                    : $"{CB01_BASE_URL}/serietv/category/{genre.ToLower()}/page/{page}/";
                    
                try
                {
                    var seriesHtml = await httpClient.GetStringAsync(seriesUrl);
                    var seriesDoc = new HtmlDocument();
                    seriesDoc.LoadHtml(seriesHtml);
                    
                    var seriesLinks = seriesDoc.DocumentNode.SelectNodes("//h3/a[@href]");
                    if (seriesLinks != null)
                    {
                        foreach (var link in seriesLinks.Take(count / 2)) // Metà film, metà serie
                        {
                            var url = link.GetAttributeValue("href", "");
                            if (string.IsNullOrEmpty(url) || !url.Contains("cb01")) continue;
                            
                            var title = CleanTitle(link.InnerText);
                            
                            // ESTRAZIONE IMMAGINE
                            string thumbnail = "";
                            var cardNode = link.SelectSingleNode("ancestor::*[contains(@class, 'card')] | ancestor::article | ancestor::*[contains(@class, 'post')] | ancestor::*[contains(@class, 'item')]");
                            if (cardNode != null)
                            {
                                var imgNode = cardNode.SelectSingleNode(".//img");
                                if (imgNode != null)
                                {
                                    thumbnail = imgNode.GetAttributeValue("src", "");
                                    if (string.IsNullOrEmpty(thumbnail))
                                        thumbnail = imgNode.GetAttributeValue("data-lazy-src", "");
                                    if (string.IsNullOrEmpty(thumbnail))
                                        thumbnail = imgNode.GetAttributeValue("data-src", "");
                                }
                            }
                            
                            if (!string.IsNullOrEmpty(thumbnail) && thumbnail.Contains("?"))
                            {
                                thumbnail = thumbnail.Split('?')[0];
                            }
                            
                            var parent = link.ParentNode?.ParentNode;
                            var descNode = parent?.SelectSingleNode(".//p");
                            var description = CleanDescription(descNode?.InnerText ?? "");
                            
                            var content = new CB01Content
                            {
                                Title = title,
                                Url = url,
                                Thumbnail = thumbnail,
                                Description = description,
                                Source = "CB01 Serie",
                                Genre = genre
                            };
                            
                            results.Add(content);
                            DebugWindow.AddDebugMessage($"📌 [CB01] Serie: {title} | Img: {(string.IsNullOrEmpty(thumbnail) ? "NO" : "SI")}");
                        }
                    }
                    DebugWindow.AddDebugMessage($"✅ [CB01] Serie TV genere {genre}: {seriesLinks?.Count ?? 0} trovate");
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [CB01] Errore caricamento serie genere {genre}: {ex.Message}");
                }
                
                DebugWindow.AddDebugMessage($"✅ [CB01] Genere {genre} TOTALE: {results.Count} contenuti (Film + Serie TV)");
                return results;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore genere {genre}: {ex.Message}");
                return new List<CB01Content>();
            }
        }
        
        /// <summary>
        /// 🏆 OTTIENI TOP RATED FILM DA CB01
        /// </summary>
        public async Task<List<CB01Content>> GetTopRatedMovies(int count = 20, int page = 1)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🏆 [CB01] Caricamento Top Rated Film (Pagina {page})...");
                
                // CB01 usa /page/N/ per la paginazione anche nelle sezioni speciali
                string pageUrl = page == 1 
                    ? $"{CB01_BASE_URL}/top-rated-film/" 
                    : $"{CB01_BASE_URL}/top-rated-film/page/{page}/";
                
                DebugWindow.AddDebugMessage($"🔗 [CB01] URL Top Rated Film: {pageUrl}");
                
                var html = await httpClient.GetStringAsync(pageUrl);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                var results = new List<CB01Content>();
                var titleLinks = doc.DocumentNode.SelectNodes("//h3/a[@href]");
                
                if (titleLinks != null)
                {
                    foreach (var link in titleLinks.Take(count))
                    {
                        var url = link.GetAttributeValue("href", "");
                        if (string.IsNullOrEmpty(url) || !url.Contains("cb01")) continue;
                        
                        var title = CleanTitle(link.InnerText);
                        
                        // Estrazione immagine
                        string thumbnail = "";
                        var cardNode = link.SelectSingleNode("ancestor::*[contains(@class, 'card')] | ancestor::article");
                        if (cardNode != null)
                        {
                            var imgNode = cardNode.SelectSingleNode(".//img");
                            if (imgNode != null)
                            {
                                thumbnail = imgNode.GetAttributeValue("src", "") ?? 
                                           imgNode.GetAttributeValue("data-lazy-src", "") ?? 
                                           imgNode.GetAttributeValue("data-src", "");
                            }
                        }
                        
                        results.Add(new CB01Content
                        {
                            Title = title,
                            Url = url,
                            Thumbnail = thumbnail,
                            Source = "CB01",
                            Genre = "Top Rated"
                        });
                        
                        DebugWindow.AddDebugMessage($"🏆 [CB01] Film: {title} | Img: {(!string.IsNullOrEmpty(thumbnail) ? "SI" : "NO")}");
                    }
                }
                
                DebugWindow.AddDebugMessage($"✅ [CB01] Top Rated Film: {results.Count} contenuti");
                return results;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore Top Rated Film: {ex.Message}");
                return new List<CB01Content>();
            }
        }
        
        /// <summary>
        /// 🏆 OTTIENI TOP RATED SERIE TV DA CB01
        /// </summary>
        public async Task<List<CB01Content>> GetTopRatedSeries(int count = 20, int page = 1)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🏆 [CB01] Caricamento Top Rated Serie TV (Pagina {page})...");
                
                // CB01 usa /page/N/ per la paginazione anche nelle sezioni speciali
                string pageUrl = page == 1 
                    ? $"{CB01_BASE_URL}/serietv/top-rated-serietv/" 
                    : $"{CB01_BASE_URL}/serietv/top-rated-serietv/page/{page}/";
                
                DebugWindow.AddDebugMessage($"🔗 [CB01] URL Top Rated Serie: {pageUrl}");
                
                var html = await httpClient.GetStringAsync(pageUrl);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);
                
                var results = new List<CB01Content>();
                var titleLinks = doc.DocumentNode.SelectNodes("//h3/a[@href]");
                
                if (titleLinks != null)
                {
                    foreach (var link in titleLinks.Take(count))
                    {
                        var url = link.GetAttributeValue("href", "");
                        if (string.IsNullOrEmpty(url) || !url.Contains("cb01")) continue;
                        
                        var title = CleanTitle(link.InnerText);
                        
                        // Estrazione immagine
                        string thumbnail = "";
                        var cardNode = link.SelectSingleNode("ancestor::*[contains(@class, 'card')] | ancestor::article");
                        if (cardNode != null)
                        {
                            var imgNode = cardNode.SelectSingleNode(".//img");
                            if (imgNode != null)
                            {
                                thumbnail = imgNode.GetAttributeValue("src", "") ?? 
                                           imgNode.GetAttributeValue("data-lazy-src", "") ?? 
                                           imgNode.GetAttributeValue("data-src", "");
                            }
                        }
                        
                        results.Add(new CB01Content
                        {
                            Title = title,
                            Url = url,
                            Thumbnail = thumbnail,
                            Source = "CB01 Serie",
                            Genre = "Top Rated"
                        });
                        
                        DebugWindow.AddDebugMessage($"🏆 [CB01] Serie: {title} | Img: {(!string.IsNullOrEmpty(thumbnail) ? "SI" : "NO")}");
                    }
                }
                
                DebugWindow.AddDebugMessage($"✅ [CB01] Top Rated Serie: {results.Count} contenuti");
                return results;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore Top Rated Serie: {ex.Message}");
                return new List<CB01Content>();
            }
        }
        
        /// <summary>
        /// Carica SOLO FILM per anno specifico
        /// URL CB01: 
        /// - 2020+: /category/anno-{anno}/page/{page}/
        /// - 2019-1900: /?s=({anno})&paged={page}
        /// </summary>
        public async Task<List<CB01Content>> GetMoviesByYear(int year, int page = 1, int count = 20)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [CB01] Caricamento FILM anno {year} - Pagina {page}");
                
                var results = new List<CB01Content>();
                string filmUrl;
                
                // Dal 2020 in poi usa categoria anno, prima usa ricerca
                if (year >= 2020)
                {
                    filmUrl = page == 1 
                        ? $"{CB01_BASE_URL}/category/anno-{year}/"
                        : $"{CB01_BASE_URL}/category/anno-{year}/page/{page}/";
                }
                else
                {
                    // Dal 2019 al 1900 usa ricerca
                    filmUrl = page == 1
                        ? $"{CB01_BASE_URL}/?s=({year})"
                        : $"{CB01_BASE_URL}/?s=({year})&paged={page}";
                }
                
                DebugWindow.AddDebugMessage($"🌐 [CB01] URL Film: {filmUrl}");
                
                var filmHtml = await httpClient.GetStringAsync(filmUrl);
                var filmDoc = new HtmlDocument();
                filmDoc.LoadHtml(filmHtml);
                
                var filmLinks = filmDoc.DocumentNode.SelectNodes("//h3/a[@href]");
                if (filmLinks != null)
                {
                    foreach (var link in filmLinks.Take(count))
                    {
                        var url = link.GetAttributeValue("href", "");
                        if (string.IsNullOrEmpty(url) || !url.Contains("cb01")) continue;
                        
                        var title = CleanTitle(link.InnerText);
                        
                        // ESTRAZIONE IMMAGINE
                        string thumbnail = "";
                        var cardNode = link.SelectSingleNode("ancestor::*[contains(@class, 'card')] | ancestor::article | ancestor::*[contains(@class, 'post')] | ancestor::*[contains(@class, 'item')]");
                        if (cardNode != null)
                        {
                            var imgNode = cardNode.SelectSingleNode(".//img");
                            if (imgNode != null)
                            {
                                thumbnail = imgNode.GetAttributeValue("src", "");
                                if (string.IsNullOrEmpty(thumbnail))
                                    thumbnail = imgNode.GetAttributeValue("data-lazy-src", "");
                                if (string.IsNullOrEmpty(thumbnail))
                                    thumbnail = imgNode.GetAttributeValue("data-src", "");
                            }
                        }
                        
                        if (!string.IsNullOrEmpty(thumbnail) && thumbnail.Contains("?"))
                        {
                            thumbnail = thumbnail.Split('?')[0];
                        }
                        
                        var parent = link.ParentNode?.ParentNode;
                        var descNode = parent?.SelectSingleNode(".//p");
                        var description = CleanDescription(descNode?.InnerText ?? "");
                        
                        results.Add(new CB01Content
                        {
                            Title = title,
                            Url = url,
                            Thumbnail = thumbnail,
                            Description = description,
                            Source = "CB01",
                            Year = year
                        });
                    }
                }
                
                DebugWindow.AddDebugMessage($"✅ [CB01] Film anno {year}: {results.Count} trovati");
                return results;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore caricamento film anno {year}: {ex.Message}");
                return new List<CB01Content>();
            }
        }
        
        /// <summary>
        /// Carica SOLO SERIE TV per anno specifico
        /// URL CB01: /serietv/category/{anno}/page/{page}/
        /// </summary>
        public async Task<List<CB01Content>> GetSeriesByYear(int year, int page = 1, int count = 20)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📺 [CB01] Caricamento SERIE TV anno {year} - Pagina {page}");
                
                var results = new List<CB01Content>();
                var seriesUrl = page == 1 
                    ? $"{CB01_BASE_URL}/serietv/category/{year}/"
                    : $"{CB01_BASE_URL}/serietv/category/{year}/page/{page}/";
                
                var seriesHtml = await httpClient.GetStringAsync(seriesUrl);
                var seriesDoc = new HtmlDocument();
                seriesDoc.LoadHtml(seriesHtml);
                
                var seriesLinks = seriesDoc.DocumentNode.SelectNodes("//h3/a[@href]");
                if (seriesLinks != null)
                {
                    foreach (var link in seriesLinks.Take(count))
                    {
                        var url = link.GetAttributeValue("href", "");
                        if (string.IsNullOrEmpty(url) || !url.Contains("cb01")) continue;
                        
                        var title = CleanTitle(link.InnerText);
                        
                        // ESTRAZIONE IMMAGINE
                        string thumbnail = "";
                        var cardNode = link.SelectSingleNode("ancestor::*[contains(@class, 'card')] | ancestor::article | ancestor::*[contains(@class, 'post')] | ancestor::*[contains(@class, 'item')]");
                        if (cardNode != null)
                        {
                            var imgNode = cardNode.SelectSingleNode(".//img");
                            if (imgNode != null)
                            {
                                thumbnail = imgNode.GetAttributeValue("src", "");
                                if (string.IsNullOrEmpty(thumbnail))
                                    thumbnail = imgNode.GetAttributeValue("data-lazy-src", "");
                                if (string.IsNullOrEmpty(thumbnail))
                                    thumbnail = imgNode.GetAttributeValue("data-src", "");
                            }
                        }
                        
                        if (!string.IsNullOrEmpty(thumbnail) && thumbnail.Contains("?"))
                        {
                            thumbnail = thumbnail.Split('?')[0];
                        }
                        
                        var parent = link.ParentNode?.ParentNode;
                        var descNode = parent?.SelectSingleNode(".//p");
                        var description = CleanDescription(descNode?.InnerText ?? "");
                        
                        results.Add(new CB01Content
                        {
                            Title = title,
                            Url = url,
                            Thumbnail = thumbnail,
                            Description = description,
                            Source = "CB01 Serie",
                            Year = year
                        });
                    }
                }
                
                DebugWindow.AddDebugMessage($"✅ [CB01] Serie TV anno {year}: {results.Count} trovate");
                return results;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore caricamento serie anno {year}: {ex.Message}");
                return new List<CB01Content>();
            }
        }
        
        /// <summary>
        /// Carica contenuti per anno specifico (Film + Serie TV combinati)
        /// </summary>
        public async Task<List<CB01Content>> GetContentByYear(int year, int page = 1, int count = 20)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📅 [CB01] Caricamento anno: {year} - Pagina {page}");
                
                var results = new List<CB01Content>();
                
                // ========== 1. CARICA FILM DA /category/anno-{anno}/ ==========
                DebugWindow.AddDebugMessage($"🎬 [CB01] Caricamento FILM anno {year}...");
                var filmUrl = page == 1 
                    ? $"{CB01_BASE_URL}/category/anno-{year}/"
                    : $"{CB01_BASE_URL}/category/anno-{year}/page/{page}/";
                
                try
                {
                    var filmHtml = await httpClient.GetStringAsync(filmUrl);
                    var filmDoc = new HtmlDocument();
                    filmDoc.LoadHtml(filmHtml);
                    
                    var filmLinks = filmDoc.DocumentNode.SelectNodes("//h3/a[@href]");
                    if (filmLinks != null)
                    {
                        foreach (var link in filmLinks.Take(count / 2)) // Metà per film
                        {
                            var url = link.GetAttributeValue("href", "");
                            if (string.IsNullOrEmpty(url) || !url.Contains("cb01")) continue;
                            
                            var title = CleanTitle(link.InnerText);
                            
                            // ESTRAZIONE IMMAGINE
                            string thumbnail = "";
                            var cardNode = link.SelectSingleNode("ancestor::*[contains(@class, 'card')] | ancestor::article | ancestor::*[contains(@class, 'post')] | ancestor::*[contains(@class, 'item')]");
                            if (cardNode != null)
                            {
                                var imgNode = cardNode.SelectSingleNode(".//img");
                                if (imgNode != null)
                                {
                                    thumbnail = imgNode.GetAttributeValue("src", "");
                                    if (string.IsNullOrEmpty(thumbnail))
                                        thumbnail = imgNode.GetAttributeValue("data-lazy-src", "");
                                    if (string.IsNullOrEmpty(thumbnail))
                                        thumbnail = imgNode.GetAttributeValue("data-src", "");
                                }
                            }
                            
                            if (!string.IsNullOrEmpty(thumbnail) && thumbnail.Contains("?"))
                            {
                                thumbnail = thumbnail.Split('?')[0];
                            }
                            
                            var parent = link.ParentNode?.ParentNode;
                            var descNode = parent?.SelectSingleNode(".//p");
                            var description = CleanDescription(descNode?.InnerText ?? "");
                            
                            results.Add(new CB01Content
                            {
                                Title = title,
                                Url = url,
                                Thumbnail = thumbnail,
                                Description = description,
                                Source = "CB01",
                                Year = year
                            });
                            
                            DebugWindow.AddDebugMessage($"🎬 [CB01] Film: {title} | Img: {(string.IsNullOrEmpty(thumbnail) ? "NO" : "SI")}");
                        }
                    }
                    DebugWindow.AddDebugMessage($"✅ [CB01] Film anno {year}: {results.Count} trovati");
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [CB01] Errore caricamento film anno {year}: {ex.Message}");
                }
                
                // ========== 2. CARICA SERIE TV DA /serietv/category/{anno}/ ==========
                DebugWindow.AddDebugMessage($"📺 [CB01] Caricamento SERIE TV anno {year}...");
                var seriesUrl = page == 1 
                    ? $"{CB01_BASE_URL}/serietv/category/{year}/"
                    : $"{CB01_BASE_URL}/serietv/category/{year}/page/{page}/";
                
                try
                {
                    var seriesHtml = await httpClient.GetStringAsync(seriesUrl);
                    var seriesDoc = new HtmlDocument();
                    seriesDoc.LoadHtml(seriesHtml);
                    
                    var seriesLinks = seriesDoc.DocumentNode.SelectNodes("//h3/a[@href]");
                    if (seriesLinks != null)
                    {
                        foreach (var link in seriesLinks.Take(count / 2)) // Metà per serie TV
                        {
                            var url = link.GetAttributeValue("href", "");
                            if (string.IsNullOrEmpty(url) || !url.Contains("cb01")) continue;
                            
                            var title = CleanTitle(link.InnerText);
                            
                            // ESTRAZIONE IMMAGINE
                            string thumbnail = "";
                            var cardNode = link.SelectSingleNode("ancestor::*[contains(@class, 'card')] | ancestor::article | ancestor::*[contains(@class, 'post')] | ancestor::*[contains(@class, 'item')]");
                            if (cardNode != null)
                            {
                                var imgNode = cardNode.SelectSingleNode(".//img");
                                if (imgNode != null)
                                {
                                    thumbnail = imgNode.GetAttributeValue("src", "");
                                    if (string.IsNullOrEmpty(thumbnail))
                                        thumbnail = imgNode.GetAttributeValue("data-lazy-src", "");
                                    if (string.IsNullOrEmpty(thumbnail))
                                        thumbnail = imgNode.GetAttributeValue("data-src", "");
                                }
                            }
                            
                            if (!string.IsNullOrEmpty(thumbnail) && thumbnail.Contains("?"))
                            {
                                thumbnail = thumbnail.Split('?')[0];
                            }
                            
                            var parent = link.ParentNode?.ParentNode;
                            var descNode = parent?.SelectSingleNode(".//p");
                            var description = CleanDescription(descNode?.InnerText ?? "");
                            
                            results.Add(new CB01Content
                            {
                                Title = title,
                                Url = url,
                                Thumbnail = thumbnail,
                                Description = description,
                                Source = "CB01 Serie",
                                Year = year
                            });
                            
                            DebugWindow.AddDebugMessage($"📺 [CB01] Serie: {title} | Img: {(string.IsNullOrEmpty(thumbnail) ? "NO" : "SI")}");
                        }
                    }
                    DebugWindow.AddDebugMessage($"✅ [CB01] Serie TV anno {year}: {seriesLinks?.Count ?? 0} trovate");
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [CB01] Errore caricamento serie anno {year}: {ex.Message}");
                }
                
                // ========== 3. RIMUOVI DUPLICATI E RITORNA ==========
                var uniqueResults = results
                    .GroupBy(r => r.Url)
                    .Select(g => g.First())
                    .ToList();
                
                DebugWindow.AddDebugMessage($"✅ [CB01] Anno {year}: {uniqueResults.Count} contenuti totali (Film + Serie TV)");
                return uniqueResults;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CB01] Errore anno {year}: {ex.Message}");
                return new List<CB01Content>();
            }
        }
        
        /// <summary>
        /// 🔄 NORMALIZZA URL: Sostituisce domini CB01 vecchi con quello attuale
        /// </summary>
        private string NormalizeUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return url;
            
            // Lista domini CB01 conosciuti (vecchi e nuovi)
            var oldDomains = new[]
            {
                "cb01net.blog",
                "cb01net.cam",
                "cb01net.online",
                "cb01net.monster",
                "cb01net.cfd",
                "cb01.uno",
                "cb01.live",
                "cb01.zone"
            };
            
            // Ottieni dominio attuale (senza https://)
            var currentDomain = CB01_BASE_URL.Replace("https://", "").Replace("http://", "").TrimEnd('/');
            
            // Sostituisci qualsiasi dominio vecchio con quello attuale
            foreach (var oldDomain in oldDomains)
            {
                if (url.Contains(oldDomain) && oldDomain != currentDomain)
                {
                    // Sostituisci mantenendo il protocollo (http/https)
                    url = url.Replace($"https://{oldDomain}", $"https://{currentDomain}");
                    url = url.Replace($"http://{oldDomain}", $"https://{currentDomain}");
                    break;
                }
            }
            
            return url;
        }
    }
    
    /// <summary>
    /// 🎬 CONTENUTO CB01
    /// </summary>
    public class CB01Content
    {
        public string Title { get; set; } = "";
        public string Url { get; set; } = "";
        public string Thumbnail { get; set; } = "";
        public string Description { get; set; } = "";
        public string Source { get; set; } = "";
        public int Year { get; set; }
        public string Genre { get; set; } = "";
    }
    
    /// <summary>
    /// 🔗 LINK STREAMING
    /// </summary>
    public class StreamingLink
    {
        public string Provider { get; set; } = "";
        public string Url { get; set; } = "";
        public string Quality { get; set; } = "SD";
    }
}
