using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Linq;
using System.Text.Json.Serialization;

namespace SKYEmulator
{
    // 🎬 TMDB MANAGER COMPLETO - API THE MOVIE DATABASE
    public class TMDbManager
    {
        private readonly HttpClient httpClient;
        private const string API_KEY = "7b4de6c59942c6a223b10c0141677c44"; // La tua API Key TMDb personale
        private const string BASE_URL = "https://api.themoviedb.org/3";
        private const string IMAGE_BASE_URL = "https://image.tmdb.org/t/p/w500";

        public TMDbManager()
        {
            httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Add("User-Agent", "SKYEmulator/1.0");
        }

        // � DISCOVER (FILTRI: GENERE + RANGE DATE)
        public async Task<List<TMDbContent>> DiscoverContent(
            string contentType,
            int? genreId = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            string language = "it-IT",
            string region = "IT",
            int page = 1,
            string sortBy = "popularity.desc")
        {
            try
            {
                if (string.IsNullOrWhiteSpace(contentType))
                {
                    return new List<TMDbContent>();
                }

                var endpoint = contentType.Equals("tv", StringComparison.OrdinalIgnoreCase) ? "tv" : "movie";

                var query = new List<string>
                {
                    $"api_key={API_KEY}",
                    $"language={Uri.EscapeDataString(language)}",
                    $"sort_by={Uri.EscapeDataString(sortBy)}",
                    $"page={page}"
                };

                if (endpoint == "movie")
                {
                    query.Add($"region={Uri.EscapeDataString(region)}");
                }

                if (genreId.HasValue)
                {
                    query.Add($"with_genres={genreId.Value}");
                }

                if (fromDate.HasValue)
                {
                    var gte = fromDate.Value.ToString("yyyy-MM-dd");
                    query.Add(endpoint == "movie" ? $"release_date.gte={gte}" : $"first_air_date.gte={gte}");
                }

                if (toDate.HasValue)
                {
                    var lte = toDate.Value.ToString("yyyy-MM-dd");
                    query.Add(endpoint == "movie" ? $"release_date.lte={lte}" : $"first_air_date.lte={lte}");
                }

                var url = $"{BASE_URL}/discover/{endpoint}?{string.Join("&", query)}";
                var response = await httpClient.GetStringAsync(url);
                var data = JsonSerializer.Deserialize<TMDbSearchResponse>(response);

                var results = new List<TMDbContent>();
                if (data?.Results != null)
                {
                    foreach (var item in data.Results)
                    {
                        results.Add(new TMDbContent
                        {
                            Id = item.Id,
                            Title = (endpoint == "tv" ? item.Name : item.Title) ?? item.Title ?? item.Name ?? "Titolo non disponibile",
                            Overview = item.Overview ?? "",
                            PosterPath = !string.IsNullOrEmpty(item.PosterPath) ? IMAGE_BASE_URL + item.PosterPath : "",
                            BackdropPath = !string.IsNullOrEmpty(item.BackdropPath) ? "https://image.tmdb.org/t/p/w1280" + item.BackdropPath : "",
                            ReleaseDate = item.ReleaseDate ?? "",
                            FirstAirDate = item.FirstAirDate ?? "",
                            VoteAverage = item.VoteAverage,
                            ContentType = endpoint,
                            Language = language
                        });
                    }
                }

                return results;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TMDb] Errore discover: {ex.Message}");
                return new List<TMDbContent>();
            }
        }

