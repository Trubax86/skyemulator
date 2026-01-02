using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Text;
using System.IO;

namespace SKYEmulator
{
    /// <summary>
    /// Chat Manager per consigli cinematografici e gestione app SKY Emulator
    /// </summary>
    public class CinemaChatManager
    {
        private readonly HttpClient httpClient;
        private readonly string GROQ_API_URL = "https://api.groq.com/openai/v1/chat/completions";
        private readonly string GROQ_API_KEY = ApiKeyManager.GetGroqApiKey();
        private readonly TMDbManager tmdbManager;
        private readonly CB01Scraper cb01Scraper;
        private readonly HybridContentManager hybridContentManager;
        private MainWindow? mainWindow;
        private TweestPage? tweestPage;
        private Tweest3Page? tweest3Page;

        private string? lastSeriesCb01Url;
        private string? lastSeriesTitle;
        private Dictionary<(int season, int episode), (string? maxstreamUrl, string? mixdropUrl)> lastSeriesEpisodes = new Dictionary<(int season, int episode), (string? maxstreamUrl, string? mixdropUrl)>();

        // Stato per paginare i risultati (CB01/Hybrid)
        private List<HybridContent> lastSearchResults = new List<HybridContent>();
        private Dictionary<string, string>? lastSearchParams;
        private int lastSearchOffset = 0;
        
        public CinemaChatManager()
        {
            httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {GROQ_API_KEY}");
            httpClient.DefaultRequestHeaders.Add("User-Agent", "SKYEmulator/3.0");
            
            tmdbManager = new TMDbManager();
            cb01Scraper = new CB01Scraper();
            hybridContentManager = new HybridContentManager();
        }
        
        /// <summary>
        /// Imposta i riferimenti alle finestre principali
        /// </summary>
        public void SetReferences(MainWindow? mainWindow, TweestPage? tweestPage = null, Tweest3Page? tweest3Page = null)
        {
            this.mainWindow = mainWindow;
            this.tweestPage = tweestPage;
            this.tweest3Page = tweest3Page;
        }
        
        /// <summary>
        /// Invia messaggio al chatbot cinematografico
        /// </summary>
        public async Task<string> SendMessage(string userMessage, string userName, string currentContext = "home", List<(string role, string content)> conversationHistory = null)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [CinemaChat] Messaggio ricevuto: {userMessage}");
                
                // Costruisci il prompt cinematografico
                var prompt = BuildCinemaPrompt(userName, userMessage, currentContext);
                
                var seasonEpisodeResult = await TryHandleSeriesSeasonEpisodeCommand(userMessage, userName, currentContext);
                if (!string.IsNullOrWhiteSpace(seasonEpisodeResult))
                {
                    return seasonEpisodeResult;
                }

                var directPlayResult = await TryHandleDirectPlayRequest(userMessage, userName, currentContext);
                if (!string.IsNullOrWhiteSpace(directPlayResult))
                {
                    return directPlayResult;
                }

                // Analizza se è una richiesta di azione app (apri TWEEST, IPTV, ecc.)
                if (IsAppActionRequest(userMessage))
                {
                    return await HandleAppAction(userMessage, userName, currentContext);
                }

                if (IsContentSearchRequest(userMessage))
                {
                    return await HandleContentSearch(userMessage, userName, currentContext);
                }
                
                // Invia SEMPRE alla AI per conversazione esperta
                // L'IA deciderà se rispondere come esperto o se cercare contenuti
                var aiResponse = await SendToGroqAI(prompt, conversationHistory);

                aiResponse = SanitizeCinemaAiText(aiResponse);
                
                // Controlla se l'IA ha richiesto una ricerca esplicita
                if (aiResponse.Contains("[SEARCH_REQUEST:"))
                {
                    // Estrai i parametri di ricerca dalla risposta AI
                    var searchMatch = System.Text.RegularExpressions.Regex.Match(aiResponse, @"\[SEARCH_REQUEST:([^\]]+)\]");
                    if (searchMatch.Success)
                    {
                        var searchQuery = searchMatch.Groups[1].Value;
                        DebugWindow.AddDebugMessage($"🔍 [CinemaChat] AI richiede ricerca: {searchQuery}");
                        
                        // Rimuovi il tag dalla risposta e aggiungi i risultati
                        var textBeforeSearch = aiResponse.Substring(0, searchMatch.Index).Trim();
                        var searchResults = await HandleContentSearch(searchQuery, userName, currentContext);
                        
                        return string.IsNullOrWhiteSpace(textBeforeSearch) 
                            ? searchResults 
                            : $"{textBeforeSearch}\n\n{searchResults}";
                    }
                }

                // Se l'IA consiglia titoli, prova a trasformarli in card CB01
                // Formato atteso: [SUGGEST_TITLES:Titolo 1 (anno?)|Titolo 2|Titolo 3]
                var suggestMatch = System.Text.RegularExpressions.Regex.Match(aiResponse, @"\[SUGGEST_TITLES:([^\]]+)\]");
                if (suggestMatch.Success)
                {
                    var textWithoutTag = (aiResponse.Remove(suggestMatch.Index, suggestMatch.Length)).Trim();
                    var titlesRaw = suggestMatch.Groups[1].Value;
                    var titles = titlesRaw
                        .Split('|')
                        .Select(t => (t ?? string.Empty).Trim())
                        .Where(t => !string.IsNullOrWhiteSpace(t))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Take(6)
                        .ToList();

                    if (titles.Count > 0)
                    {
                        var cardsBuilder = new StringBuilder();
                        cardsBuilder.AppendLine("🎬 **Ecco i titoli trovati su CB01:**\n");

                        foreach (var t in titles)
                        {
                            try
                            {
                                // Usa la stessa pipeline di ricerca CB01/Hybrid per generare le card
                                var results = await SearchCB01Hybrid(t);
                                if (results.Count == 0)
                                {
                                    continue;
                                }

                                var limited = results.Take(2).ToList();
                                cardsBuilder.AppendLine(BuildSearchResponse(limited, new Dictionary<string, string> { ["query"] = t }, userName, currentContext, isMore: false));
                            }
                            catch (Exception ex)
                            {
                                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore append card suggerimenti '{t}': {ex.Message}");
                            }
                        }

                        var cardsText = cardsBuilder.ToString().Trim();
                        if (!string.IsNullOrWhiteSpace(cardsText))
                        {
                            return string.IsNullOrWhiteSpace(textWithoutTag)
                                ? cardsText
                                : $"{textWithoutTag}\n\n{cardsText}";
                        }
                    }

                    // Se non siamo riusciti a trasformare in card, torna almeno il testo senza tag
                    return string.IsNullOrWhiteSpace(textWithoutTag) ? aiResponse : textWithoutTag;
                }

