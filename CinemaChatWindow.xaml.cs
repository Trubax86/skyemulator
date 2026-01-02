using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Documents;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Linq;

namespace SKYEmulator
{
    public partial class CinemaChatWindow : Window
    {
        private readonly CinemaChatManager chatManager;
        private readonly ChatSessionManager sessionManager;
        private string userName;
        private string currentContext;
        private bool isProcessing = false;
        private MainWindow mainWindow;
        private TweestPage tweestPage;
        private Tweest3Page tweest3Page;
        
        public CinemaChatWindow(string userName, string context = "home", MainWindow mainWindow = null, TweestPage tweestPage = null, Tweest3Page tweest3Page = null)
        {
            InitializeComponent();
            
            this.userName = userName;
            this.currentContext = context;
            
            // Fallback: se mainWindow non viene passato, usa la MainWindow corrente
            this.mainWindow = mainWindow ?? Application.Current.MainWindow as MainWindow;
            this.tweestPage = tweestPage;
            this.tweest3Page = tweest3Page;

            if (this.tweest3Page == null && this.mainWindow != null)
            {
                this.tweest3Page = this.mainWindow.GetTweest3Page();
            }
            
            chatManager = new CinemaChatManager();
            chatManager.SetReferences(this.mainWindow, this.tweestPage, this.tweest3Page);
            
            sessionManager = new ChatSessionManager(
                sessionsFolder: "CinemaSessions",
                currentSessionFile: "cinema_current_session.txt");
            
            SetupTheme();
            LoadChatSession();
            
            DebugWindow.AddDebugMessage($"🎬 [CinemaChat] Finestra aperta - Utente: {userName}, Contesto: {context}");
        }
        
        /// <summary>
        /// Imposta il tema in base al contesto
        /// </summary>
        private void SetupTheme()
        {
            if (currentContext == "tweest")
            {
                // Tema TWEEST (rosso Netflix)
                MainBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(229, 9, 20)); // Rosso Netflix
                var headerBorder = (Border)FindName("Header");
                if (headerBorder != null)
                {
                    headerBorder.Background = new SolidColorBrush(Color.FromRgb(229, 9, 20));
                }
                
                TxtChatIcon.Text = "🎭";
                TxtChatTitle.Text = "Cinema AI - TWEEST";
                Title = "🎭 Cinema AI - TWEEST Mode";
            }
            else
            {
                // Tema HOME (blu SKY)
                var skyBlue = Color.FromRgb(30, 136, 229);
                MainBorder.BorderBrush = new SolidColorBrush(skyBlue); // Blu SKY

                var headerBorder = (Border)FindName("Header");
                if (headerBorder != null)
                {
                    headerBorder.Background = new SolidColorBrush(skyBlue);
                }

                TxtChatIcon.Text = "🎬";
                TxtChatTitle.Text = "Cinema AI - SKY";
                Title = "🎬 Cinema AI - SKY Emulator";
            }
        }
        
        /// <summary>
        /// Cambia contesto mantenendo la sessione
        /// </summary>
        public void ChangeContext(string newContext, MainWindow newMainWindow = null, TweestPage newTweestPage = null, Tweest3Page newTweest3Page = null)
        {
            currentContext = newContext;
            if (newMainWindow != null) mainWindow = newMainWindow;
            if (newTweestPage != null) tweestPage = newTweestPage;
            if (newTweest3Page != null) tweest3Page = newTweest3Page;

            if (newContext == "tweest" && tweest3Page == null && mainWindow != null)
            {
                tweest3Page = mainWindow.GetTweest3Page();
            }
            
            chatManager.SetReferences(mainWindow, tweestPage, tweest3Page);
            SetupTheme();
            
            // Aggiungi messaggio di cambio contesto
            var contextMessage = newContext == "tweest" 
                ? "🎭 **Ora sei in TWEEST3!** Posso aiutarti a navigare tra i contenuti e avviare la riproduzione diretta."
                : "🏠 **Ora sei nella HOME di SKY Emulator!** Posso aprire le app e suggerirti cosa guardare.";
            
            AddBotMessage(contextMessage);
            
            DebugWindow.AddDebugMessage($"🔄 [CinemaChat] Cambio contesto: {newContext}");
        }
        
