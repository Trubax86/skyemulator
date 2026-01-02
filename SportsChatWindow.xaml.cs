using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SKYEmulator
{
    public partial class SportsChatWindow : Window
    {
        private MultiAISportsChatManager chatManager;
        private List<SportEvent> availableEvents;
        private bool isProcessing = false;
        private ChatSessionManager sessionManager;
        private BetManager betManager;

        public SportsChatWindow()
        {
            InitializeComponent();
            
            // Inizializza managers
            chatManager = new MultiAISportsChatManager();
            sessionManager = new ChatSessionManager();
            betManager = new BetManager();
            availableEvents = new List<SportEvent>();
            
            // Carica contesto utente
            UserContextManager.LoadUserContext();
            
            // Carica sessione corrente se esiste
            LoadCurrentSession();
            
            // Se non ci sono messaggi, mostra il benvenuto intelligente
            if (MessagesPanel.Children.Count == 0)
            {
                var userName = WelcomeDialog.LoadUserName();
                var context = UserContextManager.GetCurrentContext();
                
                string welcomeMessage;
                if (!string.IsNullOrEmpty(context.FavoriteTeam) || !string.IsNullOrEmpty(context.FavoriteSport))
                {
                    // Messaggio personalizzato se conosce già l'utente
                    welcomeMessage = $"Ehi {userName}! 👋\n\n" +
                                   "Bentornato! Come vanno le cose nel mondo dello sport?";
                    
                    if (!string.IsNullOrEmpty(context.FavoriteTeam))
                    {
                        welcomeMessage += $"\n\nCome sta andando la {context.FavoriteTeam} ultimamente?";
                    }
                    
                    if (!string.IsNullOrEmpty(context.FavoriteSport))
                    {
                        welcomeMessage += $"\n\nHai seguito qualche partita di {context.FavoriteSport} interessante?";
                    }
                }
                else
                {
                    // Messaggio per nuovo utente
                    welcomeMessage = $"Ehi {userName}! 👋\n\n" +
                                   "Sono TWEEST, il tuo amico che vive di sport! Come va?\n\n" +
                                   "Dimmi un po', di che squadra sei? E quale sport ti piace di più? \n\n" +
                                   "Parliamo un po' di sport, poi se vuoi possiamo anche vedere qualche scommessa interessante! 😉";
                }
                
                AddBotMessage(welcomeMessage);
            }
            
            // Assicura che lo scroll sia sempre in basso quando la finestra è caricata
            this.Loaded += (s, e) => ScrollToBottom();
        }

        /// <summary>
        /// Imposta gli eventi disponibili
        /// </summary>
        public void SetAvailableEvents(List<SportEvent> events)
        {
            availableEvents = events;
            DebugWindow.AddDebugMessage($"🤖 [Chat IA] Caricati {events.Count} eventi disponibili");
            
            var eventsWithOdds = availableEvents.Count(e => !string.IsNullOrEmpty(e.RealOdds));
            if (eventsWithOdds > 0)
            {
                AddBotMessage($"✅ Ho caricato {eventsWithOdds} eventi con **quote reali** da bookmaker internazionali!");
            }
            else
            {
                AddBotMessage($"📊 Ho caricato {events.Count} eventi sportivi. Posso stimare quote e dare consigli basati sulla mia conoscenza!");
            }
        }

        /// <summary>
        /// Invia messaggio
        /// </summary>
        private async void BtnSend_Click(object sender, RoutedEventArgs e)
        {
            await SendMessage();
        }

        /// <summary>
        /// Gestisce invio con Enter
        /// </summary>
        private async void TxtMessage_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                e.Handled = true;
                await SendMessage();
            }
        }

        /// <summary>
        /// Invia messaggio all'AI
        /// </summary>
        private async Task SendMessage()
        {
            if (isProcessing) return;

            string message = TxtMessage.Text.Trim();
            if (string.IsNullOrEmpty(message) || message == "Scrivi qui per chattare con TWEEST...")
                return;

            isProcessing = true;
            BtnSend.IsEnabled = false;
            LoadingOverlay.Visibility = Visibility.Visible;

            try
            {
                // Aggiungi messaggio utente
                AddUserMessage(message);
                sessionManager.AddMessage("user", message);
                TxtMessage.Text = "";
                
                // Comando di debug per creare schedina test
                if (message.ToLower().Contains("test schedina") || message.ToLower().Contains("crea test"))
                {
                    betManager.CreateTestBet(WelcomeDialog.LoadUserName());
                    AddBotMessage("🧪 **Schedina MULTIPLA di test creata!**\n\nHo creato una schedina multipla con 5 eventi (calcio + basket) per testare il nuovo sistema avanzato. Include anche un evento live! Controlla lo storico per vederla!");
                    return;
                }
                
                // Comando per testare sistema con molti eventi
                if (message.ToLower().Contains("test sistema") || message.ToLower().Contains("sistema test"))
                {
                    var userName = WelcomeDialog.LoadUserName();
                    // Crea una schedina sistema con eventi casuali da availableEvents
                    var systemBet = await betManager.CreateBetSlipAsync("SISTEMA con 8 eventi multipli", userName, availableEvents);
                    if (systemBet.Selections.Count > 0)
                    {
                        systemBet.BetAmount = 5.00m;
                        systemBet.PotentialWinning = systemBet.BetAmount * systemBet.TotalOdds;
                        betManager.SaveBet(systemBet);
                        AddBotMessage($"🎯 **Sistema di test creato!**\n\nHo creato un sistema con {systemBet.Selections.Count} eventi reali dalla home. Quota totale: {systemBet.TotalOdds:F2}. Controlla lo storico!");
                    }
                    else
                    {
                        AddBotMessage("❌ **Errore sistema test**\n\nNon ci sono abbastanza eventi reali disponibili per creare un sistema. Carica prima alcuni eventi nella home!");
                    }
                    return;
                }
                
                // Comando per debug eventi disponibili
                if (message.ToLower().Contains("debug eventi") || message.ToLower().Contains("eventi debug"))
                {
                    AddBotMessage($"🔍 **Debug Eventi Disponibili**\n\n📊 **Totale eventi:** {availableEvents.Count}\n\n**Primi 5 eventi:**");
                    
                    for (int i = 0; i < Math.Min(5, availableEvents.Count); i++)
                    {
                        var evt = availableEvents[i];
                        AddBotMessage($"**{i+1}.** {evt.Team1} vs {evt.Team2}\n🏅 **Sport:** {evt.Sport}\n⏰ **Orario:** {evt.Time}\n🔴 **Live:** {(evt.IsLive ? "Sì" : "No")}\n");
                    }
                    
                    if (availableEvents.Count == 0)
                    {
                        AddBotMessage("❌ **Nessun evento disponibile!** Vai nella home e carica alcuni eventi sportivi prima di creare schedine.");
                    }
                    
                    return;
                }

                // Invia all'AI con contesto della sessione
                var context = sessionManager.GetConversationContext();
                string response = await chatManager.SendMessage(message, availableEvents);
                
                // Verifica se è una richiesta di schedina
                bool isScheduleRequest = chatManager.IsScheduleRequest(response);
                
                // Aggiungi risposta AI
                AddBotMessage(response);
                sessionManager.AddMessage("assistant", response, isScheduleRequest);
                
                // Se è una richiesta di schedina, aggiungi il pulsante
                if (isScheduleRequest)
                {
                    AddScheduleButton();
                }
            }
            catch (Exception ex)
            {
                var errorMsg = $"❌ **Errore di connessione**\n\n{ex.Message}\n\nRiprova più tardi.";
                AddBotMessage(errorMsg);
                sessionManager.AddMessage("assistant", errorMsg);
                DebugWindow.AddDebugMessage($"❌ [Chat AI] Errore: {ex.Message}");
            }
            finally
            {
                isProcessing = false;
                BtnSend.IsEnabled = true;
                LoadingOverlay.Visibility = Visibility.Collapsed;
                ScrollToBottom();
            }
        }

        /// <summary>
        /// Aggiungi messaggio utente
        /// </summary>
        private void AddUserMessage(string message, bool autoScroll = true)
        {
            var border = new Border
            {
                Style = (Style)FindResource("UserMessageStyle")
            };

            var textBox = new TextBox
            {
                Text = message,
                Foreground = Brushes.White,
                FontSize = 14,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 300,
                IsReadOnly = true, // Solo lettura ma selezionabile
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.IBeam,
                IsTabStop = false
            };

            // Context menu moderno stile app
            var contextMenu = new ContextMenu
            {
                Style = (Style)FindResource("ModernContextMenu")
            };
            var copyItem = new MenuItem 
            { 
                Header = "📋 Copia",
                Style = (Style)FindResource("ModernMenuItem")
            };
            copyItem.Click += (s, e) => Clipboard.SetText(textBox.Text);
            contextMenu.Items.Add(copyItem);
            textBox.ContextMenu = contextMenu;

            border.Child = textBox;
            MessagesPanel.Children.Add(border);
            
            // Scroll automatico verso il basso per mostrare l'ultimo messaggio
            if (autoScroll)
            {
                ScrollToBottom();
            }
        }

        /// <summary>
        /// Aggiungi messaggio bot
        /// </summary>
        private void AddBotMessage(string message, bool autoScroll = true)
        {
            var border = new Border
            {
                Style = (Style)FindResource("BotMessageStyle")
            };

            // StackPanel per icona + messaggio
            var stackPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal
            };

            // Icona Android verde
            var icon = new TextBlock
            {
                Text = "🤖",
                FontSize = 16,
                Foreground = new SolidColorBrush(Color.FromRgb(0, 200, 83)), // Verde
                Margin = new Thickness(0, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Top
            };

            var textBox = new TextBox
            {
                Text = message,
                Foreground = Brushes.White,
                FontSize = 14,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 280, // Ridotto per fare spazio all'icona
                IsReadOnly = true, // Solo lettura ma selezionabile
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.IBeam,
                IsTabStop = false
            };

            // Context menu moderno stile app
            var contextMenu = new ContextMenu
            {
                Style = (Style)FindResource("ModernContextMenu")
            };
            var copyItem = new MenuItem 
            { 
                Header = "📋 Copia",
                Style = (Style)FindResource("ModernMenuItem")
            };
            copyItem.Click += (s, e) => Clipboard.SetText(textBox.Text);
            contextMenu.Items.Add(copyItem);
            textBox.ContextMenu = contextMenu;

            stackPanel.Children.Add(icon);
            stackPanel.Children.Add(textBox);

            border.Child = stackPanel;
            MessagesPanel.Children.Add(border);
            
            // Scroll automatico verso il basso per mostrare l'ultimo messaggio
            if (autoScroll)
            {
                ScrollToBottom();
            }
        }

        /// <summary>
        /// Aggiungi card con suggerimenti scommesse
        /// </summary>
        private void AddBetSuggestionsCard(List<BetSuggestion> suggestions)
        {
            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(26, 26, 26)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0, 200, 83)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(15),
                Margin = new Thickness(10, 5, 10, 5),
                MaxWidth = 380
            };

            var stackPanel = new StackPanel();

            // Header
            var header = new TextBlock
            {
                Text = "💡 SUGGERIMENTI SCOMMESSE",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(0, 200, 83)),
                Margin = new Thickness(0, 0, 0, 10)
            };
            stackPanel.Children.Add(header);

            // Suggerimenti
            foreach (var suggestion in suggestions)
            {
                var betPanel = new StackPanel
                {
                    Margin = new Thickness(0, 5, 0, 10)
                };

                // Sport + Evento
                var eventText = new TextBlock
                {
                    Text = $"{GetSportEmoji(suggestion.Sport)} {suggestion.Event}",
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    TextWrapping = TextWrapping.Wrap
                };
                betPanel.Children.Add(eventText);

                // Tipo scommessa + Quota
                var betInfo = new TextBlock
                {
                    Text = $"📌 {suggestion.BetType} | Quota: {suggestion.Odds:F2}",
                    FontSize = 12,
                    Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 170)),
                    Margin = new Thickness(0, 3, 0, 0)
                };
                betPanel.Children.Add(betInfo);

                // Confidenza
                var confidence = new TextBlock
                {
                    Text = $"🎯 Confidenza: {suggestion.Confidence}%",
                    FontSize = 11,
                    Foreground = suggestion.Confidence >= 75 
                        ? new SolidColorBrush(Color.FromRgb(0, 200, 83))
                        : new SolidColorBrush(Color.FromRgb(255, 193, 7)),
                    Margin = new Thickness(0, 2, 0, 0)
                };
                betPanel.Children.Add(confidence);

                // Ragionamento
                if (!string.IsNullOrEmpty(suggestion.Reasoning))
                {
                    var reasoning = new TextBlock
                    {
                        Text = $"💭 {suggestion.Reasoning}",
                        FontSize = 11,
                        Foreground = new SolidColorBrush(Color.FromRgb(150, 150, 150)),
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 3, 0, 0)
                    };
                    betPanel.Children.Add(reasoning);
                }

                stackPanel.Children.Add(betPanel);

                // Separatore
                if (suggestion != suggestions.Last())
                {
                    var separator = new Border
                    {
                        Height = 1,
                        Background = new SolidColorBrush(Color.FromRgb(50, 50, 50)),
                        Margin = new Thickness(0, 5, 0, 5)
                    };
                    stackPanel.Children.Add(separator);
                }
            }

            // Pulsante crea schedina
            var createButton = new Button
            {
                Content = "📋 Crea Schedina",
                Background = new SolidColorBrush(Color.FromRgb(0, 200, 83)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(15, 8, 15, 8),
                Margin = new Thickness(0, 10, 0, 0),
                Cursor = Cursors.Hand,
                FontWeight = FontWeights.Bold
            };
            createButton.Click += (s, e) => CreateScheduleFromSuggestions(suggestions);
            stackPanel.Children.Add(createButton);

            card.Child = stackPanel;
            MessagesPanel.Children.Add(card);
        }

        /// <summary>
        /// Crea schedina da suggerimenti
        /// </summary>
        private void CreateScheduleFromSuggestions(List<BetSuggestion> suggestions)
        {
            try
            {
                var bets = suggestions.Select(s => new Bet
                {
                    Sport = s.Sport,
                    Event = s.Event,
                    BetType = s.BetType,
                    Odds = s.Odds,
                    Confidence = s.Confidence,
                    Reasoning = s.Reasoning,
                    EventDate = DateTime.Now.AddDays(1)
                }).ToList();

                var schedule = BetScheduleManager.CreateSchedule(bets, 10); // Stake default 10€

                AddBotMessage($"✅ Schedina creata!\n\n" +
                             $"📊 {bets.Count} scommesse\n" +
                             $"💰 Quota totale: {schedule.TotalOdds:F2}\n" +
                             $"🎯 Vincita potenziale: €{schedule.PotentialWin:F2}\n\n" +
                             $"Vai allo storico per gestirla!");

                DebugWindow.AddDebugMessage($"✅ [Chat IA] Schedina creata: {schedule.Id}");
            }
            catch (Exception ex)
            {
                AddBotMessage($"❌ Errore nella creazione della schedina: {ex.Message}");
            }
        }

        /// <summary>
        /// Ottiene emoji per sport
        /// </summary>
        private string GetSportEmoji(string sport)
        {
            var emojis = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Calcio", "⚽" },
                { "Basket", "🏀" },
                { "Tennis", "🎾" },
                { "F1", "🏎️" },
                { "Formula 1", "🏎️" },
                { "Rugby", "🏉" },
                { "Hockey", "🏒" },
                { "Baseball", "⚾" },
                { "Football", "🏈" },
                { "MMA", "🥊" },
                { "Boxing", "🥊" }
            };

            return emojis.ContainsKey(sport) ? emojis[sport] : "🏅";
        }

        /// <summary>
        /// Scroll automatico in basso
        /// </summary>
        private void ScrollToBottom()
        {
            try
            {
                // Usa Dispatcher per assicurarsi che il layout sia aggiornato
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (ChatScrollViewer != null)
                    {
                        ChatScrollViewer.ScrollToBottom();
                        ChatScrollViewer.UpdateLayout();
                    }
                }), System.Windows.Threading.DispatcherPriority.Background);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [ScrollToBottom] Errore: {ex.Message}");
            }
        }

        /// <summary>
        /// Quick button click
        /// </summary>
        private async void QuickButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string message)
            {
                TxtMessage.Text = message;
                await SendMessage();
            }
        }

        /// <summary>
        /// Nuova conversazione
        /// </summary>
        private void BtnNewChat_Click(object sender, RoutedEventArgs e)
        {
            MessagesPanel.Children.Clear();
            chatManager.ClearHistory();
            AddBotMessage("🔄 Nuova conversazione iniziata!\n\nCosa vuoi sapere?");
        }

        /// <summary>
        /// Carica la sessione corrente
        /// </summary>
        private void LoadCurrentSession()
        {
            try
            {
                if (sessionManager?.CurrentSession?.Messages != null)
                {
                    MessagesPanel.Children.Clear();
                    
                    foreach (var message in sessionManager.CurrentSession.Messages)
                    {
                        if (message.Role == "user")
                        {
                            AddUserMessage(message.Content, false); // Non fare scroll per ogni messaggio
                        }
                        else if (message.Role == "assistant")
                        {
                            AddBotMessage(message.Content, false); // Non fare scroll per ogni messaggio
                        }
                    }
                    
                    DebugWindow.AddDebugMessage($"📚 [Sessions] Caricata sessione: {sessionManager.CurrentSession.Title}");
                    
                    // Scroll verso il basso dopo aver caricato tutti i messaggi
                    ScrollToBottom();
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Sessions] Errore caricamento sessione: {ex.Message}");
            }
        }

        /// <summary>
        /// Gestisce il pulsante Sessioni
        /// </summary>
        private void BtnSessions_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var sessionsDialog = new SessionsDialog(sessionManager);
                sessionsDialog.Owner = this;
                
                if (sessionsDialog.ShowDialog() == true)
                {
                    // Se è stata selezionata una nuova sessione o creata una nuova
                    if (sessionsDialog.SelectedSession != null)
                    {
                        sessionManager.SwitchToSession(sessionsDialog.SelectedSession.Id);
                        LoadCurrentSession();
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Sessions] Errore apertura dialog: {ex.Message}");
                AddBotMessage("❌ **Errore**\n\nImpossibile aprire la gestione sessioni.");
            }
        }

        /// <summary>
        /// Aggiunge il pulsante per piazzare la schedina
        /// </summary>
        private void AddScheduleButton()
        {
            try
            {
                var buttonBorder = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0, 200, 83)),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(15, 10, 15, 10),
                    Margin = new Thickness(10, 10, 50, 5),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Cursor = Cursors.Hand
                };

                var button = new Button
                {
                    Content = "🎫 PIAZZA SCHEDINA",
                    Background = Brushes.Transparent,
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0),
                    FontWeight = FontWeights.Bold,
                    FontSize = 14,
                    Cursor = Cursors.Hand
                };

                button.Click += (s, e) => PiazzaSchedina();
                buttonBorder.Child = button;
                
                // Effetto hover
                buttonBorder.MouseEnter += (s, e) => 
                {
                    buttonBorder.Background = new SolidColorBrush(Color.FromRgb(0, 224, 96));
                };
                buttonBorder.MouseLeave += (s, e) => 
                {
                    buttonBorder.Background = new SolidColorBrush(Color.FromRgb(0, 200, 83));
                };

                MessagesPanel.Children.Add(buttonBorder);
                ScrollToBottom();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Schedule Button] Errore: {ex.Message}");
            }
        }

        /// <summary>
        /// Gestisce il piazzamento della schedina
        /// </summary>
        private async void PiazzaSchedina()
        {
            try
            {
                AddBotMessage("🎫 **Schedina in preparazione!**\n\n" +
                             "📋 Sto analizzando gli eventi suggeriti...\n" +
                             "💰 Ricerca quote reali in corso...\n" +
                             "🎯 Preparazione della schedina ottimale...\n\n" +
                             "⏳ **Un momento, sto finalizzando tutto per te!**");

                var userName = WelcomeDialog.LoadUserName();
                
                // Ottieni l'ultima risposta AI per estrarre le scommesse
                var lastAIMessage = sessionManager.GetLastAssistantMessage();
                if (string.IsNullOrEmpty(lastAIMessage))
                {
                    AddBotMessage("❌ **Errore**\n\nNessun consiglio di scommessa trovato. Richiedi prima dei consigli!");
                    return;
                }
                
                // Crea la schedina SOLO con eventi reali disponibili
                var betSlip = await betManager.CreateBetSlipAsync(lastAIMessage, userName, availableEvents);
                
                // Mostra dialog riassunto schedina completo
                var amountDialog = new BetAmountDialog(betSlip)
                {
                    Owner = this
                };
                
                if (amountDialog.ShowDialog() == true)
                {
                    // Aggiorna la schedina con l'importo scelto
                    betSlip.BetAmount = amountDialog.BetAmount;
                    betSlip.PotentialWinning = amountDialog.PotentialWinning;
                    
                    // Salva la schedina nello storico
                    betManager.SaveBet(betSlip);
                    
                    // Mostra conferma
                    var quoteInfo = betSlip.HasRealOdds ? "✅ **Quote REALI** da TheOddsAPI" : "⚠️ **Quote STIMATE** (dati reali non disponibili)";
                    var selectionsInfo = string.Join("\n", betSlip.Selections.Select(s => 
                        $"• {s.EventName} - {s.Selection} ({s.Odds:F2}) {(s.IsRealOdds ? "✅" : "⚠️")}"));
                    
                    AddBotMessage($"✅ **Schedina piazzata con successo, {userName}!**\n\n" +
                                 $"🎫 **ID Schedina:** #{betSlip.Id[..8]}\n" +
                                 $"📅 **Data:** {betSlip.CreatedAt:dd/MM/yyyy HH:mm}\n" +
                                 $"💰 **Importo scommesso:** €{betSlip.BetAmount:F2}\n" +
                                 $"🏆 **Vincita potenziale:** €{betSlip.PotentialWinning:F2}\n" +
                                 $"📊 **Quota totale:** {betSlip.TotalOdds:F2}\n\n" +
                                 $"🎯 **Selezioni:**\n{selectionsInfo}\n\n" +
                                 $"{quoteInfo}\n\n" +
                                 $"💡 **La schedina è stata salvata nel tuo storico!**\n" +
                                 $"🎮 **Buona fortuna con le tue scommesse!**");
                }
                else
                {
                    AddBotMessage("❌ **Scommessa annullata**\n\nNessun problema! Puoi richiedermi altri consigli quando vuoi.");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Piazza Schedina] Errore: {ex.Message}");
                AddBotMessage("❌ **Errore**\n\nImpossibile creare la schedina. Riprova più tardi.");
            }
        }
        
        /// <summary>
        /// Aggiorna il nome utente nella chat
        /// </summary>
        public void UpdateUserName(string newUserName)
        {
            try
            {
                // Aggiorna il chat manager
                chatManager.SetUserName(newUserName);
                
                // Aggiorna il contesto utente
                UserContextManager.UpdateUserName(newUserName);
                
                DebugWindow.AddDebugMessage($"👤 [SportsChatWindow] Nome utente aggiornato: {newUserName}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SportsChatWindow] Errore aggiornamento nome: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Apre la finestra storico scommesse
        /// </summary>
        private void BtnHistory_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var historyWindow = new BetHistoryWindow();
                historyWindow.Show();
                DebugWindow.AddDebugMessage("📊 [SportsChatWindow] Aperto storico scommesse");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SportsChatWindow] Errore apertura storico: {ex.Message}");
            }
        }


        /// <summary>
        /// Chiudi finestra
        /// </summary>
        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Hide();
        }

        /// <summary>
        /// Drag window
        /// </summary>
        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                this.DragMove();
            }
        }

        /// <summary>
        /// Placeholder text management
        /// </summary>
        private void TxtMessage_GotFocus(object sender, RoutedEventArgs e)
        {
            if (TxtMessage.Text == "Scrivi qui per chattare con TWEEST...")
            {
                TxtMessage.Text = "";
                TxtMessage.Foreground = Brushes.White;
            }
        }

        private void TxtMessage_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtMessage.Text))
            {
                TxtMessage.Text = "Scrivi qui per chattare con TWEEST...";
                TxtMessage.Foreground = new SolidColorBrush(Color.FromRgb(150, 150, 150));
            }
        }

        /// <summary>
        /// Mostra dialog per limite API raggiunto
        /// </summary>
        private void ShowApiLimitDialog()
        {
            try
            {
                var limitDialog = new ApiLimitDialog();
                
                // Imposta owner se disponibile
                var owner = this.Owner ?? Application.Current.MainWindow;
                if (owner != null)
                {
                    limitDialog.Owner = owner;
                }
                
                var result = limitDialog.ShowDialog();
                
                if (result == true && limitDialog.OpenSettings)
                {
                    ShowApiSettingsDialog();
                }
                
                DebugWindow.AddDebugMessage($"⚠️ [Chat IA] Dialog limite API mostrato, apertura impostazioni: {limitDialog.OpenSettings}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Chat IA] Errore dialog limite API: {ex.Message}");
                // Fallback al MessageBox standard
                var result = MessageBox.Show(
                    "⚠️ Limite richieste API raggiunto!\n\nVuoi aprire le impostazioni?",
                    "🤖 TWEEST AI - Limite API",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                {
                    ShowApiSettingsDialog();
                }
            }
        }

        /// <summary>
        /// Mostra dialog impostazioni API
        /// </summary>
        private void ShowApiSettingsDialog()
        {
            try
            {
                var settingsDialog = new ApiSettingsDialog();
                
                // Imposta owner se disponibile
                var owner = this.Owner ?? Application.Current.MainWindow;
                if (owner != null)
                {
                    settingsDialog.Owner = owner;
                }
                
                settingsDialog.ShowDialog();
                DebugWindow.AddDebugMessage($"✅ [Chat IA] Dialog impostazioni API aperto");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Errore apertura impostazioni: {ex.Message}", "Errore", MessageBoxButton.OK, MessageBoxImage.Error);
                DebugWindow.AddDebugMessage($"❌ [Chat IA] Errore apertura impostazioni: {ex.Message}");
            }
        }

        /// <summary>
        /// Porta finestra in primo piano quando attivata
        /// </summary>
        private void Window_Activated(object sender, EventArgs e)
        {
            this.Topmost = true;
            this.Activate();
        }
    }
}
