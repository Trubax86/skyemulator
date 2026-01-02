using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace SKYEmulator
{
    /// <summary>
    /// Rappresenta una singola scommessa
    /// </summary>
    public class BetSlip
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public string UserName { get; set; } = "";
        public decimal BetAmount { get; set; }
        public decimal PotentialWinning { get; set; }
        public decimal TotalOdds { get; set; }
        public bool HasRealOdds { get; set; }
        public List<BetSelection> Selections { get; set; } = new();
        public BetStatus Status { get; set; } = BetStatus.Pending;
        public string Notes { get; set; } = "";
    }
    
    /// <summary>
    /// Rappresenta una singola selezione nella schedina
    /// </summary>
    public class BetSelection
    {
        public string EventName { get; set; } = "";
        public string Selection { get; set; } = "";
        public decimal Odds { get; set; }
        public bool IsRealOdds { get; set; }
        public string Source { get; set; } = "";
        public DateTime EventDate { get; set; }
    }
    
    /// <summary>
    /// Stato della scommessa
    /// </summary>
    public enum BetStatus
    {
        Pending,    // In attesa
        Won,        // Vinta
        Lost,       // Persa
        Cancelled   // Annullata
    }
    
    /// <summary>
    /// Gestisce le scommesse e lo storico
    /// </summary>
    public class BetManager
    {
        private const string BETS_FILE = "tweest_bets.json";
        private static List<BetSlip> _betHistory = new();
        private TheOddsAPIManager _oddsManager;
        
        public BetManager()
        {
            _oddsManager = new TheOddsAPIManager();
            LoadBetHistory();
        }
        
        /// <summary>
        /// Crea una nuova schedina SOLO con eventi reali disponibili
        /// </summary>
        public async Task<BetSlip> CreateBetSlipAsync(string aiResponse, string userName, List<SportEvent> availableEvents)
        {
            try
            {
                DebugWindow.AddDebugMessage("🎫 [BetManager] Creazione schedina con SOLO eventi reali disponibili...");
                
                var betSlip = new BetSlip
                {
                    UserName = userName,
                    CreatedAt = DateTime.Now
                };
                
                // Estrai le selezioni dalla risposta AI
                var aiSelections = ExtractSelectionsFromAI(aiResponse);
                DebugWindow.AddDebugMessage($"🤖 [BetManager] Estratte {aiSelections.Count} selezioni dall'AI");
                
                // Filtra solo le selezioni che corrispondono agli eventi reali disponibili
                foreach (var aiSelection in aiSelections)
                {
                    var matchingEvent = FindMatchingRealEvent(aiSelection, availableEvents);
                    if (matchingEvent != null)
                    {
                        // Crea selezione basata sull'evento reale
                        var realSelection = CreateSelectionFromRealEvent(aiSelection, matchingEvent);
                        betSlip.Selections.Add(realSelection);
                        
                        DebugWindow.AddDebugMessage($"✅ [BetManager] Evento reale trovato: {matchingEvent.Team1} vs {matchingEvent.Team2} - Quote: {realSelection.Odds:F2}");
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [BetManager] Evento non trovato negli eventi reali: {aiSelection.EventName}");
                    }
                }
                
                // Se non ci sono selezioni valide, crea una schedina con eventi casuali disponibili
                if (betSlip.Selections.Count == 0)
                {
                    DebugWindow.AddDebugMessage($"🔄 [BetManager] Nessun evento AI trovato (eventi disponibili: {availableEvents.Count}), creo schedina con eventi reali disponibili...");
                    
                    // Determina il numero di eventi in base al tipo di schedina richiesto
                    int maxEvents = DetermineMaxEventsFromAI(aiResponse);
                    betSlip.Selections = CreateSelectionsFromAvailableEvents(availableEvents, maxEvents);
                    DebugWindow.AddDebugMessage($"🎲 [BetManager] Create {betSlip.Selections.Count} selezioni casuali da eventi reali (max richiesto: {maxEvents})");
                }
                
                // Calcola quota totale
                betSlip.TotalOdds = betSlip.Selections.Count > 0 
                    ? betSlip.Selections.Aggregate(1.0m, (acc, sel) => acc * sel.Odds)
                    : 1.0m;
                
                // Tutte le selezioni sono sempre reali ora
                betSlip.HasRealOdds = betSlip.Selections.Count > 0;
                
                DebugWindow.AddDebugMessage($"🎯 [BetManager] Schedina creata con {betSlip.Selections.Count} eventi reali - Quote totali: {betSlip.TotalOdds:F2}");
                
                return betSlip;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetManager] Errore creazione schedina: {ex.Message}");
                
                // Fallback: schedina con eventi reali casuali
                return new BetSlip
                {
                    UserName = userName,
                    CreatedAt = DateTime.Now,
                    TotalOdds = 1.0m,
                    HasRealOdds = true,
                    Selections = CreateSelectionsFromAvailableEvents(availableEvents ?? new List<SportEvent>(), 1)
                };
            }
        }
        
        /// <summary>
        /// Metodo legacy per compatibilità (deprecato)
        /// </summary>
        [Obsolete("Usa CreateBetSlipAsync(aiResponse, userName, availableEvents) per schedine solo con eventi reali")]
        public async Task<BetSlip> CreateBetSlipAsync(string aiResponse, string userName)
        {
            DebugWindow.AddDebugMessage("⚠️ [BetManager] Metodo deprecato chiamato - usa eventi reali!");
            return await CreateBetSlipAsync(aiResponse, userName, new List<SportEvent>());
        }
        
        /// <summary>
        /// Restituisce una schedina per ID
        /// </summary>
        public BetSlip? GetBetById(string betId)
        {
            return _betHistory.FirstOrDefault(b => b.Id == betId);
        }

        /// <summary>
        /// Aggiorna una schedina esistente e salva su disco
        /// </summary>
        public bool UpdateBet(BetSlip betSlip)
        {
            try
            {
                var index = _betHistory.FindIndex(b => b.Id == betSlip.Id);
                if (index < 0)
                {
                    return false;
                }

                _betHistory[index] = betSlip;
                SaveBetHistory();
                return true;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($" [BetManager] Errore aggiornamento schedina: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Elimina una schedina dallo storico
        /// </summary>
        public bool DeleteBet(string betId)
        {
            try
            {
                var removed = _betHistory.RemoveAll(b => b.Id == betId) > 0;
                if (removed)
                {
                    SaveBetHistory();
                }
                return removed;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetManager] Errore eliminazione schedina: {ex.Message}");
                return false;
            }
        }
        
        /// <summary>
        /// Estrae le selezioni dalla risposta dell'AI
        /// </summary>
        private List<BetSelection> ExtractSelectionsFromAI(string aiResponse)
        {
            var selections = new List<BetSelection>();
            
            try
            {
                DebugWindow.AddDebugMessage($"🔍 [BetManager] Analizzando risposta AI per estrarre selezioni...");
                
                // Pattern per estrarre scommesse dal testo AI
                var lines = aiResponse.Split('\n');
                
                foreach (var line in lines)
                {
                    var trimmedLine = line.Trim();
                    
                    // Pattern principale: "• Juventus vs Milan - Vittoria Juventus (2.10) STIMA"
                    if (trimmedLine.StartsWith("•") && trimmedLine.Contains(" vs ") && trimmedLine.Contains("(") && trimmedLine.Contains(")"))
                    {
                        try
                        {
                            // Rimuovi il bullet point
                            var cleanLine = trimmedLine.Substring(1).Trim();
                            
                            // Controlla se è indicato REALE o STIMA
                            bool isRealOdds = cleanLine.ToUpper().Contains("REALE");
                            bool isEstimate = cleanLine.ToUpper().Contains("STIMA");
                            
                            // Rimuovi indicatori per il parsing
                            cleanLine = cleanLine.Replace("REALE", "").Replace("STIMA", "").Replace("reale", "").Replace("stima", "").Trim();
                            
                            // Estrai quota tra parentesi
                            var oddsMatch = System.Text.RegularExpressions.Regex.Match(cleanLine, @"\((\d+[.,]?\d*)\)");
                            if (oddsMatch.Success)
                            {
                                var oddsText = oddsMatch.Groups[1].Value.Replace(",", ".");
                                if (decimal.TryParse(oddsText, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out decimal odds))
                                {
                                    // Rimuovi la quota dalla stringa
                                    var withoutOdds = cleanLine.Replace(oddsMatch.Value, "").Trim();
                                    
                                    // Trova il pattern "Squadra vs Squadra - Selezione"
                                    var dashIndex = withoutOdds.LastIndexOf(" - ");
                                    if (dashIndex > 0)
                                    {
                                        var eventName = withoutOdds.Substring(0, dashIndex).Trim();
                                        var selection = withoutOdds.Substring(dashIndex + 3).Trim();
                                        
                                        selections.Add(new BetSelection
                                        {
                                            EventName = eventName,
                                            Selection = selection,
                                            Odds = odds,
                                            IsRealOdds = isRealOdds,
                                            Source = isRealOdds ? "TheOddsAPI" : "AI Estimate",
                                            EventDate = DateTime.Now.AddDays(1)
                                        });
                                        
                                        DebugWindow.AddDebugMessage($"✅ [BetManager] Estratta: {eventName} - {selection} ({odds}) {(isRealOdds ? "REALE" : "STIMA")}");
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            DebugWindow.AddDebugMessage($"⚠️ [BetManager] Errore parsing linea '{trimmedLine}': {ex.Message}");
                        }
                    }
                    // Pattern alternativo: "Juventus vs Milan - 1 (2.50)"
                    else if (trimmedLine.Contains(" vs ") && trimmedLine.Contains(" - ") && trimmedLine.Contains("(") && trimmedLine.Contains(")"))
                    {
                        try
                        {
                            var parts = trimmedLine.Split(" - ");
                            if (parts.Length >= 2)
                            {
                                var eventName = parts[0].Trim();
                                var selectionPart = parts[1].Trim();
                                
                                // Estrai quota tra parentesi
                                var oddsMatch = System.Text.RegularExpressions.Regex.Match(selectionPart, @"\((\d+[.,]?\d*)\)");
                                if (oddsMatch.Success)
                                {
                                    var oddsText = oddsMatch.Groups[1].Value.Replace(",", ".");
                                    if (decimal.TryParse(oddsText, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out decimal odds))
                                    {
                                        var selection = selectionPart.Replace(oddsMatch.Value, "").Trim();
                                        
                                        selections.Add(new BetSelection
                                        {
                                            EventName = eventName,
                                            Selection = selection,
                                            Odds = odds,
                                            IsRealOdds = false,
                                            Source = "AI Estimate",
                                            EventDate = DateTime.Now.AddDays(1)
                                        });
                                        
                                        DebugWindow.AddDebugMessage($"✅ [BetManager] Estratta (formato alternativo): {eventName} - {selection} ({odds})");
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            DebugWindow.AddDebugMessage($"⚠️ [BetManager] Errore parsing formato alternativo '{trimmedLine}': {ex.Message}");
                        }
                    }
                    // Pattern 2: "• Over 2.5 gol in Juventus-Milan (1.85) REALE"
                    else if (line.Contains("•") && line.Contains("(") && line.Contains(")"))
                    {
                        var cleanLine = line.Replace("•", "").Trim();
                        
                        // Controlla se è indicato REALE o STIMA
                        bool isRealOdds = cleanLine.ToUpper().Contains("REALE");
                        bool isEstimate = cleanLine.ToUpper().Contains("STIMA");
                        
                        // Rimuovi indicatori REALE/STIMA per il parsing
                        cleanLine = cleanLine.Replace("REALE", "").Replace("STIMA", "").Replace("reale", "").Replace("stima", "").Trim();
                        
                        var oddsMatch = System.Text.RegularExpressions.Regex.Match(cleanLine, @"\((\d+\.?\d*)\)");
                        if (oddsMatch.Success && decimal.TryParse(oddsMatch.Groups[1].Value, out decimal odds))
                        {
                            var selectionText = cleanLine.Replace(oddsMatch.Value, "").Trim();
                            
                            // Estrai evento e selezione
                            string eventName = "Evento Sportivo";
                            string selection = selectionText;
                            string source = isRealOdds ? "TheOddsAPI" : "AI Estimate";
                            
                            // Cerca pattern "in [evento]"
                            var inMatch = System.Text.RegularExpressions.Regex.Match(selectionText, @"in\s+(.+)$");
                            if (inMatch.Success)
                            {
                                eventName = inMatch.Groups[1].Value.Trim();
                                selection = selectionText.Replace(inMatch.Value, "").Trim();
                            }
                            // Cerca pattern "squadra-squadra"
                            else if (selectionText.Contains("-") && !selectionText.StartsWith("Over") && !selectionText.StartsWith("Under"))
                            {
                                var dashIndex = selectionText.LastIndexOf('-');
                                if (dashIndex > 0)
                                {
                                    var beforeDash = selectionText.Substring(0, dashIndex).Trim();
                                    var afterDash = selectionText.Substring(dashIndex + 1).Trim();
                                    
                                    // Se dopo il trattino c'è una squadra, è l'evento
                                    if (afterDash.Length > 2 && !char.IsDigit(afterDash[0]))
                                    {
                                        eventName = beforeDash + " vs " + afterDash;
                                        selection = "1X2"; // Default per eventi squadra vs squadra
                                    }
                                }
                            }
                            
                            selections.Add(new BetSelection
                            {
                                EventName = eventName,
                                Selection = selection,
                                Odds = odds,
                                IsRealOdds = isRealOdds,
                                Source = source,
                                EventDate = DateTime.Now.AddDays(1)
                            });
                        }
                    }
                    // Pattern 3: Cerca pattern generici con quote
                    else if (line.Contains("(") && line.Contains(")") && (line.Contains("Over") || line.Contains("Under") || line.Contains("Gol") || line.Contains("1X2")))
                    {
                        var oddsMatch = System.Text.RegularExpressions.Regex.Match(line, @"\((\d+\.?\d*)\)");
                        if (oddsMatch.Success && decimal.TryParse(oddsMatch.Groups[1].Value, out decimal odds))
                        {
                            var selectionText = line.Replace(oddsMatch.Value, "").Trim().Replace("•", "").Trim();
                            
                            selections.Add(new BetSelection
                            {
                                EventName = "Evento Sportivo",
                                Selection = selectionText,
                                Odds = odds,
                                IsRealOdds = false,
                                EventDate = DateTime.Now.AddDays(1)
                            });
                        }
                    }
                }
                
                // Se non trova nulla, crea una selezione generica
                if (selections.Count == 0)
                {
                    selections.Add(new BetSelection
                    {
                        EventName = "Scommessa Consigliata",
                        Selection = "Consiglio AI",
                        Odds = 2.0m,
                        IsRealOdds = false,
                        EventDate = DateTime.Now.AddDays(1)
                    });
                }
                
                DebugWindow.AddDebugMessage($"📋 [BetManager] Estratte {selections.Count} selezioni dalla risposta AI");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetManager] Errore estrazione selezioni: {ex.Message}");
            }
            
            return selections;
        }
        
        /// <summary>
        /// Cerca quote reali per una selezione
        /// </summary>
        private async Task<decimal?> GetRealOddsForSelection(BetSelection selection)
        {
            try
            {
                // Cerca eventi simili nell'API delle quote
                var events = await _oddsManager.GetOdds("soccer_italy_serie_a");
                
                foreach (var evt in events)
                {
                    // Controlla se l'evento corrisponde
                    if (evt.home_team != null && evt.away_team != null &&
                        (selection.EventName.Contains(evt.home_team) || selection.EventName.Contains(evt.away_team)))
                    {
                        // Trova la quota corrispondente alla selezione
                        if (selection.Selection.Contains("1") || selection.Selection.ToLower().Contains("casa"))
                        {
                            // Cerca quota casa nei bookmaker
                            var homeOdds = GetOddsFromBookmakers(evt, "home");
                            if (homeOdds.HasValue) return homeOdds;
                        }
                        else if (selection.Selection.Contains("X") || selection.Selection.ToLower().Contains("pareggio"))
                        {
                            // Cerca quota pareggio nei bookmaker
                            var drawOdds = GetOddsFromBookmakers(evt, "draw");
                            if (drawOdds.HasValue) return drawOdds;
                        }
                        else if (selection.Selection.Contains("2") || selection.Selection.ToLower().Contains("trasferta"))
                        {
                            // Cerca quota trasferta nei bookmaker
                            var awayOdds = GetOddsFromBookmakers(evt, "away");
                            if (awayOdds.HasValue) return awayOdds;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetManager] Errore ricerca quote reali: {ex.Message}");
            }
            
            return null;
        }
        
        /// <summary>
        /// Estrae quote dai bookmaker per un tipo specifico
        /// </summary>
        private decimal? GetOddsFromBookmakers(OddsEvent evt, string outcomeType)
        {
            try
            {
                if (evt.bookmakers == null) return null;
                
                foreach (var bookmaker in evt.bookmakers)
                {
                    if (bookmaker.markets == null) continue;
                    
                    foreach (var market in bookmaker.markets)
                    {
                        if (market.key != "h2h" || market.outcomes == null) continue;
                        
                        foreach (var outcome in market.outcomes)
                        {
                            if ((outcomeType == "home" && outcome.name == evt.home_team) ||
                                (outcomeType == "away" && outcome.name == evt.away_team) ||
                                (outcomeType == "draw" && outcome.name.ToLower().Contains("draw")))
                            {
                                return (decimal)outcome.price;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetManager] Errore estrazione quote bookmaker: {ex.Message}");
            }
            
            return null;
        }
        
        /// <summary>
        /// Salva una scommessa nello storico
        /// </summary>
        public void SaveBet(BetSlip betSlip)
        {
            try
            {
                // Debug: verifica che la schedina abbia dati
                DebugWindow.AddDebugMessage($"🔍 [BetManager] Salvando schedina - Selezioni: {betSlip.Selections.Count}, Importo: €{betSlip.BetAmount:F2}, Quote: {betSlip.TotalOdds:F2}");
                
                foreach (var selection in betSlip.Selections)
                {
                    DebugWindow.AddDebugMessage($"  📋 Selezione: {selection.EventName} - {selection.Selection} ({selection.Odds:F2}) - Fonte: {selection.Source}");
                }
                
                _betHistory.Insert(0, betSlip); // Aggiungi in cima
                
                // Mantieni solo le ultime 100 scommesse
                if (_betHistory.Count > 100)
                {
                    _betHistory = _betHistory.Take(100).ToList();
                }
                
                SaveBetHistory();
                DebugWindow.AddDebugMessage($"💾 [BetManager] Scommessa salvata: €{betSlip.BetAmount:F2} - ID: {betSlip.Id} - Totale storico: {_betHistory.Count}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetManager] Errore salvataggio scommessa: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Carica lo storico delle scommesse
        /// </summary>
        private void LoadBetHistory()
        {
            try
            {
                if (File.Exists(BETS_FILE))
                {
                    var json = File.ReadAllText(BETS_FILE);
                    _betHistory = JsonSerializer.Deserialize<List<BetSlip>>(json) ?? new List<BetSlip>();
                    DebugWindow.AddDebugMessage($"📂 [BetManager] Caricato storico: {_betHistory.Count} scommesse");
                }
                else
                {
                    _betHistory = new List<BetSlip>();
                    DebugWindow.AddDebugMessage("📂 [BetManager] Nessuno storico trovato, creato nuovo");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetManager] Errore caricamento storico: {ex.Message}");
                _betHistory = new List<BetSlip>();
            }
        }
        
        /// <summary>
        /// Salva lo storico delle scommesse
        /// </summary>
        private void SaveBetHistory()
        {
            try
            {
                var options = new JsonSerializerOptions
                {
                    WriteIndented = true,
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                };
                
                var json = JsonSerializer.Serialize(_betHistory, options);
                File.WriteAllText(BETS_FILE, json);
                DebugWindow.AddDebugMessage($"💾 [BetManager] Storico salvato: {_betHistory.Count} scommesse");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetManager] Errore salvataggio storico: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Ottiene lo storico delle scommesse
        /// </summary>
        public List<BetSlip> GetBetHistory()
        {
            DebugWindow.AddDebugMessage($"📂 [BetManager] Richiesto storico: {_betHistory.Count} scommesse disponibili");
            return _betHistory.ToList();
        }
        
        /// <summary>
        /// Crea una schedina di test per debug
        /// </summary>
        public void CreateTestBet(string userName = "TestUser")
        {
            try
            {
                var selections = new List<BetSelection>
                {
                    new BetSelection
                    {
                        EventName = "Juventus vs Milan",
                        Selection = "Vittoria Juventus",
                        Odds = 2.10m,
                        IsRealOdds = false,
                        Source = "Test",
                        EventDate = DateTime.Now.AddDays(1)
                    },
                    new BetSelection
                    {
                        EventName = "Inter vs Roma",
                        Selection = "Over 2.5 gol",
                        Odds = 1.85m,
                        IsRealOdds = false,
                        Source = "Test",
                        EventDate = DateTime.Now.AddDays(1)
                    },
                    new BetSelection
                    {
                        EventName = "Napoli vs Lazio",
                        Selection = "Gol/Gol",
                        Odds = 1.75m,
                        IsRealOdds = false,
                        Source = "Test",
                        EventDate = DateTime.Now.AddDays(2)
                    },
                    new BetSelection
                    {
                        EventName = "Atalanta vs Fiorentina",
                        Selection = "Vittoria Atalanta",
                        Odds = 1.95m,
                        IsRealOdds = false,
                        Source = "Test",
                        EventDate = DateTime.Now.AddDays(2)
                    },
                    new BetSelection
                    {
                        EventName = "Lakers vs Warriors (Live)",
                        Selection = "Prossimo Canestro Lakers",
                        Odds = 1.60m,
                        IsRealOdds = false,
                        Source = "Test Live",
                        EventDate = DateTime.Now.AddMinutes(-30) // Evento live
                    }
                };
                
                var totalOdds = selections.Aggregate(1.0m, (acc, sel) => acc * sel.Odds);
                
                var testBet = new BetSlip
                {
                    UserName = userName,
                    CreatedAt = DateTime.Now,
                    BetAmount = 10.00m,
                    TotalOdds = Math.Round(totalOdds, 2),
                    PotentialWinning = Math.Round(10.00m * totalOdds, 2),
                    HasRealOdds = false,
                    Status = BetStatus.Pending,
                    Selections = selections
                };
                
                SaveBet(testBet);
                DebugWindow.AddDebugMessage($"🧪 [BetManager] Schedina MULTIPLA di test creata: {selections.Count} eventi, quota {totalOdds:F2}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetManager] Errore creazione schedina test: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Ottiene le statistiche delle scommesse
        /// </summary>
        public BetStats GetBetStats()
        {
            return new BetStats
            {
                TotalBets = _betHistory.Count,
                TotalAmount = _betHistory.Sum(b => b.BetAmount),
                TotalPotentialWinning = _betHistory.Sum(b => b.PotentialWinning),
                WonBets = _betHistory.Count(b => b.Status == BetStatus.Won),
                LostBets = _betHistory.Count(b => b.Status == BetStatus.Lost),
                PendingBets = _betHistory.Count(b => b.Status == BetStatus.Pending)
            };
        }
        
        /// <summary>
        /// Determina il numero massimo di eventi dalla richiesta AI
        /// </summary>
        private int DetermineMaxEventsFromAI(string aiResponse)
        {
            try
            {
                var lowerResponse = aiResponse.ToLower();
                
                // Cerca indicazioni specifiche di numero
                if (lowerResponse.Contains("sistema") || lowerResponse.Contains("10") || lowerResponse.Contains("molte"))
                    return 10; // Sistema con molti eventi
                
                if (lowerResponse.Contains("multipla") || lowerResponse.Contains("più squadre") || lowerResponse.Contains("piu squadre"))
                    return 5; // Multipla standard
                
                if (lowerResponse.Contains("doppia") || lowerResponse.Contains("due"))
                    return 2; // Doppia
                
                if (lowerResponse.Contains("singola") || lowerResponse.Contains("una"))
                    return 1; // Singola
                
                // Default: multipla media
                return 5;
            }
            catch
            {
                return 3; // Fallback sicuro
            }
        }
        
        /// <summary>
        /// Trova un evento reale che corrisponde alla selezione AI
        /// </summary>
        private SportEvent? FindMatchingRealEvent(BetSelection aiSelection, List<SportEvent> availableEvents)
        {
            try
            {
                var eventName = aiSelection.EventName.ToLower();
                
                // Cerca corrispondenze per nome squadre
                foreach (var realEvent in availableEvents)
                {
                    var team1 = realEvent.Team1?.ToLower() ?? "";
                    var team2 = realEvent.Team2?.ToLower() ?? "";
                    
                    // Controlla se l'evento AI contiene i nomi delle squadre reali
                    if ((eventName.Contains(team1) && eventName.Contains(team2)) ||
                        eventName.Contains($"{team1} vs {team2}") ||
                        eventName.Contains($"{team1}-{team2}"))
                    {
                        return realEvent;
                    }
                }
                
                return null;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetManager] Errore ricerca evento: {ex.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// Crea una selezione da un evento reale
        /// </summary>
        private BetSelection CreateSelectionFromRealEvent(BetSelection aiSelection, SportEvent realEvent)
        {
            try
            {
                // Usa le quote dall'AI per ora
                decimal odds = aiSelection.Odds > 0 ? aiSelection.Odds : 2.0m;
                bool hasRealOdds = false;
                string source = "AI Estimate";
                
                // Se l'evento ha RealOdds, potremmo integrarle in futuro
                if (!string.IsNullOrEmpty(realEvent.RealOdds))
                {
                    // Per ora usiamo comunque le quote AI
                    source = "AI Estimate (Real Event)";
                }
                
                return new BetSelection
                {
                    EventName = $"{realEvent.Team1} vs {realEvent.Team2}",
                    Selection = aiSelection.Selection,
                    Odds = odds,
                    IsRealOdds = hasRealOdds,
                    Source = source,
                    EventDate = DateTime.Now.AddDays(1) // Data stimata
                };
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetManager] Errore creazione selezione: {ex.Message}");
                return aiSelection; // Fallback alla selezione AI originale
            }
        }
        
        /// <summary>
        /// Crea selezioni casuali dagli eventi disponibili con controllo orari
        /// </summary>
        private List<BetSelection> CreateSelectionsFromAvailableEvents(List<SportEvent> availableEvents, int maxSelections)
        {
            var selections = new List<BetSelection>();
            
            try
            {
                if (availableEvents == null || availableEvents.Count == 0)
                {
                    DebugWindow.AddDebugMessage("⚠️ [BetManager] Nessun evento disponibile per creare selezioni");
                    return selections;
                }
                
                // Filtra eventi per scommettibilità
                var validEvents = FilterEventsForBetting(availableEvents);
                DebugWindow.AddDebugMessage($"🔍 [BetManager] Eventi validi per scommesse: {validEvents.Count}/{availableEvents.Count}");
                
                if (validEvents.Count == 0)
                {
                    DebugWindow.AddDebugMessage("⚠️ [BetManager] Nessun evento valido per scommesse trovato");
                    return selections;
                }
                
                var random = new Random();
                // Usa tutti gli eventi validi disponibili fino al massimo richiesto
                var eventsToUse = validEvents.Take(Math.Min(maxSelections, validEvents.Count)).ToList();
                
                foreach (var sportEvent in eventsToUse)
                {
                    var eventStatus = GetEventStatus(sportEvent);
                    var availableSelections = GetAvailableSelectionsForEvent(sportEvent, eventStatus);
                    
                    DebugWindow.AddDebugMessage($"  🏅 Sport: '{sportEvent.Sport}' - Evento: {sportEvent.Team1} vs {sportEvent.Team2} - Selezioni: {availableSelections.Count}");
                    
                    if (availableSelections.Count == 0) continue;
                    
                    // Scegli una selezione casuale tra quelle disponibili
                    var selectedType = availableSelections[random.Next(availableSelections.Count)];
                    
                    decimal odds = 2.0m;
                    bool hasRealOdds = false;
                    string source = "Estimate";
                    
                    // Calcola quote in base al tipo di selezione e stato evento
                    odds = CalculateOddsForSelection(selectedType, eventStatus, random);
                    
                    var selection = new BetSelection
                    {
                        EventName = $"{sportEvent.Team1} vs {sportEvent.Team2}",
                        Selection = selectedType,
                        Odds = Math.Round(odds, 2),
                        IsRealOdds = hasRealOdds,
                        Source = source,
                        EventDate = ParseEventTime(sportEvent.Time)
                    };
                    
                    selections.Add(selection);
                    
                    DebugWindow.AddDebugMessage($"  📋 Aggiunta: {selection.EventName} - {selection.Selection} ({selection.Odds:F2}) - Status: {eventStatus}");
                }
                
                DebugWindow.AddDebugMessage($"✅ [BetManager] Create {selections.Count} selezioni da eventi reali disponibili");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetManager] Errore creazione selezioni casuali: {ex.Message}");
            }
            
            return selections;
        }
        
        /// <summary>
        /// Filtra eventi per scommettibilità in base all'orario
        /// </summary>
        private List<SportEvent> FilterEventsForBetting(List<SportEvent> events)
        {
            var validEvents = new List<SportEvent>();
            
            foreach (var sportEvent in events)
            {
                var eventStatus = GetEventStatus(sportEvent);
                
                // Includi eventi non iniziati, live (con scommesse speciali) e alcuni post-partita
                if (eventStatus == EventStatus.NotStarted || 
                    eventStatus == EventStatus.Live || 
                    eventStatus == EventStatus.PostMatch)
                {
                    validEvents.Add(sportEvent);
                }
            }
            
            return validEvents;
        }
        
        /// <summary>
        /// Determina lo stato di un evento in base all'orario
        /// </summary>
        private EventStatus GetEventStatus(SportEvent sportEvent)
        {
            try
            {
                if (sportEvent.IsLive)
                    return EventStatus.Live;
                
                var eventTime = ParseEventTime(sportEvent.Time);
                var now = DateTime.Now;
                
                if (eventTime > now)
                    return EventStatus.NotStarted;
                
                // Considera evento live se iniziato da meno di 2 ore
                if (eventTime <= now && eventTime.AddHours(2) > now)
                    return EventStatus.Live;
                
                // Considera post-partita se finito da meno di 1 ora (per risultato esatto)
                if (eventTime.AddHours(2) <= now && eventTime.AddHours(3) > now)
                    return EventStatus.PostMatch;
                
                return EventStatus.Finished;
            }
            catch
            {
                // Se non riusciamo a parsare l'orario, assumiamo sia futuro
                return EventStatus.NotStarted;
            }
        }
        
        /// <summary>
        /// Parsa l'orario dell'evento
        /// </summary>
        private DateTime ParseEventTime(string timeString)
        {
            try
            {
                if (string.IsNullOrEmpty(timeString))
                    return DateTime.Now.AddHours(1); // Default: tra 1 ora
                
                // Prova diversi formati
                if (DateTime.TryParse(timeString, out DateTime result))
                    return result;
                
                // Prova formato HH:mm
                if (TimeSpan.TryParse(timeString, out TimeSpan time))
                {
                    var today = DateTime.Today;
                    var eventDateTime = today.Add(time);
                    
                    // Se l'orario è già passato oggi, assumiamo sia domani
                    if (eventDateTime < DateTime.Now)
                        eventDateTime = eventDateTime.AddDays(1);
                    
                    return eventDateTime;
                }
                
                return DateTime.Now.AddHours(1); // Fallback
            }
            catch
            {
                return DateTime.Now.AddHours(1); // Fallback sicuro
            }
        }
        
        /// <summary>
        /// Ottiene le selezioni disponibili per un evento in base al suo stato e sport
        /// </summary>
        private List<string> GetAvailableSelectionsForEvent(SportEvent sportEvent, EventStatus status)
        {
            var selections = new List<string>();
            var sport = sportEvent.Sport?.ToLower() ?? "calcio";
            
            // Determina il tipo di sport
            bool isFootball = sport.Contains("calcio") || sport.Contains("football") || sport.Contains("soccer");
            bool isTennis = sport.Contains("tennis");
            bool isBasketball = sport.Contains("basket") || sport.Contains("nba") || sport.Contains("basketball");
            bool isFormula1 = sport.Contains("f1") || sport.Contains("formula");
            
            switch (status)
            {
                case EventStatus.NotStarted:
                    if (isFootball)
                    {
                        selections.AddRange(new[]
                        {
                            "Vittoria Casa", "Pareggio", "Vittoria Trasferta",
                            "Over 2.5 gol", "Under 2.5 gol",
                            "Gol/Gol", "NoGol/NoGol",
                            "1X", "X2", "12"
                        });
                    }
                    else if (isTennis)
                    {
                        selections.AddRange(new[]
                        {
                            "Vittoria Giocatore 1", "Vittoria Giocatore 2",
                            "Over 2.5 set", "Under 2.5 set",
                            "Set 3-0", "Set 3-1", "Set 3-2"
                        });
                    }
                    else if (isBasketball)
                    {
                        selections.AddRange(new[]
                        {
                            "Vittoria Casa", "Vittoria Trasferta",
                            "Over 200.5 punti", "Under 200.5 punti",
                            "Handicap +5.5", "Handicap -5.5"
                        });
                    }
                    else if (isFormula1)
                    {
                        selections.AddRange(new[]
                        {
                            "Vittoria Pilota 1", "Podio Pilota 1",
                            "Punti Pilota 1", "Ritiro Pilota 1"
                        });
                    }
                    else
                    {
                        // Sport generico
                        selections.AddRange(new[]
                        {
                            "Vittoria Casa", "Vittoria Trasferta",
                            "Over Totale", "Under Totale"
                        });
                    }
                    break;
                
                case EventStatus.Live:
                    if (isFootball)
                    {
                        selections.AddRange(new[]
                        {
                            "Vittoria Casa (Live)", "Pareggio (Live)", "Vittoria Trasferta (Live)",
                            "Prossimo Gol Casa", "Prossimo Gol Trasferta", "Nessun Altro Gol",
                            "Over 0.5 gol (Live)", "Under 4.5 gol (Live)"
                        });
                    }
                    else if (isTennis)
                    {
                        selections.AddRange(new[]
                        {
                            "Vittoria Giocatore 1 (Live)", "Vittoria Giocatore 2 (Live)",
                            "Prossimo Set Giocatore 1", "Prossimo Set Giocatore 2",
                            "Break nel Set (Live)"
                        });
                    }
                    else if (isBasketball)
                    {
                        selections.AddRange(new[]
                        {
                            "Vittoria Casa (Live)", "Vittoria Trasferta (Live)",
                            "Prossimo Canestro Casa", "Prossimo Canestro Trasferta",
                            "Over Quarti (Live)", "Under Quarti (Live)"
                        });
                    }
                    else
                    {
                        // Sport generico live
                        selections.AddRange(new[]
                        {
                            "Vittoria Casa (Live)", "Vittoria Trasferta (Live)",
                            "Prossimo Punto Casa", "Prossimo Punto Trasferta"
                        });
                    }
                    break;
                
                case EventStatus.PostMatch:
                    if (isFootball)
                    {
                        selections.AddRange(new[]
                        {
                            "Risultato Esatto 1-0", "Risultato Esatto 2-1", "Risultato Esatto 0-0",
                            "Risultato Esatto 1-1", "Risultato Esatto 2-0", "Risultato Esatto 3-1"
                        });
                    }
                    else if (isTennis)
                    {
                        selections.AddRange(new[]
                        {
                            "Risultato Set 3-0", "Risultato Set 3-1", "Risultato Set 3-2"
                        });
                    }
                    else if (isBasketball)
                    {
                        selections.AddRange(new[]
                        {
                            "Margine Vittoria 1-5", "Margine Vittoria 6-10", "Margine Vittoria 11+"
                        });
                    }
                    else
                    {
                        selections.AddRange(new[]
                        {
                            "Risultato Finale Casa", "Risultato Finale Trasferta"
                        });
                    }
                    break;
                
                default:
                    // Nessuna scommessa disponibile
                    break;
            }
            
            return selections;
        }
        
        /// <summary>
        /// Calcola le quote in base al tipo di selezione e stato evento
        /// </summary>
        private decimal CalculateOddsForSelection(string selectionType, EventStatus eventStatus, Random random)
        {
            decimal baseOdds = 2.0m;
            
            // Quote base per tipo di scommessa
            if (selectionType.Contains("Vittoria Casa") || selectionType.Contains("Vittoria Trasferta"))
                baseOdds = (decimal)(1.5 + random.NextDouble() * 2.0); // 1.5-3.5
            else if (selectionType.Contains("Pareggio"))
                baseOdds = (decimal)(2.8 + random.NextDouble() * 1.0); // 2.8-3.8
            else if (selectionType.Contains("Over") || selectionType.Contains("Under"))
                baseOdds = (decimal)(1.6 + random.NextDouble() * 1.0); // 1.6-2.6
            else if (selectionType.Contains("Gol"))
                baseOdds = (decimal)(1.7 + random.NextDouble() * 1.0); // 1.7-2.7
            else if (selectionType.Contains("Risultato Esatto"))
                baseOdds = (decimal)(8.0 + random.NextDouble() * 12.0); // 8.0-20.0
            else if (selectionType.Contains("Live"))
                baseOdds = (decimal)(1.3 + random.NextDouble() * 1.5); // 1.3-2.8 (quote live più basse)
            
            // Modifica quote in base allo stato evento
            switch (eventStatus)
            {
                case EventStatus.Live:
                    baseOdds *= 0.8m; // Quote live leggermente più basse
                    break;
                case EventStatus.PostMatch:
                    baseOdds *= 1.5m; // Quote risultato esatto più alte
                    break;
            }
            
            return Math.Max(1.01m, baseOdds); // Minimo 1.01
        }
    }
    
    /// <summary>
    /// Stato di un evento sportivo
    /// </summary>
    public enum EventStatus
    {
        NotStarted,  // Non iniziato
        Live,        // In corso
        PostMatch,   // Appena finito (risultato esatto disponibile)
        Finished     // Finito (nessuna scommessa disponibile)
    }
    
    /// <summary>
    /// Statistiche delle scommesse
    /// </summary>
    public class BetStats
    {
        public int TotalBets { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal TotalPotentialWinning { get; set; }
        public int WonBets { get; set; }
        public int LostBets { get; set; }
        public int PendingBets { get; set; }
        
        public decimal WinRate => TotalBets > 0 ? (decimal)WonBets / TotalBets * 100 : 0;
    }
}