        /// <summary>
        /// Carica la sessione di chat salvata
        /// </summary>
        private void LoadChatSession()
        {
            try
            {
                var messages = sessionManager.GetConversationContext();
                
                foreach (var message in messages)
                {
                    if (message.Role == "user")
                    {
                        AddUserMessage(message.Content, false);
                    }
                    else if (message.Role == "assistant")
                    {
                        AddBotMessage(message.Content, false);
                    }
                }
                
                // Scroll in fondo
                MessagesScrollViewer.ScrollToEnd();
                
                DebugWindow.AddDebugMessage($"📂 [CinemaChat] Sessione caricata: {messages.Count} messaggi");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore caricamento sessione: {ex.Message}");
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
            if (e.Key == Key.Enter && !isProcessing)
            {
                await SendMessage();
            }
        }
        
        /// <summary>
        /// Invia messaggio al chatbot
        /// </summary>
        private async Task SendMessage()
        {
            var message = TxtMessage.Text.Trim();
            if (string.IsNullOrEmpty(message) || isProcessing) return;
            
            isProcessing = true;
            BtnSend.IsEnabled = false;
            LoadingOverlay.Visibility = Visibility.Visible;
            
            try
            {
                // Aggiungi messaggio utente
                AddUserMessage(message);
                sessionManager.AddMessage("user", message);
                TxtMessage.Text = "";
                
                // Recupera storico conversazione per mantenere il contesto
                var chatHistory = sessionManager.GetConversationContext();
                var conversationHistory = chatHistory.Select(m => (m.Role, m.Content)).ToList();
                
                // Invia al chatbot con storico
                string response = await chatManager.SendMessage(message, userName, currentContext, conversationHistory);
                
                // Processa azioni speciali nella risposta
                response = await ProcessSpecialActions(response);
                
                // Aggiungi risposta bot
                AddBotMessage(response);
                sessionManager.AddMessage("assistant", response);
                
                DebugWindow.AddDebugMessage($"💬 [CinemaChat] Conversazione completata");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore invio: {ex.Message}");
                AddBotMessage("❌ **Errore di connessione**\n\nNon riesco a rispondere al momento. Riprova!");
            }
            finally
            {
                isProcessing = false;
                BtnSend.IsEnabled = true;
                LoadingOverlay.Visibility = Visibility.Collapsed;
            }
        }
        
        /// <summary>
        /// Processa azioni speciali nella risposta
        /// </summary>
        private async Task<string> ProcessSpecialActions(string response)
        {
            try
            {
                // Cerca pattern di azioni
                var actionPattern = @"\[([A-Z_]+):([^\]]+)\]";
                var matches = Regex.Matches(response, actionPattern);
                
                foreach (Match match in matches)
                {
                    var action = match.Groups[1].Value;
                    var parameter = match.Groups[2].Value;
                    
                    DebugWindow.AddDebugMessage($"🎯 [CinemaChat] Azione rilevata: {action} -> {parameter}");
                    
                    switch (action)
                    {
                        case "CINEMA_SEARCH":
                            // Sostituisci con risultati di ricerca
                            response = response.Replace(match.Value, "🔍 *Sto cercando...*");
                            break;
                            
                        case "ACTION_OPEN":
                            if (parameter == "tweest3" && mainWindow != null)
                            {
                                var op = mainWindow.Dispatcher.InvokeAsync(async () =>
                                {
                                    await mainWindow.NavigateAsync("TWEEST3");
                                    await Task.Delay(200);
                                    tweest3Page = mainWindow.GetTweest3Page();
                                    chatManager.SetReferences(mainWindow, tweestPage, tweest3Page);
                                });
                                await op.Task.Unwrap();
                                response = response.Replace(match.Value, "✅ *TWEEST3 aperto!*");
                            }
                            break;
                            
                        case "SHOW_MOVIE":
                            response = response.Replace(match.Value, $"🎬 *Mostrando dettagli di: {parameter}*");
                            break;
                            
                        case "PLAY_CONTENT":
                            if (tweestPage != null)
                            {
                                // Avvia riproduzione in TWEEST3
                                response = response.Replace(match.Value, $"▶️ *Avviando riproduzione...*");
                            }
                            break;
                    }
                }
                
                return response;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore azioni: {ex.Message}");
                return response;
            }
        }
        
        /// <summary>
        /// Aggiunge messaggio utente
        /// </summary>
        private void AddUserMessage(string message, bool scrollToEnd = true)
        {
            var border = new Border
            {
                Style = (Style)FindResource("MessageBubbleStyle"),
                Background = new SolidColorBrush(Color.FromRgb(60, 60, 60)),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(50, 5, 10, 5)
            };

            var maxWidth = GetBubbleContentMaxWidth(border);
            var textBox = CreateSelectableMessageText(message, Brushes.White, 12, FontWeights.Normal, maxWidth);

            border.Child = textBox;
            MessagesPanel.Children.Add(border);
            
            if (scrollToEnd)
            {
                MessagesScrollViewer.ScrollToEnd();
            }
        }
        
        /// <summary>
        /// Aggiunge messaggio bot con supporto card film e pulsanti
        /// </summary>
        private void AddBotMessage(string message, bool scrollToEnd = true)
        {
            message = SanitizeCinemaAiText(message);

            var borderColor = currentContext == "tweest" 
                ? Color.FromRgb(229, 9, 20)  // Rosso Netflix
                : Color.FromRgb(30, 136, 229); // Blu SKY
            
            // Controlla se il messaggio contiene card film
            if (message.Contains("[TWEEST_CARD_START:") || message.Contains("[MOVIE_CARD_START:"))
            {
                ProcessMovieCards(message, borderColor);
            }
            else if (message.Contains("[TWEEST_EPISODE_LIST_START:"))
            {
                ProcessEpisodeList(message, borderColor);
            }
            else
            {
                // Messaggio normale
                var border = new Border
                {
                    Style = (Style)FindResource("MessageBubbleStyle"),
                    Background = new SolidColorBrush(borderColor),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(10, 5, 50, 5)
                };
                
                var stackPanel = new StackPanel();
                
                // Cerca pulsanti di azione nel messaggio
                var buttonPattern = @"(🎬|▶️|🔍|📋)\s*\[([^\]]+)\]";
                var buttonMatches = Regex.Matches(message, buttonPattern);

                var maxWidth = GetBubbleContentMaxWidth(border);
                var cleanText = buttonMatches.Count > 0
                    ? Regex.Replace(message, buttonPattern, "").Trim()
                    : message;

                // Testo principale (selezionabile)
                var textBox = CreateSelectableMessageText(cleanText, Brushes.White, 12, FontWeights.Normal, maxWidth);
                stackPanel.Children.Add(textBox);
                
                if (buttonMatches.Count > 0)
                {
                    var buttonPanel = new WrapPanel
                    {
                        Margin = new Thickness(0, 8, 0, 0)
                    };
                    
                    foreach (Match match in buttonMatches)
                    {
                        var icon = match.Groups[1].Value;
                        var action = match.Groups[2].Value;
                        
                        var button = new Button
                        {
                            Content = $"{icon} {action}",
                            Style = (Style)FindResource("ActionButtonStyle"),
                            Tag = action
                        };
                        
                        button.Click += ActionButton_Click;
                        buttonPanel.Children.Add(button);
                    }
                    
                    stackPanel.Children.Add(buttonPanel);
                }
                
                border.Child = stackPanel;
                MessagesPanel.Children.Add(border);
            }
            
            if (scrollToEnd)
            {
                MessagesScrollViewer.ScrollToEnd();
            }
        }

        private string SanitizeCinemaAiText(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return text ?? string.Empty;
            }

            try
            {
                var sanitized = text;

                sanitized = sanitized.Replace("🤖 *Powered by Groq*", "", StringComparison.OrdinalIgnoreCase);
                sanitized = sanitized.Replace("Powered by Groq", "", StringComparison.OrdinalIgnoreCase);

                sanitized = Regex.Replace(
                    sanitized,
                    @"(?im)^\s*🤖\s*\*?\s*powered\s+by\s+groq\s*\*?\s*$\r?\n?",
                    "",
                    RegexOptions.IgnoreCase);

                sanitized = Regex.Replace(sanitized, @"\n{3,}", "\n\n");
                return sanitized.Trim();
            }
            catch
            {
                return text;
            }
        }
        
