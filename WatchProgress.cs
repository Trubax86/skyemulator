using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SKYEmulator
{
    // 📊 CLASSE PER TRACCIARE IL PROGRESSO DI VISIONE (NETFLIX-STYLE)
    public class WatchProgressItem
    {
        public string Title { get; set; } = "";
        public string CB01Url { get; set; } = "";
        public string PosterUrl { get; set; } = "";
        public string BackdropUrl { get; set; } = "";
        public string ContentType { get; set; } = "movie"; // "movie" o "tv"
        
        // PER FILM
        public int WatchedSeconds { get; set; } = 0; // Secondi guardati
        public int TotalSeconds { get; set; } = 0; // Durata totale (0 = sconosciuta)
        
        // PER SERIE TV
        public int CurrentSeason { get; set; } = 1;
        public int CurrentEpisode { get; set; } = 1;
        public int TotalSeasons { get; set; } = 0;
        public int TotalEpisodes { get; set; } = 0;
        
        public DateTime LastWatched { get; set; } = DateTime.Now;
        
        // CALCOLA PERCENTUALE PROGRESSO
        public int ProgressPercentage
        {
            get
            {
                if (ContentType == "tv")
                {
                    // Serie TV: progresso basato su episodi
                    if (TotalEpisodes > 0)
                    {
                        int watchedEpisodes = (CurrentSeason - 1) * (TotalEpisodes / Math.Max(1, TotalSeasons)) + CurrentEpisode;
                        return Math.Min(100, (watchedEpisodes * 100) / TotalEpisodes);
                    }
                    return 0;
                }
                else
                {
                    // Film: progresso basato su tempo
                    if (TotalSeconds > 0)
                    {
                        return Math.Min(100, (WatchedSeconds * 100) / TotalSeconds);
                    }
                    return 0;
                }
            }
        }
        
        // TESTO PROGRESSO HUMAN-READABLE
        public string ProgressText
        {
            get
            {
                if (ContentType == "tv")
                {
                    return $"S{CurrentSeason}E{CurrentEpisode}";
                }
                else
                {
                    if (TotalSeconds > 0)
                    {
                        int minutes = WatchedSeconds / 60;
                        int totalMinutes = TotalSeconds / 60;
                        return $"{minutes}/{totalMinutes} min";
                    }
                    return "In corso...";
                }
            }
        }
    }
    
    // 📊 MANAGER PER SALVARE/CARICARE PROGRESSO
    public static class WatchProgressManager
    {
        private static readonly string progressFilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SKYEmulator",
            "watch_progress.json"
        );
        
        // CARICA PROGRESSO DA FILE
        public static List<WatchProgressItem> LoadProgress()
        {
            try
            {
                if (File.Exists(progressFilePath))
                {
                    string json = File.ReadAllText(progressFilePath);
                    var items = JsonSerializer.Deserialize<List<WatchProgressItem>>(json) ?? new List<WatchProgressItem>();
                    
                    // 🔧 PULIZIA DUPLICATI ALL'AVVIO
                    var cleanedItems = RemoveDuplicates(items);
                    
                    DebugWindow.AddDebugMessage($"📂 [Progress] Caricati {items.Count} contenuti, rimossi {items.Count - cleanedItems.Count} duplicati");
                    
                    // Salva se ci sono stati cambiamenti
                    if (cleanedItems.Count != items.Count)
                    {
                        SaveProgress(cleanedItems);
                    }
                    
                    return cleanedItems;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Progress] Errore caricamento: {ex.Message}");
            }
            
            return new List<WatchProgressItem>();
        }
        
        /// <summary>
        /// 🔧 RIMUOVI DUPLICATI DA LISTA ESISTENTE
        /// </summary>
        private static List<WatchProgressItem> RemoveDuplicates(List<WatchProgressItem> items)
        {
            var uniqueItems = new List<WatchProgressItem>();
            var seenTitles = new HashSet<string>();
            var seenUrls = new HashSet<string>();
            
            foreach (var item in items.OrderByDescending(i => i.LastWatched))
            {
                var normalizedTitle = NormalizeTitle(item.Title);
                
                // Controlla se è già presente per URL o titolo
                bool isDuplicate = false;
                
                if (!string.IsNullOrEmpty(item.CB01Url) && seenUrls.Contains(item.CB01Url))
                {
                    isDuplicate = true;
                }
                else if (seenTitles.Contains(normalizedTitle))
                {
                    isDuplicate = true;
                }
                
                if (!isDuplicate)
                {
                    uniqueItems.Add(item);
                    if (!string.IsNullOrEmpty(item.CB01Url))
                        seenUrls.Add(item.CB01Url);
                    seenTitles.Add(normalizedTitle);
                }
                else
                {
                    DebugWindow.AddDebugMessage($"🗑️ [Progress] Rimosso duplicato: '{item.Title}'");
                }
            }
            
            return uniqueItems;
        }
        
        // SALVA PROGRESSO SU FILE
        public static void SaveProgress(List<WatchProgressItem> items)
        {
            try
            {
                // Ordina per data più recente
                items = items.OrderByDescending(i => i.LastWatched).ToList();
                
                // Limita a 50 elementi
                if (items.Count > 50)
                {
                    items = items.Take(50).ToList();
                }
                
                string json = JsonSerializer.Serialize(items, new JsonSerializerOptions { WriteIndented = true });
                
                // Crea directory se non esiste
                string? directory = Path.GetDirectoryName(progressFilePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                
                File.WriteAllText(progressFilePath, json);
                DebugWindow.AddDebugMessage($"💾 [Progress] Salvati {items.Count} contenuti in corso");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Progress] Errore salvataggio: {ex.Message}");
            }
        }
        
        // AGGIORNA O AGGIUNGI PROGRESSO
        public static void UpdateProgress(List<WatchProgressItem> items, WatchProgressItem newItem)
        {
            // 🔧 DEDUPLICAZIONE INTELLIGENTE: Rimuovi duplicati per URL E titolo normalizzato
            var normalizedNewTitle = NormalizeTitle(newItem.Title);
            
            // Rimuovi contenuti con stesso URL O stesso titolo normalizzato
            var duplicates = items.Where(i => 
                i.CB01Url == newItem.CB01Url || 
                NormalizeTitle(i.Title) == normalizedNewTitle
            ).ToList();
            
            foreach (var duplicate in duplicates)
            {
                items.Remove(duplicate);
                DebugWindow.AddDebugMessage($"🗑️ [Progress] Rimosso duplicato: '{duplicate.Title}' (URL: {duplicate.CB01Url})");
            }
            
            // Aggiungi nuovo progresso se:
            // - È appena iniziato (0-5%) → Mostra in "Continua a guardare"
            // - Ha progresso significativo (5-95%) → Mostra con barra
            // - È quasi completato (>95%) → NON mostrare
            if (newItem.ProgressPercentage < 95)
            {
                items.Insert(0, newItem);
                
                if (newItem.ProgressPercentage == 0)
                {
                    DebugWindow.AddDebugMessage($"📊 [Progress] Aggiunto appena iniziato: {newItem.Title} (0%)");
                }
                else
                {
                    DebugWindow.AddDebugMessage($"📊 [Progress] Aggiornato: {newItem.Title} ({newItem.ProgressPercentage}%)");
                }
            }
            else
            {
                DebugWindow.AddDebugMessage($"⏭️ [Progress] Completato, non salvato: {newItem.Title} ({newItem.ProgressPercentage}%)");
            }
            
            SaveProgress(items);
        }
        
        /// <summary>
        /// 🔄 NORMALIZZA TITOLO per confronto (rimuove caratteri speciali, spazi extra, etc.)
        /// </summary>
        private static string NormalizeTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return "";
            
            // Decodifica HTML entities
            string normalized = System.Net.WebUtility.HtmlDecode(title);
            
            // Rimuovi info episodi: "3×03", "1×05", "S01E05", etc.
            normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\s*[-–—]\s*\d+[×xX]\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\s*[-–—]\s*S\d+E\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            
            // Rimuovi info stagioni: "Stagione 4", "Season 2", etc.
            normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\s*[-–—]\s*(Stagione|Season)\s*\d+.*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            
            // Rimuovi "COMPLETA", "ITA", "SUB-ITA", "[HD]", etc.
            normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\s*[-–—]\s*(COMPLETA|ITA|SUB-ITA|HD|4K).*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\[(HD|4K|ITA|SUB-ITA)\]", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            
            // Rimuovi spazi multipli e trim
            normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\s+", " ").Trim();
            
            // Lowercase per confronto case-insensitive
            return normalized.ToLowerInvariant();
        }
    }
}
