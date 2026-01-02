using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SKYEmulator
{
    /// <summary>
    /// Rappresenta una sessione di chat
    /// </summary>
    public class ChatSession
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Title { get; set; } = "";
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime LastActivity { get; set; } = DateTime.Now;
        public List<ChatMessage> Messages { get; set; } = new List<ChatMessage>();
        public string Summary { get; set; } = "";
        public int MessageCount => Messages?.Count ?? 0;
    }

    /// <summary>
    /// Rappresenta un messaggio di chat
    /// </summary>
    public class ChatMessage
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Role { get; set; } = ""; // "user" o "assistant"
        public string Content { get; set; } = "";
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public bool IsScheduleRequest { get; set; } = false;
        public List<string> EventsReferenced { get; set; } = new List<string>();
    }

    /// <summary>
    /// Manager per gestire le sessioni di chat
    /// </summary>
    public class ChatSessionManager
    {
        private readonly string sessionsFolder;
        private readonly string currentSessionFile;
        private List<ChatSession> sessions = new List<ChatSession>();
        private ChatSession currentSession;

        public ChatSession CurrentSession => currentSession;
        public List<ChatSession> AllSessions => sessions.OrderByDescending(s => s.LastActivity).ToList();

        public ChatSessionManager(string sessionsFolder = "TweestSessions", string currentSessionFile = "current_session.txt")
        {
            this.sessionsFolder = sessionsFolder;
            this.currentSessionFile = currentSessionFile;
            InitializeSessionsFolder();
            LoadSessions();
            LoadCurrentSession();
        }

        /// <summary>
        /// Inizializza la cartella delle sessioni
        /// </summary>
        private void InitializeSessionsFolder()
        {
            try
            {
                if (!Directory.Exists(sessionsFolder))
                {
                    Directory.CreateDirectory(sessionsFolder);
                    DebugWindow.AddDebugMessage($"📁 [Sessions] Cartella creata: {sessionsFolder}");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Sessions] Errore creazione cartella: {ex.Message}");
            }
        }

        /// <summary>
        /// Carica tutte le sessioni salvate
        /// </summary>
        private void LoadSessions()
        {
            try
            {
                sessions.Clear();
                var files = Directory.GetFiles(sessionsFolder, "*.json");
                
                foreach (var file in files)
                {
                    try
                    {
                        var json = File.ReadAllText(file);
                        var session = JsonSerializer.Deserialize<ChatSession>(json);
                        if (session != null)
                        {
                            sessions.Add(session);
                        }
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [Sessions] Errore caricamento {file}: {ex.Message}");
                    }
                }

                DebugWindow.AddDebugMessage($"📚 [Sessions] Caricate {sessions.Count} sessioni");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Sessions] Errore caricamento sessioni: {ex.Message}");
            }
        }

        /// <summary>
        /// Carica la sessione corrente
        /// </summary>
        private void LoadCurrentSession()
        {
            try
            {
                if (File.Exists(currentSessionFile))
                {
                    var sessionId = File.ReadAllText(currentSessionFile).Trim();
                    currentSession = sessions.FirstOrDefault(s => s.Id == sessionId);
                }

                if (currentSession == null)
                {
                    CreateNewSession("Nuova Conversazione");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Sessions] Errore caricamento sessione corrente: {ex.Message}");
                CreateNewSession("Nuova Conversazione");
            }
        }

        /// <summary>
        /// Crea una nuova sessione
        /// </summary>
        public ChatSession CreateNewSession(string title = "")
        {
            try
            {
                var session = new ChatSession
                {
                    Title = string.IsNullOrEmpty(title) ? $"Chat {DateTime.Now:dd/MM HH:mm}" : title,
                    CreatedAt = DateTime.Now,
                    LastActivity = DateTime.Now
                };

                sessions.Add(session);
                currentSession = session;
                SaveCurrentSessionId();
                SaveSession(session);

                DebugWindow.AddDebugMessage($"✅ [Sessions] Nuova sessione creata: {session.Title}");
                return session;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Sessions] Errore creazione sessione: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Cambia sessione corrente
        /// </summary>
        public bool SwitchToSession(string sessionId)
        {
            try
            {
                var session = sessions.FirstOrDefault(s => s.Id == sessionId);
                if (session != null)
                {
                    currentSession = session;
                    session.LastActivity = DateTime.Now;
                    SaveCurrentSessionId();
                    SaveSession(session);
                    DebugWindow.AddDebugMessage($"🔄 [Sessions] Cambiata a: {session.Title}");
                    return true;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Sessions] Errore cambio sessione: {ex.Message}");
            }
            return false;
        }

        /// <summary>
        /// Aggiunge un messaggio alla sessione corrente
        /// </summary>
        public void AddMessage(string role, string content, bool isScheduleRequest = false, List<string> eventsReferenced = null)
        {
            try
            {
                if (currentSession == null)
                {
                    CreateNewSession();
                }

                var message = new ChatMessage
                {
                    Role = role,
                    Content = content,
                    Timestamp = DateTime.Now,
                    IsScheduleRequest = isScheduleRequest,
                    EventsReferenced = eventsReferenced ?? new List<string>()
                };

                currentSession.Messages.Add(message);
                currentSession.LastActivity = DateTime.Now;

                // Aggiorna il titolo se è il primo messaggio utente
                if (role == "user" && currentSession.Messages.Count(m => m.Role == "user") == 1)
                {
                    currentSession.Title = content.Length > 30 ? content.Substring(0, 30) + "..." : content;
                }

                SaveSession(currentSession);
                DebugWindow.AddDebugMessage($"💬 [Sessions] Messaggio aggiunto ({role}): {content.Substring(0, Math.Min(50, content.Length))}...");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Sessions] Errore aggiunta messaggio: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Ottiene l'ultimo messaggio dell'assistente
        /// </summary>
        public string GetLastAssistantMessage()
        {
            try
            {
                var lastAssistantMessage = currentSession?.Messages
                    .Where(m => m.Role == "assistant")
                    .OrderByDescending(m => m.Timestamp)
                    .FirstOrDefault();
                
                return lastAssistantMessage?.Content ?? "";
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Sessions] Errore recupero ultimo messaggio AI: {ex.Message}");
                return "";
            }
        }

        /// <summary>
        /// Elimina una sessione
        /// </summary>
        public bool DeleteSession(string sessionId)
        {
            try
            {
                var session = sessions.FirstOrDefault(s => s.Id == sessionId);
                if (session != null)
                {
                    sessions.Remove(session);
                    
                    // Elimina il file
                    var filePath = Path.Combine(sessionsFolder, $"{sessionId}.json");
                    if (File.Exists(filePath))
                    {
                        File.Delete(filePath);
                    }

                    // Se era la sessione corrente, crea una nuova
                    if (currentSession?.Id == sessionId)
                    {
                        CreateNewSession();
                    }

                    DebugWindow.AddDebugMessage($"🗑️ [Sessions] Sessione eliminata: {session.Title}");
                    return true;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Sessions] Errore eliminazione sessione: {ex.Message}");
            }
            return false;
        }

        /// <summary>
        /// Salva una sessione su file
        /// </summary>
        private void SaveSession(ChatSession session)
        {
            try
            {
                var filePath = Path.Combine(sessionsFolder, $"{session.Id}.json");
                var json = JsonSerializer.Serialize(session, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(filePath, json);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Sessions] Errore salvataggio sessione: {ex.Message}");
            }
        }

        /// <summary>
        /// Salva l'ID della sessione corrente
        /// </summary>
        private void SaveCurrentSessionId()
        {
            try
            {
                if (currentSession != null)
                {
                    File.WriteAllText(currentSessionFile, currentSession.Id);
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Sessions] Errore salvataggio ID sessione corrente: {ex.Message}");
            }
        }

        /// <summary>
        /// Ottiene il contesto della conversazione per l'AI
        /// </summary>
        public List<ChatMessage> GetConversationContext(int maxMessages = 10)
        {
            if (currentSession?.Messages == null)
                return new List<ChatMessage>();

            return currentSession.Messages
                .OrderByDescending(m => m.Timestamp)
                .Take(maxMessages)
                .OrderBy(m => m.Timestamp)
                .ToList();
        }

        /// <summary>
        /// Pulisce la sessione corrente
        /// </summary>
        public void ClearCurrentSession()
        {
            if (currentSession != null)
            {
                currentSession.Messages.Clear();
                currentSession.LastActivity = DateTime.Now;
                SaveSession(currentSession);
                DebugWindow.AddDebugMessage($"🧹 [Sessions] Sessione pulita: {currentSession.Title}");
            }
        }
    }
}