        /// <summary>
        /// Processa e crea card film con anteprima
        /// </summary>
        private void ProcessMovieCards(string message, Color borderColor)
        {
            try
            {
                // Estrai header del messaggio (prima delle card)
                var lines = message.Split('\n');
                var headerLines = new List<string>();
                var cardData = new List<Dictionary<string, string>>();
                
                bool inCard = false;
                Dictionary<string, string> currentCard = null;
                
                foreach (var line in lines)
                {
                    if (line.StartsWith("[TWEEST_CARD_START:") || line.StartsWith("[MOVIE_CARD_START:"))
                    {
                        inCard = true;
                        var rawId = line
                            .Replace("[TWEEST_CARD_START:", "")
                            .Replace("[MOVIE_CARD_START:", "")
                            .Replace("]", "");
                        currentCard = new Dictionary<string, string> { ["ID"] = rawId };
                    }
                    else if (line.StartsWith("[TWEEST_CARD_END:") || line.StartsWith("[MOVIE_CARD_END:"))
                    {
                        inCard = false;
                        if (currentCard != null)
                        {
                            cardData.Add(currentCard);
                            currentCard = null;
                        }
                    }
                    else if (inCard && currentCard != null)
                    {
                        var parts = line.Split(':', 2);
                        if (parts.Length == 2)
                        {
                            currentCard[parts[0]] = parts[1];
                        }
                    }
                    else if (!inCard && !line.StartsWith("[MOVIE_CARD"))
                    {
                        headerLines.Add(line);
                    }
                }
                
                // Aggiungi header se presente
                if (headerLines.Any(l => !string.IsNullOrWhiteSpace(l)))
                {
                    var headerText = string.Join("\n", headerLines).Trim();
                    if (!string.IsNullOrWhiteSpace(headerText))
                    {
                        var headerBorder = new Border
                        {
                            Style = (Style)FindResource("MessageBubbleStyle"),
                            Background = new SolidColorBrush(borderColor),
                            HorizontalAlignment = HorizontalAlignment.Left,
                            Margin = new Thickness(10, 5, 50, 5)
                        };

                        var maxWidth = GetBubbleContentMaxWidth(headerBorder);
                        var headerTextBox = CreateSelectableMessageText(headerText, Brushes.White, 12, FontWeights.Normal, maxWidth);

                        headerBorder.Child = headerTextBox;
                        MessagesPanel.Children.Add(headerBorder);
                    }
                }
                
                // Crea card per ogni film
                foreach (var card in cardData)
                {
                    CreateMovieCard(card, borderColor);
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore ProcessMovieCards: {ex.Message}");
            }
        }

        private void ProcessEpisodeList(string message, Color borderColor)
        {
            try
            {
                var lines = message.Split('\n');
                var headerLines = new List<string>();
                var episodeLines = new List<string>();

                bool inList = false;
                string seriesId = "";
                string seriesTitle = "";
                int seasonNumber = 1;

                foreach (var line in lines)
                {
                    if (line.StartsWith("[TWEEST_EPISODE_LIST_START:"))
                    {
                        inList = true;
                        seriesId = line.Replace("[TWEEST_EPISODE_LIST_START:", "").Replace("]", "");
                        continue;
                    }

                    if (line.StartsWith("[TWEEST_EPISODE_LIST_END:"))
                    {
                        inList = false;
                        continue;
                    }

                    if (inList)
                    {
                        if (line.StartsWith("TITLE:"))
                        {
                            seriesTitle = line.Substring("TITLE:".Length);
                        }
                        else if (line.StartsWith("SEASON:"))
                        {
                            int.TryParse(line.Substring("SEASON:".Length), out seasonNumber);
                            if (seasonNumber <= 0) seasonNumber = 1;
                        }
                        else if (line.StartsWith("EP:"))
                        {
                            episodeLines.Add(line);
                        }
                    }
                    else
                    {
                        if (!line.StartsWith("[TWEEST_EPISODE_LIST"))
                        {
                            headerLines.Add(line);
                        }
                    }
                }

                if (headerLines.Any(l => !string.IsNullOrWhiteSpace(l)))
                {
                    var headerText = string.Join("\n", headerLines).Trim();
                    if (!string.IsNullOrWhiteSpace(headerText))
                    {
                        var headerBorder = new Border
                        {
                            Style = (Style)FindResource("MessageBubbleStyle"),
                            Background = new SolidColorBrush(borderColor),
                            HorizontalAlignment = HorizontalAlignment.Left,
                            Margin = new Thickness(10, 5, 50, 5)
                        };

                        var maxWidth = GetBubbleContentMaxWidth(headerBorder);
                        var headerTextBox = CreateSelectableMessageText(headerText, Brushes.White, 12, FontWeights.Normal, maxWidth);

                        headerBorder.Child = headerTextBox;
                        MessagesPanel.Children.Add(headerBorder);
                    }
                }

                foreach (var epLine in episodeLines)
                {
                    var parts = epLine.Split(':');
                    if (parts.Length < 5) continue;
                    if (!int.TryParse(parts[1], out var s)) s = seasonNumber;
                    if (!int.TryParse(parts[2], out var e)) continue;

                    var maxB64 = parts[3];
                    var mixB64 = parts[4];

                    CreateEpisodeRow(seriesId, seriesTitle, s, e, maxB64, mixB64, borderColor);
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore ProcessEpisodeList: {ex.Message}");
            }
        }

        private void CreateEpisodeRow(string seriesId, string seriesTitle, int season, int episode, string maxUrlB64, string mixUrlB64, Color borderColor)
        {
            try
            {
                var container = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(40, 40, 40)),
                    CornerRadius = new CornerRadius(10),
                    Margin = new Thickness(10, 5, 50, 5),
                    Padding = new Thickness(12),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    MaxWidth = 420
                };

                var stack = new StackPanel();

                var titleBlock = new TextBlock
                {
                    Text = $"{seriesTitle} - S{season}E{episode}",
                    Foreground = Brushes.White,
                    FontWeight = FontWeights.SemiBold,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap
                };
                stack.Children.Add(titleBlock);

                var btnPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(0, 8, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Left
                };

                var btnMax = new Button
                {
                    Content = "▶ Maxstream",
                    Background = new SolidColorBrush(borderColor),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(12, 6, 12, 6),
                    Margin = new Thickness(0, 0, 8, 0),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Cursor = Cursors.Hand,
                    Tag = $"PLAY_EPISODE|{maxUrlB64}|{Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"{seriesTitle} - S{season}E{episode}"))}|Maxstream"
                };
                btnMax.Click += EpisodeActionButton_Click;
                btnPanel.Children.Add(btnMax);

                var btnMix = new Button
                {
                    Content = "▶ Mixdrop",
                    Background = new SolidColorBrush(Color.FromRgb(230, 230, 230)),
                    Foreground = Brushes.Black,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(12, 6, 12, 6),
                    Margin = new Thickness(0, 0, 0, 0),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Cursor = Cursors.Hand,
                    Tag = $"PLAY_EPISODE|{mixUrlB64}|{Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"{seriesTitle} - S{season}E{episode}"))}|Mixdrop"
                };
                btnMix.Click += EpisodeActionButton_Click;
                btnPanel.Children.Add(btnMix);

                if (string.IsNullOrWhiteSpace(maxUrlB64)) btnMax.IsEnabled = false;
                if (string.IsNullOrWhiteSpace(mixUrlB64)) btnMix.IsEnabled = false;

                stack.Children.Add(btnPanel);
                container.Child = stack;
                MessagesPanel.Children.Add(container);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore CreateEpisodeRow: {ex.Message}");
            }
        }

