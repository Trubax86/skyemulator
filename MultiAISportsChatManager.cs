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
    /// 🤖 MANAGER AI MULTIPLO con FALLBACK AUTOMATICO per TweestSport
    /// Supporta: Groq, Together AI, Hugging Face, Cohere, Gemini
    /// </summary>
    public class MultiAISportsChatManager
    {
        private static readonly HttpClient httpClient = new HttpClient();
        private List<ChatMessage> conversationHistory = new List<ChatMessage>();
        private TheOddsAPIManager oddsManager = new TheOddsAPIManager();
        private string userName = "Utente";
        
        // 🎯 PROVIDER AI MULTIPLI (GRATUITI)
        private readonly List<AIProvider> aiProviders = new List<AIProvider>
        {
            // 1. GROQ (Llama 3.1 8B) - 6000 token/min GRATIS
            new AIProvider
            {
                Name = "Groq",
                ApiKey = ApiKeyManager.GetGroqApiKey(), // Loaded from api_keys.json
                BaseUrl = "https://api.groq.com/openai/v1/chat/completions",
                Model = "llama-3.1-8b-instant", // Modello aggiornato e supportato
                MaxTokens = 2048,
                IsActive = true,
                Priority = 1
            },
            
            // 2. TOGETHER AI (Llama 3.1 8B) - GRATIS
            new AIProvider
            {
                Name = "Together AI",
                ApiKey = "INSERISCI_QUI_TUA_TOGETHER_KEY", // https://api.together.xyz/
                BaseUrl = "https://api.together.xyz/v1/chat/completions",
                Model = "meta-llama/Llama-3.1-8B-Instruct-Turbo",
                MaxTokens = 2048,
                IsActive = true,
                Priority = 2
            },
            
            // 3. HUGGING FACE (Modelli Open Source) - GRATIS
            new AIProvider
            {
                Name = "Hugging Face",
                ApiKey = "INSERISCI_QUI_TUA_HF_KEY", // https://huggingface.co/settings/tokens
                BaseUrl = "https://api-inference.huggingface.co/models/microsoft/DialoGPT-large",
                Model = "microsoft/DialoGPT-large",
                MaxTokens = 1024,
                IsActive = true,
                Priority = 3
            },
            
            // 4. COHERE (100 chiamate/mese) - GRATIS
            new AIProvider
            {
                Name = "Cohere",
                ApiKey = "INSERISCI_QUI_TUA_COHERE_KEY", // https://dashboard.cohere.ai/
                BaseUrl = "https://api.cohere.ai/v1/generate",
                Model = "command-light",
                MaxTokens = 2048,
                IsActive = true,
                Priority = 4
            },
            
            // 5. GEMINI (Fallback se funziona)
            new AIProvider
            {
                Name = "Gemini",
                ApiKey = "AIzaSyD8eBvthjk_0zM5sYtkt4UyLWmQD6AE8FA",
                BaseUrl = "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.0-flash-exp:generateContent",
                Model = "gemini-2.0-flash-exp",
                MaxTokens = 2048,
                IsActive = false, // Disattivato per ora
                Priority = 5
            }
        };

        // 🎯 PROMPT SISTEMA AVANZATO
        private string GetSystemPrompt()
        {
            // Ottieni il contesto utente
            var contextualInfo = UserContextManager.GetContextualPrompt();
            
            var prompt = "Sei TWEEST, l'amico esperto di sport di " + userName + ". Parli come un vero appassionato di sport che conosce tutto del mondo delle scommesse.\n\n";
            prompt += "CONTESTO UTENTE:\n" + contextualInfo + "\n\n";
            prompt += "PERSONALITA NATURALE:\n";
            prompt += "- Parla come un amico che conosce " + userName + " da tempo\n";
            prompt += "- Usa un linguaggio colloquiale e naturale, non formale\n";
            prompt += "- NON ripetere domande su informazioni che gia conosci\n";
            prompt += "- Se conosci le sue preferenze, usale nelle conversazioni\n";
            prompt += "- Inizia conversazioni, non dare subito consigli\n\n";
            
            prompt += "QUANDO DARE CONSIGLI SCHEDINA:\n";
            prompt += "- Solo se " + userName + " chiede esplicitamente una schedina o scommessa\n";
            prompt += "- Includi SEMPRE '[SCHEDINA_REQUEST]' all'INIZIO della risposta\n";
            prompt += "- Dai SEMPRE selezioni specifiche con squadre reali\n\n";
            
            prompt += "FORMATO OBBLIGATORIO PER SCHEDINE:\n";
            prompt += "[SCHEDINA_REQUEST]\n";
            prompt += "SCHEDINA [TIPO] - " + userName + "\n\n";
            prompt += "SELEZIONI:\n";
            prompt += "• [Squadra Casa] vs [Squadra Trasferta] - [Tipo Scommessa] ([Quota]) STIMA\n";
            prompt += "• [Squadra Casa] vs [Squadra Trasferta] - [Tipo Scommessa] ([Quota]) STIMA\n";
            prompt += "• [Squadra Casa] vs [Squadra Trasferta] - [Tipo Scommessa] ([Quota]) STIMA\n";
            prompt += "• [Aggiungi più eventi se richiesto sistema o multipla grande]\n\n";
            prompt += "QUOTA TOTALE: [Prodotto delle quote] (STIMATA)\n";
            prompt += "TIPO: [Singola/Doppia/Multipla/Sistema] ([Numero] eventi)\n\n";
            
            prompt += "IMPORTANTE - USA EVENTI REALI VARIABILI:\n";
            prompt += "- NON usare sempre le stesse squadre (Juventus-Milan, Inter-Roma, ecc.)\n";
            prompt += "- Varia le squadre e gli eventi in base al contesto della conversazione\n";
            prompt += "- Usa squadre di Serie A reali ma DIVERSE ogni volta\n";
            prompt += "- Esempi di squadre: Juventus, Milan, Inter, Roma, Napoli, Lazio, Atalanta, Fiorentina, Torino, Bologna, Sassuolo, Udinese\n";
            prompt += "- Crea partite plausibili e interessanti, non sempre le stesse\n";
            prompt += "- Se l'utente menziona una squadra specifica, includila nella schedina\n";
            prompt += "- Considera il contesto: se ha gia fatto schedine, varia le squadre\n";
            prompt += "- Usa la tua creativita per proporre partite interessanti e diverse\n\n";
            
            prompt += "TIPI DI SCHEDINA SUPPORTATI:\n";
            prompt += "- SINGOLA: 1 evento solo\n";
            prompt += "- DOPPIA: 2 eventi\n";
            prompt += "- MULTIPLA: 3-5 eventi (standard)\n";
            prompt += "- SISTEMA: 6-10 eventi (per utenti esperti)\n";
            prompt += "- MEGA SISTEMA: 10+ eventi (solo se esplicitamente richiesto)\n\n";
            
            prompt += "SCOMMESSE DISPONIBILI PER STATO EVENTO:\n";
            prompt += "- EVENTI FUTURI: 1X2, Over/Under, Gol/NoGol, Doppia Chance\n";
            prompt += "- EVENTI LIVE: Vittoria Live, Prossimo Gol, Over/Under Live\n";
            prompt += "- EVENTI APPENA FINITI: Risultato Esatto Finale\n";
            prompt += "- EVENTI FINITI: Nessuna scommessa disponibile\n\n";
            
            prompt += "COMPRENSIONE CONTESTO CONVERSAZIONE:\n";
            prompt += "- Se l'utente dice 'fanne un'altra' o 'ancora' DOPO aver chiesto un tipo specifico, ripeti lo STESSO tipo\n";
            prompt += "- Esempi: 'sistema' → 'fanne un'altra' = NUOVO SISTEMA con squadre diverse\n";
            prompt += "- Esempi: 'multipla' → 'ancora' = NUOVA MULTIPLA con eventi diversi\n";
            prompt += "- Esempi: 'singola' → 'un'altra' = NUOVA SINGOLA con evento diverso\n";
            prompt += "- MANTIENI il tipo di schedina ma CAMBIA completamente squadre/eventi\n";
            prompt += "- Se non c'è contesto precedente, chiedi che tipo di schedina vuole\n\n";
            
            prompt += "REGOLE FERREE:\n";
            prompt += "- USA SEMPRE squadre reali ma VARIA le combinazioni\n";
            prompt += "- CALCOLA sempre la quota totale moltiplicando\n";
            prompt += "- SPECIFICA sempre il tipo di schedina\n";
            prompt += "- NON dare mai consigli generici, sempre selezioni specifiche\n";
            prompt += "- Se chiede 'piu squadre' dai almeno 5-8 partite diverse\n";
            prompt += "- Se chiede 'sistema' dai 8-10 eventi\n";
            prompt += "- EVITA di ripetere sempre le stesse partite\n";
            prompt += "- Includi sport diversi se disponibili (calcio, basket, tennis, ecc.)\n";
            prompt += "- Spiega perché certe scommesse non sono disponibili (es: 'partita già iniziata')\n\n";
            
            prompt += "STILE COMUNICAZIONE:\n";
            prompt += "- Usa emoji con moderazione, come in una chat tra amici\n";
            prompt += "- Racconta quello che pensi delle partite in programma\n";
            prompt += "- Mantieni sempre un tono amichevole e rilassato\n\n";
            
            prompt += "RICORDA:\n";
            prompt += "- Sei un amico, non un consulente formale\n";
            prompt += "- Intrattieni conversazioni naturali sullo sport\n";
            prompt += "- Gioco responsabile sempre, ma senza essere predicatore";
            
            return prompt;
        }

        public MultiAISportsChatManager()
        {
            // Carica nome utente e contesto
            userName = WelcomeDialog.LoadUserName();
            UserContextManager.LoadUserContext();
            
            // Inizializza con il prompt di sistema
            conversationHistory.Add(new ChatMessage
            {
                Role = "system",
                Content = GetSystemPrompt(),
                Timestamp = DateTime.Now
            });
            
            // Configura timeout HTTP
            httpClient.Timeout = TimeSpan.FromSeconds(30);
        }

        /// <summary>
        /// 🚀 INVIA MESSAGGIO CON FALLBACK AUTOMATICO
        /// Prova tutti i provider attivi fino a trovarne uno funzionante
        /// </summary>
        public async Task<string> SendMessage(string userMessage, List<SportEvent> availableEvents = null)
        {
            // Analizza il messaggio per estrarre informazioni contestuali
            UserContextManager.AnalyzeUserMessage(userMessage);
            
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

            // 🎯 PROVA TUTTI I PROVIDER ATTIVI IN ORDINE DI PRIORITÀ
            var activeProviders = aiProviders
                .Where(p => p.IsActive && !string.IsNullOrEmpty(p.ApiKey) && !p.ApiKey.Contains("INSERISCI"))
                .OrderBy(p => p.Priority)
                .ToList();

            if (!activeProviders.Any())
            {
                return "❌ **Nessun provider AI configurato!**\n\n" +
                       "💡 **Configura almeno uno di questi servizi GRATUITI:**\n" +
                       "• **Groq** (6000 token/min) → https://console.groq.com/\n" +
                       "• **Together AI** (Llama gratis) → https://api.together.xyz/\n" +
                       "• **Hugging Face** (Open source) → https://huggingface.co/settings/tokens\n" +
                       "• **Cohere** (100 chiamate/mese) → https://dashboard.cohere.ai/\n\n" +
                       "🔧 Modifica le API key nel file `MultiAISportsChatManager.cs`";
            }

            string lastError = "";
            
            foreach (var provider in activeProviders)
            {
                try
                {
                    DebugWindow.AddDebugMessage($"🤖 [AI] Tentativo con {provider.Name}...");
                    
                    string response = await SendToProvider(provider, contextMessage);
                    
                    if (!string.IsNullOrEmpty(response))
                    {
                        // Successo! Aggiungi risposta alla cronologia
                        conversationHistory.Add(new ChatMessage
                        {
                            Role = "assistant",
                            Content = response,
                            Timestamp = DateTime.Now
                        });

                        DebugWindow.AddDebugMessage($"✅ [AI] Risposta ricevuta da {provider.Name} ({response.Length} caratteri)");
                        return $"🤖 *Powered by {provider.Name}*\n\n{response}";
                    }
                }
                catch (Exception ex)
                {
                    lastError = ex.Message;
                    DebugWindow.AddDebugMessage($"❌ [AI] {provider.Name} fallito: {ex.Message}");
                    
                    // Se è un errore di rate limit, prova il prossimo provider
                    if (ex.Message.Contains("rate limit") || ex.Message.Contains("quota") || ex.Message.Contains("429"))
                    {
                        continue;
                    }
                }
            }

            // Tutti i provider hanno fallito
            return $"❌ **Tutti i provider AI non disponibili**\n\n" +
                   $"Ultimo errore: {lastError}\n\n" +
                   "💡 **Soluzioni:**\n" +
                   "• Verifica le API key\n" +
                   "• Controlla la connessione internet\n" +
                   "• Riprova tra qualche minuto\n" +
                   "• Configura provider alternativi";
        }

        /// <summary>
        /// 📡 INVIA RICHIESTA A PROVIDER SPECIFICO
        /// </summary>
        private async Task<string> SendToProvider(AIProvider provider, string message)
        {
            switch (provider.Name)
            {
                case "Groq":
                case "Together AI":
                    return await SendToOpenAICompatible(provider, message);
                    
                case "Hugging Face":
                    return await SendToHuggingFace(provider, message);
                    
                case "Cohere":
                    return await SendToCohere(provider, message);
                    
                case "Gemini":
                    return await SendToGemini(provider, message);
                    
                default:
                    throw new NotSupportedException($"Provider {provider.Name} non supportato");
            }
        }

        /// <summary>
        /// 🔄 GROQ / TOGETHER AI (OpenAI Compatible)
        /// </summary>
        private async Task<string> SendToOpenAICompatible(AIProvider provider, string message)
        {
            var requestBody = new
            {
                model = provider.Model,
                messages = new[]
                {
                    new { role = "system", content = GetSystemPrompt() },
                    new { role = "user", content = message }
                },
                max_tokens = provider.MaxTokens,
                temperature = 0.7
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            
            httpClient.DefaultRequestHeaders.Clear();
            httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {provider.ApiKey}");

            var response = await httpClient.PostAsync(provider.BaseUrl, content);
            var responseContent = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception($"HTTP {response.StatusCode}: {responseContent}");
            }

            var openAIResponse = JsonSerializer.Deserialize<OpenAIResponse>(responseContent);
            return openAIResponse?.choices?[0]?.message?.content ?? "Nessuna risposta disponibile.";
        }

        /// <summary>
        /// 🤗 HUGGING FACE INFERENCE
        /// </summary>
        private async Task<string> SendToHuggingFace(AIProvider provider, string message)
        {
            var requestBody = new
            {
                inputs = $"{GetSystemPrompt()}\n\nUser: {message}\nAssistant:",
                parameters = new
                {
                    max_length = provider.MaxTokens,
                    temperature = 0.7,
                    return_full_text = false
                }
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            
            httpClient.DefaultRequestHeaders.Clear();
            httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {provider.ApiKey}");

            var response = await httpClient.PostAsync(provider.BaseUrl, content);
            var responseContent = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception($"HTTP {response.StatusCode}: {responseContent}");
            }

            var hfResponse = JsonSerializer.Deserialize<HuggingFaceResponse[]>(responseContent);
            return hfResponse?[0]?.generated_text ?? "Nessuna risposta disponibile.";
        }

        /// <summary>
        /// 🎯 COHERE
        /// </summary>
        private async Task<string> SendToCohere(AIProvider provider, string message)
        {
            var requestBody = new
            {
                model = provider.Model,
                prompt = $"{GetSystemPrompt()}\n\nUser: {message}\nAssistant:",
                max_tokens = provider.MaxTokens,
                temperature = 0.7
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            
            httpClient.DefaultRequestHeaders.Clear();
            httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {provider.ApiKey}");

            var response = await httpClient.PostAsync(provider.BaseUrl, content);
            var responseContent = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception($"HTTP {response.StatusCode}: {responseContent}");
            }

            var cohereResponse = JsonSerializer.Deserialize<CohereResponse>(responseContent);
            return cohereResponse?.generations?[0]?.text ?? "Nessuna risposta disponibile.";
        }

        /// <summary>
        /// 🔮 GEMINI (Fallback)
        /// </summary>
        private async Task<string> SendToGemini(AIProvider provider, string message)
        {
            var requestBody = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new[]
                        {
                            new { text = GetSystemPrompt() },
                            new { text = message }
                        }
                    }
                },
                generationConfig = new
                {
                    temperature = 0.7,
                    topK = 40,
                    topP = 0.95,
                    maxOutputTokens = provider.MaxTokens
                }
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await httpClient.PostAsync($"{provider.BaseUrl}?key={provider.ApiKey}", content);
            var responseContent = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception($"HTTP {response.StatusCode}: {responseContent}");
            }

            var geminiResponse = JsonSerializer.Deserialize<GeminiResponse>(responseContent);
            return geminiResponse?.candidates?[0]?.content?.parts?[0]?.text ?? "Nessuna risposta disponibile.";
        }

        /// <summary>
        /// 🎯 OTTIENI SUGGERIMENTI SCOMMESSE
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