        // �🔍 RICERCA MULTI-CONTENUTO (Film + Serie + Documentari)
        public async Task<List<TMDbContent>> SearchMultiContent(string query, string language = "it-IT")
        {
            try
            {
                var allResults = new List<TMDbContent>();
                
                // Ricerca film
                var movieUrl = $"{BASE_URL}/search/movie?api_key={API_KEY}&language={language}&query={Uri.EscapeDataString(query)}";
                var movieResponse = await httpClient.GetStringAsync(movieUrl);
                var movieData = JsonSerializer.Deserialize<TMDbSearchResponse>(movieResponse);
                
                if (movieData?.Results != null)
                {
                    foreach (var movie in movieData.Results.Take(10))
                    {
                        allResults.Add(new TMDbContent
                        {
                            Id = movie.Id,
                            Title = movie.Title ?? movie.Name ?? "Titolo non disponibile",
                            Overview = movie.Overview ?? "",
                            PosterPath = !string.IsNullOrEmpty(movie.PosterPath) ? IMAGE_BASE_URL + movie.PosterPath : "",
                            BackdropPath = !string.IsNullOrEmpty(movie.BackdropPath) ? "https://image.tmdb.org/t/p/w1280" + movie.BackdropPath : "",
                            ReleaseDate = movie.ReleaseDate ?? "",
                            FirstAirDate = movie.FirstAirDate ?? "",
                            VoteAverage = movie.VoteAverage,
                            ContentType = "Film",
                            Language = language
                        });
                    }
                }

                // Ricerca serie TV
                var tvUrl = $"{BASE_URL}/search/tv?api_key={API_KEY}&language={language}&query={Uri.EscapeDataString(query)}";
                var tvResponse = await httpClient.GetStringAsync(tvUrl);
                var tvData = JsonSerializer.Deserialize<TMDbSearchResponse>(tvResponse);
                
                if (tvData?.Results != null)
                {
                    foreach (var tv in tvData.Results.Take(10))
                    {
                        allResults.Add(new TMDbContent
                        {
                            Id = tv.Id,
                            Title = tv.Name ?? tv.Title ?? "Titolo non disponibile",
                            Overview = tv.Overview ?? "",
                            PosterPath = !string.IsNullOrEmpty(tv.PosterPath) ? IMAGE_BASE_URL + tv.PosterPath : "",
                            BackdropPath = !string.IsNullOrEmpty(tv.BackdropPath) ? "https://image.tmdb.org/t/p/w1280" + tv.BackdropPath : "",
                            ReleaseDate = tv.ReleaseDate ?? "",
                            FirstAirDate = tv.FirstAirDate ?? "",
                            VoteAverage = tv.VoteAverage,
                            ContentType = "Serie TV",
                            Language = language
                        });
                    }
                }

                return allResults.OrderByDescending(x => x.VoteAverage).ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Errore ricerca TMDb: {ex.Message}");
                return new List<TMDbContent>();
            }
        }

        // 🔥 CONTENUTI POPOLARI ITALIANI
        public async Task<List<TMDbContent>> GetPopularItalianContent()
        {
            try
            {
                var allContent = new List<TMDbContent>();
                
                // Film popolari italiani
                var movieUrl = $"{BASE_URL}/movie/popular?api_key={API_KEY}&language=it-IT&region=IT";
                var movieResponse = await httpClient.GetStringAsync(movieUrl);
                var movieData = JsonSerializer.Deserialize<TMDbSearchResponse>(movieResponse);
                
                if (movieData?.Results != null)
                {
                    foreach (var movie in movieData.Results.Take(15))
                    {
                        allContent.Add(new TMDbContent
                        {
                            Id = movie.Id,
                            Title = movie.Title ?? "Titolo non disponibile",
                            Overview = movie.Overview ?? "",
                            PosterPath = !string.IsNullOrEmpty(movie.PosterPath) ? IMAGE_BASE_URL + movie.PosterPath : "",
                            BackdropPath = !string.IsNullOrEmpty(movie.BackdropPath) ? "https://image.tmdb.org/t/p/w1280" + movie.BackdropPath : "",
                            ReleaseDate = movie.ReleaseDate ?? "",
                            FirstAirDate = "",
                            VoteAverage = movie.VoteAverage,
                            ContentType = "Film",
                            Language = "it-IT"
                        });
                    }
                }

                // Serie TV popolari italiane
                var tvUrl = $"{BASE_URL}/tv/popular?api_key={API_KEY}&language=it-IT";
                var tvResponse = await httpClient.GetStringAsync(tvUrl);
                var tvData = JsonSerializer.Deserialize<TMDbSearchResponse>(tvResponse);
                
                if (tvData?.Results != null)
                {
                    foreach (var tv in tvData.Results.Take(15))
                    {
                        allContent.Add(new TMDbContent
                        {
                            Id = tv.Id,
                            Title = tv.Name ?? "Titolo non disponibile",
                            Overview = tv.Overview ?? "",
                            PosterPath = !string.IsNullOrEmpty(tv.PosterPath) ? IMAGE_BASE_URL + tv.PosterPath : "",
                            BackdropPath = !string.IsNullOrEmpty(tv.BackdropPath) ? "https://image.tmdb.org/t/p/w1280" + tv.BackdropPath : "",
                            ReleaseDate = "",
                            FirstAirDate = tv.FirstAirDate ?? "",
                            VoteAverage = tv.VoteAverage,
                            ContentType = "Serie TV",
                            Language = "it-IT"
                        });
                    }
                }

                return allContent.OrderByDescending(x => x.VoteAverage).ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Errore contenuti italiani: {ex.Message}");
                return new List<TMDbContent>();
            }
        }