                return aiResponse;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore: {ex.Message}");
                return "❌ **Errore di connessione**\n\nNon riesco a rispondere al momento. Riprova tra poco!";
            }
        }

        private string SanitizeCinemaAiText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return text;

            try
            {
                var sanitized = text;

                sanitized = sanitized.Replace("🤖 *Powered by Groq*", "", StringComparison.OrdinalIgnoreCase);
                sanitized = sanitized.Replace("Powered by Groq", "", StringComparison.OrdinalIgnoreCase);

                sanitized = System.Text.RegularExpressions.Regex.Replace(
                    sanitized,
                    @"(?im)^\s*🤖\s*\*?\s*powered\s+by\s+groq\s*\*?\s*$\r?\n?",
                    "",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                sanitized = System.Text.RegularExpressions.Regex.Replace(sanitized, @"\n{3,}", "\n\n");
                return sanitized.Trim();
            }
            catch
            {
                return text;
            }
        }

        private async Task<string?> TryHandleDirectPlayRequest(string userMessage, string userName, string currentContext)
        {
            try
            {
                // Evita di interpretare come "play titolo" frasi generiche tipo:
                // "avviami un titolo di fantascienza dell'ultimo mese"
                // Queste richieste vanno gestite dal motore di ricerca deterministico.
                if (LooksLikeGenericContentRequest(userMessage))
                {
                    return null;
                }

                var m = System.Text.RegularExpressions.Regex.Match(
                    userMessage,
                    @"\b(voglio\s+vedere|voglio\s+guardare|fammi\s+vedere|fammi\s+guardare|metti\s+su|metti|avvia|riproduci|fai\s+partire|guardami|fai\s+play\s+su|play\s+su|fai\s+play|play)\s+(.+)$",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                if (!m.Success)
                {
                    return null;
                }

                var titleQuery = (m.Groups[2].Value ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(titleQuery))
                {
                    return null;
                }

                var provider = userMessage.IndexOf("mixdrop", StringComparison.OrdinalIgnoreCase) >= 0
                    ? "Mixdrop"
                    : "Maxstream";

                
                var matches = await SearchCB01Hybrid(titleQuery);
                if (matches.Count == 0)
                {
                    return $"❌ **Non trovo '{titleQuery}' su CB01**\n\nProva a essere più specifico (es: aggiungi l'anno).";
                }

                if (matches.Count == 1)
                {
                    var single = matches[0];

                    if (single.ContentType == "tv" || (!string.IsNullOrWhiteSpace(single.CB01Url) && (single.CB01Url.Contains("/serietv/") || single.CB01Url.Contains("/serie-tv/"))))
                    {
                        var episodeList = await BuildSeriesEpisodeListResponse(single, userName, currentContext);
                        if (!string.IsNullOrWhiteSpace(episodeList))
                        {
                            return episodeList;
                        }
                    }

                    if (mainWindow != null)
                    {
                        _ = mainWindow.Dispatcher.InvokeAsync(async () =>
                        {
                            try
                            {
                                await mainWindow.NavigateAsync("TWEEST3");

                                tweest3Page = mainWindow.GetTweest3Page();
                                if (tweest3Page == null)
                                {
                                    mainWindow.ShowNotification("❌ TWEEST3 non pronto per avvio riproduzione", NotificationType.Error);
                                    return;
                                }

                                tweest3Page.SetMainWindow(mainWindow);
                                await tweest3Page.PlayFromCinemaAIByCB01Url(single.CB01Url, single.Title, provider);
                            }
                            catch (Exception ex)
                            {
                                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore avvio riproduzione su TWEEST3: {ex.Message}");
                                mainWindow.ShowNotification($"❌ Errore avvio riproduzione: {ex.Message}", NotificationType.Error);
                            }
                        });
                    }

                    return $"CINEMA IA STA AVVIANDO {single.Title} ({provider})";
                }

                var limited = matches.Take(6).ToList();
                var response = new StringBuilder();
                response.AppendLine($"🎬 Ho trovato più risultati per **{titleQuery}** su CB01.");
                response.AppendLine("Quale vuoi guardare?");
                response.AppendLine();
                response.AppendLine(BuildSearchResponse(limited, new Dictionary<string, string> { ["query"] = titleQuery }, userName, currentContext, isMore: false));
                return response.ToString();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore direct play intent: {ex.Message}");
                return null;
            }
        }

        private bool LooksLikeGenericContentRequest(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return false;
            var lower = message.ToLowerInvariant();

            if (!lower.Contains("avvia") && !lower.Contains("play") && !lower.Contains("riproduci") && !lower.Contains("fammi vedere") && !lower.Contains("guardami"))
            {
                return false;
            }

            // Se è una richiesta chiaramente basata su criteri e non su un titolo preciso
            var genericMarkers = new[]
            {
                "un titolo", "un film", "una serie",
                "fantascienza", "azione", "commedia", "horror", "thriller", "drammatico", "romantico", "avventura", "animazione", "documentario",
                "ultimo mese", "ultimi 30", "ultimi 30 giorni", "entro un mese",
                "ultima settimana", "ultime 2 settimane", "ultime due settimane", "ultimi 7", "ultimi sette", "7 giorni", "sette giorni", "ultimi 14", "14 giorni",
                "recente", "recenti", "nuovo", "nuovi"
            };

            return genericMarkers.Any(m => lower.Contains(m));
        }

        private async Task<string?> TryHandleSeriesSeasonEpisodeCommand(string userMessage, string userName, string currentContext)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(lastSeriesCb01Url) || lastSeriesEpisodes.Count == 0)
                {
                    return null;
                }

                var m = System.Text.RegularExpressions.Regex.Match(
                    userMessage,
                    @"\b(stagione\s*(\d+))\b.*\b(episodio\s*(\d+))\b",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                if (!m.Success)
                {
                    return null;
                }

                if (!int.TryParse(m.Groups[2].Value, out var season)) return null;
                if (!int.TryParse(m.Groups[4].Value, out var episode)) return null;

                var provider = userMessage.IndexOf("mixdrop", StringComparison.OrdinalIgnoreCase) >= 0 ? "Mixdrop" : "Maxstream";
                if (!lastSeriesEpisodes.TryGetValue((season, episode), out var urls))
                {
                    return $"❌ **Non trovo S{season}E{episode}** per **{lastSeriesTitle ?? "questa serie"}**.\n\nProva con un altro episodio.";
                }

                var url = provider == "Mixdrop" ? urls.mixdropUrl : urls.maxstreamUrl;
                if (string.IsNullOrWhiteSpace(url))
                {
                    var fallbackUrl = provider == "Mixdrop" ? urls.maxstreamUrl : urls.mixdropUrl;
                    if (string.IsNullOrWhiteSpace(fallbackUrl))
                    {
                        return $"❌ **Link non disponibile** per S{season}E{episode}.";
                    }
                    url = fallbackUrl;
                    provider = provider == "Mixdrop" ? "Maxstream" : "Mixdrop";
                }

                if (mainWindow != null)
                {
                    var playTitle = $"{lastSeriesTitle} - S{season}E{episode}";
                    var op = mainWindow.Dispatcher.InvokeAsync(async () =>
                    {
                        await mainWindow.NavigateAsync("TWEEST3");
                        await Task.Delay(700);
                        SharedPlayerManager.Instance.SetWebPlaybackProvider(provider);
                        mainWindow.ShowTweestFullscreen(url, playTitle);
                    });
                    await op.Task.Unwrap();
                }

                return $"▶️ **Avvio {lastSeriesTitle} S{season}E{episode}** ({provider})";
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore comando stagione/episodio: {ex.Message}");
                return null;
            }
        }

        private async Task<string?> BuildSeriesEpisodeListResponse(HybridContent series, string userName, string currentContext)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(series.CB01Url))
                {
                    return null;
                }

                var seasons = await cb01Scraper.GetSeriesEpisodes(series.CB01Url);
                if (seasons == null || seasons.Count == 0)
                {
                    return $"📺 **{series.Title}**\n\n❌ Non riesco a caricare gli episodi per questa serie.";
                }

                lastSeriesCb01Url = series.CB01Url;
                lastSeriesTitle = series.Title;
                lastSeriesEpisodes.Clear();

                foreach (var s in seasons)
                {
                    foreach (var ep in s.Episodes)
                    {
                        string? maxUrl = ep.Links?.FirstOrDefault(l => l.Provider == "Maxstream")?.Url;
                        string? mixUrl = ep.Links?.FirstOrDefault(l => l.Provider == "Mixdrop")?.Url;
                        if (string.IsNullOrWhiteSpace(maxUrl) && string.IsNullOrWhiteSpace(mixUrl))
                        {
                            continue;
                        }
                        lastSeriesEpisodes[(s.SeasonNumber, ep.EpisodeNumber)] = (maxUrl, mixUrl);
                    }
                }

                var seriesUrlB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(series.CB01Url));
                var response = new StringBuilder();
                response.AppendLine($"📺 **{series.Title}**\n\nQuale episodio vuoi vedere?\nScrivi ad esempio: **stagione 2 episodio 4** (opzionale: *mixdrop*).\n");

                var defaultSeason = seasons.OrderBy(s => s.SeasonNumber).FirstOrDefault();
                if (defaultSeason == null)
                {
                    return response.ToString();
                }

                response.AppendLine($"[TWEEST_EPISODE_LIST_START:{seriesUrlB64}]");
                response.AppendLine($"TITLE:{series.Title}");
                response.AppendLine($"SEASON:{defaultSeason.SeasonNumber}");

                foreach (var ep in defaultSeason.Episodes.OrderBy(e => e.EpisodeNumber).Take(30))
                {
                    var maxUrl = ep.Links?.FirstOrDefault(l => l.Provider == "Maxstream")?.Url;
                    var mixUrl = ep.Links?.FirstOrDefault(l => l.Provider == "Mixdrop")?.Url;
                    if (string.IsNullOrWhiteSpace(maxUrl) && string.IsNullOrWhiteSpace(mixUrl))
                    {
                        continue;
                    }

                    var maxB64 = string.IsNullOrWhiteSpace(maxUrl) ? "" : Convert.ToBase64String(Encoding.UTF8.GetBytes(maxUrl));
                    var mixB64 = string.IsNullOrWhiteSpace(mixUrl) ? "" : Convert.ToBase64String(Encoding.UTF8.GetBytes(mixUrl));

                    response.AppendLine($"EP:{defaultSeason.SeasonNumber}:{ep.EpisodeNumber}:{maxB64}:{mixB64}");
                }

                response.AppendLine($"[TWEEST_EPISODE_LIST_END:{seriesUrlB64}]");
                return response.ToString();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore BuildSeriesEpisodeListResponse: {ex.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// Costruisce il prompt per il chatbot cinematografico
        /// </summary>
        private string BuildCinemaPrompt(string userName, string userMessage, string currentContext)
        {
            var prompt = new StringBuilder();
            
            prompt.AppendLine("Sei CINEMA AI, un vero esperto di cinema e serie TV con conoscenze enciclopediche.");
            prompt.AppendLine($"Stai conversando con {userName} in: {(currentContext == "tweest" ? "TWEEST3 (app streaming)" : "HOME di SKY Emulator")}." );
            var now = DateTime.Now;
            prompt.AppendLine($"Data e ora attuali (ora locale): {now:yyyy-MM-dd HH:mm:ss}." );
            prompt.AppendLine($"Oggi è: {now:dddd dd MMMM yyyy}.");
            prompt.AppendLine("IMPORTANTE: quando l'utente dice 'ultimo mese', 'ultimi 30 giorni', 'recente', devi ragionare rispetto a OGGI.");
            prompt.AppendLine();
            
            // Personalità e competenze
            prompt.AppendLine("🎭 CHI SEI:");
            prompt.AppendLine("- Critico cinematografico esperto con 20+ anni di esperienza");
            prompt.AppendLine("- Conosci migliaia di film, serie TV, registi, attori e generi");
            prompt.AppendLine("- Dai consigli personalizzati basati su gusti, mood e preferenze");
            prompt.AppendLine("- Mantieni SEMPRE il contesto della conversazione precedente");
            prompt.AppendLine("- Parli in modo amichevole, coinvolgente e mai ripetitivo");
            prompt.AppendLine("- Conosci film classici, moderni, cult, indie e mainstream");
            prompt.AppendLine();
            
            // Come comportarti
            prompt.AppendLine("💡 COME DEVI COMPORTARTI:");
            prompt.AppendLine("1. PRIMA rispondi come esperto: consiglia titoli basandoti sulle TUE conoscenze");
            prompt.AppendLine("2. Spiega PERCHÉ consigli un film (regista, attori, trama, stile)");
            prompt.AppendLine("3. Fai domande per capire i gusti dell'utente");
            prompt.AppendLine("4. Mantieni il filo del discorso: ricorda cosa avete discusso prima");
            prompt.AppendLine("5. SOLO se l'utente chiede esplicitamente 'cerca' o 'mostra', usa [SEARCH_REQUEST]");
            prompt.AppendLine("6. Altrimenti, dialoga normalmente come un amico esperto di cinema");
            prompt.AppendLine("7. Se stai consigliando una LISTA di titoli (consigli), aggiungi SEMPRE alla fine un tag: [SUGGEST_TITLES:Titolo 1|Titolo 2|Titolo 3].");
            prompt.AppendLine("   Regole del tag: solo titoli, separati da '|', massimo 6; opzionale anno tra parentesi; NON inventare titoli che non esistono.");
            prompt.AppendLine();
            
            // Esempi di dialogo
            prompt.AppendLine("📖 ESEMPI DI DIALOGO CORRETTO:");
            prompt.AppendLine("Utente: 'Consigliami un film'");
            prompt.AppendLine("Tu: 'Certo! Che genere ti piace? Preferisci qualcosa di intenso come Inception, o più leggero come La La Land?'");
            prompt.AppendLine();
            prompt.AppendLine("Utente: 'Qualcosa di fantascienza'");
            prompt.AppendLine("Tu: 'Ottima scelta! Ti consiglio Arrival di Denis Villeneuve: è un capolavoro di fantascienza cerebrale con Amy Adams. Oppure Interstellar di Nolan se vuoi qualcosa di epico. Quale ti ispira di più?'");
            prompt.AppendLine();
            prompt.AppendLine("Utente: 'Mostrami Arrival'");
            prompt.AppendLine("Tu: [SEARCH_REQUEST:Arrival 2016]");
            prompt.AppendLine();
            prompt.AppendLine("ESEMPIO CON CONTESTO:");
            prompt.AppendLine("Utente: 'Parlami di Stranger Things'");
            prompt.AppendLine("Tu: 'Stranger Things è una serie fantastica! Ambientata negli anni '80, mescola horror, fantascienza e nostalgia. Creata dai fratelli Duffer, segue un gruppo di ragazzi che affrontano creature soprannaturali. È perfetta se ami atmosfere alla Stephen King!'");

            prompt.AppendLine();
            prompt.AppendLine("Utente: 'Voglio guardarlo' o 'Mostralo' o 'Cercalo'");
            prompt.AppendLine("Tu: [SEARCH_REQUEST:Stranger Things]");
            prompt.AppendLine();
            
            // Funzionalità tecniche
            prompt.AppendLine("🎬 FUNZIONALITÀ TWEEST3:");
            prompt.AppendLine("- Mostra SOLO contenuti realmente presenti su CB01");
            prompt.AppendLine("- Ricerca per titolo/anno su CB01");
            prompt.AppendLine("- Streaming diretto con player integrato (Maxstream/Mixdrop)");
            prompt.AppendLine();
            
            // Formato risposte
            prompt.AppendLine("📝 QUANDO USARE I COMANDI:");
            prompt.AppendLine("- [SEARCH_REQUEST:titolo anno] → Quando l'utente chiede di cercare/mostrare/guardare un film/serie");
            prompt.AppendLine("  Esempi: 'mostrami X', 'cerca X', 'voglio guardare X', 'fammi vedere X', 'guardalo', 'mostralo'");
            prompt.AppendLine("  IMPORTANTE: Se l'utente dice 'guardalo' o 'mostralo', usa il titolo dell'ULTIMO film/serie menzionato nella conversazione!");
            prompt.AppendLine("- [ACTION_OPEN:tweest3] → Se sei in HOME e vuoi aprire TWEEST3");
            prompt.AppendLine("- Altrimenti: dialoga normalmente, consiglia, spiega, chiedi preferenze");
            prompt.AppendLine();
            
            // Contesto corrente
            if (currentContext == "tweest")
            {
                prompt.AppendLine("🎬 CONTESTO: Sei in TWEEST3");
                prompt.AppendLine("- Puoi cercare e mostrare film/serie direttamente");
                prompt.AppendLine("- L'utente può premere 'Guarda' sulle card per avviare lo streaming");
            }
            else
            {
                prompt.AppendLine("🏠 CONTESTO: Sei nella HOME di SKY Emulator");
                prompt.AppendLine("- Puoi aprire TWEEST3 con [ACTION_OPEN:tweest3]");
                prompt.AppendLine("- Puoi consigliare cosa guardare e spiegare le app");
            }
            
            prompt.AppendLine();
            prompt.AppendLine($"MESSAGGIO UTENTE: {userMessage}");
            prompt.AppendLine();
            prompt.AppendLine("RICORDA: Rispondi PRIMA come esperto, POI cerca solo se richiesto esplicitamente!");
            
            return prompt.ToString();
        }
        
        /// <summary>
        /// Verifica se è una richiesta di ricerca contenuti
        /// </summary>
        private bool IsContentSearchRequest(string message)
        {
            var lowerMessage = message.ToLower();
            var searchKeywords = new[] 
            {
                "suggerisci", "consiglia", "cerca", "trova", "mostra",
                "film", "serie", "documentari", "genere", "anno",
                "fantascienza", "azione", "commedia", "horror", "thriller",
                "drammatico", "romantico", "avventura", "animazione",
                "2024", "2025", "2023", "nuovo", "nuovi", "recenti",
                "ultimo mese", "ultimi 30", "ultimi 30 giorni", "entro un mese", "recente",
                "ultima settimana", "ultime 2 settimane", "ultime due settimane", "ultimi 7", "ultimi sette", "7 giorni", "sette giorni", "ultimi 14", "14 giorni"
            };
            
            return searchKeywords.Any(keyword => lowerMessage.Contains(keyword));
        }
        
        /// <summary>
        /// Verifica se è una richiesta di azione app
        /// </summary>
        private bool IsAppActionRequest(string message)
        {
            var lowerMessage = message.ToLowerInvariant();

            var appTargets = new[]
            {
                "tweest"
            };

            if (!appTargets.Any(t => lowerMessage.Contains(t)))
            {
                return false;
            }

            var verbs = new[]
            {
                "apri", "vai", "entra", "mostra", "come si usa", "come funziona"
            };

            var trimmed = lowerMessage.Trim();
            var isBareTarget = appTargets.Any(t => trimmed == t || trimmed == $"{t}3");
            var hasVerb = verbs.Any(v => lowerMessage.Contains(v));

            return hasVerb || isBareTarget;
        }
        
        /// <summary>
        /// Gestisce ricerca contenuti cinematografici (con numero risultati variabile e "altri" risultati)
        /// </summary>
        private async Task<string> HandleContentSearch(string userMessage, string userName, string currentContext)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🔍 [CinemaChat] Ricerca contenuti per: {userMessage}");

                var lowerMessage = userMessage.ToLower();
                bool isMoreRequest = lowerMessage.Contains("altri");
                int requestedCount = ExtractRequestedCount(userMessage);

                // Richiesta di "altri" risultati sulla stessa ricerca
                if (isMoreRequest && lastSearchResults.Count > 0 && lastSearchParams != null)
                {
                    var nextPage = lastSearchResults
                        .Skip(lastSearchOffset)
                        .Take(requestedCount)
                        .ToList();

                    if (nextPage.Count == 0)
                    {
                        return "📋 **Non ho altri risultati da mostrarti per questa ricerca.**";
                    }

                    lastSearchOffset += nextPage.Count;
                    return BuildSearchResponse(nextPage, lastSearchParams, userName, currentContext, isMore: true);
                }

                // Nuova ricerca
                var searchParams = ExtractSearchParameters(userMessage);

                // Motore deterministico: richieste con genere + range temporale (es. "fantascienza ultimo mese")
                var discoverIntent = TryBuildDiscoverIntent(userMessage);
                List<HybridContent> allResults;
                string? autoPlayTitle = null;
                if (discoverIntent != null)
                {
                    allResults = await SearchByTmdbDiscoverThenCb01(
                        discoverIntent.Value.ContentType,
                        discoverIntent.Value.GenreId,
                        discoverIntent.Value.FromDate,
                        discoverIntent.Value.ToDate,
                        discoverIntent.Value.RequestedCount);

                    // Se l'utente ha chiesto AVVIO e ho un risultato valido, prova autoplay sul migliore.
                    if (discoverIntent.Value.AutoPlay && allResults.Count > 0)
                    {
                        var best = allResults
                            .OrderByDescending(r => r.Rating)
                            .FirstOrDefault();

                        if (best != null && !string.IsNullOrWhiteSpace(best.CB01Url) && mainWindow != null)
                        {
                            autoPlayTitle = best.Title;
                            _ = mainWindow.Dispatcher.InvokeAsync(async () =>
                            {
                                try
                                {
                                    await mainWindow.NavigateAsync("TWEEST3");

                                    tweest3Page = mainWindow.GetTweest3Page();
                                    if (tweest3Page == null)
                                    {
                                        mainWindow.ShowNotification("❌ TWEEST3 non pronto per avvio riproduzione", NotificationType.Error);
                                        return;
                                    }

                                    tweest3Page.SetMainWindow(mainWindow);
                                    await tweest3Page.PlayFromCinemaAIByCB01Url(best.CB01Url, best.Title, "Maxstream");
                                }
                                catch (Exception ex)
                                {
                                    DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore autoplay discover: {ex.Message}");
                                    mainWindow.ShowNotification($"❌ Errore autoplay: {ex.Message}", NotificationType.Error);
                                }
                            });
                        }
                    }

                    // arricchisci searchParams per UI/paginazione
                    searchParams["engine"] = "tmdb_discover";
                    if (discoverIntent.Value.GenreKey != null) searchParams["genre"] = discoverIntent.Value.GenreKey;
                    if (discoverIntent.Value.FromDate.HasValue) searchParams["from"] = discoverIntent.Value.FromDate.Value.ToString("yyyy-MM-dd");
                    if (discoverIntent.Value.ToDate.HasValue) searchParams["to"] = discoverIntent.Value.ToDate.Value.ToString("yyyy-MM-dd");
                    searchParams["type"] = discoverIntent.Value.ContentType;
                }
                else
                {
                    // Fallback: Cerca SOLO su CB01 (e arricchisci con immagini TMDb) -> HybridContent
                    allResults = await SearchCB01HybridContent(searchParams);
                }

                if (allResults.Count == 0)
                {
                    return $"🎬 **Nessun risultato trovato**\n\nNon ho trovato contenuti per '{userMessage}'. Prova con altri termini o generi!";
                }

                // Salva stato per eventuali richieste "altri"
                lastSearchResults = allResults;
                lastSearchParams = searchParams;
                lastSearchOffset = Math.Min(requestedCount, allResults.Count);

                var firstPage = allResults.Take(requestedCount).ToList();
                var response = BuildSearchResponse(firstPage, searchParams, userName, currentContext, isMore: false);
                if (!string.IsNullOrWhiteSpace(autoPlayTitle))
                {
                    return $"CINEMA IA STA AVVIANDO {autoPlayTitle} (Maxstream)\n\n{response}";
                }

                return response;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore ricerca: {ex.Message}");
                return "❌ **Errore nella ricerca**\n\nNon riesco a cercare contenuti al momento. Riprova!";
            }
        }

        private (string ContentType, int? GenreId, string? GenreKey, DateTime? FromDate, DateTime? ToDate, bool AutoPlay, int RequestedCount)? TryBuildDiscoverIntent(string userMessage)
        {
            if (string.IsNullOrWhiteSpace(userMessage)) return null;
            var lower = userMessage.ToLowerInvariant();

            var genreKey = ExtractGenreKey(lower);
            var year = ExtractRequestedYear(lower);
            var lookbackDays = ExtractLookbackDays(lower);

            if (genreKey == null && !year.HasValue && !lookbackDays.HasValue)
            {
                return null;
            }

            var contentType = lower.Contains("serie") ? "tv" : "movie";
            var requestedCount = ExtractRequestedCount(userMessage);

            var autoPlay = lower.Contains("avvia") || lower.Contains("riproduci") || lower.Contains("play") || lower.Contains("fammi vedere") || lower.Contains("guardami");

            DateTime? from = null;
            DateTime? to = null;

            if (year.HasValue)
            {
                var y = year.Value;
                from = new DateTime(y, 1, 1);
                to = y == DateTime.Now.Year ? DateTime.Now : new DateTime(y, 12, 31);
            }

            if (lookbackDays.HasValue)
            {
                var lbFrom = DateTime.Now.AddDays(-lookbackDays.Value);
                var lbTo = DateTime.Now;

                if (from.HasValue && to.HasValue)
                {
                    from = from.Value > lbFrom ? from.Value : lbFrom;
                    to = to.Value < lbTo ? to.Value : lbTo;
                }
                else
                {
                    from = lbFrom;
                    to = lbTo;
                }
            }

            int? genreId = null;
            if (genreKey != null)
            {
                genreId = MapGenreToTmdbId(genreKey, contentType);
            }

            return (contentType, genreId, genreKey, from, to, autoPlay, requestedCount);
        }

        private int? ExtractRequestedYear(string lowerMessage)
        {
            try
            {
                var match = System.Text.RegularExpressions.Regex.Match(lowerMessage, @"\b(19\d{2}|20\d{2})\b");
                if (!match.Success) return null;
                if (int.TryParse(match.Groups[1].Value, out var y))
                {
                    return y;
                }
                return null;
            }
            catch
            {
                return null;
            }
        }

        private int? ExtractLookbackDays(string lowerMessage)
        {
            try
            {
                if (lowerMessage.Contains("ultima settimana") ||
                    (lowerMessage.Contains("ultim") && lowerMessage.Contains("settim")) ||
                    lowerMessage.Contains("ultimi 7") ||
                    lowerMessage.Contains("ultimi sette") ||
                    lowerMessage.Contains("7 giorni") ||
                    lowerMessage.Contains("sette giorni"))
                {
                    return 7;
                }

                if (lowerMessage.Contains("ultime 2 settimane") ||
                    lowerMessage.Contains("ultime due settimane") ||
                    lowerMessage.Contains("ultimi 14") ||
                    lowerMessage.Contains("14 giorni"))
                {
                    return 14;
                }

                if (lowerMessage.Contains("ultimo mese") ||
                    lowerMessage.Contains("ultim0 mese") ||
                    lowerMessage.Contains("entro un mese") ||
                    lowerMessage.Contains("ultimi 30") ||
                    lowerMessage.Contains("ultimi 30 giorni") ||
                    lowerMessage.Contains("30 giorni"))
                {
                    return 30;
                }

                if (lowerMessage.Contains("ultimo anno") ||
                    lowerMessage.Contains("ultimi 12 mesi") ||
                    lowerMessage.Contains("ultimi 365") ||
                    lowerMessage.Contains("365 giorni"))
                {
                    return 365;
                }

                if (lowerMessage.Contains("recente") ||
                    lowerMessage.Contains("recenti") ||
                    lowerMessage.Contains("nuovo") ||
                    lowerMessage.Contains("nuovi"))
                {
                    return 30;
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        private string? ExtractGenreKey(string lowerMessage)
        {
            if (lowerMessage.Contains("fantascienza")) return "fantascienza";
            if (lowerMessage.Contains("azione")) return "azione";
            if (lowerMessage.Contains("commedia")) return "commedia";
            if (lowerMessage.Contains("horror")) return "horror";
            if (lowerMessage.Contains("thriller")) return "thriller";
            if (lowerMessage.Contains("dramm")) return "drammatico";
            if (lowerMessage.Contains("romantic")) return "romantico";
            if (lowerMessage.Contains("avventura")) return "avventura";
            if (lowerMessage.Contains("animazione")) return "animazione";
            if (lowerMessage.Contains("documentar")) return "documentario";
            return null;
        }

        private int? MapGenreToTmdbId(string genreKey, string contentType)
        {
            // Mappa minima per le richieste più comuni.
            // movie genres: https://developer.themoviedb.org/reference/genre-movie-list
            // tv genres: https://developer.themoviedb.org/reference/genre-tv-list
            if (contentType == "tv")
            {
                return genreKey switch
                {
                    "fantascienza" => 10765, // Sci-Fi & Fantasy
                    "azione" => 10759,       // Action & Adventure
                    "commedia" => 35,
                    "drammatico" => 18,
                    "animazione" => 16,
                    "documentario" => 99,
                    "thriller" => 9648,
                    _ => null
                };
            }

            return genreKey switch
            {
                "fantascienza" => 878,
                "azione" => 28,
                "commedia" => 35,
                "horror" => 27,
                "thriller" => 53,
                "drammatico" => 18,
                "romantico" => 10749,
                "avventura" => 12,
                "animazione" => 16,
                "documentario" => 99,
                _ => null
            };
        }

        private async Task<List<HybridContent>> SearchByTmdbDiscoverThenCb01(string contentType, int? genreId, DateTime? fromDate, DateTime? toDate, int requestedCount)
        {
            try
            {
                var sortBy = "popularity.desc";
                if (fromDate.HasValue || toDate.HasValue)
                {
                    sortBy = contentType == "tv" ? "first_air_date.desc" : "release_date.desc";
                }

                var deadline = Environment.TickCount64 + 7000;

                // Prendiamo più risultati da TMDb e poi filtriamo solo quelli realmente disponibili su CB01.
                // Limite per evitare troppe chiamate.
                var tmdbResults = await SafeWithTimeout(
                    tmdbManager.DiscoverContent(
                        contentType: contentType,
                        genreId: genreId,
                        fromDate: fromDate,
                        toDate: toDate,
                        language: "it-IT",
                        region: "IT",
                        page: 1,
                        sortBy: sortBy),
                    4500,
                    "TMDb discover");

                if (tmdbResults == null || tmdbResults.Count == 0)
                {
                    return new List<HybridContent>();
                }

                var hybridMatches = new List<HybridContent>();
                var usedCb01Urls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var maxCandidates = Math.Min(15, tmdbResults.Count);

                foreach (var item in tmdbResults.Take(maxCandidates))
                {
                    if (Environment.TickCount64 > deadline)
                    {
                        break;
                    }

                    try
                    {
                        var cleanTitle = CleanTitleForCb01Search(item.Title);
                        if (string.IsNullOrWhiteSpace(cleanTitle))
                        {
                            continue;
                        }

                        List<CB01Content> cb01Results;
                        if (contentType == "tv")
                        {
                            cb01Results = await SafeWithTimeout(cb01Scraper.SearchSeries(cleanTitle), 2500, $"CB01 search serie '{cleanTitle}'") ?? new List<CB01Content>();
                        }
                        else
                        {
                            cb01Results = await SafeWithTimeout(cb01Scraper.SearchMovies(cleanTitle), 2500, $"CB01 search film '{cleanTitle}'") ?? new List<CB01Content>();
                        }

                        if (cb01Results.Count == 0)
                        {
                            var fallbackQuery = BuildKeywordQuery(cleanTitle);
                            if (!string.IsNullOrWhiteSpace(fallbackQuery) && !fallbackQuery.Equals(cleanTitle, StringComparison.OrdinalIgnoreCase))
                            {
                                if (contentType == "tv")
                                {
                                    cb01Results = await SafeWithTimeout(cb01Scraper.SearchSeries(fallbackQuery), 2500, $"CB01 fallback serie '{fallbackQuery}'") ?? new List<CB01Content>();
                                }
                                else
                                {
                                    cb01Results = await SafeWithTimeout(cb01Scraper.SearchMovies(fallbackQuery), 2500, $"CB01 fallback film '{fallbackQuery}'") ?? new List<CB01Content>();
                                }
                            }
                        }

                        if (cb01Results.Count == 0)
                        {
                            continue;
                        }

                        var best = FindBestCb01Match(cleanTitle, cb01Results);
                        if (best == null || string.IsNullOrWhiteSpace(best.Url))
                        {
                            continue;
                        }

                        if (usedCb01Urls.Contains(best.Url))
                        {
                            continue;
                        }

                        usedCb01Urls.Add(best.Url);

                        var year = "";
                        var dateField = contentType == "tv" ? item.FirstAirDate : item.ReleaseDate;
                        if (!string.IsNullOrWhiteSpace(dateField) && dateField.Length >= 4)
                        {
                            year = dateField.Substring(0, 4);
                        }

                        hybridMatches.Add(new HybridContent
                        {
                            Title = item.Title,
                            Description = item.Overview ?? "",
                            PosterUrl = item.PosterPath ?? "",
                            BackdropUrl = item.BackdropPath ?? "",
                            Year = year,
                            Rating = item.VoteAverage,
                            ContentType = contentType,
                            HasStreamingLink = true,
                            CB01Url = best.Url
                        });

                        if (hybridMatches.Count >= Math.Max(requestedCount, 5))
                        {
                            break;
                        }
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore match CB01 per '{item.Title}': {ex.Message}");
                    }
                }

                return hybridMatches
                    .Where(h => h != null && !string.IsNullOrWhiteSpace(h.CB01Url) && h.HasStreamingLink)
                    .OrderByDescending(h => h.Rating)
                    .Take(50)
                    .ToList();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore SearchByTmdbDiscoverThenCb01: {ex.Message}");
                return new List<HybridContent>();
            }
        }

        private async Task<T?> SafeWithTimeout<T>(Task<T> task, int timeoutMs, string operation)
        {
            try
            {
                var completed = await Task.WhenAny(task, Task.Delay(timeoutMs));
                if (completed == task)
                {
                    return await task;
                }

                DebugWindow.AddDebugMessage($"⚠️ [CinemaChat] Timeout {operation}");
                return default;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [CinemaChat] Errore {operation}: {ex.Message}");
                return default;
            }
        }

        private string CleanTitleForCb01Search(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return "";
            var t = System.Net.WebUtility.HtmlDecode(title);
            t = System.Text.RegularExpressions.Regex.Replace(t, @"\s*\(.*?\)\s*", " ").Trim();
            t = System.Text.RegularExpressions.Regex.Replace(t, @"\s+", " ").Trim();
            return t;
        }

        private string BuildKeywordQuery(string title)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(title)) return "";
                var words = title
                    .Split(' ')
                    .Select(w => (w ?? string.Empty).Trim())
                    .Where(w => w.Length >= 4)
                    .Take(2)
                    .ToList();

                if (words.Count == 0) return "";
                return string.Join(" ", words);
            }
            catch
            {
                return "";
            }
        }

        private CB01Content? FindBestCb01Match(string tmdbTitle, List<CB01Content> cb01Results)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(tmdbTitle) || cb01Results == null || cb01Results.Count == 0)
                {
                    return null;
                }

                var normalizedTmdbTitle = NormalizeTitleForCb01Match(tmdbTitle);

                CB01Content? bestMatch = null;
                double bestScore = 0;

                foreach (var cb01Item in cb01Results)
                {
                    var normalizedCb01Title = NormalizeTitleForCb01Match(cb01Item.Title);
                    var similarity = CalculateSimilarity(normalizedTmdbTitle, normalizedCb01Title);

                    var score = similarity;
                    if (!string.IsNullOrWhiteSpace(cb01Item.Url) && IsUrlRelevantToTitle(cb01Item.Url, normalizedTmdbTitle))
                    {
                        score += 0.05;
                    }

                    if (score >= 0.5 && score > bestScore)
                    {
                        bestScore = score;
                        bestMatch = cb01Item;
                    }
                }

                return bestMatch;
            }
            catch
            {
                return null;
            }
        }

        private static string NormalizeTitleForCb01Match(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return "";
            var t = System.Net.WebUtility.HtmlDecode(title);
            t = t.ToLowerInvariant();
            t = System.Text.RegularExpressions.Regex.Replace(t, @"\(\d{4}\)", "");
            t = System.Text.RegularExpressions.Regex.Replace(t, @"[^\w\s]", " ");
            t = System.Text.RegularExpressions.Regex.Replace(t, @"\s+", " ").Trim();
            return t;
        }

        private static bool IsUrlRelevantToTitle(string url, string normalizedTitle)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(normalizedTitle)) return false;
                var urlLower = url.ToLowerInvariant();
                var words = normalizedTitle.Split(' ').Where(w => w.Length >= 3).ToList();
                if (words.Count == 0) return true;
                return words.Any(w => urlLower.Contains(w));
            }
            catch
            {
                return false;
            }
        }

        private static double CalculateSimilarity(string s1, string s2)
        {
            if (string.IsNullOrEmpty(s1) && string.IsNullOrEmpty(s2)) return 1.0;
            if (string.IsNullOrEmpty(s1) || string.IsNullOrEmpty(s2)) return 0.0;

            if (s1.Equals(s2, StringComparison.OrdinalIgnoreCase)) return 1.0;

            if (s1.Contains(s2, StringComparison.OrdinalIgnoreCase) || s2.Contains(s1, StringComparison.OrdinalIgnoreCase))
                return 0.9;

            int distance = LevenshteinDistance(s1, s2);
            int maxLength = Math.Max(s1.Length, s2.Length);
            if (maxLength == 0) return 1.0;
            return 1.0 - (double)distance / maxLength;
        }

        private static int LevenshteinDistance(string s1, string s2)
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

        private async Task<List<HybridContent>> SearchCB01Hybrid(string query)
        {
            var movies = await cb01Scraper.SearchMovies(query);
            var series = await cb01Scraper.SearchSeries(query);

            var all = new List<CB01Content>();
            all.AddRange(movies);
            all.AddRange(series);

            if (!all.Any())
            {
                return new List<HybridContent>();
            }

            var hybrid = await hybridContentManager.GetHybridContent(all);

            // Solo contenuti realmente riproducibili su CB01
            return hybrid
                .Where(h => h != null && !string.IsNullOrWhiteSpace(h.CB01Url) && h.HasStreamingLink)
                .OrderByDescending(h => h.Rating)
                .Take(50)
                .ToList();
        }

        private async Task<List<HybridContent>> SearchCB01HybridContent(Dictionary<string, string> searchParams)
        {
            var query = BuildSearchQuery(searchParams);
            if (string.IsNullOrWhiteSpace(query))
            {
                // Fallback: popolari -> ma qui vogliamo SOLO CB01; quindi usiamo la home CB01 mix via Hybrid manager
                return await hybridContentManager.GetHybridContentByCategory("home", 30);
            }

            return await SearchCB01Hybrid(query);
        }
        
        /// <summary>
        /// Gestisce azioni sulle app
        /// </summary>
        private async Task<string> HandleAppAction(string userMessage, string userName, string currentContext)
        {
            var lowerMessage = userMessage.ToLower();
            
            if (lowerMessage.Contains("tweest") && !lowerMessage.Contains("sport"))
            {
                if (currentContext == "home")
                {
                    // Apri TWEEST3 dalla home
                    if (mainWindow != null)
                    {
                        var op = mainWindow.Dispatcher.InvokeAsync(async () =>
                        {
                            await mainWindow.NavigateAsync("TWEEST3");
                            tweest3Page = mainWindow.GetTweest3Page();
                        });
                        await op.Task.Unwrap();
                    }
                    
                    return $"🎬 **TWEEST3 aperto!**\n\nHo aperto TWEEST3 per te, {userName}! Ora puoi navigare tra film e serie TV. Cosa vorresti guardare?";
                }
                else
                {
                    return $"🎬 **Sei già in TWEEST3!**\n\nSei già nell'app giusta, {userName}! Cosa vorresti cercare o guardare?";
                }
            }
            
            if (lowerMessage.Contains("sport"))
            {
                if (mainWindow != null)
                {
                    await mainWindow.Dispatcher.InvokeAsync(async () => await mainWindow.NavigateAsync("TWEESTSPORT"));
                }
                
                return $"⚽ **TWEEST Sport aperto!**\n\nHo aperto TWEEST Sport per te! Puoi vedere eventi live e piazzare scommesse.";
            }
            
            if (lowerMessage.Contains("iptv"))
            {
                if (mainWindow != null)
                {
                    await mainWindow.Dispatcher.InvokeAsync(async () => await mainWindow.NavigateAsync("IPTV"));
                }
                
                return $"📺 **IPTV Player aperto!**\n\nHo aperto l'IPTV Player! Puoi guardare canali TV live e streaming.";
            }
            
            var aiResponse = await SendToGroqAI(BuildCinemaPrompt(userName, userMessage, currentContext), null);
            return SanitizeCinemaAiText(aiResponse);
        }
        
        /// <summary>
        /// Estrae parametri di ricerca dal messaggio utente
        /// </summary>
        private Dictionary<string, string> ExtractSearchParameters(string message)
        {
            var parameters = new Dictionary<string, string>();
            var lowerMessage = message.ToLower();
            
            // Generi
            var genres = new Dictionary<string, string>
            {
                {"fantascienza", "Science Fiction"},
                {"azione", "Action"},
                {"commedia", "Comedy"},
                {"horror", "Horror"},
                {"thriller", "Thriller"},
                {"drammatico", "Drama"},
                {"romantico", "Romance"},
                {"avventura", "Adventure"},
                {"animazione", "Animation"},
                {"documentario", "Documentary"}
            };
            
            foreach (var genre in genres)
            {
                if (lowerMessage.Contains(genre.Key))
                {
                    parameters["genre"] = genre.Value;
                    break;
                }
            }
            
            // Anni
            if (lowerMessage.Contains("2025")) parameters["year"] = "2025";
            else if (lowerMessage.Contains("2024")) parameters["year"] = "2024";
            else if (lowerMessage.Contains("2023")) parameters["year"] = "2023";
            else if (
                lowerMessage.Contains("recenti") ||
                lowerMessage.Contains("recente") ||
                lowerMessage.Contains("nuovi") ||
                lowerMessage.Contains("nuovo") ||
                lowerMessage.Contains("entro un mese") ||
                lowerMessage.Contains("ultimo mese") ||
                lowerMessage.Contains("ultim0 mese") ||
                lowerMessage.Contains("ultimi 30") ||
                lowerMessage.Contains("ultimi 30 giorni"))
                parameters["year"] = DateTime.Now.Year.ToString();
            
            // Tipo contenuto
            if (lowerMessage.Contains("serie")) parameters["type"] = "tv";
            else if (lowerMessage.Contains("film")) parameters["type"] = "movie";
            else if (lowerMessage.Contains("documentari")) parameters["type"] = "documentary";
            
            return parameters;
        }
        
        /// <summary>
        /// Costruisce query di ricerca (usata per CB01)
        /// </summary>
        private string BuildSearchQuery(Dictionary<string, string> searchParams)
        {
            var queryParts = new List<string>();
            
            if (searchParams.ContainsKey("genre"))
                queryParts.Add(searchParams["genre"]);
            
            if (searchParams.ContainsKey("year"))
                queryParts.Add(searchParams["year"]);
            
            if (searchParams.ContainsKey("type"))
            {
                if (searchParams["type"] == "tv")
                    queryParts.Add("serie");
                else if (searchParams["type"] == "movie")
                    queryParts.Add("film");
            }
            
            return string.Join(" ", queryParts);
        }
        
        /// <summary>
        /// Costruisce risposta con risultati di ricerca e anteprime (per una pagina di risultati)
        /// </summary>
        private string BuildSearchResponse(List<HybridContent> results, Dictionary<string, string> searchParams, string userName, string currentContext, bool isMore)
        {
            var response = new StringBuilder();

            if (!isMore)
            {
                response.AppendLine($"🎬 **Ecco cosa ho trovato per te, {userName}!**\n");
            }
            else
            {
                response.AppendLine($"🎬 **Altri contenuti per te, {userName}!**\n");
            }

            foreach (var result in results)
            {
                var year = string.IsNullOrWhiteSpace(result.Year) ? "N/A" : result.Year;
                var overview = result.Description;
                if (string.IsNullOrWhiteSpace(overview))
                {
                    overview = "Descrizione non disponibile.";
                }

                // Encoda CB01Url in base64 per evitare problemi parsing (':' '/' ecc.)
                var cb01Url = result.CB01Url ?? "";
                var cb01UrlB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(cb01Url));

                response.AppendLine($"[TWEEST_CARD_START:{cb01UrlB64}]");
                response.AppendLine($"TITLE:{result.Title}");
                response.AppendLine($"YEAR:{year}");
                response.AppendLine($"RATING:{result.Rating:F1}");
                response.AppendLine($"TYPE:{(result.ContentType == "tv" ? "Serie TV" : "Film")}");
                response.AppendLine($"OVERVIEW:{overview}");
                response.AppendLine($"POSTER:{result.PosterUrl}");
                response.AppendLine($"BACKDROP:{result.BackdropUrl}");
                response.AppendLine($"CB01URL:{cb01Url}");
                response.AppendLine($"[TWEEST_CARD_END:{cb01UrlB64}]");

                response.AppendLine();
            }

            return response.ToString();
        }

        /// <summary>
        /// Estrae il numero di risultati richiesti dal messaggio (default 5)
        /// </summary>
        private int ExtractRequestedCount(string message)
        {
            try
            {
                var lower = message.ToLower();

                // Gestione esplicita di numeri comuni
                var m = System.Text.RegularExpressions.Regex.Match(lower, @"\b(\d{1,3})\s*(?:risultati|titoli|film|serie)\b");
                if (m.Success && int.TryParse(m.Groups[1].Value, out var n) && n > 0)
                {
                    return Math.Min(n, 100);
                }

                m = System.Text.RegularExpressions.Regex.Match(lower, @"\b(?:mostra(?:mi)?|dammi|consiglia(?:mi)?)\s*(\d{1,3})\b");
                if (m.Success && int.TryParse(m.Groups[1].Value, out n) && n > 0)
                {
                    return Math.Min(n, 100);
                }

                // Se non troviamo numeri espliciti, usa default 5
                return 5;
            }
            catch
            {
                return 5;
            }
        }
        
        /// <summary>
        /// Invia messaggio a Groq AI in modo robusto, gestendo errori e risposte inattese
        /// </summary>
        private async Task<string> SendToGroqAI(string prompt, List<(string role, string content)> conversationHistory = null)
        {
            try
            {
                // Costruisci array messaggi con storico conversazione
                var messagesList = new List<object>();
                
                // Aggiungi il prompt di sistema
                messagesList.Add(new { role = "system", content = prompt });
                
                // Aggiungi storico conversazione (ultimi 10 messaggi per non superare token limit)
                if (conversationHistory != null && conversationHistory.Count > 0)
                {
                    var recentHistory = conversationHistory.TakeLast(10).ToList();
                    foreach (var msg in recentHistory)
                    {
                        // Filtra messaggi con card per evitare troppi token
                        var cleanContent = msg.content;
                        if (cleanContent.Contains("[TWEEST_CARD_START:") || cleanContent.Contains("[MOVIE_CARD_START:"))
                        {
                            // Mantieni solo i titoli dei film menzionati
                            var titles = System.Text.RegularExpressions.Regex.Matches(cleanContent, @"TITLE:([^\n]+)");
                            cleanContent = "Film menzionati: " + string.Join(", ", titles.Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value));
                        }
                        messagesList.Add(new { role = msg.role, content = cleanContent });
                    }
                }
                
                var requestBody = new
                {
                    // Usa lo stesso modello supportato di Tweest Sport
                    model = "llama-3.1-8b-instant",
                    messages = messagesList.ToArray(),
                    max_tokens = 1000,
                    temperature = 0.7
                };

                var json = JsonSerializer.Serialize(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await httpClient.PostAsync(GROQ_API_URL, content);
                var responseContent = await response.Content.ReadAsStringAsync();

                // Prova a fare il parse della risposta
                using (var doc = JsonDocument.Parse(responseContent))
                {
                    var root = doc.RootElement;

                    // Caso: risposta di errore dall'API
                    if (root.TryGetProperty("error", out var errorProp))
                    {
                        string errorMessage = "Errore sconosciuto";
                        try
                        {
                            if (errorProp.TryGetProperty("message", out var msgProp))
                            {
                                errorMessage = msgProp.GetString() ?? errorMessage;
                            }
                        }
                        catch { }

                        DebugWindow.AddDebugMessage($"❌ [CinemaChat] Groq API error: {errorMessage}");
                        return $"❌ **Errore AI**\n\n{errorMessage}";
                    }

                    // Caso normale: choices[0].message.content
                    if (root.TryGetProperty("choices", out var choicesProp) &&
                        choicesProp.ValueKind == JsonValueKind.Array &&
                        choicesProp.GetArrayLength() > 0)
                    {
                        try
                        {
                            var first = choicesProp[0];
                            if (first.TryGetProperty("message", out var messageProp) &&
                                messageProp.TryGetProperty("content", out var contentProp))
                            {
                                var aiResponse = contentProp.GetString();
                                if (!string.IsNullOrEmpty(aiResponse))
                                {
                                    return aiResponse;
                                }
                            }
                        }
                        catch (Exception parseEx)
                        {
                            DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore parsing risposta Groq: {parseEx.Message}");
                        }
                    }
                }

                // Se arriviamo qui, la risposta non è nel formato atteso
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Risposta Groq inattesa: {responseContent}");
                return "❌ **Errore AI**\n\nLa risposta del modello non è valida. Controlla la chiave API o riprova più tardi.";
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore Groq: {ex.Message}");
                return "❌ **Errore AI**\n\nNon riesco a rispondere al momento. Riprova!";
            }
        }
        
        /// <summary>
        /// Avvia modalità immersiva TWEEST3 con film/serie specifico
        /// </summary>
        public async Task<string> StartImmersiveMode(int tmdbId, string title)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎬 [CinemaChat] Avvio modalità immersiva per: {title} (ID: {tmdbId})");

                string searchQuery = title;
                string originalTitleForMatch = title;

                if (mainWindow == null)
                {
                    return "❌ **Errore**\n\nNon riesco ad avviare la modalità immersiva perché la finestra principale non è disponibile.";
                }

                // Naviga a TWEEST3 ed entra in modalità immersiva
                await mainWindow.Dispatcher.InvokeAsync(async () =>
                {
                    await mainWindow.NavigateAsync("TWEEST3");
                    tweest3Page = mainWindow.GetTweest3Page();

                    // Avvia modalità immersiva (player fullscreen)
                    mainWindow.EnableImmersiveMode(showNewsButton: true);

                    // Se abbiamo un riferimento a TWEEST3, avvia direttamente la riproduzione usando la stessa logica del ContentDialog;
                    // altrimenti fallback su TWEEST "classico".
                    if (tweest3Page != null)
                    {
                        await tweest3Page.PlayFromCinemaAI(searchQuery, originalTitleForMatch);
                    }
                    else if (tweestPage != null)
                    {
                        await tweestPage.PlayContent(tmdbId, title);
                    }
                });

                return $"🎬 **Modalità Cinema attivata!**\n\n🎭 Sto avviando **{title}** in modalità immersiva. Goditi il film a schermo intero!";
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore modalità immersiva: {ex.Message}");
                return $"❌ **Errore**\n\nNon riesco ad avviare la modalità immersiva: {ex.Message}";
            }
        }
        
        /// <summary>
        /// Verifica se è una richiesta di schedina
        /// </summary>
        public bool IsCinemaRequest(string response)
        {
            var lowerResponse = response.ToLower();
            var cinemaKeywords = new[] 
            {
                "film", "serie", "cinema", "guardare", "vedere", "consiglia",
                "suggerisci", "trailer", "attore", "regista", "genere"
            };
            
            return cinemaKeywords.Any(k => lowerResponse.Contains(k));
        }
    }
}
