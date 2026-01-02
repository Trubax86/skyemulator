using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace SKYEmulator
{
    /// <summary>
    /// Rappresenta il contesto utente per personalizzare la chat
    /// </summary>
    public class UserContext
    {
        public string UserName { get; set; } = "";
        public string FavoriteTeam { get; set; } = "";
        public string FavoriteSport { get; set; } = "";
        public List<string> PreferredLeagues { get; set; } = new();
        public Dictionary<string, string> Preferences { get; set; } = new();
        public DateTime LastUpdated { get; set; } = DateTime.Now;
        
        // Informazioni estratte dalle conversazioni
        public string Location { get; set; } = "";
        public string BettingStyle { get; set; } = ""; // conservativo, aggressivo, bilanciato
        public decimal TypicalBetAmount { get; set; } = 0;
        public List<string> InterestTopics { get; set; } = new();
    }
    
    /// <summary>
    /// Gestisce il contesto utente per personalizzare le risposte AI
    /// </summary>
    public class UserContextManager
    {
        private const string CONTEXT_FILE = "tweest_user_context.json";
        private static UserContext _userContext = new();
        
        /// <summary>
        /// Carica il contesto utente
        /// </summary>
        public static UserContext LoadUserContext()
        {
            try
            {
                if (File.Exists(CONTEXT_FILE))
                {
                    var json = File.ReadAllText(CONTEXT_FILE);
                    _userContext = JsonSerializer.Deserialize<UserContext>(json) ?? new UserContext();
                    DebugWindow.AddDebugMessage($"📋 [Context] Contesto caricato per {_userContext.UserName}");
                }
                else
                {
                    _userContext = new UserContext();
                    DebugWindow.AddDebugMessage("📋 [Context] Nuovo contesto creato");
                }
                
                // Aggiorna nome utente se cambiato
                var currentUserName = WelcomeDialog.LoadUserName();
                if (!string.IsNullOrEmpty(currentUserName) && _userContext.UserName != currentUserName)
                {
                    _userContext.UserName = currentUserName;
                    SaveUserContext();
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Context] Errore caricamento: {ex.Message}");
                _userContext = new UserContext();
            }
            
            return _userContext;
        }
        
        /// <summary>
        /// Salva il contesto utente
        /// </summary>
        public static void SaveUserContext()
        {
            try
            {
                _userContext.LastUpdated = DateTime.Now;
                
                var options = new JsonSerializerOptions
                {
                    WriteIndented = true,
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                };
                
                var json = JsonSerializer.Serialize(_userContext, options);
                File.WriteAllText(CONTEXT_FILE, json);
                
                DebugWindow.AddDebugMessage($"💾 [Context] Contesto salvato per {_userContext.UserName}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Context] Errore salvataggio: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Aggiorna una preferenza utente
        /// </summary>
        public static void UpdatePreference(string key, string value)
        {
            try
            {
                _userContext.Preferences[key] = value;
                SaveUserContext();
                DebugWindow.AddDebugMessage($"✏️ [Context] Aggiornata preferenza: {key} = {value}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Context] Errore aggiornamento preferenza: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Imposta la squadra del cuore
        /// </summary>
        public static void SetFavoriteTeam(string team)
        {
            _userContext.FavoriteTeam = team;
            SaveUserContext();
            DebugWindow.AddDebugMessage($"⚽ [Context] Squadra del cuore: {team}");
        }
        
        /// <summary>
        /// Imposta lo sport preferito
        /// </summary>
        public static void SetFavoriteSport(string sport)
        {
            _userContext.FavoriteSport = sport;
            SaveUserContext();
            DebugWindow.AddDebugMessage($"🏆 [Context] Sport preferito: {sport}");
        }
        
        /// <summary>
        /// Aggiunge una lega di interesse
        /// </summary>
        public static void AddPreferredLeague(string league)
        {
            if (!_userContext.PreferredLeagues.Contains(league))
            {
                _userContext.PreferredLeagues.Add(league);
                SaveUserContext();
                DebugWindow.AddDebugMessage($"🏅 [Context] Aggiunta lega: {league}");
            }
        }
        
        /// <summary>
        /// Analizza un messaggio utente per estrarre informazioni contestuali
        /// </summary>
        public static void AnalyzeUserMessage(string message)
        {
            try
            {
                var lowerMessage = message.ToLower();
                
                // Rileva squadra del cuore
                var teams = new Dictionary<string, string[]>
                {
                    { "Juventus", new[] { "juve", "juventus", "bianconeri", "vecchia signora" } },
                    { "Inter", new[] { "inter", "nerazzurri", "internazionale" } },
                    { "Milan", new[] { "milan", "rossoneri", "diavolo" } },
                    { "Napoli", new[] { "napoli", "azzurri", "partenopei" } },
                    { "Roma", new[] { "roma", "giallorossi", "romanisti" } },
                    { "Lazio", new[] { "lazio", "biancocelesti", "laziali" } },
                    { "Atalanta", new[] { "atalanta", "nerazzurri bergamaschi" } },
                    { "Fiorentina", new[] { "fiorentina", "viola", "gigliati" } }
                };
                
                foreach (var team in teams)
                {
                    foreach (var keyword in team.Value)
                    {
                        if (lowerMessage.Contains($"sono della {keyword}") || 
                            lowerMessage.Contains($"tifo {keyword}") ||
                            lowerMessage.Contains($"supporter {keyword}") ||
                            lowerMessage.Contains($"tifoso {keyword}"))
                        {
                            SetFavoriteTeam(team.Key);
                            break;
                        }
                    }
                }
                
                // Rileva sport preferito
                var sports = new Dictionary<string, string[]>
                {
                    { "Calcio", new[] { "calcio", "football", "serie a", "champions" } },
                    { "Basket", new[] { "basket", "basketball", "nba", "eurolega" } },
                    { "Tennis", new[] { "tennis", "atp", "wta", "wimbledon" } },
                    { "Formula 1", new[] { "formula 1", "f1", "gran premio", "ferrari" } }
                };
                
                foreach (var sport in sports)
                {
                    foreach (var keyword in sport.Value)
                    {
                        if (lowerMessage.Contains($"amo il {keyword}") || 
                            lowerMessage.Contains($"preferisco il {keyword}") ||
                            lowerMessage.Contains($"seguo il {keyword}"))
                        {
                            SetFavoriteSport(sport.Key);
                            break;
                        }
                    }
                }
                
                // Rileva leghe di interesse
                var leagues = new Dictionary<string, string[]>
                {
                    { "Serie A", new[] { "serie a", "campionato italiano" } },
                    { "Champions League", new[] { "champions", "champions league" } },
                    { "Premier League", new[] { "premier", "premier league", "inghilterra" } },
                    { "La Liga", new[] { "liga", "spagna", "real madrid", "barcellona" } }
                };
                
                foreach (var league in leagues)
                {
                    foreach (var keyword in league.Value)
                    {
                        if (lowerMessage.Contains(keyword))
                        {
                            AddPreferredLeague(league.Key);
                        }
                    }
                }
                
                // Rileva stile di scommessa
                if (lowerMessage.Contains("conservativo") || lowerMessage.Contains("sicuro") || lowerMessage.Contains("basso rischio"))
                {
                    _userContext.BettingStyle = "conservativo";
                    SaveUserContext();
                }
                else if (lowerMessage.Contains("aggressivo") || lowerMessage.Contains("alto rischio") || lowerMessage.Contains("scommetto tanto"))
                {
                    _userContext.BettingStyle = "aggressivo";
                    SaveUserContext();
                }
                
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Context] Errore analisi messaggio: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Genera il prompt contestuale per l'AI
        /// </summary>
        public static string GetContextualPrompt()
        {
            try
            {
                var context = LoadUserContext();
                var prompt = "";
                
                if (!string.IsNullOrEmpty(context.FavoriteTeam))
                {
                    prompt += $"L'utente tifa {context.FavoriteTeam}. ";
                }
                
                if (!string.IsNullOrEmpty(context.FavoriteSport))
                {
                    prompt += $"Il suo sport preferito è {context.FavoriteSport}. ";
                }
                
                if (context.PreferredLeagues.Count > 0)
                {
                    prompt += $"Segue principalmente: {string.Join(", ", context.PreferredLeagues)}. ";
                }
                
                if (!string.IsNullOrEmpty(context.BettingStyle))
                {
                    prompt += $"Ha uno stile di scommessa {context.BettingStyle}. ";
                }
                
                if (context.TypicalBetAmount > 0)
                {
                    prompt += $"Scommette tipicamente €{context.TypicalBetAmount:F0}. ";
                }
                
                if (context.Preferences.Count > 0)
                {
                    prompt += "Preferenze: ";
                    foreach (var pref in context.Preferences)
                    {
                        prompt += $"{pref.Key}: {pref.Value}; ";
                    }
                }
                
                return prompt.Trim();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Context] Errore generazione prompt: {ex.Message}");
                return "";
            }
        }
        
        /// <summary>
        /// Aggiorna il nome utente nel contesto
        /// </summary>
        public static void UpdateUserName(string newUserName)
        {
            _userContext.UserName = newUserName;
            SaveUserContext();
            DebugWindow.AddDebugMessage($"👤 [Context] Nome utente aggiornato: {newUserName}");
        }
        
        /// <summary>
        /// Ottiene il contesto corrente
        /// </summary>
        public static UserContext GetCurrentContext()
        {
            return _userContext;
        }
    }
}