        private static double GetBubbleContentMaxWidth(Border border)
        {
            try
            {
                if (!double.IsInfinity(border.MaxWidth) && border.MaxWidth > 0)
                {
                    var pad = border.Padding;
                    var w = border.MaxWidth - pad.Left - pad.Right;
                    if (w > 0)
                        return w;
                }
            }
            catch
            {
                return 296;
            }

            return 296;
        }

        private TextBox CreateSelectableMessageText(string text, Brush foreground, double fontSize, FontWeight fontWeight, double maxContentWidth)
        {
            var textBox = new TextBox
            {
                Text = text,
                Foreground = foreground,
                FontSize = fontSize,
                FontWeight = fontWeight,
                TextWrapping = TextWrapping.Wrap,
                AcceptsReturn = true,
                IsReadOnly = true,
                IsReadOnlyCaretVisible = false,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                Margin = new Thickness(0),
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MinWidth = 0
            };

            try
            {
                var dpi = VisualTreeHelper.GetDpi(this);
                var typeface = new Typeface(textBox.FontFamily, textBox.FontStyle, textBox.FontWeight, textBox.FontStretch);

                var noWrap = new FormattedText(
                    text ?? "",
                    CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    typeface,
                    fontSize,
                    Brushes.Black,
                    dpi.PixelsPerDip);

                var targetWidth = Math.Min(maxContentWidth, Math.Ceiling(noWrap.WidthIncludingTrailingWhitespace));
                if (targetWidth <= 0)
                    targetWidth = maxContentWidth;
                if (targetWidth < 20)
                    targetWidth = Math.Min(20, maxContentWidth);

                var wrapped = new FormattedText(
                    text ?? "",
                    CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    typeface,
                    fontSize,
                    Brushes.Black,
                    dpi.PixelsPerDip)
                {
                    MaxTextWidth = targetWidth
                };

                var targetHeight = Math.Ceiling(wrapped.Height) + 2;
                if (targetHeight < 18)
                    targetHeight = 18;

                textBox.Width = targetWidth;
                textBox.Height = targetHeight;
            }
            catch
            {
                textBox.MaxWidth = maxContentWidth;
            }

            return textBox;
        }
        
