using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SKYEmulator
{
    /// <summary>
    /// 🎬 HYBRID CONTENT MANAGER - FUSIONE TMDb (immagini) + CB01 (streaming)
    /// </summary>
    public class HybridContentManager
    {
        private readonly TMDbManager tmdbManager;
        private readonly CB01Scraper cb01Scraper;

        public HybridContentManager()
        {
            tmdbManager = new TMDbManager();
            cb01Scraper = new CB01Scraper();
        }

        /// <summary>
        /// 🔥 OTTIENI CONTENUTI IBRIDI PER CATEGORIA (CB01 base + TMDb immagini HD)
        /// </summary>
        public async Task<List<HybridContent>> GetHybridContentByCategory(string category, int count = 50)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🔥 [Hybrid] Caricamento {category}: {count} contenuti...");
                
                // 1. CARICA DA CB01 in base alla categoria
                List<CB01Content> cb01Content;
                string contentType;
                
                switch (category.ToLower())
                {
                    case "series":
                    case "serie":
                        cb01Content = await cb01Scraper.GetLatestSeries(count);
                        contentType = "tv";
                        DebugWindow.AddDebugMessage($"✅ [Hybrid] CB01: {cb01Content.Count} serie TV");
                        break;
                    case "movies":
                    case "film":
                        cb01Content = await cb01Scraper.GetLatestMovies(count);
                        contentType = "movie";
                        DebugWindow.AddDebugMessage($"✅ [Hybrid] CB01: {cb01Content.Count} film");
                        break;
                    default: // Home = mix (CON FALLBACK ALTADEFINIZIONE!)
                        var movies = await cb01Scraper.GetLatestMovies(30);
                        var series = await cb01Scraper.GetLatestSeries(50); // Aumentato per "Ultime Serie"
                        
                        DebugWindow.AddDebugMessage($"📊 [Hybrid] CB01 Film: {movies.Count}, Serie: {series.Count}");
                        
                        // FALLBACK 1: Se CB01 non ha serie, usa AltaDefinizione
                        if (series.Count == 0)
                        {
                            DebugWindow.AddDebugMessage($"⚠️ [Hybrid] CB01 senza serie, tentativo AltaDefinizione...");
                            
                            try
                            {
                                var altaDefScraper = new AltaDefinizioneScraper();
                                
                                // Cerca serie popolari su AltaDefinizione
                                var altaDefSeries = await altaDefScraper.SearchMovies("serie tv");
                                
                                // Converti in CB01Content
                                series = altaDefSeries.Take(30).Select(a => new CB01Content
                                {
                                    Title = a.Title,
                                    Url = a.Url,
                                    Thumbnail = a.Thumbnail,
                                    Description = a.Description,
                                    Source = "AltaDef Serie"
                                }).ToList();
                                
                                DebugWindow.AddDebugMessage($"✅ [Hybrid] AltaDefinizione: {series.Count} serie trovate");
                            }
                            catch (Exception ex)
                            {
                                DebugWindow.AddDebugMessage($"❌ [Hybrid] Errore AltaDefinizione: {ex.Message}");
                            }
                        }
                        
                        // FALLBACK 2: Se ancora nessuna serie, usa EuroStreaming
                        if (series.Count == 0)
                        {
                            DebugWindow.AddDebugMessage($"⚠️ [Hybrid] AltaDef fallito, tentativo EuroStreaming...");
                            
                            try
                            {
                                var euroScraper = new EuroStreamingScraper();
                                
                                // Carica serie dalla home di EuroStreaming
                                var euroSeries = await euroScraper.LoadSeriesFromHome(30);
                                
                                // Converti in CB01Content
                                series = euroSeries.Select(e => new CB01Content
                                {
                                    Title = e.Title,
                                    Url = e.Url,
                                    Thumbnail = e.Thumbnail,
                                    Description = e.Description,
                                    Source = "EuroStreaming"
                                }).ToList();
                                
                                DebugWindow.AddDebugMessage($"✅ [Hybrid] EuroStreaming: {series.Count} serie trovate");
                            }
                            catch (Exception ex)
                            {
                                DebugWindow.AddDebugMessage($"❌ [Hybrid] Errore EuroStreaming: {ex.Message}");
                            }
                        }
                        
                        cb01Content = movies.Concat(series).ToList();
                        contentType = "mixed";
                        DebugWindow.AddDebugMessage($"✅ [Hybrid] TOTALE: {cb01Content.Count} contenuti (Film: {movies.Count}, Serie: {series.Count})");
                        break;
                }
                
                var hybridResults = new List<HybridContent>();
                
                // 2. Per ogni contenuto CB01, cerca immagini HD su TMDb
                foreach (var cb01 in cb01Content.Take(count))
                {
                    try
                    {
                        // DEBUG: Log thumbnail CB01
                        if (!string.IsNullOrEmpty(cb01.Thumbnail))
                        {
                            DebugWindow.AddDebugMessage($"✅ [CB01→Hybrid] {cb01.Title.Substring(0, Math.Min(40, cb01.Title.Length))} ha thumbnail CB01");
                        }
                        else
                        {
                            DebugWindow.AddDebugMessage($"⚠️ [CB01→Hybrid] {cb01.Title.Substring(0, Math.Min(40, cb01.Title.Length))} SENZA thumbnail CB01");
                        }
                        
                        // Pulisci titolo CB01 per ricerca TMDb (SUPER PULIZIA!)
                        var cleanTitle = cb01.Title;
                        
                        // Decodifica HTML PRIMA di tutto
                        cleanTitle = System.Net.WebUtility.HtmlDecode(cleanTitle);
                        
                        // ESTRAI ANNO PRIMA DI RIMUOVERE PARENTESI (es. "IT (2017)" → anno = "2017")
                        string extractedYear = "";
                        var yearMatch = System.Text.RegularExpressions.Regex.Match(cleanTitle, @"\((\d{4})\)");
                        if (yearMatch.Success)
                        {
                            extractedYear = yearMatch.Groups[1].Value;
                        }
                        
                        // Rimuovi info episodi: "3×03", "1×05", "Stagione 4", etc.
                        cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*\d+[×x]\d+.*$", "").Trim();
                        cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*Stagione\s+\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                        cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*COMPLETA.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                        
                        // Rimuovi parentesi e quadre
                        cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*\(.*?\)\s*", "").Trim();
                        cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*\[.*?\]\s*", "").Trim();
                        
                        // Rimuovi trattini finali
                        cleanTitle = cleanTitle.TrimEnd('-', '–', ' ');
                        
                        // Determina se è serie TV per ricerca mirata
                        bool isSeries = cb01.Source.Contains("Serie") || cb01.Source.Contains("AltaDef");
                        
                        // AGGIUNGI ANNO ALLA RICERCA SE DISPONIBILE (migliora accuratezza per titoli corti come "IT")
                        string searchQuery = cleanTitle;
                        if (!string.IsNullOrEmpty(extractedYear))
                        {
                            searchQuery = $"{cleanTitle} {extractedYear}";
                            DebugWindow.AddDebugMessage($"🔍 [Hybrid] Ricerca TMDb con anno: '{searchQuery}'");
                        }
                        
                        // Cerca su TMDb per immagini HD (con tipo specifico per serie)
                        var tmdbResults = await tmdbManager.SearchMultiContent(searchQuery);
                        
                        // Per serie TV, preferisci risultati TV CON IMMAGINI
                        TMDbContent? tmdbMatch;
                        if (isSeries)
                        {
                            // Cerca prima risultati "Serie TV" CON POSTER, poi qualsiasi altro CON POSTER
                            tmdbMatch = tmdbResults.FirstOrDefault(r => r.ContentType.Contains("Serie") && !string.IsNullOrEmpty(r.PosterPath))
                                       ?? tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath))
                                       ?? tmdbResults.FirstOrDefault();
                            
                            if (tmdbMatch != null)
                            {
                                DebugWindow.AddDebugMessage($"🔍 [Hybrid] Serie TV: {cleanTitle} → TMDb: {tmdbMatch.ContentType} | Poster: {(!string.IsNullOrEmpty(tmdbMatch.PosterPath) ? "SI" : "NO")}");
                            }
                            else
                            {
                                DebugWindow.AddDebugMessage($"⚠️ [Hybrid] Serie TV: {cleanTitle} → Nessun risultato TMDb");
                            }
                        }
                        else
                        {
                            // Per film, preferisci risultati CON POSTER
                            tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath))
                                       ?? tmdbResults.FirstOrDefault();
                            
                            if (tmdbMatch != null)
                            {
                                DebugWindow.AddDebugMessage($"🔍 [Hybrid] Film: {cleanTitle} → TMDb: {tmdbMatch.Title} | Poster: {(!string.IsNullOrEmpty(tmdbMatch.PosterPath) ? "SI" : "NO")}");
                            }
                        }
                        
                        // FALLBACK: Se non trova nulla o senza poster, prova ricerca INGLESE
                        if (tmdbMatch == null || string.IsNullOrEmpty(tmdbMatch.PosterPath))
                        {
                            DebugWindow.AddDebugMessage($"🔍 [Hybrid] {cleanTitle} → Tentativo ricerca EN...");
                            var englishResults = await tmdbManager.SearchMultiContent(cleanTitle, "en-US");
                            
                            if (isSeries)
                            {
                                tmdbMatch = englishResults.FirstOrDefault(r => r.ContentType.Contains("Serie") && !string.IsNullOrEmpty(r.PosterPath))
                                           ?? englishResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                            }
                            else
                            {
                                tmdbMatch = englishResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                            }
                            
                            if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.PosterPath))
                            {
                                DebugWindow.AddDebugMessage($"✅ [Hybrid] {cleanTitle} → Trovato con ricerca EN!");
                            }
                            
                            // FALLBACK 2: Titoli alternativi per film specifici
                            if ((tmdbMatch == null || string.IsNullOrEmpty(tmdbMatch.PosterPath)) && !isSeries)
                            {
                                string alternativeTitle = "";
                                
                                // Dizionario titoli problematici (IT → EN)
                                if (cleanTitle.Contains("Trafficanti", StringComparison.OrdinalIgnoreCase))
                                {
                                    alternativeTitle = "Traffickers";
                                }
                                else if (cleanTitle.Contains("Maratona", StringComparison.OrdinalIgnoreCase) && 
                                         cleanTitle.Contains("New York", StringComparison.OrdinalIgnoreCase))
                                {
                                    alternativeTitle = "Marathon New York";
                                }
                                
                                if (!string.IsNullOrEmpty(alternativeTitle))
                                {
                                    DebugWindow.AddDebugMessage($"🔍 [Hybrid] {cleanTitle} → Tentativo con titolo alternativo: '{alternativeTitle}'");
                                    var altResults = await tmdbManager.SearchMultiContent(alternativeTitle, "en-US");
                                    tmdbMatch = altResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                                    
                                    if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.PosterPath))
                                    {
                                        DebugWindow.AddDebugMessage($"✅ [Hybrid] {cleanTitle} → Trovato con titolo alternativo '{alternativeTitle}'!");
                                    }
                                }
                            }
                        }
                        
                        // ESTRAI ANNO (TMDb o titolo CB01)
                        string year = "";
                        if (tmdbMatch != null)
                        {
                            // Film: usa ReleaseDate, Serie TV: usa FirstAirDate
                            string dateField = isSeries ? tmdbMatch.FirstAirDate : tmdbMatch.ReleaseDate;
                            if (!string.IsNullOrEmpty(dateField) && dateField.Length >= 4)
                            {
                                year = dateField.Substring(0, 4);
                            }
                        }
                        
                        // Fallback: estrai anno dal titolo CB01 (es. "Film (2024)")
                        if (string.IsNullOrEmpty(year))
                        {
                            var yearMatchFallback = System.Text.RegularExpressions.Regex.Match(cb01.Title, @"\((\d{4})\)");
                            if (yearMatchFallback.Success)
                            {
                                year = yearMatchFallback.Groups[1].Value;
                            }
                        }
                        
                        // DESCRIZIONE: CB01 → TMDb fallback → Estrazione da pagina CB01
                        string description = cb01.Description;
                        
                        // Se CB01 non ha descrizione, prova a estrarla dalla pagina dettaglio
                        if (string.IsNullOrEmpty(description) && !string.IsNullOrEmpty(cb01.Url))
                        {
                            try
                            {
                                description = await cb01Scraper.ExtractDescriptionFromPage(cb01.Url);
                                if (!string.IsNullOrEmpty(description))
                                {
                                    DebugWindow.AddDebugMessage($"📝 [Hybrid] {cleanTitle} → Descrizione estratta da pagina CB01");
                                }
                            }
                            catch { }
                        }
                        
                        // Fallback finale: TMDb
                        if (string.IsNullOrEmpty(description) && tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.Overview))
                        {
                            description = tmdbMatch.Overview;
                            DebugWindow.AddDebugMessage($"📝 [Hybrid] {cb01.Title} → Descrizione da TMDb");
                        }
                        
                        // IMMAGINI: TMDb → CB01 → Placeholder
                        string posterUrl = "";
                        string backdropUrl = "";
                        
                        if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.PosterPath))
                        {
                            posterUrl = "https://image.tmdb.org/t/p/w500" + tmdbMatch.PosterPath;
                            DebugWindow.AddDebugMessage($"🖼️ [Hybrid] {cleanTitle} → Poster da TMDb");
                        }
                        else if (!string.IsNullOrEmpty(cb01.Thumbnail))
                        {
                            posterUrl = cb01.Thumbnail;
                            DebugWindow.AddDebugMessage($"🖼️ [Hybrid] {cleanTitle} → Poster da CB01 (HD)");
                        }
                        else
                        {
                            posterUrl = "https://placehold.co/500x750/1a1a1a/e50914?text=" + Uri.EscapeDataString(cleanTitle.Substring(0, Math.Min(20, cleanTitle.Length)));
                            DebugWindow.AddDebugMessage($"⚠️ [Hybrid] {cleanTitle} → Nessuna immagine (TMDb: {(tmdbMatch != null ? "trovato ma senza poster" : "non trovato")}, CB01: vuoto)");
                        }
                        
                        if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                        {
                            backdropUrl = "https://image.tmdb.org/t/p/w1280" + tmdbMatch.BackdropPath;
                        }
                        else if (!string.IsNullOrEmpty(cb01.Thumbnail))
                        {
                            backdropUrl = cb01.Thumbnail;
                        }
                        else
                        {
                            backdropUrl = "https://placehold.co/1280x720/1a1a1a/e50914?text=" + Uri.EscapeDataString(cleanTitle.Substring(0, Math.Min(20, cleanTitle.Length)));
                        }
                        
                        var hybrid = new HybridContent
                        {
                            // DA CB01 (TUTTO!)
                            Title = cb01.Title,
                            Description = description, // FALLBACK TMDb se CB01 vuota
                            CB01Url = cb01.Url,
                            HasStreamingLink = true,
                            Year = year,
                            Rating = tmdbMatch?.VoteAverage ?? 0,
                            ContentType = cb01.Source.Contains("Serie") || cb01.Source.Contains("AltaDef") ? "tv" : contentType,
                            
                            // IMMAGINI CON FALLBACK COMPLETO
                            PosterUrl = posterUrl,
                            BackdropUrl = backdropUrl
                        };
                        
                        hybridResults.Add(hybrid);
                        
                        if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.PosterPath))
                        {
                            DebugWindow.AddDebugMessage($"✅ [Hybrid] {cb01.Title} → Immagini HD da TMDb");
                        }
                        else if (!string.IsNullOrEmpty(cb01.Thumbnail))
                        {
                            DebugWindow.AddDebugMessage($"✅ [Hybrid] {cb01.Title} → Immagini HD da CB01 + Descrizione CB01");
                        }
                        else
                        {
                            DebugWindow.AddDebugMessage($"⚠️ [Hybrid] {cb01.Title} → Placeholder (nessuna immagine disponibile)");
                        }
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"❌ [Hybrid] Errore processing {cb01.Title}: {ex.Message}");
                        
                        // Fallback: usa solo CB01
                        // Estrai anno dal titolo
                        string fallbackYear = "";
                        var yearMatch = System.Text.RegularExpressions.Regex.Match(cb01.Title, @"\((\d{4})\)");
                        if (yearMatch.Success)
                        {
                            fallbackYear = yearMatch.Groups[1].Value;
                        }
                        
                        hybridResults.Add(new HybridContent
                        {
                            Title = cb01.Title,
                            Description = cb01.Description,
                            CB01Url = cb01.Url,
                            PosterUrl = cb01.Thumbnail,
                            BackdropUrl = cb01.Thumbnail,
                            HasStreamingLink = true,
                            Year = fallbackYear,
                            Rating = 0,
                            ContentType = cb01.Source.Contains("Serie") ? "tv" : contentType
                        });
                    }
                }
                
                DebugWindow.AddDebugMessage($"✅ [Hybrid] Creati {hybridResults.Count} contenuti ibridi (CB01 + immagini TMDb)");
                return hybridResults;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Hybrid] Errore caricamento: {ex.Message}");
                return new List<HybridContent>();
            }
        }

        /// <summary>
        /// 🔥 OTTIENI CONTENUTI POPOLARI IBRIDI (CB01 base + TMDb immagini HD)
        /// </summary>
        public async Task<List<HybridContent>> GetPopularHybridContent(int count = 50)
        {
            return await GetHybridContentByCategory("home", count);
        }

        /// <summary>
        /// 🔍 RICERCA IBRIDA (TMDb + CB01 Film + CB01 Serie)
        /// </summary>
        public async Task<List<HybridContent>> SearchHybridContent(string query)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🔍 [Hybrid] *** RICERCA IBRIDA CON MATCHING INTELLIGENTE ***: {query}");
                
                // 1. CERCA SU TMDB PRIMA
                var tmdbResults = await tmdbManager.SearchMultiContent(query);
                DebugWindow.AddDebugMessage($"✅ [Hybrid] TMDb: {tmdbResults.Count} risultati");
                
                var hybridResults = new List<HybridContent>();
                
                // 2. SE TMDB HA RISULTATI, USALI E CERCA LINK STREAMING SU CB01
                if (tmdbResults.Any())
                {
                    DebugWindow.AddDebugMessage($"✅ [Hybrid] Uso risultati TMDb (trovati {tmdbResults.Count})");
                    
                    foreach (var tmdb in tmdbResults.Take(20))
                    {
                        bool isSeries = tmdb.ContentType.Contains("tv") || tmdb.ContentType.Contains("Serie");
                        string cb01Url = "";
                        bool hasStreamingLink = false;
                        
                        // CERCA SU CB01 PER LINK STREAMING (specialmente per serie TV con episodi)
                        try
                        {
                            var cleanTitle = System.Text.RegularExpressions.Regex.Replace(tmdb.Title, @"\s*\(.*?\)\s*", "").Trim();
                            
                            if (isSeries)
                            {
                                // Cerca serie TV su CB01 per avere episodi
                                var seriesResults = await cb01Scraper.SearchSeries(cleanTitle);
                                
                                // 🔧 FIX: Se non trova risultati o nessun match valido, prova con parole chiave
                                if (!seriesResults.Any() || FindBestTitleMatch(cleanTitle, seriesResults) == null)
                                {
                                    // Estrai parole chiave principali (almeno 4 caratteri)
                                    var keywords = cleanTitle.Split(' ').Where(w => w.Length >= 4).Take(2);
                                    if (keywords.Any())
                                    {
                                        var keywordQuery = string.Join(" ", keywords);
                                        DebugWindow.AddDebugMessage($"📺 [Hybrid] Serie '{cleanTitle}' → Tentativo con parole chiave: '{keywordQuery}'");
                                        seriesResults = await cb01Scraper.SearchSeries(keywordQuery);
                                    }
                                }
                                
                                if (seriesResults.Any())
                                {
                                    // 🔍 MATCHING INTELLIGENTE: Trova il risultato più simile al titolo TMDb
                                    var bestMatch = FindBestTitleMatch(cleanTitle, seriesResults);
                                    if (bestMatch != null)
                                    {
                                        cb01Url = bestMatch.Url;
                                        hasStreamingLink = true;
                                        DebugWindow.AddDebugMessage($"📺 [Hybrid] Serie '{tmdb.Title}' → CB01 MATCH: {bestMatch.Title} → {cb01Url}");
                                    }
                                }
                            }
                            else
                            {
                                // Cerca film su CB01
                                var filmResults = await cb01Scraper.SearchMovies(cleanTitle);
                                
                                // 🔧 FIX: Se non trova risultati o nessun match valido, prova con parole chiave
                                if (!filmResults.Any() || FindBestTitleMatch(cleanTitle, filmResults) == null)
                                {
                                    // Estrai parole chiave principali (almeno 4 caratteri)
                                    var keywords = cleanTitle.Split(' ').Where(w => w.Length >= 4).Take(2);
                                    if (keywords.Any())
                                    {
                                        var keywordQuery = string.Join(" ", keywords);
                                        DebugWindow.AddDebugMessage($"🎬 [Hybrid] Film '{cleanTitle}' → Tentativo con parole chiave: '{keywordQuery}'");
                                        filmResults = await cb01Scraper.SearchMovies(keywordQuery);
                                    }
                                }
                                
                                if (filmResults.Any())
                                {
                                    // 🔍 MATCHING INTELLIGENTE: Trova il risultato più simile al titolo TMDb
                                    var bestMatch = FindBestTitleMatch(cleanTitle, filmResults);
                                    if (bestMatch != null)
                                    {
                                        cb01Url = bestMatch.Url;
                                        hasStreamingLink = true;
                                        DebugWindow.AddDebugMessage($"🎬 [Hybrid] Film '{tmdb.Title}' → CB01 MATCH: {bestMatch.Title} → {cb01Url}");
                                    }
                                    else
                                    {
                                        // 🔧 FIX FINALE: Se ancora nessun match, prova con solo "Dracula" per titoli complessi
                                        if (cleanTitle.ToLower().Contains("dracula"))
                                        {
                                            DebugWindow.AddDebugMessage($"🎬 [Hybrid] Film '{cleanTitle}' → Tentativo con 'Dracula' generico");
                                            var draculaResults = await cb01Scraper.SearchMovies("Dracula");
                                            var draculaMatch = draculaResults.FirstOrDefault(r => 
                                                r.Title.ToLower().Contains("amore") && r.Title.ToLower().Contains("perduto"));
                                            
                                            if (draculaMatch != null)
                                            {
                                                cb01Url = draculaMatch.Url;
                                                hasStreamingLink = true;
                                                DebugWindow.AddDebugMessage($"🎬 [Hybrid] Film '{tmdb.Title}' → CB01 MATCH SPECIFICO: {draculaMatch.Title} → {cb01Url}");
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            DebugWindow.AddDebugMessage($"⚠️ [Hybrid] Errore ricerca CB01 per '{tmdb.Title}': {ex.Message}");
                        }
                        
                        var hybrid = new HybridContent
                        {
                            Title = tmdb.Title,
                            Description = tmdb.Overview,
                            PosterUrl = !string.IsNullOrEmpty(tmdb.PosterPath) ? $"https://image.tmdb.org/t/p/w500{tmdb.PosterPath}" : "",
                            BackdropUrl = !string.IsNullOrEmpty(tmdb.BackdropPath) ? $"https://image.tmdb.org/t/p/w1280{tmdb.BackdropPath}" : "",
                            Year = tmdb.ReleaseDate?.Length >= 4 ? tmdb.ReleaseDate.Substring(0, 4) : "",
                            Rating = tmdb.VoteAverage,
                            ContentType = isSeries ? "tv" : "movie",
                            HasStreamingLink = hasStreamingLink,
                            CB01Url = cb01Url
                        };
                        
                        hybridResults.Add(hybrid);
                    }
                    
                    // 🔧 DEDUPLICAZIONE: Rimuovi duplicati e dai priorità ai risultati con URL più pertinenti
                    var finalResults = DeduplicateSearchResults(hybridResults);
                    DebugWindow.AddDebugMessage($"🔧 [Hybrid] Deduplicazione: {hybridResults.Count} → {finalResults.Count} risultati");
                    
                    return finalResults;
                }
                
                // 3. SE TMDB NON HA RISULTATI, CERCA SU CB01 (FILM + SERIE)
                DebugWindow.AddDebugMessage($"⚠️ [Hybrid] TMDb senza risultati, cerco su CB01...");
                
                // 3a. CERCA FILM SU CB01
                var cb01Films = await cb01Scraper.SearchMovies(query);
                DebugWindow.AddDebugMessage($"🎬 [Hybrid] CB01 Film: {cb01Films.Count} risultati");
                
                // 3b. CERCA SERIE TV SU CB01
                var cb01Series = await cb01Scraper.SearchSeries(query);
                DebugWindow.AddDebugMessage($"📺 [Hybrid] CB01 Serie: {cb01Series.Count} risultati");
                
                // 4. COMBINA RISULTATI CB01
                var cb01Results = new List<CB01Content>();
                cb01Results.AddRange(cb01Films);
                cb01Results.AddRange(cb01Series);
                
                DebugWindow.AddDebugMessage($"✅ [Hybrid] CB01 TOTALE: {cb01Results.Count} risultati (Film: {cb01Films.Count}, Serie: {cb01Series.Count})");
                
                if (!cb01Results.Any())
                {
                    DebugWindow.AddDebugMessage($"❌ [Hybrid] Nessun risultato trovato né su TMDb né su CB01");
                    return hybridResults;
                }
                
                // 2. Per ogni risultato CB01, cerca immagini HD su TMDb
                foreach (var cb01 in cb01Results.Take(20))
                {
                    try
                    {
                        // Pulisci titolo CB01 per ricerca TMDb
                        var cleanTitle = cb01.Title;
                        
                        // ✅ DECODIFICA ENTITÀ HTML PRIMA DI TUTTO (&#8211; → –, &#215; → ×, etc.)
                        cleanTitle = System.Net.WebUtility.HtmlDecode(cleanTitle);
                        
                        // Rimuovi informazioni episodi per serie TV (es: "– 1×02 –", "– Stagione 1 –")
                        cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*\d+[×x]\d+.*$", "").Trim();
                        cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*Stagione\s+\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                        cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*COMPLETA.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                        
                        // Rimuovi parentesi e quadre
                        cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*\(.*?\)\s*", "").Trim();
                        cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*\[.*?\]\s*", "").Trim();
                        
                        // Rimuovi trattini finali residui
                        cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*$", "").Trim();
                        
                        DebugWindow.AddDebugMessage($"🔍 [Hybrid Search] Titolo pulito: '{cb01.Title}' → '{cleanTitle}'");
                        
                        // Cerca su TMDb per immagini HD
                        var tmdbSearchResults = await tmdbManager.SearchMultiContent(cleanTitle);
                        var tmdbMatch = tmdbSearchResults.FirstOrDefault();
                        
                        // FALLBACK: Se non trova nulla, prova con ricerca inglese
                        if (tmdbMatch == null || string.IsNullOrEmpty(tmdbMatch.PosterPath))
                        {
                            var englishResults = await tmdbManager.SearchMultiContent(cleanTitle, "en-US");
                            var englishMatch = englishResults.FirstOrDefault();
                            if (englishMatch != null && !string.IsNullOrEmpty(englishMatch.PosterPath))
                            {
                                tmdbMatch = englishMatch;
                                DebugWindow.AddDebugMessage($"🔍 [Hybrid Search] {cleanTitle} → Trovato con ricerca EN");
                            }
                        }
                        
                        // ESTRAI ANNO
                        string year = "";
                        bool isSeries = cb01.Source.Contains("Serie");
                        if (tmdbMatch != null)
                        {
                            string dateField = isSeries ? tmdbMatch.FirstAirDate : tmdbMatch.ReleaseDate;
                            if (!string.IsNullOrEmpty(dateField) && dateField.Length >= 4)
                            {
                                year = dateField.Substring(0, 4);
                            }
                        }
                        if (string.IsNullOrEmpty(year))
                        {
                            var yearMatch = System.Text.RegularExpressions.Regex.Match(cb01.Title, @"\((\d{4})\)");
                            if (yearMatch.Success) year = yearMatch.Groups[1].Value;
                        }
                        
                        // DESCRIZIONE: CB01 → TMDb fallback
                        string description = cb01.Description;
                        if (string.IsNullOrEmpty(description) && tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.Overview))
                        {
                            description = tmdbMatch.Overview;
                            DebugWindow.AddDebugMessage($"📝 [Hybrid Search] {cb01.Title} → Descrizione da TMDb");
                        }
                        
                        // IMMAGINI: TMDb → CB01 → Placeholder
                        string posterUrl = "";
                        string backdropUrl = "";
                        string cleanTitleForPlaceholder = System.Text.RegularExpressions.Regex.Replace(cb01.Title, @"\s*\(.*?\)\s*", "").Trim();
                        
                        if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.PosterPath))
                        {
                            posterUrl = "https://image.tmdb.org/t/p/w500" + tmdbMatch.PosterPath;
                            DebugWindow.AddDebugMessage($"🖼️ [Hybrid Search] {cleanTitle} → Poster da TMDb");
                        }
                        else if (!string.IsNullOrEmpty(cb01.Thumbnail))
                        {
                            posterUrl = cb01.Thumbnail;
                            DebugWindow.AddDebugMessage($"🖼️ [Hybrid Search] {cleanTitle} → Poster da CB01 (HD)");
                        }
                        else
                        {
                            posterUrl = "https://via.placeholder.com/500x750/1a1a1a/e50914?text=" + Uri.EscapeDataString(cleanTitleForPlaceholder);
                            DebugWindow.AddDebugMessage($"⚠️ [Hybrid Search] {cleanTitle} → Nessuna immagine, uso placeholder");
                        }
                        
                        if (tmdbMatch != null && !string.IsNullOrEmpty(tmdbMatch.BackdropPath))
                        {
                            backdropUrl = "https://image.tmdb.org/t/p/w1280" + tmdbMatch.BackdropPath;
                        }
                        else if (!string.IsNullOrEmpty(cb01.Thumbnail))
                        {
                            backdropUrl = cb01.Thumbnail;
                        }
                        else
                        {
                            backdropUrl = "https://via.placeholder.com/1280x720/1a1a1a/e50914?text=" + Uri.EscapeDataString(cleanTitleForPlaceholder);
                        }
                        
                        var hybrid = new HybridContent
                        {
                            // DA CB01 (TUTTO!)
                            Title = cb01.Title,
                            Description = description, // FALLBACK TMDb se CB01 vuota
                            CB01Url = cb01.Url,
                            HasStreamingLink = true,
                            Year = year,
                            Rating = tmdbMatch?.VoteAverage ?? 0,
                            ContentType = isSeries ? "tv" : "movie",
                            
                            // IMMAGINI CON FALLBACK COMPLETO
                            PosterUrl = posterUrl,
                            BackdropUrl = backdropUrl
                        };
                        
                        hybridResults.Add(hybrid);
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"❌ [Hybrid] Errore processing {cb01.Title}: {ex.Message}");
                        
                        // Fallback: usa solo CB01
                        string fallbackYear = "";
                        var yearMatch = System.Text.RegularExpressions.Regex.Match(cb01.Title, @"\((\d{4})\)");
                        if (yearMatch.Success) fallbackYear = yearMatch.Groups[1].Value;
                        
                        hybridResults.Add(new HybridContent
                        {
                            Title = cb01.Title,
                            Description = cb01.Description,
                            CB01Url = cb01.Url,
                            PosterUrl = cb01.Thumbnail,
                            BackdropUrl = cb01.Thumbnail,
                            HasStreamingLink = true,
                            Year = fallbackYear,
                            Rating = 0,
                            ContentType = cb01.Source.Contains("Serie") ? "tv" : "movie"
                        });
                    }
                }
                
                // 🔧 DEDUPLICAZIONE: Rimuovi duplicati e dai priorità ai risultati con URL più pertinenti
                var deduplicatedResults = DeduplicateSearchResults(hybridResults);
                DebugWindow.AddDebugMessage($"🔧 [Hybrid] Deduplicazione: {hybridResults.Count} → {deduplicatedResults.Count} risultati");
                
                return deduplicatedResults;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Hybrid] Errore ricerca: {ex.Message}");
                return new List<HybridContent>();
            }
        }
        
        /// <summary>
        /// 🎯 CONVERTI LISTA CB01CONTENT IN HYBRIDCONTENT (COME HOME PAGE)
        /// Questo metodo usa lo stesso sistema robusto della Home Page senza deduplicazione problematica
        /// </summary>
        public async Task<List<HybridContent>> GetHybridContent(List<CB01Content> cb01Contents)
        {
            var hybridResults = new List<HybridContent>();
            
            foreach (var cb01 in cb01Contents)
            {
                try
                {
                    // Pulisci titolo CB01 per ricerca TMDb (STESSO SISTEMA DELLA HOME)
                    var cleanTitle = cb01.Title;
                    
                    // Decodifica HTML PRIMA di tutto
                    cleanTitle = System.Net.WebUtility.HtmlDecode(cleanTitle);
                    
                    // ESTRAI ANNO PRIMA DI RIMUOVERE PARENTESI
                    string extractedYear = "";
                    var yearMatch = System.Text.RegularExpressions.Regex.Match(cleanTitle, @"\((\d{4})\)");
                    if (yearMatch.Success)
                    {
                        extractedYear = yearMatch.Groups[1].Value;
                    }
                    
                    // Rimuovi info episodi: "3×03", "1×05", "Stagione 4", etc.
                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*\d+[×x]\d+.*$", "").Trim();
                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*Stagione\s+\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*[–-]\s*COMPLETA.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                    
                    // Rimuovi parentesi e quadre
                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*\(.*?\)\s*", "").Trim();
                    cleanTitle = System.Text.RegularExpressions.Regex.Replace(cleanTitle, @"\s*\[.*?\]\s*", "").Trim();
                    
                    // Rimuovi trattini finali
                    cleanTitle = cleanTitle.TrimEnd('-', '–', ' ');
                    
                    // Determina se è serie TV
                    bool isSeries = cb01.Source.Contains("Serie") || cb01.Source.Contains("TV") || cb01.Url.Contains("/serietv/");
                    
                    // AGGIUNGI ANNO ALLA RICERCA SE DISPONIBILE
                    string searchQuery = cleanTitle;
                    if (!string.IsNullOrEmpty(extractedYear))
                    {
                        searchQuery = $"{cleanTitle} {extractedYear}";
                    }
                    
                    // Cerca su TMDb per immagini HD
                    var tmdbResults = await tmdbManager.SearchMultiContent(searchQuery);
                    
                    // Per serie TV, preferisci risultati TV CON IMMAGINI
                    TMDbContent? tmdbMatch;
                    if (isSeries)
                    {
                        tmdbMatch = tmdbResults.FirstOrDefault(r => r.ContentType.Contains("Serie") && !string.IsNullOrEmpty(r.PosterPath))
                                   ?? tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath))
                                   ?? tmdbResults.FirstOrDefault();
                    }
                    else
                    {
                        tmdbMatch = tmdbResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath))
                                   ?? tmdbResults.FirstOrDefault();
                    }
                    
                    // FALLBACK: Se non trova nulla, prova ricerca inglese
                    if (tmdbMatch == null || string.IsNullOrEmpty(tmdbMatch.PosterPath))
                    {
                        var englishResults = await tmdbManager.SearchMultiContent(cleanTitle, "en-US");
                        if (isSeries)
                        {
                            tmdbMatch = englishResults.FirstOrDefault(r => r.ContentType.Contains("Serie") && !string.IsNullOrEmpty(r.PosterPath))
                                       ?? englishResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                        }
                        else
                        {
                            tmdbMatch = englishResults.FirstOrDefault(r => !string.IsNullOrEmpty(r.PosterPath));
                        }
                    }
                    
                    // CREA HYBRID CONTENT (STESSO SISTEMA DELLA HOME)
                    var hybrid = new HybridContent
                    {
                        Title = cb01.Title,
                        Description = tmdbMatch?.Overview ?? cb01.Description ?? "",
                        CB01Url = cb01.Url,
                        PosterUrl = tmdbMatch?.PosterPath != null ? $"https://image.tmdb.org/t/p/w500{tmdbMatch.PosterPath}" : (cb01.Thumbnail ?? ""),
                        BackdropUrl = tmdbMatch?.BackdropPath != null ? $"https://image.tmdb.org/t/p/w1280{tmdbMatch.BackdropPath}" : (cb01.Thumbnail ?? ""),
                        HasStreamingLink = true, // CB01 ha sempre link streaming
                        ContentType = isSeries ? "tv" : "movie",
                        Year = tmdbMatch?.ReleaseDate?.Length >= 4 ? tmdbMatch.ReleaseDate.Substring(0, 4) : extractedYear,
                        Rating = tmdbMatch?.VoteAverage ?? 0
                    };
                    
                    hybridResults.Add(hybrid);
                    DebugWindow.AddDebugMessage($"✅ [Hybrid Simple] {cb01.Title} → TMDb: {(tmdbMatch != null ? "SI" : "NO")} | Poster: {(!string.IsNullOrEmpty(hybrid.PosterUrl) ? "SI" : "NO")}");
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"❌ [Hybrid Simple] Errore per '{cb01.Title}': {ex.Message}");
                    
                    // Fallback senza TMDb
                    hybridResults.Add(new HybridContent
                    {
                        Title = cb01.Title,
                        Description = cb01.Description ?? "",
                        CB01Url = cb01.Url,
                        PosterUrl = cb01.Thumbnail ?? "",
                        BackdropUrl = cb01.Thumbnail ?? "",
                        HasStreamingLink = true,
                        ContentType = cb01.Source.Contains("Serie") ? "tv" : "movie",
                        Year = "",
                        Rating = 0
                    });
                }
            }
            
            return hybridResults;
        }
        
        /// <summary>
        /// 🔧 DEDUPLICAZIONE INTELLIGENTE dei risultati di ricerca
        /// </summary>
        private List<HybridContent> DeduplicateSearchResults(List<HybridContent> results)
        {
            var deduplicated = new List<HybridContent>();
            
            // 🔧 FIX: Raggruppa per TITOLO COMPLETO + URL per evitare mix di URL sbagliati
            var titleGroups = results.GroupBy(h => $"{NormalizeTitle(h.Title)}|{h.CB01Url}");
            
            foreach (var group in titleGroups)
            {
                // Prendi sempre il primo (ogni gruppo ha un solo elemento ora)
                var item = group.First();
                
                // 🔧 FIX: Verifica coerenza URL solo per casi evidentemente sbagliati
                // Non scartare se l'URL è vuoto o se almeno una parola del titolo è nell'URL
                if (!string.IsNullOrEmpty(item.CB01Url))
                {
                    var normalizedTitle = NormalizeTitle(item.Title);
                    var normalizedUrl = item.CB01Url.ToLowerInvariant();
                    var titleWords = normalizedTitle.Split(' ').Where(w => w.Length >= 3).ToList();
                    
                    // Scarta solo se NESSUNA parola del titolo è nell'URL (caso evidentemente sbagliato)
                    if (titleWords.Any() && !titleWords.Any(word => normalizedUrl.Contains(word)))
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [Dedup] SKIP '{item.Title}' → URL completamente non coerente: {item.CB01Url}");
                        continue;
                    }
                }
                
                deduplicated.Add(item);
                DebugWindow.AddDebugMessage($"✅ [Dedup] Mantenuto: '{item.Title}' → {item.CB01Url}");
            }
            
            // 🔧 DEDUPLICAZIONE SECONDARIA: Se ci sono ancora titoli simili, mantieni solo il migliore
            var finalResults = new List<HybridContent>();
            var normalizedGroups = deduplicated.GroupBy(h => NormalizeTitle(h.Title));
            
            foreach (var group in normalizedGroups)
            {
                if (group.Count() == 1)
                {
                    finalResults.Add(group.First());
                }
                else
                {
                    // Se ci sono ancora duplicati (titoli molto simili), scegli il migliore
                    var best = group
                        .OrderByDescending(h => 
                        {
                            // Priorità 4: URL CB01 pertinente (contiene parole del titolo)
                            if (!string.IsNullOrEmpty(h.CB01Url) && IsUrlRelevantToTitle(h.CB01Url, h.Title)) return 4;
                            // Priorità 3: Ha immagine TMDb
                            if (h.PosterUrl.Contains("image.tmdb.org")) return 3;
                            // Priorità 2: Ha immagine CB01
                            if (h.PosterUrl.Contains("cb01")) return 2;
                            // Priorità 1: Placeholder
                            return 1;
                        })
                        .ThenByDescending(h => h.Rating) // In caso di parità, usa rating
                        .First();
                    
                    finalResults.Add(best);
                    DebugWindow.AddDebugMessage($"🔄 [Dedup Final] '{group.Key}' → Rimossi {group.Count() - 1} duplicati simili, mantenuto: {best.Title}");
                }
            }
            
            return finalResults;
        }
        
        /// <summary>
        /// 🔍 VERIFICA SE L'URL CB01 È PERTINENTE AL TITOLO
        /// </summary>
        private bool IsUrlRelevantToTitle(string url, string title)
        {
            if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(title)) return false;
            
            // Normalizza titolo per confronto
            var normalizedTitle = NormalizeTitle(title);
            var normalizedUrl = url.ToLowerInvariant();
            
            // 🔧 FIX: Estrai il nome del file dall'URL per confronto più preciso
            var urlPath = "";
            try
            {
                var uri = new Uri(url);
                urlPath = uri.AbsolutePath.ToLowerInvariant();
                // Rimuovi estensioni e caratteri speciali dall'URL
                urlPath = System.Text.RegularExpressions.Regex.Replace(urlPath, @"[^\w\s-]", " ");
                urlPath = System.Text.RegularExpressions.Regex.Replace(urlPath, @"\s+", " ").Trim();
            }
            catch
            {
                // Se l'URL non è valido, usa l'URL completo
                urlPath = normalizedUrl;
            }
            
            // Estrai parole significative dal titolo (almeno 3 caratteri)
            var titleWords = normalizedTitle.Split(' ')
                .Where(w => w.Length >= 3)
                .ToList();
            
            // 🔧 FIX: Soglia bilanciata (40%) per non scartare contenuti validi
            if (titleWords.Any())
            {
                var matchingWords = titleWords.Count(word => urlPath.Contains(word));
                var relevanceScore = (double)matchingWords / titleWords.Count;
                
                DebugWindow.AddDebugMessage($"🔍 [URL Check] '{title}' vs '{urlPath}' → Score: {relevanceScore:F2} ({matchingWords}/{titleWords.Count})");
                
                return relevanceScore >= 0.4; // Soglia più bassa per non scartare contenuti validi
            }
            
            return false;
        }
        
        /// <summary>
        /// 🔄 NORMALIZZA TITOLO per confronto (rimuove caratteri speciali, spazi extra, etc.)
        /// </summary>
        private string NormalizeTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return "";
            
            // Decodifica entità HTML
            title = System.Net.WebUtility.HtmlDecode(title);
            
            // Rimuovi tutto dopo trattini/parentesi (anno, info extra)
            title = System.Text.RegularExpressions.Regex.Replace(title, @"\s*[-–—]\s*\d{4}.*$", "");
            title = System.Text.RegularExpressions.Regex.Replace(title, @"\s*\(\d{4}\).*$", "");
            
            // Converti a minuscolo
            title = title.ToLowerInvariant();
            
            // Rimuovi caratteri speciali e spazi multipli
            title = System.Text.RegularExpressions.Regex.Replace(title, @"[^\w\s]", "");
            title = System.Text.RegularExpressions.Regex.Replace(title, @"\s+", " ");
            
            return title.Trim();
        }

        /// <summary>
        /// 🔍 TROVA IL MIGLIOR MATCH tra un titolo TMDb e una lista di risultati CB01
        /// </summary>
        private CB01Content? FindBestTitleMatch(string tmdbTitle, List<CB01Content> cb01Results)
        {
            if (string.IsNullOrEmpty(tmdbTitle) || !cb01Results.Any())
                return null;

            var normalizedTmdbTitle = NormalizeTitle(tmdbTitle);
            DebugWindow.AddDebugMessage($"🔍 [TitleMatch] Cerco match per: '{tmdbTitle}' → normalizzato: '{normalizedTmdbTitle}'");

            CB01Content? bestMatch = null;
            double bestScore = 0;

            foreach (var cb01Item in cb01Results)
            {
                var normalizedCb01Title = NormalizeTitle(cb01Item.Title);
                
                // Calcola similarità usando Levenshtein distance normalizzata
                double similarity = CalculateSimilarity(normalizedTmdbTitle, normalizedCb01Title);
                
                DebugWindow.AddDebugMessage($"🔍 [TitleMatch] '{cb01Item.Title}' → '{normalizedCb01Title}' → Similarità: {similarity:F2}");

                // 🔧 FIX: Soglia ammorbidita a 0.5 (50%) per più risultati
                if (similarity >= 0.5 && similarity > bestScore)
                {
                    bestScore = similarity;
                    bestMatch = cb01Item;
                }
            }

            if (bestMatch != null)
            {
                DebugWindow.AddDebugMessage($"✅ [TitleMatch] MIGLIOR MATCH: '{bestMatch.Title}' con score {bestScore:F2}");
            }
            else
            {
                DebugWindow.AddDebugMessage($"❌ [TitleMatch] Nessun match valido trovato (soglia 0.5)");
            }

            return bestMatch;
        }

        /// <summary>
        /// 📊 CALCOLA SIMILARITÀ tra due stringhe usando Levenshtein distance normalizzata
        /// </summary>
        private double CalculateSimilarity(string s1, string s2)
        {
            if (string.IsNullOrEmpty(s1) && string.IsNullOrEmpty(s2)) return 1.0;
            if (string.IsNullOrEmpty(s1) || string.IsNullOrEmpty(s2)) return 0.0;

            // Controllo match esatto
            if (s1.Equals(s2, StringComparison.OrdinalIgnoreCase)) return 1.0;

            // Controllo se uno contiene l'altro
            if (s1.Contains(s2, StringComparison.OrdinalIgnoreCase) || s2.Contains(s1, StringComparison.OrdinalIgnoreCase))
                return 0.9;

            // Calcola Levenshtein distance
            int distance = LevenshteinDistance(s1, s2);
            int maxLength = Math.Max(s1.Length, s2.Length);
            
            // Normalizza: 1.0 = identico, 0.0 = completamente diverso
            return 1.0 - (double)distance / maxLength;
        }

        /// <summary>
        /// 📏 CALCOLA LEVENSHTEIN DISTANCE tra due stringhe
        /// </summary>
        private int LevenshteinDistance(string s1, string s2)
        {
            int[,] matrix = new int[s1.Length + 1, s2.Length + 1];

            for (int i = 0; i <= s1.Length; i++)
                matrix[i, 0] = i;

            for (int j = 0; j <= s2.Length; j++)
                matrix[0, j] = j;

            for (int i = 1; i <= s1.Length; i++)
            {
                for (int j = 1; j <= s2.Length; j++)
                {
                    int cost = s1[i - 1] == s2[j - 1] ? 0 : 1;
                    matrix[i, j] = Math.Min(
                        Math.Min(matrix[i - 1, j] + 1, matrix[i, j - 1] + 1),
                        matrix[i - 1, j - 1] + cost);
                }
            }

            return matrix[s1.Length, s2.Length];
        }
    }

    /// <summary>
    /// 🎬 CONTENUTO IBRIDO (TMDb + CB01)
    /// </summary>
    public class HybridContent
    {
        // Da TMDb (immagini HD)
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string PosterUrl { get; set; } = "";
        public string BackdropUrl { get; set; } = "";
        public string Year { get; set; } = "";
        public double Rating { get; set; }
        public string ContentType { get; set; } = "";
        
        // Da CB01 (streaming)
        public string CB01Url { get; set; } = "";
        public bool HasStreamingLink { get; set; }
    }
}