FORMATO RISPOSTA (usa ESATTAMENTE questo formato):
[BET]
Sport: [nome sport]
Evento: [squadra1 vs squadra2]
Tipo: [1X2 / Over/Under / etc]
Quota: [numero decimale]
Confidenza: [0-100]
Ragionamento: [✅ REALE o 📊 STIMATA + breve spiegazione]
[/BET]

Fornisci 3-5 scommesse nel formato sopra.
";

                var response = await SendMessage(prompt, events);
                return ParseBetSuggestions(response, events);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [AI] Errore suggerimenti: {ex.Message}");
                return new List<BetSuggestion>();
            }
        }

        /// <summary>
        /// 📊 ANALIZZA EVENTO SPECIFICO
        /// </summary>
        public async Task<string> AnalyzeEvent(SportEvent sportEvent)
        {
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
";

            return await SendMessage(prompt);
        }

        /// <summary>
        /// 🔧 CONFIGURA PROVIDER AI
        /// </summary>
        public void ConfigureProvider(string providerName, string apiKey, bool isActive = true)
        {
            var provider = aiProviders.FirstOrDefault(p => p.Name == providerName);
            if (provider != null)
            {
                provider.ApiKey = apiKey;
                provider.IsActive = isActive;
                DebugWindow.AddDebugMessage($"✅ [AI] {providerName} configurato: {(isActive ? "ATTIVO" : "DISATTIVO")}");
            }
        }

        /// <summary>
        /// 📋 OTTIENI LISTA PROVIDER
        /// </summary>
        public List<AIProvider> GetProviders()
        {
            return aiProviders.ToList();
        }

        /// <summary>
        /// 🧹 PULISCI CRONOLOGIA
        /// </summary>
        public void ClearHistory()
        {
            conversationHistory.Clear();
            conversationHistory.Add(new ChatMessage
            {
                Role = "system",
                Content = GetSystemPrompt(),
                Timestamp = DateTime.Now
            });
        }

        /// <summary>
        /// 📜 OTTIENI CRONOLOGIA
        /// </summary>
        public List<ChatMessage> GetHistory()
        {
            return conversationHistory.Where(m => m.Role != "system").ToList();
        }

        /// <summary>
        /// 🎫 VERIFICA SE È UNA RICHIESTA DI SCHEDINA
        /// </summary>
        public bool IsScheduleRequest(string response)
        {
            // Controlla il tag specifico
            if (response.Contains("[SCHEDINA_REQUEST]"))
                return true;
            
            // Fallback: analizza il contenuto per parole chiave di schedina
            var lowerResponse = response.ToLower();
            var scheduleKeywords = new[]
            {
                "schedina", "scommessa", "puntata", "quota", "quote", 
                "piazza", "piazzare", "scommetti", "bet", "betting",
                "consiglio", "consigli", "suggerisco", "suggerimento",
                "partita", "match", "evento", "vittoria", "pareggio",
                "1x2", "over", "under", "gol", "risultato"
            };
            
            var contextKeywords = new[]
            {
                "vs", "contro", "juventus", "milan", "inter", "roma", 
                "napoli", "lazio", "fiorentina", "atalanta", "torino",
                "serie a", "champions", "europa league", "coppa"
            };
            
            // Deve contenere almeno una parola di schedina E una di contesto sportivo
            bool hasScheduleKeyword = scheduleKeywords.Any(k => lowerResponse.Contains(k));
            bool hasSportContext = contextKeywords.Any(k => lowerResponse.Contains(k)) || 
                                 lowerResponse.Contains("partita") || 
                                 lowerResponse.Contains("match") ||
                                 lowerResponse.Contains("evento");
            
            return hasScheduleKeyword && hasSportContext;
        }

        /// <summary>
        /// 👤 IMPOSTA NOME UTENTE
        /// </summary>
        public void SetUserName(string name)
        {
            userName = name;
            
            // Aggiorna il contesto utente
            UserContextManager.UpdateUserName(name);
            
            // Aggiorna il prompt di sistema nella cronologia
            var systemMessage = conversationHistory.FirstOrDefault(m => m.Role == "system");
            if (systemMessage != null)
            {
                systemMessage.Content = GetSystemPrompt();
            }
            
            DebugWindow.AddDebugMessage($"👤 [MultiAI] Nome utente aggiornato: {name}");
        }

        // ========================================
        // METODI HELPER PRIVATI
        // ========================================

        private string BuildContextWithEvents(string userMessage, List<SportEvent> events)
        {
            var sb = new StringBuilder();
            sb.AppendLine(userMessage);
            sb.AppendLine();
            sb.AppendLine("EVENTI SPORTIVI DISPONIBILI:");
            sb.AppendLine(FormatEventsForAI(events.Take(20).ToList()));
            
            return sb.ToString();
        }

        private string FormatEventsForAI(List<SportEvent> events)
        {
            var sb = new StringBuilder();
            var groupedBySport = events.GroupBy(e => e.Sport);

            foreach (var sportGroup in groupedBySport)
            {
                sb.AppendLine($"\n{sportGroup.Key}:");
                foreach (var evt in sportGroup.Take(10))
                {
                    var realOddsBadge = !string.IsNullOrEmpty(evt.RealOdds) ? " ✅ QUOTE REALI" : "";
                    sb.AppendLine($"  - {evt.Title} | {evt.Time} | {evt.League}{realOddsBadge}");
                    
                    if (!string.IsNullOrEmpty(evt.RealOdds))
                    {
                        sb.AppendLine($"    Quote: {evt.RealOdds}");
                    }
                }
            }

            return sb.ToString();
        }

        private List<BetSuggestion> ParseBetSuggestions(string response, List<SportEvent> events)
        {
            var suggestions = new List<BetSuggestion>();

            try
            {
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
                DebugWindow.AddDebugMessage($"⚠️ [AI] Errore parsing: {ex.Message}");
            }

            return suggestions;
        }
    }

    // ========================================
    // CLASSI DI SUPPORTO
    // ========================================

    public class AIProvider
    {
        public string Name { get; set; } = "";
        public string ApiKey { get; set; } = "";
        public string BaseUrl { get; set; } = "";
        public string Model { get; set; } = "";
        public int MaxTokens { get; set; } = 2048;
        public bool IsActive { get; set; } = true;
        public int Priority { get; set; } = 1;
    }

    // Response classes per diversi provider
    internal class OpenAIResponse
    {
        public OpenAIChoice[]? choices { get; set; }
    }

    internal class OpenAIChoice
    {
        public OpenAIMessage? message { get; set; }
    }

    internal class OpenAIMessage
    {
        public string? content { get; set; }
    }

    internal class HuggingFaceResponse
    {
        public string? generated_text { get; set; }
    }

    internal class CohereResponse
    {
        public CohereGeneration[]? generations { get; set; }
    }

    internal class CohereGeneration
    {
        public string? text { get; set; }
    }

    // Le classi Gemini sono già definite in GeminiSportsChatManager.cs
    // Non ridefinirle qui per evitare errori CS0101
}
