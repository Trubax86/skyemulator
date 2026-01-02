using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace SKYEmulator
{
    /// <summary>
    /// Elemento documentario da YouTube
    /// </summary>
    public class DocumentaryItem
    {
        public string VideoId { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string ThumbnailUrl { get; set; } = "";
        public DateTime PublishedAt { get; set; }
        public string ChannelTitle { get; set; } = "";
        public string ChannelId { get; set; } = "";
        public int ViewCount { get; set; }
        public string Duration { get; set; } = "";
        public int DurationSeconds { get; set; }
    }

    /// <summary>
    /// Parametri di ricerca per documentari
    /// </summary>
    public class DocumentarySearchParams
    {
        public string Query { get; set; } = "";
        public string Genre { get; set; } = ""; // storia, scienza, natura, etc.
        public DateTime? MinDate { get; set; }
        public int? MaxDurationMinutes { get; set; }
        public int? MinDurationMinutes { get; set; }
        public string OrderBy { get; set; } = "relevance"; // relevance, viewCount, date
        public int MaxResults { get; set; } = 50;
    }

    /// <summary>
    /// Manager per ricerca documentari su YouTube
    /// </summary>
    public class DocumentarySearchManager
    {
        private const string YouTubeApiBaseUrl = "https://www.googleapis.com/youtube/v3";
        private readonly string _apiKey;
        private readonly HttpClient _httpClient;

        public DocumentarySearchManager(string apiKey)
        {
            _apiKey = apiKey;
            _httpClient = new HttpClient();
        }

        /// <summary>
        /// Ricerca documentari su YouTube
        /// </summary>
        public async Task<List<DocumentaryItem>> SearchDocumentariesAsync(DocumentarySearchParams searchParams)
        {
            try
            {
                var results = new List<DocumentaryItem>();

                // Costruisci query di ricerca
                string query = $"{searchParams.Query} documentario";
                if (!string.IsNullOrEmpty(searchParams.Genre))
                {
                    query += $" {searchParams.Genre}";
                }

                DebugWindow.AddDebugMessage($"🔍 [Documentary] Parametri ricerca -> QueryBase='{searchParams.Query}', GenreTag='{searchParams.Genre}', MinDate={searchParams.MinDate}, MinDur={searchParams.MinDurationMinutes}, MaxDur={searchParams.MaxDurationMinutes}, OrderBy='{searchParams.OrderBy}'");
                DebugWindow.AddDebugMessage($"🔍 [Documentary] Query finale inviata a YouTube: '{query}'");

                // Ricerca video
                var searchUrl = BuildSearchUrl(query, searchParams);
                DebugWindow.AddDebugMessage($"🌐 [Documentary] Search URL: {searchUrl}");

                var searchResponse = await _httpClient.GetAsync(searchUrl);
                DebugWindow.AddDebugMessage($"🌐 [Documentary] Search HTTP status: {(int)searchResponse.StatusCode} {searchResponse.ReasonPhrase}");

                if (!searchResponse.IsSuccessStatusCode)
                {
                    var errorBody = await searchResponse.Content.ReadAsStringAsync();
                    DebugWindow.AddDebugMessage($"❌ [Documentary] Search error body: {errorBody}");
                    if ((int)searchResponse.StatusCode == 403)
                    {
                        DebugWindow.AddDebugMessage("⚠️ [Documentary] HTTP 403: possibile quota API YouTube esaurita o chiave non valida.");
                    }
                    searchResponse.EnsureSuccessStatusCode();
                }

                var searchContent = await searchResponse.Content.ReadAsStringAsync();
                var searchJson = JsonSerializer.Deserialize<JsonElement>(searchContent);

                if (searchJson.TryGetProperty("items", out var items))
                {
                    var videoIds = new List<string>();

                    foreach (var item in items.EnumerateArray())
                    {
                        if (item.TryGetProperty("id", out var idObj) && 
                            idObj.TryGetProperty("videoId", out var videoId))
                        {
                            videoIds.Add(videoId.GetString() ?? "");
                        }
                    }

                    // Ottieni dettagli video (durata, viewCount, etc.)
                    if (videoIds.Count > 0)
                    {
                        results = await GetVideoDetailsAsync(videoIds, searchParams);
                    }
                }

                DebugWindow.AddDebugMessage($"🎬 [Documentary] Trovati {results.Count} documentari per: {searchParams.Query}");
                return results;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Documentary] Errore ricerca: {ex.Message}");
                return new List<DocumentaryItem>();
            }
        }

        /// <summary>
        /// Costruisce URL per ricerca YouTube
        /// </summary>
        private string BuildSearchUrl(string query, DocumentarySearchParams searchParams)
        {
            var url = $"{YouTubeApiBaseUrl}/search?";
            url += $"key={_apiKey}";
            url += $"&q={Uri.EscapeDataString(query)}";
            url += $"&type=video";
            url += $"&part=snippet";
            url += $"&maxResults={searchParams.MaxResults}";
            url += $"&order={searchParams.OrderBy}";
            url += $"&relevanceLanguage=it";

            if (searchParams.MinDate.HasValue)
            {
                url += $"&publishedAfter={searchParams.MinDate:yyyy-MM-ddTHH:mm:ssZ}";
            }

            return url;
        }

        /// <summary>
        /// Ottiene dettagli completi dei video (durata, viewCount, etc.)
        /// </summary>
        private async Task<List<DocumentaryItem>> GetVideoDetailsAsync(List<string> videoIds, DocumentarySearchParams searchParams)
        {
            try
            {
                var results = new List<DocumentaryItem>();
                var videoIdString = string.Join(",", videoIds);

                var detailsUrl = $"{YouTubeApiBaseUrl}/videos?";
                detailsUrl += $"key={_apiKey}";
                detailsUrl += $"&id={videoIdString}";
                detailsUrl += $"&part=snippet,statistics,contentDetails";

                DebugWindow.AddDebugMessage($"🌐 [Documentary] Details URL: {detailsUrl}");

                var response = await _httpClient.GetAsync(detailsUrl);
                DebugWindow.AddDebugMessage($"🌐 [Documentary] Details HTTP status: {(int)response.StatusCode} {response.ReasonPhrase}");

                if (!response.IsSuccessStatusCode)
                {
                    var errorBody = await response.Content.ReadAsStringAsync();
                    DebugWindow.AddDebugMessage($"❌ [Documentary] Details error body: {errorBody}");
                    if ((int)response.StatusCode == 403)
                    {
                        DebugWindow.AddDebugMessage("⚠️ [Documentary] HTTP 403 sui dettagli: possibile quota API YouTube esaurita.");
                    }
                    response.EnsureSuccessStatusCode();
                }

                var content = await response.Content.ReadAsStringAsync();
                var json = JsonSerializer.Deserialize<JsonElement>(content);

                if (json.TryGetProperty("items", out var items))
                {
                    foreach (var item in items.EnumerateArray())
                    {
                        var documentary = ParseVideoItem(item);

                        // Applica filtri
                        if (ShouldIncludeVideo(documentary, searchParams))
                        {
                            results.Add(documentary);
                        }
                    }
                }

                return results.OrderByDescending(d => d.PublishedAt).ToList();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Documentary] Errore dettagli video: {ex.Message}");
                return new List<DocumentaryItem>();
            }
        }

        /// <summary>
        /// Estrae informazioni da un item video
        /// </summary>
        private DocumentaryItem ParseVideoItem(JsonElement item)
        {
            var documentary = new DocumentaryItem();

            // ID
            if (item.TryGetProperty("id", out var id))
            {
                documentary.VideoId = id.GetString() ?? "";
            }

            // Snippet (titolo, descrizione, thumbnail, data)
            if (item.TryGetProperty("snippet", out var snippet))
            {
                documentary.Title = snippet.TryGetProperty("title", out var title) 
                    ? title.GetString() ?? "" : "";
                
                documentary.Description = snippet.TryGetProperty("description", out var desc) 
                    ? desc.GetString() ?? "" : "";
                
                documentary.ChannelTitle = snippet.TryGetProperty("channelTitle", out var channel) 
                    ? channel.GetString() ?? "" : "";
                
                documentary.ChannelId = snippet.TryGetProperty("channelId", out var channelId) 
                    ? channelId.GetString() ?? "" : "";

                if (snippet.TryGetProperty("publishedAt", out var pubDate) && 
                    DateTime.TryParse(pubDate.GetString(), out var parsedDate))
                {
                    documentary.PublishedAt = parsedDate;
                }

                // Thumbnail
                if (snippet.TryGetProperty("thumbnails", out var thumbnails))
                {
                    if (thumbnails.TryGetProperty("high", out var highThumb))
                    {
                        documentary.ThumbnailUrl = highThumb.TryGetProperty("url", out var thumbUrl) 
                            ? thumbUrl.GetString() ?? "" : "";
                    }
                    else if (thumbnails.TryGetProperty("medium", out var mediumThumb))
                    {
                        documentary.ThumbnailUrl = mediumThumb.TryGetProperty("url", out var thumbUrl) 
                            ? thumbUrl.GetString() ?? "" : "";
                    }
                }
            }

            // Statistics (viewCount)
            if (item.TryGetProperty("statistics", out var stats))
            {
                if (stats.TryGetProperty("viewCount", out var viewCount) && 
                    int.TryParse(viewCount.GetString(), out var views))
                {
                    documentary.ViewCount = views;
                }
            }

            // ContentDetails (durata)
            if (item.TryGetProperty("contentDetails", out var details))
            {
                if (details.TryGetProperty("duration", out var duration))
                {
                    var durationStr = duration.GetString() ?? "";
                    documentary.Duration = durationStr;
                    documentary.DurationSeconds = ParseISO8601Duration(durationStr);
                }
            }

            return documentary;
        }

        /// <summary>
        /// Converte durata ISO8601 (PT1H30M45S) in secondi
        /// </summary>
        private int ParseISO8601Duration(string duration)
        {
            try
            {
                // Formato: PT[n]H[n]M[n]S
                var timespan = System.Xml.XmlConvert.ToTimeSpan(duration);
                return (int)timespan.TotalSeconds;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// Verifica se il video rispetta i filtri
        /// </summary>
        private bool ShouldIncludeVideo(DocumentaryItem video, DocumentarySearchParams searchParams)
        {
            // Filtro durata massima
            if (searchParams.MaxDurationMinutes.HasValue)
            {
                var maxSeconds = searchParams.MaxDurationMinutes.Value * 60;
                if (video.DurationSeconds > maxSeconds)
                    return false;
            }

            // Filtro durata minima
            if (searchParams.MinDurationMinutes.HasValue)
            {
                var minSeconds = searchParams.MinDurationMinutes.Value * 60;
                if (video.DurationSeconds < minSeconds)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Formatta durata in formato leggibile (1h 30m 45s)
        /// </summary>
        public static string FormatDuration(int seconds)
        {
            if (seconds <= 0) return "0s";

            var hours = seconds / 3600;
            var minutes = (seconds % 3600) / 60;
            var secs = seconds % 60;

            var parts = new List<string>();
            if (hours > 0) parts.Add($"{hours}h");
            if (minutes > 0) parts.Add($"{minutes}m");
            if (secs > 0) parts.Add($"{secs}s");

            return string.Join(" ", parts);
        }

        /// <summary>
        /// Formatta data in formato leggibile
        /// </summary>
        public static string FormatDate(DateTime date)
        {
            var now = DateTime.Now;
            var diff = now - date;

            if (diff.TotalDays < 1)
                return "Oggi";
            else if (diff.TotalDays < 7)
                return $"{(int)diff.TotalDays}g fa";
            else if (diff.TotalDays < 30)
                return $"{(int)(diff.TotalDays / 7)}w fa";
            else if (diff.TotalDays < 365)
                return $"{(int)(diff.TotalDays / 30)}m fa";
            else
                return date.ToString("dd/MM/yyyy");
        }
    }
}