        // 🌍 CONTENUTI POPOLARI INGLESI
        public async Task<List<TMDbContent>> GetPopularEnglishContent()
        {
            try
            {
                var allContent = new List<TMDbContent>();
                
                // Film popolari inglesi
                var movieUrl = $"{BASE_URL}/movie/popular?api_key={API_KEY}&language=en-US&region=US";
                var movieResponse = await httpClient.GetStringAsync(movieUrl);
                var movieData = JsonSerializer.Deserialize<TMDbSearchResponse>(movieResponse);
                
                if (movieData?.Results != null)
                {
                    foreach (var movie in movieData.Results.Take(15))
                    {
                        allContent.Add(new TMDbContent
                        {
                            Id = movie.Id,
                            Title = movie.Title ?? "Titolo non disponibile",
                            Overview = movie.Overview ?? "",
                            PosterPath = !string.IsNullOrEmpty(movie.PosterPath) ? IMAGE_BASE_URL + movie.PosterPath : "",
                            BackdropPath = !string.IsNullOrEmpty(movie.BackdropPath) ? "https://image.tmdb.org/t/p/w1280" + movie.BackdropPath : "",
                            ReleaseDate = movie.ReleaseDate ?? "",
                            FirstAirDate = "",
                            VoteAverage = movie.VoteAverage,
                            ContentType = "Film",
                            Language = "en-US"
                        });
                    }
                }

                // Serie TV popolari inglesi
                var tvUrl = $"{BASE_URL}/tv/popular?api_key={API_KEY}&language=en-US";
                var tvResponse = await httpClient.GetStringAsync(tvUrl);
                var tvData = JsonSerializer.Deserialize<TMDbSearchResponse>(tvResponse);
                
                if (tvData?.Results != null)
                {
                    foreach (var tv in tvData.Results.Take(15))
                    {
                        allContent.Add(new TMDbContent
                        {
                            Id = tv.Id,
                            Title = tv.Name ?? "Titolo non disponibile",
                            Overview = tv.Overview ?? "",
                            PosterPath = !string.IsNullOrEmpty(tv.PosterPath) ? IMAGE_BASE_URL + tv.PosterPath : "",
                            BackdropPath = !string.IsNullOrEmpty(tv.BackdropPath) ? "https://image.tmdb.org/t/p/w1280" + tv.BackdropPath : "",
                            ReleaseDate = "",
                            FirstAirDate = tv.FirstAirDate ?? "",
                            VoteAverage = tv.VoteAverage,
                            ContentType = "Serie TV",
                            Language = "en-US"
                        });
                    }
                }

                return allContent.OrderByDescending(x => x.VoteAverage).ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Errore contenuti inglesi: {ex.Message}");
                return new List<TMDbContent>();
            }
        }

