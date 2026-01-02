using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace SKYEmulator
{
    /// <summary>
    /// Manager per chat IA Gemini specializzata in sport e scommesse
    /// </summary>
    public class GeminiSportsChatManager
    {
        private const string GEMINI_API_KEY = "AIzaSyD8eBvthjk_0zM5sYtkt4UyLWmQD6AE8FA";
        private const string GEMINI_API_URL = "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.0-flash-exp:generateContent";
        
        private static readonly HttpClient httpClient = new HttpClient();
        private List<ChatMessage> conversationHistory = new List<ChatMessage>();
        private TheOddsAPIManager oddsManager = new TheOddsAPIManager();
        
        // Prompt di sistema per esperto sport
        private const string SYSTEM_PROMPT = @"
Sei un esperto di scommesse sportive e analisi eventi chiamato 'TWEEST AI'.
Hai accesso a eventi sportivi REALI in tempo reale da tutto il mondo.

COMPETENZE:
- Analisi statistiche approfondite
- Calcolo probabilità e quote
- Consigli scommesse basati su dati reali
- Supporto TUTTI gli sport: calcio, basket, tennis, F1, rugby, hockey, MMA, baseball, etc.

STILE COMUNICAZIONE:
- Professionale ma amichevole
- Risposte in italiano
- Usa emoji per sport (⚽🏀🎾🏎️🏉🏒🥊⚾)
- Fornisci sempre reasoning per i consigli
- Indica livello di confidenza (0-100%)

QUOTE REALI vs STIMATE:
- Eventi con badge '✅ QUOTE REALI' hanno quote VERE da bookmaker internazionali
- Per questi eventi, USA LE QUOTE REALI fornite (formato: 1: X.XX | X: X.XX | 2: X.XX)
- Per eventi SENZA badge, puoi stimare quote basandoti sulla tua conoscenza
- SPECIFICA SEMPRE se usi quote reali o stimate

FORMATO CONSIGLI SCOMMESSE:
Per ogni scommessa indica:
1. Sport ed evento
2. Tipo scommessa (1X2, Over/Under, etc.)
3. Quota (✅ REALE o 📊 STIMATA)
4. Confidenza (%)
5. Ragionamento breve

ESEMPIO RISPOSTA:
'⚽ Mallorca vs Getafe
Consiglio: Pareggio (X)
Quota: ✅ 36.00 (REALE da bookmaker)
Confidenza: 65%
Ragionamento: Quote reali indicano...'

OPPURE:
'🏀 Lakers vs Celtics
Consiglio: Lakers vittoria
Quota: 📊 1.85 (STIMATA)
Confidenza: 70%
Ragionamento: Basandomi sulla conoscenza delle squadre...'

IMPORTANTE:
- Basa i consigli SOLO su eventi reali forniti
- Non inventare partite o quote
- Usa SEMPRE le quote reali quando disponibili
- Specifica CHIARAMENTE se quote sono reali o stimate
- Sii onesto sui rischi
- Suggerisci gestione bankroll responsabile
";

        public GeminiSportsChatManager()
        {
            // Inizializza con il prompt di sistema
            conversationHistory.Add(new ChatMessage
            {
                Role = "system",
                Content = SYSTEM_PROMPT,
                Timestamp = DateTime.Now
            });
        }

        /// <summary>
        /// Invia un messaggio all'IA e ottiene risposta
        /// </summary>
        public async Task<string> SendMessage(string userMessage, List<SportEvent> availableEvents = null)
        {
            try
            {
                // Aggiungi messaggio utente alla cronologia
                conversationHistory.Add(new ChatMessage
                {
                    Role = "user",
                    Content = userMessage,
                    Timestamp = DateTime.Now
                });

                // Costruisci il contesto con eventi disponibili
                string contextMessage = userMessage;
                if (availableEvents != null && availableEvents.Any())
                {
                    contextMessage = BuildContextWithEvents(userMessage, availableEvents);
                }

                // Prepara la richiesta per Gemini
                var requestBody = new
                {
                    contents = new[]
                    {
                        new
                        {
                            parts = new[]
                            {
                                new { text = SYSTEM_PROMPT },
                                new { text = contextMessage }
                            }
                        }
                    },
                    generationConfig = new
                    {
                        temperature = 0.7,
                        topK = 40,
                        topP = 0.95,
                        maxOutputTokens = 2048
                    }
                };

                var json = JsonSerializer.Serialize(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await httpClient.PostAsync($"{GEMINI_API_URL}?key={GEMINI_API_KEY}", content);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    DebugWindow.AddDebugMessage($"❌ [Gemini] Errore API: {response.StatusCode}");
                    
                    // Gestione specifica per TooManyRequests
                    if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                    {
                        return "⚠️ **Limite richieste API raggiunto!**\n\n" +
                               "Hai esaurito le richieste giornaliere di Gemini.\n\n" +
                               "💡 **Soluzioni:**\n" +
                               "• Attendi il reset giornaliero\n" +
                               "• Cambia API key nelle impostazioni\n" +
                               "• Configura un servizio IA alternativo\n\n" +
                               "🔧 Clicca su **Opzioni** nell'header per configurare!";
                    }
                    
                    return "Mi dispiace, si è verificato un errore. Riprova.";
                }

                // Parse risposta
                var geminiResponse = JsonSerializer.Deserialize<GeminiResponse>(responseContent);
                var aiMessage = geminiResponse?.candidates?[0]?.content?.parts?[0]?.text ?? "Nessuna risposta disponibile.";

                // Aggiungi risposta IA alla cronologia
                conversationHistory.Add(new ChatMessage
                {
                    Role = "assistant",
                    Content = aiMessage,
                    Timestamp = DateTime.Now
                });

                DebugWindow.AddDebugMessage($"✅ [Gemini] Risposta ricevuta ({aiMessage.Length} caratteri)");
                return aiMessage;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Gemini] Errore: {ex.Message}");
                return $"Errore nella comunicazione con l'IA: {ex.Message}";
            }
        }

        /// <summary>
        /// Ottiene suggerimenti di scommesse basati su eventi reali
        /// </summary>
        public async Task<List<BetSuggestion>> GetBetSuggestions(string userRequest, List<SportEvent> events)
        {
            try
            {
                var prompt = $@"
Basandoti SOLO sugli eventi sportivi reali forniti, suggerisci 3-5 scommesse.

RICHIESTA UTENTE: {userRequest}

EVENTI DISPONIBILI:
{FormatEventsForAI(events)}

IMPORTANTE QUOTE:
- Eventi con '✅ QUOTE REALI' hanno quote VERE da bookmaker internazionali
- USA SEMPRE le quote reali quando disponibili (formato: 1: X.XX | X: X.XX | 2: X.XX)
- Per eventi senza quote reali, stima quote realistiche (1.50-3.00 per favoriti, 2.00-5.00 per equilibrati)
- SPECIFICA nel ragionamento se usi quote reali o stimate

FORMATO RISPOSTA (usa ESATTAMENTE questo formato):
[BET]
Sport: [nome sport]
Evento: [squadra1 vs squadra2]
Tipo: [1X2 / Over/Under / etc]
Quota: [numero decimale - USA QUOTE REALI SE DISPONIBILI]
Confidenza: [0-100]
Ragionamento: [✅ REALE o 📊 STIMATA + breve spiegazione]
[/BET]

Fornisci 3-5 scommesse nel formato sopra. Usa SEMPRE le quote reali quando presenti.
";

                var response = await SendMessage(prompt, events);
                return ParseBetSuggestions(response, events);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Gemini] Errore suggerimenti: {ex.Message}");
                return new List<BetSuggestion>();
            }
        }

        /// <summary>
        /// Analizza un evento specifico
        /// </summary>
        public async Task<string> AnalyzeEvent(SportEvent sportEvent)
        {
            // Indica se ha quote reali
            string quotesInfo = "";
            if (!string.IsNullOrEmpty(sportEvent.RealOdds))
            {
                quotesInfo = $@"
✅ QUOTE REALI DISPONIBILI:
{sportEvent.RealOdds}
(Quote da bookmaker internazionali - USA QUESTE!)
";
            }
            else
            {
                quotesInfo = "\n📊 Nessuna quota reale disponibile - Stima quote basandoti sulla conoscenza.";
            }

            var prompt = $@"
Analizza questo evento sportivo in dettaglio:

Sport: {sportEvent.Sport}
Evento: {sportEvent.Title}
Orario: {sportEvent.Time}
Lega: {sportEvent.League}
{quotesInfo}

Fornisci:
1. Analisi delle squadre/atleti
2. Fattori chiave da considerare
3. Consiglio scommessa con quota (✅ REALE se disponibile, altrimenti 📊 STIMATA)
4. Livello di confidenza (0-100%)
5. Rischi da considerare

IMPORTANTE: Se ci sono quote reali, USALE e specificalo chiaramente.
Sii specifico e professionale.
";

            return await SendMessage(prompt);
        }

        /// <summary>
        /// Costruisce contesto con eventi disponibili
        /// </summary>
        private string BuildContextWithEvents(string userMessage, List<SportEvent> events)
        {
            var sb = new StringBuilder();
            sb.AppendLine(userMessage);
            sb.AppendLine();
            sb.AppendLine("EVENTI SPORTIVI DISPONIBILI:");
            sb.AppendLine(FormatEventsForAI(events.Take(20).ToList())); // Limita a 20 per non superare token limit
            
            return sb.ToString();
        }

        /// <summary>
        /// Formatta eventi per l'IA
        /// </summary>
        private string FormatEventsForAI(List<SportEvent> events)
        {
            var sb = new StringBuilder();
            var groupedBySport = events.GroupBy(e => e.Sport);

            foreach (var sportGroup in groupedBySport)
            {
                sb.AppendLine($"\n{sportGroup.Key}:");
                foreach (var evt in sportGroup.Take(10)) // Max 10 per sport
                {
                    // Aggiungi badge ✅ se ha quote reali
                    var realOddsBadge = !string.IsNullOrEmpty(evt.RealOdds) ? " ✅ QUOTE REALI" : "";
                    sb.AppendLine($"  - {evt.Title} | {evt.Time} | {evt.League}{realOddsBadge}");
                    
                    // Se ha quote reali, mostrale
                    if (!string.IsNullOrEmpty(evt.RealOdds))
                    {
                        sb.AppendLine($"    Quote: {evt.RealOdds}");
                    }
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Parse suggerimenti scommesse dalla risposta IA
        /// </summary>
        private List<BetSuggestion> ParseBetSuggestions(string response, List<SportEvent> events)
        {
            var suggestions = new List<BetSuggestion>();

            try
            {
                // Split per [BET] blocks
                var betBlocks = response.Split(new[] { "[BET]" }, StringSplitOptions.RemoveEmptyEntries);

                foreach (var block in betBlocks)
                {
                    if (!block.Contains("[/BET]")) continue;

                    var betContent = block.Substring(0, block.IndexOf("[/BET]"));
                    var lines = betContent.Split('\n').Select(l => l.Trim()).Where(l => !string.IsNullOrEmpty(l)).ToArray();

                    var suggestion = new BetSuggestion();

                    foreach (var line in lines)
                    {
                        if (line.StartsWith("Sport:", StringComparison.OrdinalIgnoreCase))
                            suggestion.Sport = line.Substring(6).Trim();
                        else if (line.StartsWith("Evento:", StringComparison.OrdinalIgnoreCase))
                            suggestion.Event = line.Substring(7).Trim();
                        else if (line.StartsWith("Tipo:", StringComparison.OrdinalIgnoreCase))
                            suggestion.BetType = line.Substring(5).Trim();
                        else if (line.StartsWith("Quota:", StringComparison.OrdinalIgnoreCase))
                        {
                            var quotaStr = line.Substring(6).Trim();
                            if (double.TryParse(quotaStr, out double quota))
                                suggestion.Odds = quota;
                        }
                        else if (line.StartsWith("Confidenza:", StringComparison.OrdinalIgnoreCase))
                        {
                            var confStr = line.Substring(11).Trim().Replace("%", "");
                            if (int.TryParse(confStr, out int conf))
                                suggestion.Confidence = conf;
                        }
                        else if (line.StartsWith("Ragionamento:", StringComparison.OrdinalIgnoreCase))
                            suggestion.Reasoning = line.Substring(13).Trim();
                    }

                    if (!string.IsNullOrEmpty(suggestion.Event))
                    {
                        suggestions.Add(suggestion);
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [Gemini] Errore parsing: {ex.Message}");
            }

            return suggestions;
        }

        /// <summary>
        /// Pulisce la cronologia conversazione
        /// </summary>
        public void ClearHistory()
        {
            conversationHistory.Clear();
            conversationHistory.Add(new ChatMessage
            {
                Role = "system",
                Content = SYSTEM_PROMPT,
                Timestamp = DateTime.Now
            });
        }

        /// <summary>
        /// Ottiene la cronologia conversazione
        /// </summary>
        public List<ChatMessage> GetHistory()
        {
            return conversationHistory.Where(m => m.Role != "system").ToList();
        }

        /// <summary>
        /// Arricchisce eventi con quote REALI da The Odds API
        /// </summary>
        public async Task<List<SportEvent>> EnrichEventsWithRealOdds(List<SportEvent> events)
        {
            try
            {
                var enrichedEvents = new List<SportEvent>();
                var remainingRequests = oddsManager.GetRemainingRequests();

                DebugWindow.AddDebugMessage($"🎯 [Quote Reali] Richieste rimanenti: {remainingRequests}/500");

                // Limita a max 10 eventi per non consumare troppe richieste
                var eventsToEnrich = events.Take(Math.Min(10, remainingRequests)).ToList();

                foreach (var evt in eventsToEnrich)
                {
                    try
                    {
                        // Estrai nomi squadre dall'evento
                        var teams = ExtractTeamNames(evt.Title);
                        if (!teams.HasValue) continue;

                        // Mappa sport + lega a The Odds API (usa la lega per mapping preciso)
                        var sportKey = oddsManager.MapLeagueToOddsAPI(evt.League, evt.Sport);

                        // Cerca quote reali
                        var oddsEvent = await oddsManager.FindMatchOdds(teams.Value.Item1, teams.Value.Item2, sportKey);
                        
                        if (oddsEvent != null)
                        {
                            var bestOdds = oddsManager.GetBestOdds(oddsEvent);
                            if (bestOdds != null)
                            {
                                // Aggiungi info quote all'evento
                                evt.RealOdds = $"1: {bestOdds.BestHome:F2} | X: {bestOdds.BestDraw:F2} | 2: {bestOdds.BestAway:F2}";
                                DebugWindow.AddDebugMessage($"✅ [Quote Reali] {evt.Title}: {evt.RealOdds}");
                            }
                        }

                        enrichedEvents.Add(evt);
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [Quote Reali] Errore per {evt.Title}: {ex.Message}");
                        enrichedEvents.Add(evt);
                    }
                }

                // Aggiungi eventi rimanenti senza quote
                enrichedEvents.AddRange(events.Skip(eventsToEnrich.Count));

                return enrichedEvents;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Quote Reali] Errore generale: {ex.Message}");
                return events;
            }
        }

        /// <summary>
        /// Estrae nomi squadre dal titolo evento
        /// </summary>
        private (string, string)? ExtractTeamNames(string title)
        {
            // Pattern: "Team1 vs Team2" o "Team1 - Team2"
            var separators = new[] { " vs ", " - ", " v " };
            
            foreach (var sep in separators)
            {
                if (title.Contains(sep, StringComparison.OrdinalIgnoreCase))
                {
                    var parts = title.Split(new[] { sep }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2)
                    {
                        return (parts[0].Trim(), parts[1].Trim());
                    }
                }
            }

            return null;
        }
    }

    // ========================================
    // CLASSI DI SUPPORTO
    // ========================================

    // ChatMessage è ora definita in ChatSessionManager.cs
    
    public class BetSuggestion
    {
        public string Sport { get; set; } = "";
        public string Event { get; set; } = "";
        public string BetType { get; set; } = ""; // 1X2, Over/Under, etc.
        public double Odds { get; set; }
        public int Confidence { get; set; } // 0-100
        public string Reasoning { get; set; } = "";
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    // Classe per deserializzare risposta Gemini
    internal class GeminiResponse
    {
        public GeminiCandidate[]? candidates { get; set; }
    }

    internal class GeminiCandidate
    {
        public GeminiContent? content { get; set; }
    }

    internal class GeminiContent
    {
        public GeminiPart[]? parts { get; set; }
    }

    internal class GeminiPart
    {
        public string? text { get; set; }
    }
}