        /// <summary>
        /// Crea una card film con anteprima e pulsanti
        /// </summary>
        private void CreateMovieCard(Dictionary<string, string> cardData, Color borderColor)
        {
            try
            {
                var movieId = cardData.GetValueOrDefault("ID", "0");
                var title = cardData.GetValueOrDefault("TITLE", "Titolo non disponibile");
                var titleB64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(title));
                var year = cardData.GetValueOrDefault("YEAR", "N/A");
                var rating = cardData.GetValueOrDefault("RATING", "0.0");
                var type = cardData.GetValueOrDefault("TYPE", "Film");
                var overview = cardData.GetValueOrDefault("OVERVIEW", "Descrizione non disponibile");
                var posterUrl = cardData.GetValueOrDefault("POSTER", "");
                var cb01Url = cardData.GetValueOrDefault("CB01URL", "");
                
                // Container principale della card
                var cardBorder = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(40, 40, 40)),
                    CornerRadius = new CornerRadius(12),
                    Margin = new Thickness(10, 5, 50, 10),
                    Padding = new Thickness(0),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    MaxWidth = 350
                };
                
                var mainGrid = new Grid();
                mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(200) }); // Poster
                mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });     // Info
                mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });     // Pulsanti
                
                // Poster del film
                var posterBorder = new Border
                {
                    CornerRadius = new CornerRadius(12, 12, 0, 0),
                    Background = new SolidColorBrush(Color.FromRgb(20, 20, 20)),
                    Height = 200
                };
                
                if (!string.IsNullOrEmpty(posterUrl))
                {
                    var posterImage = new Image
                    {
                        Source = new BitmapImage(new Uri(posterUrl)),
                        Stretch = Stretch.UniformToFill,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    posterBorder.Child = posterImage;
                }
                else
                {
                    var placeholderText = new TextBlock
                    {
                        Text = "🎬",
                        FontSize = 48,
                        Foreground = Brushes.Gray,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    posterBorder.Child = placeholderText;
                }
                
                Grid.SetRow(posterBorder, 0);
                mainGrid.Children.Add(posterBorder);
                
                // Info del film
                var infoPanel = new StackPanel
                {
                    Margin = new Thickness(15, 12, 15, 8)
                };
                
                // Titolo e anno
                var titlePanel = new StackPanel { Orientation = Orientation.Horizontal };
                titlePanel.Children.Add(new TextBlock
                {
                    Text = title,
                    FontWeight = FontWeights.Bold,
                    FontSize = 14,
                    Foreground = Brushes.White,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                titlePanel.Children.Add(new TextBlock
                {
                    Text = $" ({year})",
                    FontSize = 12,
                    Foreground = Brushes.LightGray,
                    Margin = new Thickness(5, 0, 0, 0)
                });
                infoPanel.Children.Add(titlePanel);
                
                // Rating e tipo
                var metaPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
                metaPanel.Children.Add(new TextBlock
                {
                    Text = $"⭐ {rating}",
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(255, 193, 7)),
                    Margin = new Thickness(0, 0, 10, 0)
                });
                // Mostra il tipo come "genere" principale (Film / Serie TV)
                metaPanel.Children.Add(new TextBlock
                {
                    Text = type,
                    FontSize = 11,
                    Foreground = Brushes.LightGray
                });
                infoPanel.Children.Add(metaPanel);
                
                // Descrizione completa sotto l'immagine
                if (!string.IsNullOrEmpty(overview))
                {
                    infoPanel.Children.Add(new TextBlock
                    {
                        Text = overview,
                        FontSize = 11,
                        Foreground = Brushes.LightGray,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 6, 0, 0),
                        LineHeight = 16
                    });
                }
                
                Grid.SetRow(infoPanel, 1);
                mainGrid.Children.Add(infoPanel);
                
                // Pulsanti azione (solo Play)
                var buttonPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(15, 0, 15, 12)
                };

                var detailsButton = new Button
                {
                    Content = "ℹ Dettagli",
                    Background = new SolidColorBrush(Color.FromRgb(60, 60, 60)),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(14, 8, 14, 8),
                    Margin = new Thickness(0, 0, 8, 0),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Cursor = Cursors.Hand,
                    Tag = $"DETAILS_TWEEST|{movieId}|{titleB64}"
                };
                detailsButton.Click += MovieActionButton_Click;
                buttonPanel.Children.Add(detailsButton);

                var playMaxstream = new Button
                {
                    Content = "▶ Maxstream",
                    Background = new SolidColorBrush(borderColor),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(14, 8, 14, 8),
                    Margin = new Thickness(0, 0, 8, 0),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Cursor = Cursors.Hand,
                    Tag = $"PLAY_TWEEST|{movieId}|{titleB64}|Maxstream"
                };
                playMaxstream.Click += MovieActionButton_Click;
                buttonPanel.Children.Add(playMaxstream);

                var playMixdrop = new Button
                {
                    Content = "▶ Mixdrop",
                    Background = new SolidColorBrush(Color.FromRgb(230, 230, 230)),
                    Foreground = Brushes.Black,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(14, 8, 14, 8),
                    Margin = new Thickness(0, 0, 0, 0),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Cursor = Cursors.Hand,
                    Tag = $"PLAY_TWEEST|{movieId}|{titleB64}|Mixdrop"
                };
                playMixdrop.Click += MovieActionButton_Click;
                buttonPanel.Children.Add(playMixdrop);
                
                Grid.SetRow(buttonPanel, 2);
                mainGrid.Children.Add(buttonPanel);
                
                cardBorder.Child = mainGrid;
                MessagesPanel.Children.Add(cardBorder);
                
                DebugWindow.AddDebugMessage($"🎬 [CinemaChat] Card creata per: {title}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore CreateMovieCard: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Gestisce click sui pulsanti delle card film
        /// </summary>
        private async void MovieActionButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string action)
            {
                try
                {
                    string actionType;
                    string movieId;
                    string title;
                    string provider;

                    if (action.Contains("|"))
                    {
                        var parts = action.Split('|');
                        if (parts.Length < 3) return;

                        actionType = parts[0];
                        movieId = parts[1];
                        title = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(parts[2]));
                        provider = parts.Length >= 4 ? parts[3] : "";
                    }
                    else
                    {
                        var parts = action.Split(':');
                        if (parts.Length < 3) return;

                        actionType = parts[0];
                        movieId = parts[1];
                        title = parts[2];
                        provider = parts.Length >= 4 ? parts[3] : "";
                    }

                    DebugWindow.AddDebugMessage($"🎬 [CinemaChat] Azione film: {actionType} -> {title} (ID: {movieId})");

                    if (actionType == "DETAILS_TWEEST")
                    {
                        this.Close();

                        if (mainWindow != null)
                        {
                            var op = mainWindow.Dispatcher.InvokeAsync(async () =>
                            {
                                await mainWindow.NavigateAsync("TWEEST3");

                                var waited = 0;
                                while (waited < 8000)
                                {
                                    tweest3Page = mainWindow.GetTweest3Page();
                                    if (tweest3Page != null)
                                    {
                                        tweest3Page.SetMainWindow(mainWindow);
                                        break;
                                    }
                                    await Task.Delay(250);
                                    waited += 250;
                                }

                                chatManager.SetReferences(mainWindow, tweestPage, tweest3Page);

                                if (tweest3Page != null)
                                {
                                    await tweest3Page.OpenDetailsFromCinemaAIByCB01UrlFromChatCard(movieId, title);
                                }
                                else
                                {
                                    mainWindow.ShowNotification("❌ TWEEST3 non pronto per aprire i dettagli", NotificationType.Error);
                                }
                            });
                            await op.Task.Unwrap();
                        }
                        else if (tweest3Page != null)
                        {
                            await tweest3Page.OpenDetailsFromCinemaAIByCB01UrlFromChatCard(movieId, title);
                        }
                    }

                    if (actionType == "PLAY_TWEEST")
                    {
                        this.Close();

                        if (mainWindow != null)
                        {
                            var op = mainWindow.Dispatcher.InvokeAsync(async () =>
                            {
                                await mainWindow.NavigateAsync("TWEEST3");

                                var waited = 0;
                                while (waited < 8000)
                                {
                                    tweest3Page = mainWindow.GetTweest3Page();
                                    if (tweest3Page != null)
                                    {
                                        tweest3Page.SetMainWindow(mainWindow);
                                        break;
                                    }
                                    await Task.Delay(250);
                                    waited += 250;
                                }

                                chatManager.SetReferences(mainWindow, tweestPage, tweest3Page);

                                if (tweest3Page != null)
                                {
                                    await tweest3Page.PlayFromCinemaAIByCB01UrlFromChatCard(movieId, title, provider);
                                }
                                else
                                {
                                    mainWindow.ShowNotification("❌ TWEEST3 non pronto per avvio riproduzione", NotificationType.Error);
                                }
                            });
                            await op.Task.Unwrap();
                        }
                        else if (tweest3Page != null)
                        {
                            await tweest3Page.PlayFromCinemaAIByCB01UrlFromChatCard(movieId, title, provider);
                        }
                    }
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore azione film: {ex.Message}");
                    AddBotMessage($"❌ **Errore**\n\nNon riesco a eseguire l'azione richiesta: {ex.Message}");
                }
            }
        }

        private async void EpisodeActionButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string action)
            {
                try
                {
                    var parts = action.Split('|');
                    if (parts.Length < 4) return;

                    var actionType = parts[0];
                    var urlB64 = parts[1];
                    var titleB64 = parts[2];
                    var provider = parts[3];

                    if (actionType != "PLAY_EPISODE") return;

                    if (string.IsNullOrWhiteSpace(urlB64))
                    {
                        AddBotMessage($"❌ Link non disponibile ({provider}).");
                        return;
                    }

                    var url = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(urlB64));
                    var title = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(titleB64));

                    this.Close();
                    if (mainWindow != null)
                    {
                        var op = mainWindow.Dispatcher.InvokeAsync(async () =>
                        {
                            await mainWindow.NavigateAsync("TWEEST3");
                            await Task.Delay(700);
                            SharedPlayerManager.Instance.SetWebPlaybackProvider(provider);
                            mainWindow.ShowTweestFullscreen(url, title);
                        });
                        await op.Task.Unwrap();
                    }
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore azione episodio: {ex.Message}");
                    AddBotMessage($"❌ **Errore**\n\nNon riesco a riprodurre l'episodio: {ex.Message}");
                }
            }
        }
        
        /// <summary>
        /// Gestisce click sui pulsanti di azione
        /// </summary>
        private async void ActionButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string action)
            {
                DebugWindow.AddDebugMessage($"🎯 [CinemaChat] Pulsante cliccato: {action}");
                
                // Simula messaggio utente per l'azione
                await SendActionMessage(action);
            }
        }
        
        /// <summary>
        /// Invia messaggio di azione
        /// </summary>
        private async Task SendActionMessage(string action)
        {
            var message = $"Esegui azione: {action}";
            
            AddUserMessage($"🎯 {action}");
            sessionManager.AddMessage("user", message);
            
            var response = await chatManager.SendMessage(message, userName, currentContext);
            response = await ProcessSpecialActions(response);
            
            AddBotMessage(response);
            sessionManager.AddMessage("assistant", response);
        }
        
        /// <summary>
        /// Drag della finestra
        /// </summary>
        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                this.DragMove();
            }
        }
        
        /// <summary>
        /// Apertura gestione sessioni (storico chat)
        /// </summary>
        private void BtnSessions_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new SessionsDialog(sessionManager);
                if (Application.Current.MainWindow is MainWindow owner)
                {
                    dialog.Owner = owner;
                }
                
                if (dialog.ShowDialog() == true && dialog.SelectedSession != null)
                {
                    // Cambia la sessione corrente e ricarica i messaggi
                    sessionManager.SwitchToSession(dialog.SelectedSession.Id);
                    MessagesPanel.Children.Clear();
                    LoadChatSession();
                    DebugWindow.AddDebugMessage($"💬 [CinemaChat] Sessione cambiata: {dialog.SelectedSession.Title}");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [CinemaChat] Errore apertura SessionsDialog: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Minimizza finestra
        /// </summary>
        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        {
            this.WindowState = WindowState.Minimized;
        }
        
        /// <summary>
        /// Chiudi finestra
        /// </summary>
        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Hide();
            DebugWindow.AddDebugMessage("🎬 [CinemaChat] Finestra nascosta");
        }
        
        /// <summary>
        /// Mostra finestra se nascosta
        /// </summary>
        public void ShowChat()
        {
            if (this.WindowState == WindowState.Minimized)
            {
                this.WindowState = WindowState.Normal;
            }
            
            this.Show();
            this.Activate();
            this.Topmost = true;
            
            TxtMessage.Focus();
            
            DebugWindow.AddDebugMessage("🎬 [CinemaChat] Finestra mostrata e attivata");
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