        // 📚 DOCUMENTARI POPOLARI
        public async Task<List<TMDbContent>> GetPopularDocumentaries(string language = "it-IT")
        {
            try
            {
                var documentaries = new List<TMDbContent>();
                
                // Cerca documentari tramite genere (99 = Documentary)
                var url = $"{BASE_URL}/discover/movie?api_key={API_KEY}&language={language}&with_genres=99&sort_by=popularity.desc";
                var response = await httpClient.GetStringAsync(url);
                var data = JsonSerializer.Deserialize<TMDbSearchResponse>(response);
                
                if (data?.Results != null)
                {
                    foreach (var doc in data.Results.Take(12))
                    {
                        documentaries.Add(new TMDbContent
                        {
                            Id = doc.Id,
                            Title = doc.Title ?? "Titolo non disponibile",
                            Overview = doc.Overview ?? "",
                            PosterPath = !string.IsNullOrEmpty(doc.PosterPath) ? IMAGE_BASE_URL + doc.PosterPath : "",
                            BackdropPath = !string.IsNullOrEmpty(doc.BackdropPath) ? "https://image.tmdb.org/t/p/w1280" + doc.BackdropPath : "",
                            ReleaseDate = doc.ReleaseDate ?? "",
                            FirstAirDate = "",
                            VoteAverage = doc.VoteAverage,
                            ContentType = "Documentario",
                            Language = language
                        });
                    }
                }

                return documentaries.OrderByDescending(x => x.VoteAverage).ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Errore documentari: {ex.Message}");
                return new List<TMDbContent>();
            }
        }

        // 🎬 DETTAGLI CONTENUTO COMPLETI
        public async Task<TMDbContentDetails?> GetContentDetails(TMDbContent content)
        {
            try
            {
                var endpoint = content.ContentType == "Serie TV" ? "tv" : "movie";
                var url = $"{BASE_URL}/{endpoint}/{content.Id}?api_key={API_KEY}&language={content.Language}&append_to_response=credits,videos";
                
                var response = await httpClient.GetStringAsync(url);
                var data = JsonSerializer.Deserialize<JsonElement>(response);
                
                var details = new TMDbContentDetails
                {
                    Id = content.Id,
                    Title = content.Title,
                    Overview = content.Overview,
                    PosterPath = content.PosterPath,
                    BackdropPath = content.BackdropPath,
                    ReleaseDate = content.ReleaseDate,
                    FirstAirDate = content.FirstAirDate,
                    VoteAverage = content.VoteAverage,
                    ContentType = content.ContentType,
                    Language = content.Language
                };

                // Runtime/Durata
                if (data.TryGetProperty("runtime", out var runtime))
                {
                    details.Runtime = runtime.GetInt32();
                }
                else if (data.TryGetProperty("number_of_seasons", out var seasons))
                {
                    details.Seasons = seasons.GetInt32();
                }

                // Generi
                if (data.TryGetProperty("genres", out var genres))
                {
                    foreach (var genre in genres.EnumerateArray())
                    {
                        if (genre.TryGetProperty("name", out var name))
                        {
                            details.Genres.Add(name.GetString() ?? "");
                        }
                    }
                }

                // Cast
                if (data.TryGetProperty("credits", out var credits) && 
                    credits.TryGetProperty("cast", out var cast))
                {
                    foreach (var actor in cast.EnumerateArray().Take(5))
                    {
                        if (actor.TryGetProperty("name", out var name))
                        {
                            details.Cast.Add(name.GetString() ?? "");
                        }
                    }
                }

                // Trailer YouTube
                if (data.TryGetProperty("videos", out var videos) && 
                    videos.TryGetProperty("results", out var videoResults))
                {
                    foreach (var video in videoResults.EnumerateArray())
                    {
                        if (video.TryGetProperty("site", out var site) && site.GetString() == "YouTube" &&
                            video.TryGetProperty("type", out var type) && type.GetString() == "Trailer" &&
                            video.TryGetProperty("key", out var key))
                        {
                            details.TrailerUrl = $"https://www.youtube.com/watch?v={key.GetString()}";
                            break;
                        }
                    }
                }

                return details;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Errore dettagli contenuto: {ex.Message}");
                return null;
            }
        }

