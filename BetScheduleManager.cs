using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SKYEmulator
{
    /// <summary>
    /// Manager per gestione schedine e storico scommesse
    /// </summary>
    public class BetScheduleManager
    {
        private static readonly string schedulesFilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SKYEmulator",
            "bet_schedules.json"
        );

        /// <summary>
        /// Crea una nuova schedina
        /// </summary>
        public static BetSchedule CreateSchedule(List<Bet> bets, decimal stake)
        {
            var schedule = new BetSchedule
            {
                Id = Guid.NewGuid().ToString(),
                CreatedAt = DateTime.Now,
                Bets = bets,
                Stake = stake,
                TotalOdds = bets.Aggregate(1.0, (acc, bet) => acc * bet.Odds),
                PotentialWin = stake * (decimal)bets.Aggregate(1.0, (acc, bet) => acc * bet.Odds),
                Status = BetStatus.Pending
            };

            SaveSchedule(schedule);
            DebugWindow.AddDebugMessage($"📊 [Schedina] Creata: {schedule.Id} - {bets.Count} scommesse - Quota totale: {schedule.TotalOdds:F2}");
            
            return schedule;
        }

        /// <summary>
        /// Salva una schedina
        /// </summary>
        public static void SaveSchedule(BetSchedule schedule)
        {
            try
            {
                var schedules = LoadAllSchedules();
                
                // Rimuovi vecchia versione se esiste
                schedules.RemoveAll(s => s.Id == schedule.Id);
                
                // Aggiungi nuova versione
                schedules.Add(schedule);
                
                // Salva su file
                Directory.CreateDirectory(Path.GetDirectoryName(schedulesFilePath)!);
                var json = JsonSerializer.Serialize(schedules, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(schedulesFilePath, json);
                
                DebugWindow.AddDebugMessage($"💾 [Schedina] Salvata: {schedule.Id}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Schedina] Errore salvataggio: {ex.Message}");
            }
        }

        /// <summary>
        /// Carica tutte le schedine
        /// </summary>
        public static List<BetSchedule> LoadAllSchedules()
        {
            try
            {
                if (!File.Exists(schedulesFilePath))
                    return new List<BetSchedule>();

                var json = File.ReadAllText(schedulesFilePath);
                var schedules = JsonSerializer.Deserialize<List<BetSchedule>>(json) ?? new List<BetSchedule>();
                
                DebugWindow.AddDebugMessage($"📂 [Schedina] Caricate {schedules.Count} schedine");
                return schedules;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Schedina] Errore caricamento: {ex.Message}");
                return new List<BetSchedule>();
            }
        }

        /// <summary>
        /// Ottiene una schedina per ID
        /// </summary>
        public static BetSchedule? GetScheduleById(string id)
        {
            var schedules = LoadAllSchedules();
            return schedules.FirstOrDefault(s => s.Id == id);
        }

        /// <summary>
        /// Elimina una schedina
        /// </summary>
        public static void DeleteSchedule(string id)
        {
            try
            {
                var schedules = LoadAllSchedules();
                schedules.RemoveAll(s => s.Id == id);
                
                var json = JsonSerializer.Serialize(schedules, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(schedulesFilePath, json);
                
                DebugWindow.AddDebugMessage($"🗑️ [Schedina] Eliminata: {id}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Schedina] Errore eliminazione: {ex.Message}");
            }
        }

        /// <summary>
        /// Aggiorna lo stato di una schedina
        /// </summary>
        public static void UpdateScheduleStatus(string id, BetStatus newStatus, decimal? actualWin = null)
        {
            var schedule = GetScheduleById(id);
            if (schedule == null) return;

            schedule.Status = newStatus;
            schedule.UpdatedAt = DateTime.Now;
            
            if (actualWin.HasValue)
            {
                schedule.ActualWin = actualWin.Value;
            }

            SaveSchedule(schedule);
            DebugWindow.AddDebugMessage($"🔄 [Schedina] Aggiornata: {id} → {newStatus}");
        }

        /// <summary>
        /// Ottiene statistiche schedine
        /// </summary>
        public static BetStatistics GetStatistics()
        {
            var schedules = LoadAllSchedules();
            
            var stats = new BetStatistics
            {
                TotalSchedules = schedules.Count,
                WonSchedules = schedules.Count(s => s.Status == BetStatus.Won),
                LostSchedules = schedules.Count(s => s.Status == BetStatus.Lost),
                PendingSchedules = schedules.Count(s => s.Status == BetStatus.Pending),
                TotalStake = schedules.Sum(s => s.Stake),
                TotalWinnings = schedules.Where(s => s.Status == BetStatus.Won).Sum(s => s.ActualWin),
                TotalLosses = schedules.Where(s => s.Status == BetStatus.Lost).Sum(s => s.Stake)
            };

            stats.NetProfit = stats.TotalWinnings - stats.TotalLosses;
            stats.WinRate = stats.TotalSchedules > 0 ? (double)stats.WonSchedules / stats.TotalSchedules * 100 : 0;
            stats.ROI = stats.TotalStake > 0 ? (double)stats.NetProfit / (double)stats.TotalStake * 100 : 0;

            return stats;
        }

        /// <summary>
        /// Ottiene schedine per periodo
        /// </summary>
        public static List<BetSchedule> GetSchedulesByPeriod(DateTime startDate, DateTime endDate)
        {
            var schedules = LoadAllSchedules();
            return schedules.Where(s => s.CreatedAt >= startDate && s.CreatedAt <= endDate).ToList();
        }

        /// <summary>
        /// Ottiene schedine per stato
        /// </summary>
        public static List<BetSchedule> GetSchedulesByStatus(BetStatus status)
        {
            var schedules = LoadAllSchedules();
            return schedules.Where(s => s.Status == status).ToList();
        }
    }

    // ========================================
    // CLASSI DATI SCOMMESSE
    // ========================================

    public class BetSchedule
    {
        public string Id { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public List<Bet> Bets { get; set; } = new List<Bet>();
        public decimal Stake { get; set; }
        public double TotalOdds { get; set; }
        public decimal PotentialWin { get; set; }
        public decimal ActualWin { get; set; }
        public BetStatus Status { get; set; }
        public string Notes { get; set; } = "";
    }

    public class Bet
    {
        public string Sport { get; set; } = "";
        public string Event { get; set; } = "";
        public string BetType { get; set; } = ""; // 1X2, Over/Under, etc.
        public double Odds { get; set; }
        public int Confidence { get; set; } // 0-100
        public string Reasoning { get; set; } = "";
        public DateTime EventDate { get; set; }
        public BetResult Result { get; set; } = BetResult.Pending;
    }

    public enum BetResult
    {
        Pending,
        Won,
        Lost,
        Void
    }

    public class BetStatistics
    {
        public int TotalSchedules { get; set; }
        public int WonSchedules { get; set; }
        public int LostSchedules { get; set; }
        public int PendingSchedules { get; set; }
        public decimal TotalStake { get; set; }
        public decimal TotalWinnings { get; set; }
        public decimal TotalLosses { get; set; }
        public decimal NetProfit { get; set; }
        public double WinRate { get; set; } // Percentuale
        public double ROI { get; set; } // Return on Investment percentuale
    }
}
