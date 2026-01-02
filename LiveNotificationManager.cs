using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace SKYEmulator
{
    /// <summary>
    /// Manager per notifiche live da Diretta.it
    /// </summary>
    public class LiveNotificationManager
    {
        private DirettaScraper scraper;
        private Timer updateTimer;
        private Dictionary<string, LiveMatch> previousMatches = new Dictionary<string, LiveMatch>();
        private List<LiveNotification> notifications = new List<LiveNotification>();
        private bool isRunning = false;

        // Eventi
        public event Action<LiveNotification> OnNewNotification;
        public event Action<int> OnNotificationCountChanged;

        public LiveNotificationManager()
        {
            scraper = new DirettaScraper();
        }

        /// <summary>
        /// Avvia monitoraggio eventi live
        /// </summary>
        public void Start()
        {
            if (isRunning) return;

            isRunning = true;
            DebugWindow.AddDebugMessage("🔔 [Notifiche Live] Avvio monitoraggio...");

            // Aggiorna ogni 30 secondi
            updateTimer = new Timer(async _ => await CheckForUpdates(), null, 0, 30000);
        }

        /// <summary>
        /// Ferma monitoraggio
        /// </summary>
        public void Stop()
        {
            isRunning = false;
            updateTimer?.Dispose();
            DebugWindow.AddDebugMessage("🔔 [Notifiche Live] Monitoraggio fermato");
        }

        /// <summary>
        /// Controlla aggiornamenti e genera notifiche
        /// </summary>
        private async Task CheckForUpdates()
        {
            try
            {
                var currentMatches = await scraper.GetLiveMatches();

                foreach (var match in currentMatches.Where(m => m.IsLive))
                {
                    var key = $"{match.HomeTeam}-{match.AwayTeam}";

                    if (previousMatches.ContainsKey(key))
                    {
                        var prevMatch = previousMatches[key];

                        // Controlla goal casa
                        if (match.HomeScore > prevMatch.HomeScore)
                        {
                            var goalDiff = match.HomeScore - prevMatch.HomeScore;
                            for (int i = 0; i < goalDiff; i++)
                            {
                                await CreateGoalNotification(match, match.HomeTeam, true);
                            }
                        }

                        // Controlla goal trasferta
                        if (match.AwayScore > prevMatch.AwayScore)
                        {
                            var goalDiff = match.AwayScore - prevMatch.AwayScore;
                            for (int i = 0; i < goalDiff; i++)
                            {
                                await CreateGoalNotification(match, match.AwayTeam, false);
                            }
                        }
                    }

                    previousMatches[key] = match;
                }

                // Rimuovi match terminati dopo 5 minuti
                var keysToRemove = previousMatches
                    .Where(kvp => !currentMatches.Any(m => $"{m.HomeTeam}-{m.AwayTeam}" == kvp.Key))
                    .Select(kvp => kvp.Key)
                    .ToList();

                foreach (var key in keysToRemove)
                {
                    previousMatches.Remove(key);
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Notifiche Live] Errore: {ex.Message}");
            }
        }

        /// <summary>
        /// Crea notifica goal con dettagli giocatore
        /// </summary>
        private async Task CreateGoalNotification(LiveMatch match, string scoringTeam, bool isHome)
        {
            try
            {
                // Ottieni dettagli match per nome giocatore
                var details = await scraper.GetMatchDetails(match.MatchId);
                
                string player = "Sconosciuto";
                string description = "";

                if (details != null && details.Events.Any())
                {
                    // Cerca ultimo goal della squadra
                    var lastGoal = details.Events
                        .Where(e => e.Type == "Goal")
                        .OrderByDescending(e => e.Minute)
                        .FirstOrDefault();

                    if (lastGoal != null)
                    {
                        player = lastGoal.Player;
                    }
                }

                var notification = new LiveNotification
                {
                    Id = Guid.NewGuid().ToString(),
                    Type = LiveEventType.Goal,
                    Title = $"⚽ GOAL! {scoringTeam}",
                    Message = $"{match.HomeTeam} {match.HomeScore} - {match.AwayScore} {match.AwayTeam}",
                    Player = player,
                    Description = description,
                    Minute = match.Minute,
                    League = match.League,
                    Timestamp = DateTime.Now,
                    IsRead = false
                };

                notifications.Insert(0, notification); // Aggiungi in cima
                
                // Limita a 50 notifiche
                if (notifications.Count > 50)
                {
                    notifications.RemoveAt(notifications.Count - 1);
                }

                OnNewNotification?.Invoke(notification);
                OnNotificationCountChanged?.Invoke(GetUnreadCount());

                DebugWindow.AddDebugMessage($"🔔 [Notifica] ⚽ GOAL! {scoringTeam} - {player} ({match.Minute}')");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Notifica Goal] Errore: {ex.Message}");
            }
        }

        /// <summary>
        /// Ottiene tutte le notifiche
        /// </summary>
        public List<LiveNotification> GetNotifications()
        {
            return notifications.ToList();
        }

        /// <summary>
        /// Ottiene numero notifiche non lette
        /// </summary>
        public int GetUnreadCount()
        {
            return notifications.Count(n => !n.IsRead);
        }

        /// <summary>
        /// Segna notifica come letta
        /// </summary>
        public void MarkAsRead(string notificationId)
        {
            var notification = notifications.FirstOrDefault(n => n.Id == notificationId);
            if (notification != null)
            {
                notification.IsRead = true;
                OnNotificationCountChanged?.Invoke(GetUnreadCount());
            }
        }

        /// <summary>
        /// Segna tutte come lette
        /// </summary>
        public void MarkAllAsRead()
        {
            foreach (var notification in notifications)
            {
                notification.IsRead = true;
            }
            OnNotificationCountChanged?.Invoke(0);
        }

        /// <summary>
        /// Cancella tutte le notifiche
        /// </summary>
        public void ClearAll()
        {
            notifications.Clear();
            OnNotificationCountChanged?.Invoke(0);
        }
    }

    // ========================================
    // CLASSI NOTIFICHE
    // ========================================

    public class LiveNotification
    {
        public string Id { get; set; } = "";
        public LiveEventType Type { get; set; }
        public string Title { get; set; } = "";
        public string Message { get; set; } = "";
        public string Player { get; set; } = "";
        public string Description { get; set; } = "";
        public string Minute { get; set; } = "";
        public string League { get; set; } = "";
        public DateTime Timestamp { get; set; }
        public bool IsRead { get; set; }
    }

    public enum LiveEventType
    {
        Goal,
        RedCard,
        YellowCard,
        Substitution,
        MatchStart,
        MatchEnd
    }
}