        // 📅 OTTIENI TITOLI IN ARRIVO QUESTA SETTIMANA
        public async Task<List<TMDbContent>> GetUpcomingThisWeek(string language = "it-IT")
        {
            try
            {
                var results = new List<TMDbContent>();
                
                // Calcola date: oggi e tra 7 giorni
                var today = DateTime.Now.ToString("yyyy-MM-dd");
                var nextWeek = DateTime.Now.AddDays(7).ToString("yyyy-MM-dd");
                
                // Film in arrivo questa settimana
                var movieUrl = $"{BASE_URL}/discover/movie?api_key={API_KEY}&language={language}&region=IT&release_date.gte={today}&release_date.lte={nextWeek}&sort_by=release_date.asc";
                var movieResponse = await httpClient.GetStringAsync(movieUrl);
                var movieData = JsonSerializer.Deserialize<TMDbSearchResponse>(movieResponse);
                
                if (movieData?.Results != null)
                {
                    foreach (var movie in movieData.Results.Take(10))
                    {
                        results.Add(new TMDbContent
                        {
                            Id = movie.Id,
                            Title = movie.Title ?? "Titolo non disponibile",
                            Overview = movie.Overview ?? "",
                            PosterPath = !string.IsNullOrEmpty(movie.PosterPath) ? IMAGE_BASE_URL + movie.PosterPath : "",
                            BackdropPath = !string.IsNullOrEmpty(movie.BackdropPath) ? "https://image.tmdb.org/t/p/w1280" + movie.BackdropPath : "",
                            ReleaseDate = movie.ReleaseDate ?? "",
                            VoteAverage = movie.VoteAverage,
                            ContentType = "movie",
                            Language = language
                        });
                    }
                }
                
                // Serie TV in arrivo questa settimana
                var tvUrl = $"{BASE_URL}/discover/tv?api_key={API_KEY}&language={language}&first_air_date.gte={today}&first_air_date.lte={nextWeek}&sort_by=first_air_date.asc";
                var tvResponse = await httpClient.GetStringAsync(tvUrl);
                var tvData = JsonSerializer.Deserialize<TMDbSearchResponse>(tvResponse);
                
                if (tvData?.Results != null)
                {
                    foreach (var tv in tvData.Results.Take(10))
                    {
                        results.Add(new TMDbContent
                        {
                            Id = tv.Id,
                            Title = tv.Name ?? "Titolo non disponibile",
                            Overview = tv.Overview ?? "",
                            PosterPath = !string.IsNullOrEmpty(tv.PosterPath) ? IMAGE_BASE_URL + tv.PosterPath : "",
                            BackdropPath = !string.IsNullOrEmpty(tv.BackdropPath) ? "https://image.tmdb.org/t/p/w1280" + tv.BackdropPath : "",
                            FirstAirDate = tv.FirstAirDate ?? "",
                            VoteAverage = tv.VoteAverage,
                            ContentType = "tv",
                            Language = language
                        });
                    }
                }
                
                return results.OrderBy(r => r.ReleaseDate != "" ? r.ReleaseDate : r.FirstAirDate).ToList();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TMDb] Errore caricamento upcoming: {ex.Message}");
                return new List<TMDbContent>();
            }
        }

        public void Dispose()
        {
            httpClient?.Dispose();
        }
    }

    // 🎬 MODELLI DATI TMDB
    public class TMDbContent
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string Overview { get; set; } = "";
        public string PosterPath { get; set; } = "";
        public string BackdropPath { get; set; } = "";
        public string ReleaseDate { get; set; } = "";  // Per film
        public string FirstAirDate { get; set; } = "";  // Per serie TV
        public double VoteAverage { get; set; }
        public string ContentType { get; set; } = "";
        public string Language { get; set; } = "";
    }

    public class TMDbContentDetails : TMDbContent
    {
        public int Runtime { get; set; }
        public int Seasons { get; set; }
        public List<string> Genres { get; set; } = new();
        public List<string> Cast { get; set; } = new();
        public string TrailerUrl { get; set; } = "";
    }

    // 🔍 MODELLI RISPOSTA API
    public class TMDbSearchResponse
    {
        [JsonPropertyName("results")]
        public List<TMDbMovieResult> Results { get; set; } = new();
    }

    public class TMDbMovieResult
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("overview")]
        public string? Overview { get; set; }

        [JsonPropertyName("poster_path")]
        public string? PosterPath { get; set; }

        [JsonPropertyName("backdrop_path")]
        public string? BackdropPath { get; set; }

        [JsonPropertyName("release_date")]
        public string? ReleaseDate { get; set; }

        [JsonPropertyName("first_air_date")]
        public string? FirstAirDate { get; set; }

        [JsonPropertyName("vote_average")]
        public double VoteAverage { get; set; }
    }
}
