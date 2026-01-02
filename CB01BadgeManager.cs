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
    /// Manager per determinare quali badge mostrare sulle card in base ai contenuti CB01
    /// </summary>
    public class CB01BadgeManager
    {
        private static CB01Scraper cb01Scraper = new CB01Scraper(); // USA CB01Scraper per DNS
        private static HashSet<string> newMovieTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static HashSet<string> newSeriesTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static HashSet<string> recentlyAddedTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static DateTime lastUpdate = DateTime.MinValue;
        private static readonly TimeSpan cacheExpiration = TimeSpan.FromHours(6); // Cache 6 ore

        /// <summary>
        /// Carica tutte le liste badge da CB01 (async, con cache)
        /// </summary>
        public static async Task LoadBadgeListsAsync()
        {
            // Usa cache se valida
            if (DateTime.Now - lastUpdate < cacheExpiration && 
                (newMovieTitles.Any() || newSeriesTitles.Any() || recentlyAddedTitles.Any()))
            {
                DebugWindow.AddDebugMessage($"🏷️ [Badge Manager] Cache valida, skip reload");
                return;
            }

            DebugWindow.AddDebugMessage($"🏷️ [Badge Manager] Caricamento liste badge da CB01...");

            try
            {
                // Carica in parallelo
                var tasks = new[]
                {
                    LoadNewMoviesAsync(),
                    LoadNewSeriesAsync(),
                    LoadRecentlyAddedAsync()
                };

                await Task.WhenAll(tasks);

                lastUpdate = DateTime.Now;
                DebugWindow.AddDebugMessage($"✅ [Badge Manager] Liste caricate: {newMovieTitles.Count} nuovi film, {newSeriesTitles.Count} nuove serie, {recentlyAddedTitles.Count} aggiunti di recente");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Badge Manager] Errore caricamento: {ex.Message}");
            }
        }

        /// <summary>
        /// Carica primi 30 film da https://cb01net.cam/category/anno-2025/
        /// </summary>
        private static async Task LoadNewMoviesAsync()
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [Badge Manager] Caricamento nuovi film 2025...");

                // USA CB01Scraper che ha già il DNS risolto
                var movies = await cb01Scraper.GetLatestMovies(30, 1);
                
                newMovieTitles.Clear();
                int count = 0;
                
                foreach (var movie in movies.Take(30))
                {
                    string title = System.Net.WebUtility.HtmlDecode(movie.Title);
                    
                    // Pulisci titolo (rimuovi anno, qualità, ecc.)
                    title = CleanTitle(title);
                    
                    if (!string.IsNullOrEmpty(title))
                    {
                        newMovieTitles.Add(title);
                        count++;
                    }
                }
                
                DebugWindow.AddDebugMessage($"✅ [Badge Manager] Caricati {count} nuovi film 2025");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Badge Manager] Errore caricamento nuovi film: {ex.Message}");
            }
        }

        /// <summary>
        /// Carica prime 30 serie da https://cb01net.cam/serietv/category/2025/
        /// </summary>
        private static async Task LoadNewSeriesAsync()
        {
            try
            {
                DebugWindow.AddDebugMessage($"📺 [Badge Manager] Caricamento nuove serie 2025...");

                // USA CB01Scraper che ha già il DNS risolto
                var series = await cb01Scraper.GetLatestSeries(30, 1);
                
                newSeriesTitles.Clear();
                int count = 0;
                
                foreach (var serie in series.Take(30))
                {
                    string title = System.Net.WebUtility.HtmlDecode(serie.Title);
                    
                    // Pulisci titolo (rimuovi stagione/episodio)
                    title = CleanTitle(title);
                    
                    if (!string.IsNullOrEmpty(title))
                    {
                        newSeriesTitles.Add(title);
                        count++;
                    }
                }
                
                DebugWindow.AddDebugMessage($"✅ [Badge Manager] Caricate {count} nuove serie 2025");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Badge Manager] Errore caricamento nuove serie: {ex.Message}");
            }
        }

        /// <summary>
        /// Carica contenuti aggiunti di recente (primi 30 film + 30 serie da pagine 2025)
        /// </summary>
        private static async Task LoadRecentlyAddedAsync()
        {
            try
            {
                DebugWindow.AddDebugMessage($"🆕 [Badge Manager] Caricamento aggiunti di recente (60 totali)...");
                
                recentlyAddedTitles.Clear();

                // CARICA 30 FILM + 30 SERIE (totale 60 contenuti)
                var recentMovies = await cb01Scraper.GetLatestMovies(30, 1);
                var recentSeries = await cb01Scraper.GetLatestSeries(30, 1);
                
                // Aggiungi film
                foreach (var movie in recentMovies)
                {
                    string title = System.Net.WebUtility.HtmlDecode(movie.Title);
                    title = CleanTitle(title);
                    
                    if (!string.IsNullOrEmpty(title) && title.Length > 3)
                    {
                        recentlyAddedTitles.Add(title);
                    }
                }
                
                // Aggiungi serie
                foreach (var serie in recentSeries)
                {
                    string title = System.Net.WebUtility.HtmlDecode(serie.Title);
                    title = CleanTitle(title);
                    
                    if (!string.IsNullOrEmpty(title) && title.Length > 3)
                    {
                        recentlyAddedTitles.Add(title);
                    }
                }

                DebugWindow.AddDebugMessage($"✅ [Badge Manager] Caricati {recentlyAddedTitles.Count} contenuti aggiunti di recente");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Badge Manager] Errore caricamento aggiunti di recente: {ex.Message}");
            }
        }

        /// <summary>
        /// Pulisce il titolo rimuovendo stagioni, episodi, anno, qualità, ecc.
        /// </summary>
        private static string CleanTitle(string title)
        {
            if (string.IsNullOrEmpty(title))
                return "";

            // Rimuovi stagione/episodio (es: "1×01/02", "S01E01", "Stagione 1")
            title = Regex.Replace(title, @"\s*[-–—]\s*\d+[×xX]\d+.*$", "", RegexOptions.IgnoreCase);
            title = Regex.Replace(title, @"\s*[-–—]\s*S\d+E\d+.*$", "", RegexOptions.IgnoreCase);
            title = Regex.Replace(title, @"\s*[-–—]\s*Stagione\s+\d+.*$", "", RegexOptions.IgnoreCase);
            title = Regex.Replace(title, @"\s*[-–—]\s*COMPLETA.*$", "", RegexOptions.IgnoreCase);
            
            // Rimuovi anno (es: "(2025)", "[2025]")
            title = Regex.Replace(title, @"\s*[\[\(]\d{4}[\]\)].*$", "");
            
            // Rimuovi qualità (es: "[HD]", "[4K]", "[B/N]")
            title = Regex.Replace(title, @"\s*\[HD\]|\[4K\]|\[B/N\]|\[Sub-ITA\]|\[ITA\]", "", RegexOptions.IgnoreCase);
            
            // Rimuovi "ITA", "Sub-ITA" finali
            title = Regex.Replace(title, @"\s*[-–—]\s*(ITA|Sub-ITA)$", "", RegexOptions.IgnoreCase);
            
            return title.Trim();
        }

        /// <summary>
        /// Determina quale badge mostrare per un contenuto (null se nessuno)
        /// </summary>
        public static string? GetBadgeType(HybridContent content)
        {
            if (content == null || string.IsNullOrEmpty(content.Title))
                return null;

            // DECODIFICA ENTITÀ HTML PRIMA DI PULIRE (es: &#8211; → –)
            string decodedTitle = System.Net.WebUtility.HtmlDecode(content.Title);
            string cleanTitle = CleanTitle(decodedTitle);

            // Priorità: Nuovo Film/Serie > Aggiunto di Recente
            
            // 1. NUOVO FILM (solo per film)
            if (content.ContentType == "movie" && newMovieTitles.Contains(cleanTitle))
            {
                return "newmovie";
            }

            // 2. NUOVA SERIE (solo per serie TV)
            if (content.ContentType == "tv" && newSeriesTitles.Contains(cleanTitle))
            {
                return "newseries";
            }

            // 3. AGGIUNTO DI RECENTE (per tutti)
            if (recentlyAddedTitles.Contains(cleanTitle))
            {
                return "recent";
            }

            return null; // Nessun badge
        }

        /// <summary>
        /// Forza il reload delle liste (ignora cache)
        /// </summary>
        public static async Task ForceReloadAsync()
        {
            lastUpdate = DateTime.MinValue;
            await LoadBadgeListsAsync();
        }

        /// <summary>
        /// Ottieni statistiche badge per debug
        /// </summary>
        public static string GetStats()
        {
            return $"Nuovi Film: {newMovieTitles.Count}, Nuove Serie: {newSeriesTitles.Count}, Aggiunti Recente: {recentlyAddedTitles.Count}";
        }

        /// <summary>
        /// Ottieni lista contenuti "Aggiunti di Recente" (30 film + 30 serie alternati)
        /// </summary>
        public static async Task<List<HybridContent>> GetRecentlyAddedContentAsync()
        {
            var result = new List<HybridContent>();
            
            try
            {
                // Carica 30 film + 30 serie
                var movies = await cb01Scraper.GetLatestMovies(30, 1);
                var series = await cb01Scraper.GetLatestSeries(30, 1);
                
                DebugWindow.AddDebugMessage($"🆕 [Badge Manager] Creazione lista alternata: {movies.Count} film + {series.Count} serie");
                
                // ALTERNA 1 FILM, 1 SERIE fino a 60 totali
                int maxCount = Math.Max(movies.Count, series.Count);
                for (int i = 0; i < maxCount; i++)
                {
                    // Aggiungi film se disponibile
                    if (i < movies.Count)
                    {
                        var movie = movies[i];
                        
                        // Estrai anno dal titolo (es: "Film (2024)")
                        string year = "";
                        var yearMatch = System.Text.RegularExpressions.Regex.Match(movie.Title, @"\((\d{4})\)");
                        if (yearMatch.Success)
                        {
                            year = yearMatch.Groups[1].Value;
                        }
                        
                        result.Add(new HybridContent
                        {
                            Title = movie.Title,
                            Description = movie.Description,
                            CB01Url = movie.Url,
                            PosterUrl = movie.Thumbnail,
                            BackdropUrl = movie.Thumbnail,
                            ContentType = "movie",
                            HasStreamingLink = true,
                            Year = year,
                            Rating = 0 // Sarà arricchito da TMDb se disponibile
                        });
                    }
                    
                    // Aggiungi serie se disponibile
                    if (i < series.Count)
                    {
                        var serie = series[i];
                        
                        // Estrai anno dal titolo
                        string year = "";
                        var yearMatch = System.Text.RegularExpressions.Regex.Match(serie.Title, @"\((\d{4})\)");
                        if (yearMatch.Success)
                        {
                            year = yearMatch.Groups[1].Value;
                        }
                        
                        result.Add(new HybridContent
                        {
                            Title = serie.Title,
                            Description = serie.Description,
                            CB01Url = serie.Url,
                            PosterUrl = serie.Thumbnail,
                            BackdropUrl = serie.Thumbnail,
                            ContentType = "tv",
                            HasStreamingLink = true,
                            Year = year,
                            Rating = 0 // Sarà arricchito da TMDb se disponibile
                        });
                    }
                }
                
                DebugWindow.AddDebugMessage($"✅ [Badge Manager] Lista alternata creata: {result.Count} contenuti totali");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Badge Manager] Errore creazione lista alternata: {ex.Message}");
            }
            
            return result;
        }
    }
}
