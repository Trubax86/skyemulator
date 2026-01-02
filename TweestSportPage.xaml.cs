using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace SKYEmulator
{
    public partial class TweestSportPage : UserControl
    {
        public event Action<string> NavigateRequested;
        private MainWindow mainWindow;
        private List<SportEvent> allEvents = new List<SportEvent>();
        private string currentSport = "Tutti";
        private DispatcherTimer autoRefreshTimer;
        private DateTime lastUpdateTime;
        private bool isRefreshing = false;
        private RojadirectaScraper scraper;
        private SportsChatWindow? chatWindow;
        private LiveNotificationManager notificationManager;
        private LiveNotificationsWindow? notificationsWindow;

        public TweestSportPage()
        {
            InitializeComponent();
            scraper = new RojadirectaScraper();
            
            // Inizializza notification manager
            notificationManager = new LiveNotificationManager();
            notificationManager.OnNewNotification += OnNewNotification;
            notificationManager.OnNotificationCountChanged += OnNotificationCountChanged;
            
            // Avvia monitoraggio notifiche
            notificationManager.Start();
            
            // Inizializza timer auto-refresh (5 minuti)
            autoRefreshTimer = new DispatcherTimer();
            autoRefreshTimer.Interval = TimeSpan.FromMinutes(5);
            autoRefreshTimer.Tick += AutoRefreshTimer_Tick;
            
            // Carica e mostra il nome utente
            UpdateUserNameDisplay();
            
            Loaded += TweestSportPage_Loaded;
        }

        public void SetMainWindow(MainWindow window)
        {
            mainWindow = window;
        }
        
        /// <summary>
        /// Aggiorna la visualizzazione del nome utente
        /// </summary>
        public void UpdateUserNameDisplay(string? newUserName = null)
        {
            try
            {
                var userName = newUserName ?? WelcomeDialog.LoadUserName();
                if (string.IsNullOrWhiteSpace(userName) || userName == "Utente")
                {
                    userName = "Clicca per impostare";
                }
                
                // Trova il TextBlock nel template del pulsante
                BtnUserNameSport.ApplyTemplate();
                if (BtnUserNameSport.Template?.FindName("TxtUserNameSportDisplay", BtnUserNameSport) is TextBlock txtDisplay)
                {
                    txtDisplay.Text = userName;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TweestSport] Errore aggiornamento nome utente: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Gestisce il click sul nome utente
        /// </summary>
        private void BtnUserNameSport_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Usa il tema TweestSport (verde) - cambio nome
                var welcomeDialog = new WelcomeDialog(DialogTheme.TweestSport, false);
                welcomeDialog.Owner = mainWindow;
                
                if (welcomeDialog.ShowDialog() == true)
                {
                    var newUserName = welcomeDialog.UserName;
                    if (!string.IsNullOrWhiteSpace(newUserName) && newUserName != "Utente")
                    {
                        mainWindow?.UpdateUserNameEverywhere(newUserName);
                    }
                }
                
                // Aggiorna la visualizzazione dopo il cambio
                UpdateUserNameDisplay();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TweestSport] Errore click nome utente: {ex.Message}");
            }
        }

        private async void TweestSportPage_Loaded(object sender, RoutedEventArgs e)
        {
            mainWindow = Window.GetWindow(this) as MainWindow;
            
            // 🎬 MOSTRA TOGGLE STREAMING ESTERNO
            mainWindow?.UpdateExternalStreamingToggleUI("TWEESTSPORT");
            
            await LoadSportEvents();
            // I filtri vengono generati automaticamente in LoadSportEvents()
            
            // Avvia auto-refresh in background
            autoRefreshTimer.Start();
            lastUpdateTime = DateTime.Now;
            UpdateLastUpdateText();
        }

        private async Task LoadSportEvents()
        {
            try
            {
                LoadingOverlay.Visibility = Visibility.Visible;
                EventsContainer.Children.Clear();

                mainWindow?.ShowNotification("🏆 Caricamento eventi sportivi...", NotificationType.Loading);

                // Carica eventi da Rojadirecta
                var events = await scraper.GetLiveEvents();
                
                if (events.Count == 0)
                {
                    mainWindow?.ShowNotification("⚠️ Nessun evento live al momento", NotificationType.Warning);
                    ShowNoEventsMessage();
                    return;
                }

                // Arricchisci con immagini da TheSportsDB
                allEvents.Clear();
                allEvents.AddRange(events);

                // Filtra per sport se necessario (rimuovi emoji per confronto)
                var filteredEvents = currentSport == "Tutti" 
                    ? allEvents 
                    : allEvents.Where(e => e.Sport.Contains(currentSport, StringComparison.OrdinalIgnoreCase)).ToList();

                // 🎯 GENERA FILTRI DINAMICI BASATI SU SPORT DISPONIBILI
                GenerateDynamicFilters();
                
                // Mostra eventi
                DisplayEvents(filteredEvents);

                mainWindow?.ShowNotification($"✅ {filteredEvents.Count} eventi sportivi caricati!", NotificationType.Success);
                
                DebugWindow.AddDebugMessage($"✅ [TWEEST SPORT] {filteredEvents.Count} eventi caricati");
                
                // ❌ PRELOAD QUOTE DISABILITATO - Gestione IA futura
            }
            catch (Exception ex)
            {
                mainWindow?.ShowNotification($"❌ Errore caricamento eventi: {ex.Message}", NotificationType.Error);
                DebugWindow.AddDebugMessage($"❌ [TWEEST SPORT] Errore: {ex.Message}");
            }
            finally
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
            }
        }

        // 🧹 RIMUOVI EMOJI DA STRINGA (METODO MIGLIORATO)
        private string RemoveEmojis(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            
            // Rimuovi tutti i caratteri emoji (range Unicode completo)
            // \p{So} = Simboli vari (emoji)
            // \p{Cs} = Surrogate pairs (emoji composte)
            // \uFE0F = Variation selector (emoji colorate)
            var cleaned = System.Text.RegularExpressions.Regex.Replace(text, 
                @"[\p{So}\p{Cs}\uFE0F\u200D]+", "").Trim();
            
            DebugWindow.AddDebugMessage($"🧹 [RemoveEmojis] '{text}' → '{cleaned}'");
            return cleaned;
        }

        // 📐 GESTIONE LAYOUT ADAPTIVE (FILTRI IN ALTO O IN BASSO)
        private const double MIN_WIDTH_FOR_INLINE_FILTERS = 1400; // Larghezza minima per filtri in alto
        
        private void HeaderGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateFiltersLayout();
        }
        
        private void UpdateFiltersLayout()
        {
            try
            {
                double availableWidth = this.ActualWidth;
                
                // Se abbiamo abbastanza spazio (>1400px) → Filtri in alto
                if (availableWidth >= MIN_WIDTH_FOR_INLINE_FILTERS)
                {
                    FiltersInlineContainer.Visibility = Visibility.Visible;
                    FiltersBottomContainer.Visibility = Visibility.Collapsed;
                    DebugWindow.AddDebugMessage($"📐 [Layout] Filtri IN ALTO (larghezza: {availableWidth:F0}px)");
                }
                else
                {
                    FiltersInlineContainer.Visibility = Visibility.Collapsed;
                    FiltersBottomContainer.Visibility = Visibility.Visible;
                    DebugWindow.AddDebugMessage($"📐 [Layout] Filtri IN BASSO (larghezza: {availableWidth:F0}px)");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Layout] Errore: {ex.Message}");
            }
        }

        // 🎯 GENERA FILTRI DINAMICI BASATI SU SPORT DISPONIBILI
        private void GenerateDynamicFilters()
        {
            try
            {
                // Estrai tutti gli sport unici dagli eventi (RIMUOVI EMOJI ESISTENTI!)
                var uniqueSports = allEvents
                    .Select(e => RemoveEmojis(e.Sport.Trim()))
                    .Where(s => !string.IsNullOrEmpty(s))
                    .Distinct()
                    .OrderBy(s => s)
                    .ToList();

                DebugWindow.AddDebugMessage($"🎯 [Filtri Dinamici] Trovati {uniqueSports.Count} sport unici");

                // Mappa sport → emoji (ICONE DEDICATE)
                var sportEmojis = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    // 🏈 AMERICAN FOOTBALL (PRIMA per priorità!)
                    { "Football", "🏈" },  // ⚠️ RojadirectaScraper usa "Football" per NFL
                    { "American Football", "🏈" },
                    { "NFL", "🏈" },
                    
                    // ⚽ CALCIO
                    { "Calcio", "⚽" },
                    { "Soccer", "⚽" },
                    
                    // 🏀 BASKET
                    { "Basket", "🏀" },
                    { "Basketball", "🏀" },
                    
                    // 🏐 VOLLEY
                    { "Pallavolo", "🏐" },
                    { "Volleyball", "🏐" },
                    
                    // 🤽 PALLANUOTO
                    { "Pallanuoto", "🤽" },
                    { "Water Polo", "🤽" },
                    
                    // 🏉 RUGBY
                    { "Rugby", "🏉" },
                    
                    // 🏒 HOCKEY
                    { "Hockey", "🏒" },
                    
                    // ⚾ BASEBALL
                    { "Baseball", "⚾" },
                    
                    // 🎾 SPORT INDIVIDUALI
                    { "Tennis", "🎾" },
                    { "Golf", "⛳" },
                    { "Cricket", "🏏" },
                    { "Atletica", "🏃" },
                    { "Athletics", "🏃" },
                    
                    // 🥊 SPORT DA COMBATTIMENTO
                    { "Boxing", "🥊" },
                    { "MMA", "🥊" },
                    { "UFC", "🥊" },
                    { "Fight", "🥊" },
                    
                    // 🏎️ SPORT MOTORISTICI
                    { "Formula 1", "🏎️" },
                    { "F1", "🏎️" },
                    { "MotoGP", "🏍️" },
                    { "Moto", "🏍️" },
                    
                    // 🚴 SPORT SU RUOTE/NEVE
                    { "Ciclismo", "🚴" },
                    { "Cycling", "🚴" },
                    { "Sci", "⛷️" },
                    { "Skiing", "⛷️" },
                    { "Snowboard", "🏂" }
                };

                // Pulisci ENTRAMBI i container filtri
                FiltersInlinePanel.Children.Clear();
                var filtersBottomPanel = FiltersScrollViewer.Content as StackPanel;
                if (filtersBottomPanel != null)
                {
                    filtersBottomPanel.Children.Clear();
                }

                // Crea lista pulsanti da duplicare in entrambi i container
                var filterButtons = new List<(string emoji, string sport)>();
                
                // Aggiungi sempre "🏆 Tutti" come primo filtro
                filterButtons.Add(("🏆", "Tutti"));

                // Aggiungi filtri per ogni sport trovato
                foreach (var sport in uniqueSports)
                {
                    // Trova emoji appropriata (con fallback generico)
                    string emoji = "🏅"; // 🏅 EMOJI GENERICA per sport sconosciuti
                    bool found = false;
                    
                    foreach (var kvp in sportEmojis)
                    {
                        if (sport.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase))
                        {
                            emoji = kvp.Value;
                            found = true;
                            break;
                        }
                    }
                    
                    // Log per debug
                    if (!found)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [Filtro] Sport sconosciuto '{sport}' → Usando emoji generica 🏅");
                    }

                    filterButtons.Add((emoji, sport));
                }

                // Crea pulsanti in ENTRAMBI i container
                foreach (var (emoji, sport) in filterButtons)
                {
                    // Pulsante per container INLINE (in alto)
                    var btnInline = new Button
                    {
                        Content = $"{emoji} {sport}",
                        Style = (Style)this.Resources["SportNavButton"],
                        Margin = new Thickness(5, 0, 5, 0),
                        Tag = sport
                    };
                    btnInline.Click += DynamicFilter_Click;
                    FiltersInlinePanel.Children.Add(btnInline);

                    // Pulsante per container BOTTOM (in basso)
                    if (filtersBottomPanel != null)
                    {
                        var btnBottom = new Button
                        {
                            Content = $"{emoji} {sport}",
                            Style = (Style)this.Resources["SportNavButton"],
                            Margin = new Thickness(5, 0, 5, 0),
                            Tag = sport
                        };
                        btnBottom.Click += DynamicFilter_Click;
                        filtersBottomPanel.Children.Add(btnBottom);
                    }

                    DebugWindow.AddDebugMessage($"✅ [Filtro] Creato: {emoji} {sport}");
                }

                // Evidenzia filtro attivo in entrambi i container
                UpdateDynamicFilterStyles();
                
                // Aggiorna layout in base alla larghezza
                UpdateFiltersLayout();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Filtri Dinamici] Errore: {ex.Message}");
            }
        }

        // 🎯 HANDLER CLICK FILTRI DINAMICI
        private void DynamicFilter_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string sport)
            {
                currentSport = sport;
                UpdateDynamicFilterStyles();

                // Filtra eventi (confronta senza emoji!)
                var filtered = currentSport == "Tutti"
                    ? allEvents
                    : allEvents.Where(ev => RemoveEmojis(ev.Sport).Contains(currentSport, StringComparison.OrdinalIgnoreCase)).ToList();

                DisplayEvents(filtered);
                DebugWindow.AddDebugMessage($"🎯 [Filtro] Selezionato: {currentSport} ({filtered.Count} eventi)");
            }
        }

        // 🎯 AGGIORNA STILE FILTRI DINAMICI (ENTRAMBI I CONTAINER)
        private void UpdateDynamicFilterStyles()
        {
            var defaultBg = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)); // Trasparente
            var defaultFg = new SolidColorBrush(Color.FromRgb(170, 170, 170));
            var activeBg = new SolidColorBrush(Color.FromRgb(0, 200, 83)); // Verde
            var activeFg = Brushes.White;

            // Aggiorna filtri INLINE (in alto)
            foreach (var child in FiltersInlinePanel.Children)
            {
                if (child is Button btn && btn.Tag is string sport)
                {
                    btn.Background = sport == currentSport ? activeBg : defaultBg;
                    btn.Foreground = sport == currentSport ? activeFg : defaultFg;
                }
            }

            // Aggiorna filtri BOTTOM (in basso)
            var filtersBottomPanel = FiltersScrollViewer.Content as StackPanel;
            if (filtersBottomPanel != null)
            {
                foreach (var child in filtersBottomPanel.Children)
                {
                    if (child is Button btn && btn.Tag is string sport)
                    {
                        btn.Background = sport == currentSport ? activeBg : defaultBg;
                        btn.Foreground = sport == currentSport ? activeFg : defaultFg;
                    }
                }
            }
        }

        private async void DisplayEvents(List<SportEvent> events)
        {
            EventsContainer.Children.Clear();

            if (events.Count == 0)
            {
                ShowNoEventsMessage();
                return;
            }

            // Raggruppa per sport
            var groupedBySport = events.GroupBy(e => e.Sport).OrderBy(g => g.Key);

            foreach (var sportGroup in groupedBySport)
            {
                // Rimuovi emoji esistenti dal nome sport
                string cleanSportName = RemoveEmojis(sportGroup.Key);
                
                // Titolo sport (emoji corretta + nome pulito)
                var sportTitle = new TextBlock
                {
                    Text = $"{GetSportEmoji(sportGroup.Key)} {cleanSportName.ToUpper()} ({sportGroup.Count()})",
                    FontSize = 22,
                    FontWeight = FontWeights.Bold,
                    Foreground = GetSportColor(sportGroup.Key),
                    Margin = new Thickness(0, 20, 0, 15)
                };
                EventsContainer.Children.Add(sportTitle);

                // Griglia eventi (3 colonne)
                var grid = new Grid { Margin = new Thickness(0, 0, 0, 20) };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                int row = 0;
                int col = 0;

                foreach (var sportEvent in sportGroup)
                {
                    if (col == 0)
                    {
                        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    }

                    var card = await CreateEventCard(sportEvent);
                    Grid.SetRow(card, row);
                    Grid.SetColumn(card, col);
                    grid.Children.Add(card);

                    col++;
                    if (col >= 3)
                    {
                        col = 0;
                        row++;
                    }
                }

                EventsContainer.Children.Add(grid);
            }
        }

        private async Task<Border> CreateEventCard(SportEvent sportEvent)
        {
            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(26, 26, 26)),
                CornerRadius = new CornerRadius(12),
                Margin = new Thickness(10),
                Cursor = System.Windows.Input.Cursors.Hand,
                Tag = sportEvent
            };

            card.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 20,
                ShadowDepth = 5,
                Opacity = 0.5
            };

            var mainStack = new StackPanel();

            // Immagine evento
            var image = new Image
            {
                Height = 200,
                Stretch = Stretch.UniformToFill
            };

            // Carica immagine dello sport dalla cartella Assets
            var sportImagePath = GetSportImagePath(sportEvent.Sport);
            try
            {
                image.Source = new BitmapImage(new Uri(sportImagePath, UriKind.Absolute));
            }
            catch (Exception ex)
            {
                // Fallback a immagine calcio
                DebugWindow.AddDebugMessage($"⚠️ Errore caricamento immagine {sportEvent.Sport}: {ex.Message}");
                image.Source = new BitmapImage(new Uri("pack://application:,,,/Assets/calcio.jpg", UriKind.Absolute));
            }

            var imageContainer = new Grid();
            imageContainer.Children.Add(image);

            // Badge LIVE o Orario
            if (!string.IsNullOrEmpty(sportEvent.Time))
            {
                var timeBadge = new Border
                {
                    Background = sportEvent.IsLive 
                        ? new SolidColorBrush(Color.FromRgb(229, 9, 20))  // Rosso per LIVE
                        : new SolidColorBrush(Color.FromRgb(0, 200, 83)), // Verde per orario futuro
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(10, 5, 10, 5),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(10)
                };

                // Mostra LIVE + orario oppure solo orario
                string timeTextContent;
                if (sportEvent.IsLive)
                {
                    timeTextContent = sportEvent.Time == "LIVE" 
                        ? "🔴 LIVE" 
                        : $"🔴 LIVE • {sportEvent.Time}";
                }
                else
                {
                    // Evento futuro: mostra solo l'orario con icona orologio
                    timeTextContent = $"🕐 {sportEvent.Time}";
                }
                
                var timeText = new TextBlock
                {
                    Text = timeTextContent,
                    Foreground = Brushes.White,
                    FontWeight = FontWeights.Bold,
                    FontSize = 12
                };

                timeBadge.Child = timeText;

                // Animazione lampeggiante solo per LIVE
                if (sportEvent.IsLive)
                {
                    var animation = new DoubleAnimation
                    {
                        From = 1.0,
                        To = 0.3,
                        Duration = TimeSpan.FromSeconds(0.8),
                        AutoReverse = true,
                        RepeatBehavior = RepeatBehavior.Forever
                    };
                    timeBadge.BeginAnimation(Border.OpacityProperty, animation);
                }

                imageContainer.Children.Add(timeBadge);
            }

            // BANDIERE SQUADRE - DISABILITATE (causano crash)
            // TODO: Fix Canvas sharing issue
            /*
            try
            {
                AddTeamFlags(imageContainer, sportEvent);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ ERRORE AddTeamFlags: {ex.Message}");
                DebugWindow.AddDebugMessage($"   Stack: {ex.StackTrace}");
            }
            */

            // Badge loghi squadre in basso (se disponibili)
            try
            {
                await AddTeamBadges(imageContainer, sportEvent);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ ERRORE AddTeamBadges: {ex.Message}");
            }

            mainStack.Children.Add(imageContainer);

            // Info evento
            var infoStack = new StackPanel
            {
                Margin = new Thickness(15),
                Background = new SolidColorBrush(Color.FromRgb(20, 20, 20))
            };

            // Titolo (squadre)
            var title = new TextBlock
            {
                Text = sportEvent.GetTeams(),
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            };
            infoStack.Children.Add(title);

            // Campionato
            if (!string.IsNullOrEmpty(sportEvent.League))
            {
                var league = new TextBlock
                {
                    Text = $"🏆 {sportEvent.League}",
                    FontSize = 13,
                    Foreground = GetSportColor(sportEvent.Sport),
                    Margin = new Thickness(0, 0, 0, 5)
                };
                infoStack.Children.Add(league);
            }

            // GRIGLIA ORARIO + BANDIERA CAMPIONATO
            var bottomGrid = new Grid
            {
                Margin = new Thickness(0, 0, 0, 5)
            };
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Orario (sinistra)
            if (!string.IsNullOrEmpty(sportEvent.Time))
            {
                var time = new TextBlock
                {
                    Text = $"🕐 {sportEvent.Time}",
                    FontSize = 12,
                    Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 170)),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(time, 0);
                bottomGrid.Children.Add(time);
            }

            // BANDIERA CAMPIONATO - DISABILITATA (causa crash)
            // TODO: Fix Canvas sharing issue
            /*
            var leagueCountry = LogoManager.GetCountryFromLeague(sportEvent.League);
            if (!string.IsNullOrEmpty(leagueCountry))
            {
                var flagCanvas = LogoManager.GetCountryFlagCanvas(leagueCountry);
                if (flagCanvas != null)
                {
                    var flagBorder = new Border
                    {
                        Width = 35,
                        Height = 25,
                        CornerRadius = new CornerRadius(3),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(100, 100, 100)),
                        BorderThickness = new Thickness(1),
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(5, 0, 0, 0),
                        ClipToBounds = true
                    };

                    var flagControl = new System.Windows.Controls.ContentControl
                    {
                        Content = flagCanvas,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        VerticalAlignment = VerticalAlignment.Stretch
                    };

                    flagBorder.Child = flagControl;
                    Grid.SetColumn(flagBorder, 1);
                    bottomGrid.Children.Add(flagBorder);
                }
            }
            */

            infoStack.Children.Add(bottomGrid);

            // Numero link disponibili
            var linksCount = new TextBlock
            {
                Text = $"📡 {sportEvent.StreamLinks.Count} link disponibili",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(0, 200, 83)),
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 8, 0, 0)
            };
            infoStack.Children.Add(linksCount);

            // ❌ QUOTE RIMOSSE - Saranno gestite dall'IA in futuro

            mainStack.Children.Add(infoStack);
            card.Child = mainStack;

            // Click handler
            card.MouseLeftButtonDown += (s, e) => ShowEventDetails(sportEvent);

            // Hover effect
            card.MouseEnter += (s, e) =>
            {
                card.Background = new SolidColorBrush(Color.FromRgb(40, 40, 40));
                var scaleTransform = new ScaleTransform(1.05, 1.05);
                card.RenderTransform = scaleTransform;
                card.RenderTransformOrigin = new Point(0.5, 0.5);
            };

            card.MouseLeave += (s, e) =>
            {
                card.Background = new SolidColorBrush(Color.FromRgb(26, 26, 26));
                card.RenderTransform = null;
            };

            return card;
        }

        // ❌ VECCHIO METODO RIMOSSO - Ora usa dialog integrato stile Tweest3
        
        private string ExtractDomain(string url)
        {
            try
            {
                var uri = new Uri(url);
                return uri.Host.Replace("www.", "");
            }
            catch
            {
                return "Link";
            }
        }

        private void ShowNoEventsMessage()
        {
            var message = new TextBlock
            {
                Text = "⚠️ Nessun evento sportivo live al momento\n\nRiprova più tardi!",
                FontSize = 18,
                Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 170)),
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 50, 0, 0)
            };
            EventsContainer.Children.Add(message);
        }

        private Brush GetSportColor(string sport)
        {
            return sport switch
            {
                "Calcio" => new SolidColorBrush(Color.FromRgb(0, 200, 83)),      // Verde
                "Basket" => new SolidColorBrush(Color.FromRgb(255, 111, 0)),     // Arancione
                "Formula 1" => new SolidColorBrush(Color.FromRgb(213, 0, 0)),    // Rosso
                "Tennis" => new SolidColorBrush(Color.FromRgb(255, 214, 0)),     // Giallo
                "Rugby" => new SolidColorBrush(Color.FromRgb(98, 0, 234)),       // Viola
                "MotoGP" => new SolidColorBrush(Color.FromRgb(0, 145, 234)),     // Blu
                _ => new SolidColorBrush(Color.FromRgb(0, 200, 83))
            };
        }

        private void UpdateNavigationButtons()
        {
            // Reset tutti (colore E background)
            var defaultBg = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)); // Trasparente
            var defaultFg = new SolidColorBrush(Color.FromRgb(170, 170, 170));
            
            BtnAllSports.Foreground = defaultFg;
            BtnAllSports.Background = defaultBg;
            BtnSoccer.Foreground = defaultFg;
            BtnSoccer.Background = defaultBg;
            BtnBasket.Foreground = defaultFg;
            BtnBasket.Background = defaultBg;
            BtnF1.Foreground = defaultFg;
            BtnF1.Background = defaultBg;
            BtnTennis.Foreground = defaultFg;
            BtnTennis.Background = defaultBg;
            BtnRugby.Foreground = defaultFg;
            BtnRugby.Background = defaultBg;
            BtnHockey.Foreground = defaultFg;
            BtnHockey.Background = defaultBg;
            BtnFootball.Foreground = defaultFg;
            BtnFootball.Background = defaultBg;
            BtnMotoGP.Foreground = defaultFg;
            BtnMotoGP.Background = defaultBg;
            BtnCombat.Foreground = defaultFg;
            BtnCombat.Background = defaultBg;

            // Evidenzia attivo
            Button? activeButton = currentSport switch
            {
                "Tutti" => BtnAllSports,
                "Calcio" => BtnSoccer,
                "Basket" => BtnBasket,
                "Formula 1" => BtnF1,
                "Tennis" => BtnTennis,
                "Rugby" => BtnRugby,
                "Hockey" => BtnHockey,
                "Football" => BtnFootball,
                "MotoGP" => BtnMotoGP,
                "Combat" => BtnCombat,
                _ => BtnAllSports
            };

            if (activeButton != null)
            {
                activeButton.Foreground = Brushes.White;
                activeButton.Background = new SolidColorBrush(Color.FromRgb(0, 200, 83));
            }
        }

        // Event Handlers
        private async void BtnAllSports_Click(object sender, RoutedEventArgs e)
        {
            currentSport = "Tutti";
            UpdateNavigationButtons();
            DisplayEvents(allEvents);
        }

        private async void BtnSoccer_Click(object sender, RoutedEventArgs e)
        {
            currentSport = "Calcio";
            UpdateNavigationButtons();
            var filtered = allEvents.Where(ev => ev.Sport.Contains("Calcio", StringComparison.OrdinalIgnoreCase)).ToList();
            DisplayEvents(filtered);
        }

        private async void BtnBasket_Click(object sender, RoutedEventArgs e)
        {
            currentSport = "Basket";
            UpdateNavigationButtons();
            var filtered = allEvents.Where(ev => ev.Sport.Contains("Basket", StringComparison.OrdinalIgnoreCase)).ToList();
            DisplayEvents(filtered);
        }

        private async void BtnF1_Click(object sender, RoutedEventArgs e)
        {
            currentSport = "Formula 1";
            UpdateNavigationButtons();
            var filtered = allEvents.Where(ev => ev.Sport.Contains("Formula", StringComparison.OrdinalIgnoreCase)).ToList();
            DisplayEvents(filtered);
        }

        private async void BtnTennis_Click(object sender, RoutedEventArgs e)
        {
            currentSport = "Tennis";
            UpdateNavigationButtons();
            var filtered = allEvents.Where(ev => ev.Sport.Contains("Tennis", StringComparison.OrdinalIgnoreCase)).ToList();
            DisplayEvents(filtered);
        }

        private async void BtnRugby_Click(object sender, RoutedEventArgs e)
        {
            currentSport = "Rugby";
            UpdateNavigationButtons();
            var filtered = allEvents.Where(ev => ev.Sport.Contains("Rugby", StringComparison.OrdinalIgnoreCase)).ToList();
            DisplayEvents(filtered);
        }

        private async void BtnHockey_Click(object sender, RoutedEventArgs e)
        {
            currentSport = "Hockey";
            UpdateNavigationButtons();
            var filtered = allEvents.Where(ev => ev.Sport.Contains("Hockey", StringComparison.OrdinalIgnoreCase)).ToList();
            DisplayEvents(filtered);
        }

        private async void BtnFootball_Click(object sender, RoutedEventArgs e)
        {
            currentSport = "Football";
            UpdateNavigationButtons();
            var filtered = allEvents.Where(ev => ev.Sport.Contains("Football", StringComparison.OrdinalIgnoreCase) || ev.Sport.Contains("American", StringComparison.OrdinalIgnoreCase)).ToList();
            DisplayEvents(filtered);
        }

        private async void BtnMotoGP_Click(object sender, RoutedEventArgs e)
        {
            currentSport = "MotoGP";
            UpdateNavigationButtons();
            var filtered = allEvents.Where(ev => ev.Sport.Contains("MotoGP", StringComparison.OrdinalIgnoreCase) || ev.Sport.Contains("Moto", StringComparison.OrdinalIgnoreCase)).ToList();
            DisplayEvents(filtered);
        }

        private async void BtnCombat_Click(object sender, RoutedEventArgs e)
        {
            currentSport = "Combat";
            UpdateNavigationButtons();
            var filtered = allEvents.Where(ev => 
                ev.Sport.Contains("Boxing", StringComparison.OrdinalIgnoreCase) || 
                ev.Sport.Contains("MMA", StringComparison.OrdinalIgnoreCase) ||
                ev.Sport.Contains("UFC", StringComparison.OrdinalIgnoreCase) ||
                ev.Sport.Contains("Fight", StringComparison.OrdinalIgnoreCase)).ToList();
            DisplayEvents(filtered);
        }

        // 🔄 SCROLL ORIZZONTALE FILTRI
        private void BtnScrollLeft_Click(object sender, RoutedEventArgs e)
        {
            FiltersScrollViewer.ScrollToHorizontalOffset(FiltersScrollViewer.HorizontalOffset - 200);
        }

        private void BtnScrollRight_Click(object sender, RoutedEventArgs e)
        {
            FiltersScrollViewer.ScrollToHorizontalOffset(FiltersScrollViewer.HorizontalOffset + 200);
        }

        private void BtnOptions_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🔧 [TweestSport] Tentativo apertura dialog impostazioni...");
                
                var settingsDialog = new ApiSettingsDialog();
                DebugWindow.AddDebugMessage($"🔧 [TweestSport] Dialog creato con successo");
                
                // Trova la finestra principale
                var owner = mainWindow ?? Application.Current.MainWindow;
                DebugWindow.AddDebugMessage($"🔧 [TweestSport] Owner trovato: {owner?.GetType().Name ?? "null"}");
                
                if (owner != null)
                {
                    settingsDialog.Owner = owner;
                    DebugWindow.AddDebugMessage($"🔧 [TweestSport] Owner impostato");
                }
                
                DebugWindow.AddDebugMessage($"🔧 [TweestSport] Apertura ShowDialog...");
                settingsDialog.ShowDialog();
                DebugWindow.AddDebugMessage($"✅ [TweestSport] Dialog impostazioni API aperto");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Errore apertura impostazioni: {ex.Message}\n\nStack trace:\n{ex.StackTrace}", "Errore", MessageBoxButton.OK, MessageBoxImage.Error);
                DebugWindow.AddDebugMessage($"❌ [TweestSport] Errore apertura impostazioni: {ex.Message}");
                DebugWindow.AddDebugMessage($"❌ [TweestSport] Stack trace: {ex.StackTrace}");
            }
        }

        private void BtnBack_Click(object sender, RoutedEventArgs e)
        {
            NavigateRequested?.Invoke("HOME");
        }

        // RICERCA EVENTI
        private void TxtSearch_GotFocus(object sender, RoutedEventArgs e)
        {
            if (TxtSearch.Text == "Cerca evento...")
            {
                TxtSearch.Text = "";
                TxtSearch.Foreground = Brushes.White;
            }
        }

        private void TxtSearch_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtSearch.Text))
            {
                TxtSearch.Text = "Cerca evento...";
                TxtSearch.Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 170));
            }
        }

        private void TxtSearch_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                SearchEvents();
            }
        }

        private void SearchEvents()
        {
            var query = TxtSearch.Text?.Trim().ToLower();
            if (string.IsNullOrEmpty(query) || query == "cerca evento...") return;

            // Filtra eventi per query
            var filtered = allEvents.Where(ev => 
                ev.Title.ToLower().Contains(query) ||
                ev.Team1.ToLower().Contains(query) ||
                ev.Team2.ToLower().Contains(query) ||
                ev.League.ToLower().Contains(query) ||
                ev.Sport.ToLower().Contains(query)
            ).ToList();

            DisplayEvents(filtered);
            
            mainWindow?.ShowNotification($"🔍 {filtered.Count} eventi trovati per '{query}'", NotificationType.Success);
        }

        // AUTO-REFRESH IN BACKGROUND
        private async void AutoRefreshTimer_Tick(object sender, EventArgs e)
        {
            if (isRefreshing) return; // Evita refresh multipli
            
            DebugWindow.AddDebugMessage("🔄 [Auto-Refresh] Aggiornamento eventi in background...");
            await RefreshEventsInBackground();
        }

        private async Task RefreshEventsInBackground()
        {
            if (isRefreshing) return;
            
            try
            {
                isRefreshing = true;
                
                // Scraping in background senza bloccare UI
                var scraper = new RojadirectaScraper();
                var newEvents = await Task.Run(() => scraper.GetLiveEvents());
                
                if (newEvents != null && newEvents.Count > 0)
                {
                    // Aggiorna lista eventi
                    allEvents = newEvents;
                    
                    // Aggiorna UI solo se necessario (cambio filtro corrente)
                    await Dispatcher.InvokeAsync(() =>
                    {
                        var filtered = currentSport == "Tutti" 
                            ? allEvents 
                            : allEvents.Where(e => e.Sport.Contains(currentSport, StringComparison.OrdinalIgnoreCase)).ToList();
                        
                        DisplayEvents(filtered);
                        
                        lastUpdateTime = DateTime.Now;
                        UpdateLastUpdateText();
                    });
                    
                    DebugWindow.AddDebugMessage($"✅ [Auto-Refresh] {newEvents.Count} eventi aggiornati");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Auto-Refresh] Errore: {ex.Message}");
            }
            finally
            {
                isRefreshing = false;
            }
        }

        // REFRESH MANUALE
        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            if (isRefreshing)
            {
                mainWindow?.ShowNotification("⏳ Aggiornamento già in corso...", NotificationType.Warning);
                return;
            }
            
            // L'animazione è gestita nel XAML (EventTrigger sul Click)
            
            mainWindow?.ShowNotification("🔄 Aggiornamento eventi...", NotificationType.Loading);
            
            await RefreshEventsInBackground();
            
            mainWindow?.ShowNotification($"✅ {allEvents.Count} eventi aggiornati!", NotificationType.Success);
        }

        private void UpdateLastUpdateText()
        {
            // Testo rimosso - non mostriamo più l'indicatore di aggiornamento
            // var elapsed = DateTime.Now - lastUpdateTime;
            // TxtLastUpdate.Text = "";
        }

        // MAPPA SPORT -> IMMAGINI ASSETS
        private string GetSportImagePath(string sport)
        {
            // Converti in lowercase per il confronto
            var sportLower = sport.ToLower();

            // FOOTBALL AMERICANO
            if (sportLower.Contains("football") || sportLower.Contains("american") || 
                sportLower.Contains("nfl") || sportLower.Contains("🏈"))
                return "pack://application:,,,/Assets/football.jpeg";
            
            // CALCIO ITALIANO / SOCCER
            if (sportLower.Contains("calcio") || sportLower.Contains("soccer") || sportLower.Contains("⚽"))
                return "pack://application:,,,/Assets/calcio.jpg";
            
            // BASKET
            if (sportLower.Contains("basket"))
                return "pack://application:,,,/Assets/basket.avif";
            
            // TENNIS
            if (sportLower.Contains("tennis"))
                return "pack://application:,,,/Assets/tennis.jpg";
            
            // RUGBY
            if (sportLower.Contains("rugby"))
                return "pack://application:,,,/Assets/rugby.avif";
            
            // FORMULA 1
            if (sportLower.Contains("formula") || sportLower.Contains("f1"))
                return "pack://application:,,,/Assets/f1.jpg";
            
            // HOCKEY
            if (sportLower.Contains("hockey"))
                return "pack://application:,,,/Assets/hockey.jpg";
            
            // COMBAT / COMBATTIMENTO (UFC, MMA, Boxe, etc.)
            if (sportLower.Contains("combat") || sportLower.Contains("ufc") || sportLower.Contains("mma") || 
                sportLower.Contains("boxe") || sportLower.Contains("boxing") || sportLower.Contains("fight"))
                return "pack://application:,,,/Assets/combat.jpg";
            
            // MOTOGP (usa immagine F1)
            if (sportLower.Contains("moto"))
                return "pack://application:,,,/Assets/f1.jpg";
            
            // Default: calcio (sport più comune)
            return "pack://application:,,,/Assets/calcio.jpg";
        }

        // AGGIUNGI BADGE LOGHI SQUADRE (SVG LOCALI)
        private async Task AddTeamBadges(Grid imageContainer, SportEvent sportEvent)
        {
            await Task.Run(() =>
            {
                Dispatcher.Invoke(() =>
                {
                    try
                    {
                        // Se ci sono due squadre, mostra i loro loghi SVG
                        if (!string.IsNullOrEmpty(sportEvent.Team1) && !string.IsNullOrEmpty(sportEvent.Team2))
                        {
                            // Logo squadra 1 (sinistra)
                            var team1Logo = LogoManager.GetTeamLogo(sportEvent.Team1);
                            if (team1Logo != null)
                            {
                                var badge1 = CreateTeamBadgeSVG(team1Logo, HorizontalAlignment.Left);
                                imageContainer.Children.Add(badge1);
                            }

                            // Logo squadra 2 (destra)
                            var team2Logo = LogoManager.GetTeamLogo(sportEvent.Team2);
                            if (team2Logo != null)
                            {
                                var badge2 = CreateTeamBadgeSVG(team2Logo, HorizontalAlignment.Right);
                                imageContainer.Children.Add(badge2);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ Errore caricamento loghi SVG: {ex.Message}");
                    }
                });
            });
        }

        // CREA BADGE SVG PER LOGHI SQUADRE
        private Border CreateTeamBadgeSVG(ImageSource logoSource, HorizontalAlignment alignment)
        {
            var badge = new Border
            {
                Width = 50,
                Height = 50,
                Background = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), // Bianco semi-trasparente
                CornerRadius = new CornerRadius(25), // Circolare
                HorizontalAlignment = alignment,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(10),
                BorderBrush = new SolidColorBrush(Color.FromRgb(30, 136, 229)), // Blu SKY
                BorderThickness = new Thickness(2)
            };

            var image = new Image
            {
                Source = logoSource,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(5)
            };

            badge.Child = image;
            return badge;
        }

        // AGGIUNGI BANDIERE SQUADRE sopra immagine (SX/DX con VS al centro)
        private void AddTeamFlags(Grid imageContainer, SportEvent sportEvent)
        {
            try
            {
                // Se non ci sono 2 squadre, mostra solo bandiera campionato
                if (string.IsNullOrEmpty(sportEvent.Team1) || string.IsNullOrEmpty(sportEvent.Team2))
                {
                    // Per eventi singoli (F1, MotoGP) mostra bandiera campionato in alto
                    var country = LogoManager.GetCountryFromLeague(sportEvent.League);
                    if (!string.IsNullOrEmpty(country))
                    {
                        var flagCanvas = LogoManager.GetCountryFlagCanvas(country);
                        if (flagCanvas != null)
                        {
                            var singleFlagBorder = new Border
                            {
                                Width = 50,
                                Height = 35,
                                CornerRadius = new CornerRadius(5),
                                HorizontalAlignment = HorizontalAlignment.Center,
                                VerticalAlignment = VerticalAlignment.Top,
                                Margin = new Thickness(0, 15, 0, 0),
                                BorderBrush = new SolidColorBrush(Color.FromRgb(255, 255, 255)),
                                BorderThickness = new Thickness(2),
                                ClipToBounds = true
                            };

                            var flagControl = new System.Windows.Controls.ContentControl
                            {
                                Content = flagCanvas,
                                HorizontalAlignment = HorizontalAlignment.Stretch,
                                VerticalAlignment = VerticalAlignment.Stretch
                            };

                            singleFlagBorder.Child = flagControl;
                            imageContainer.Children.Add(singleFlagBorder);
                        }
                    }
                    return;
                }

                // GRIGLIA per bandiere + VS
                var flagsGrid = new Grid
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 15, 0, 0)
                };

                flagsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                flagsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                flagsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                // BANDIERA SQUADRA 1 (sinistra)
                var team1Country = LogoManager.GetTeamCountry(sportEvent.Team1, sportEvent.League);
                if (!string.IsNullOrEmpty(team1Country))
                {
                    var flag1Canvas = LogoManager.GetCountryFlagCanvas(team1Country);
                    if (flag1Canvas != null)
                    {
                        var flag1Border = new Border
                        {
                            Width = 45,
                            Height = 32,
                            CornerRadius = new CornerRadius(5),
                            BorderBrush = new SolidColorBrush(Color.FromRgb(255, 255, 255)),
                            BorderThickness = new Thickness(2),
                            Margin = new Thickness(0, 0, 5, 0),
                            ClipToBounds = true
                        };

                        var flag1Control = new System.Windows.Controls.ContentControl
                        {
                            Content = flag1Canvas,
                            HorizontalAlignment = HorizontalAlignment.Stretch,
                            VerticalAlignment = VerticalAlignment.Stretch
                        };

                        flag1Border.Child = flag1Control;
                        Grid.SetColumn(flag1Border, 0);
                        flagsGrid.Children.Add(flag1Border);
                    }
                }

                // TESTO "VS" (centro)
                var vsText = new TextBlock
                {
                    Text = "VS",
                    FontSize = 16,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    Background = new SolidColorBrush(Color.FromArgb(220, 0, 0, 0)),
                    Padding = new Thickness(8, 5, 8, 5),
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(5, 0, 5, 0)
                };

                var vsBorder = new Border
                {
                    Child = vsText,
                    CornerRadius = new CornerRadius(5),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(255, 255, 255)),
                    BorderThickness = new Thickness(2)
                };

                Grid.SetColumn(vsBorder, 1);
                flagsGrid.Children.Add(vsBorder);

                // BANDIERA SQUADRA 2 (destra)
                var team2Country = LogoManager.GetTeamCountry(sportEvent.Team2, sportEvent.League);
                if (!string.IsNullOrEmpty(team2Country))
                {
                    var flag2Canvas = LogoManager.GetCountryFlagCanvas(team2Country);
                    if (flag2Canvas != null)
                    {
                        var flag2Border = new Border
                        {
                            Width = 45,
                            Height = 32,
                            CornerRadius = new CornerRadius(5),
                            BorderBrush = new SolidColorBrush(Color.FromRgb(255, 255, 255)),
                            BorderThickness = new Thickness(2),
                            Margin = new Thickness(5, 0, 0, 0),
                            ClipToBounds = true
                        };

                        var flag2Control = new System.Windows.Controls.ContentControl
                        {
                            Content = flag2Canvas,
                            HorizontalAlignment = HorizontalAlignment.Stretch,
                            VerticalAlignment = VerticalAlignment.Stretch
                        };

                        flag2Border.Child = flag2Control;
                        Grid.SetColumn(flag2Border, 2);
                        flagsGrid.Children.Add(flag2Border);
                    }
                }

                imageContainer.Children.Add(flagsGrid);
                DebugWindow.AddDebugMessage($"🏳️ Bandiere squadre: {team1Country} vs {team2Country}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ Errore bandiere squadre: {ex.Message}");
            }
        }

        // AGGIUNGI QUOTE SCOMMESSE ALLA CARD
        private async Task AddBettingOdds(StackPanel infoStack, SportEvent sportEvent)
        {
            try
            {
                // Carica quote solo se ci sono 2 squadre
                if (string.IsNullOrEmpty(sportEvent.Team1) || string.IsNullOrEmpty(sportEvent.Team2))
                    return;

                // Ottieni quote da FlashScore (asincrono)
                var odds = await FlashScoreScraper.GetOdds(sportEvent.Sport, sportEvent.Team1, sportEvent.Team2);

                // SE NON CI SONO QUOTE REALI, MOSTRA "N/D"
                if (odds == null || !odds.HasOdds || !odds.IsValid())
                {
                    // PANNELLO N/D con sfondo grigio
                    var noOddsPanel = new Border
                    {
                        Background = new SolidColorBrush(Color.FromArgb(100, 100, 100, 100)), // Grigio trasparente
                        CornerRadius = new CornerRadius(8),
                        Padding = new Thickness(12, 8, 12, 8),
                        Margin = new Thickness(0, 10, 0, 0),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(120, 120, 120)),
                        BorderThickness = new Thickness(1)
                    };

                    var noOddsText = new TextBlock
                    {
                        Text = "💰 QUOTE SCOMMESSE: N/D",
                        FontSize = 11,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 170)),
                        HorizontalAlignment = HorizontalAlignment.Center
                    };

                    noOddsPanel.Child = noOddsText;
                    infoStack.Children.Add(noOddsPanel);
                    return;
                }

                // PANNELLO QUOTE con sfondo dorato
                var oddsPanel = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(180, 255, 215, 0)), // Oro semi-trasparente
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 10, 0, 0),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(255, 215, 0)),
                    BorderThickness = new Thickness(2)
                };

                var oddsStack = new StackPanel();

                // Titolo "QUOTE SCOMMESSE"
                var oddsTitle = new TextBlock
                {
                    Text = $"💰 QUOTE SCOMMESSE ({odds.Bookmaker})",
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(20, 20, 20)),
                    Margin = new Thickness(0, 0, 0, 6)
                };
                oddsStack.Children.Add(oddsTitle);

                // GRIGLIA QUOTE
                var oddsGrid = new Grid
                {
                    Margin = new Thickness(0, 4, 0, 0)
                };

                // Quote 1X2 (Calcio, Hockey)
                if (odds.HomeWin.HasValue && odds.Draw.HasValue && odds.AwayWin.HasValue)
                {
                    oddsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    oddsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    oddsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    // 1️⃣ Casa
                    var home = CreateOddsButton("1️⃣", odds.HomeWin.Value);
                    Grid.SetColumn(home, 0);
                    oddsGrid.Children.Add(home);

                    // ❌ Pareggio
                    var draw = CreateOddsButton("❌", odds.Draw.Value);
                    Grid.SetColumn(draw, 1);
                    oddsGrid.Children.Add(draw);

                    // 2️⃣ Trasferta
                    var away = CreateOddsButton("2️⃣", odds.AwayWin.Value);
                    Grid.SetColumn(away, 2);
                    oddsGrid.Children.Add(away);
                }
                // Quote Spread (Basket, NFL)
                else if (odds.HomeSpread.HasValue && odds.AwaySpread.HasValue)
                {
                    oddsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    oddsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    var homeSpread = CreateOddsButton($"{odds.HomeSpread:+0.0;-0.0}", odds.HomeSpreadOdds ?? 1.90m);
                    Grid.SetColumn(homeSpread, 0);
                    oddsGrid.Children.Add(homeSpread);

                    var awaySpread = CreateOddsButton($"{odds.AwaySpread:+0.0;-0.0}", odds.AwaySpreadOdds ?? 1.90m);
                    Grid.SetColumn(awaySpread, 1);
                    oddsGrid.Children.Add(awaySpread);
                }
                // Quote Moneyline (Tennis, Baseball)
                else if (odds.HomeWin.HasValue && odds.AwayWin.HasValue && !odds.Draw.HasValue)
                {
                    oddsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    oddsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    var home = CreateOddsButton("1️⃣", odds.HomeWin.Value);
                    Grid.SetColumn(home, 0);
                    oddsGrid.Children.Add(home);

                    var away = CreateOddsButton("2️⃣", odds.AwayWin.Value);
                    Grid.SetColumn(away, 1);
                    oddsGrid.Children.Add(away);
                }

                oddsStack.Children.Add(oddsGrid);

                // Timestamp aggiornamento
                var timestamp = new TextBlock
                {
                    Text = $"⏱️ Agg. {odds.LastUpdate:HH:mm}",
                    FontSize = 9,
                    Foreground = new SolidColorBrush(Color.FromRgb(60, 60, 60)),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 4, 0, 0)
                };
                oddsStack.Children.Add(timestamp);

                oddsPanel.Child = oddsStack;
                infoStack.Children.Add(oddsPanel);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ Errore caricamento quote: {ex.Message}");
            }
        }

        // CREA PULSANTE QUOTA
        private Border CreateOddsButton(string label, decimal odds)
        {
            var button = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(40, 40, 40)),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(2),
                BorderBrush = new SolidColorBrush(Color.FromRgb(255, 215, 0)),
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            var stack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center
            };

            var labelText = new TextBlock
            {
                Text = label,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            var oddsText = new TextBlock
            {
                Text = odds.ToString("F2"),
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(255, 215, 0)),
                HorizontalAlignment = HorizontalAlignment.Center
            };

            stack.Children.Add(labelText);
            stack.Children.Add(oddsText);
            button.Child = stack;

            // Hover effect
            button.MouseEnter += (s, e) =>
            {
                button.Background = new SolidColorBrush(Color.FromRgb(60, 60, 60));
            };

            button.MouseLeave += (s, e) =>
            {
                button.Background = new SolidColorBrush(Color.FromRgb(40, 40, 40));
            };

            return button;
        }

        // OTTIENI EMOJI PER SPORT (PULISCI PRIMA!)
        private string GetSportEmoji(string sport)
        {
            if (string.IsNullOrEmpty(sport)) return "🏅";
            
            // PULISCI EMOJI ESISTENTI PRIMA DI CONFRONTARE
            var sportClean = RemoveEmojis(sport).ToLower().Trim();
            
            // ⚠️ IMPORTANTE: American Football PRIMA di Calcio
            // RojadirectaScraper restituisce "🏈 Football" (senza "american")
            if (sportClean.Contains("american") || sportClean.Contains("nfl"))
                return "🏈";
            
            // Se è SOLO "football" (senza altre parole) → American Football
            if (sportClean == "football")
                return "🏈";
            
            // ⚽ CALCIO (con altre parole tipo "soccer", "calcio")
            if (sportClean.Contains("calcio") || sportClean.Contains("soccer"))
                return "⚽";
            
            // 🏀 BASKET
            if (sportClean.Contains("basket"))
                return "🏀";
            
            // 🎾 TENNIS
            if (sportClean.Contains("tennis"))
                return "🎾";
            
            // 🏒 HOCKEY
            if (sportClean.Contains("hockey"))
                return "🏒";
            
            // 🏉 RUGBY
            if (sportClean.Contains("rugby"))
                return "🏉";
            
            // ⚾ BASEBALL
            if (sportClean.Contains("baseball"))
                return "⚾";
            
            // 🏐 VOLLEY
            if (sportClean.Contains("volleyball") || sportClean.Contains("pallavolo") || sportClean.Contains("volley"))
                return "🏐";
            
            // 🤾 PALLAMANO
            if (sportClean.Contains("handball") || sportClean.Contains("pallamano"))
                return "🤾";
            
            // 🥊 COMBAT SPORTS
            if (sportClean.Contains("martial") || sportClean.Contains("ufc") || sportClean.Contains("mma") || sportClean.Contains("boxing") || sportClean.Contains("fight"))
                return "🥊";
            
            // 🏏 CRICKET
            if (sportClean.Contains("cricket"))
                return "🏏";
            
            // ⛳ GOLF
            if (sportClean.Contains("golf"))
                return "⛳";
            
            // 🏎️ MOTORSPORT
            if (sportClean.Contains("formula") || sportClean.Contains("f1"))
                return "🏎️";
            
            // 🏍️ MOTOGP
            if (sportClean.Contains("motogp") || sportClean.Contains("moto"))
                return "🏍️";
            
            // 🚴 CICLISMO
            if (sportClean.Contains("cycling") || sportClean.Contains("ciclismo"))
                return "🚴";
            
            // ⛷️ SCI
            if (sportClean.Contains("ski") || sportClean.Contains("sci"))
                return "⛷️";
            
            // 🏂 SNOWBOARD
            if (sportClean.Contains("snowboard"))
                return "🏂";
            
            // 🤽 PALLANUOTO
            if (sportClean.Contains("water polo") || sportClean.Contains("pallanuoto"))
                return "🤽";
            
            return "🏅"; // Default generico
        }
        
        // ========================================
        // DIALOG INTEGRATO STILE TWEEST3
        // ========================================
        
        private SportEvent? currentDialogEvent = null;
        
        // MOSTRA DIALOG DETTAGLI EVENTO (INTEGRATO NELLA PAGINA)
        private void ShowEventDetails(SportEvent sportEvent)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📋 [TWEEST SPORT] Apertura dialog: {sportEvent.Team1} vs {sportEvent.Team2}");
                
                // MEMORIZZA EVENTO CORRENTE
                currentDialogEvent = sportEvent;
                
                // POPOLA DIALOG
                DialogTitle.Text = $"{sportEvent.Team1} vs {sportEvent.Team2}";
                DialogTime.Text = $"🕐 {sportEvent.Time}";
                DialogSport.Text = $"{GetSportEmoji(sportEvent.Sport)} {sportEvent.Sport}";
                DialogLeague.Text = sportEvent.League ?? "";
                DialogLinksCount.Text = $"📡 {sportEvent.StreamLinks.Count} link disponibili";
                
                // PULISCI E POPOLA LISTA LINK
                DialogLinksList.Children.Clear();
                
                for (int i = 0; i < sportEvent.StreamLinks.Count; i++)
                {
                    var linkUrl = sportEvent.StreamLinks[i];
                    var linkButton = CreateStreamLinkButton(linkUrl, i + 1, sportEvent);
                    DialogLinksList.Children.Add(linkButton);
                }
                
                // MOSTRA OVERLAY E DIALOG
                DialogOverlay.Visibility = Visibility.Visible;
                
                DebugWindow.AddDebugMessage($"✅ [TWEEST SPORT] Dialog mostrato con {sportEvent.StreamLinks.Count} link");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST SPORT] Errore dialog: {ex.Message}");
                DialogOverlay.Visibility = Visibility.Collapsed;
            }
        }
        
        // CREA PULSANTE LINK STREAMING STILE TWEEST3
        private Border CreateStreamLinkButton(string linkUrl, int linkNumber, SportEvent sportEvent)
        {
            var button = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(26, 26, 26)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(20, 15, 20, 15),
                Margin = new Thickness(0, 0, 0, 10),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            
            var stack = new StackPanel { Orientation = Orientation.Horizontal };
            
            // ICONA PLAY
            var playIcon = new TextBlock
            {
                Text = "▶️",
                FontSize = 20,
                Foreground = new SolidColorBrush(Color.FromRgb(0, 200, 83)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 15, 0)
            };
            stack.Children.Add(playIcon);
            
            // INFO LINK
            var infoStack = new StackPanel();
            
            var titleText = new TextBlock
            {
                Text = $"🎬 Link {linkNumber} - {ExtractDomain(linkUrl)}",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White
            };
            infoStack.Children.Add(titleText);
            
            var urlText = new TextBlock
            {
                Text = linkUrl,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 170)),
                Margin = new Thickness(0, 5, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            infoStack.Children.Add(urlText);
            
            stack.Children.Add(infoStack);
            button.Child = stack;
            
            // CLICK HANDLER → AVVIA STREAMING IN MODALITÀ IMMERSIVA
            button.MouseLeftButtonDown += async (s, e) =>
            {
                await PlayStreamInImmersiveMode(linkUrl, sportEvent);
            };
            
            // HOVER EFFECTS
            button.MouseEnter += (s, e) =>
            {
                button.Background = new SolidColorBrush(Color.FromRgb(40, 40, 40));
            };
            
            button.MouseLeave += (s, e) =>
            {
                button.Background = new SolidColorBrush(Color.FromRgb(26, 26, 26));
            };
            
            return button;
        }
        
        // AVVIA STREAMING IN MODALITÀ IMMERSIVA (STILE TWEEST3)
        private async Task PlayStreamInImmersiveMode(string streamUrl, SportEvent sportEvent)
        {
            try
            {
                // 🎬 CHECK STREAMING ESTERNO ABILITATO
                if (!Properties.Settings.Default.ExternalStreamingEnabled)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [TWEEST SPORT] Streaming esterno DISABILITATO - mostro guida");
                    ShowStreamingDisabledDialog();
                    return;
                }
                
                DebugWindow.AddDebugMessage($"🎬 [TWEEST SPORT] Avvio streaming: {streamUrl}");
                
                // CHIUDI DIALOG
                DialogOverlay.Visibility = Visibility.Collapsed;
                
                // OTTIENI MAINWINDOW E AVVIA FULLSCREEN PLAYER
                if (mainWindow != null)
                {
                    // Usa ShowTweestFullscreen per avviare streaming in fullscreen
                    // 🎯 PASSA "TWEESTSPORT" come sorgente per tornare alla home corretta
                    mainWindow.ShowTweestFullscreen(
                        streamUrl, 
                        $"{sportEvent.Team1} vs {sportEvent.Team2}",
                        sourcePage: "TWEESTSPORT"
                    );
                    
                    DebugWindow.AddDebugMessage($"✅ [TWEEST SPORT] Fullscreen player avviato (sorgente: TWEESTSPORT)");
                }
                else
                {
                    DebugWindow.AddDebugMessage($"⚠️ [TWEEST SPORT] MainWindow non disponibile");
                    mainWindow?.ShowNotification("⚠️ Impossibile avviare streaming", NotificationType.Error);
                }
                
                await Task.CompletedTask; // Per mantenere async
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TWEEST SPORT] Errore streaming: {ex.Message}");
                mainWindow?.ShowNotification($"❌ Errore: {ex.Message}", NotificationType.Error);
            }
        }
        
        // 🎬 DIALOG STREAMING DISABILITATO - GUIDA ATTIVAZIONE
        private void ShowStreamingDisabledDialog()
        {
            var dialog = new Window
            {
                Title = "Streaming Esterno Disabilitato",
                Width = 550,
                Height = 480,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = mainWindow,
                Background = new SolidColorBrush(Color.FromRgb(26, 26, 26)),
                ResizeMode = ResizeMode.NoResize
            };
            
            var mainGrid = new Grid { Margin = new Thickness(25) };
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            
            // ========== TITOLO ==========
            var title = new TextBlock
            {
                Text = "🎬 Streaming Esterno Disabilitato",
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                Margin = new Thickness(0, 0, 0, 20),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Grid.SetRow(title, 0);
            mainGrid.Children.Add(title);
            
            // ========== CONTENUTO ==========
            var contentStack = new StackPanel();
            Grid.SetRow(contentStack, 1);
            
            var warningIcon = new TextBlock
            {
                Text = "⚠",
                FontSize = 52,
                Foreground = new SolidColorBrush(Color.FromRgb(255, 193, 7)), // Giallo/Arancione
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 15)
            };
            contentStack.Children.Add(warningIcon);
            
            var description = new TextBlock
            {
                Text = "Lo streaming da fonti esterne è attualmente disabilitato.\n\n" +
                       "Per guardare eventi sportivi in diretta, devi abilitare lo streaming esterno.\n" +
                       "Questa funzione utilizza siti di terze parti per lo streaming dei contenuti.",
                FontSize = 14,
                Foreground = new SolidColorBrush(Color.FromRgb(200, 200, 200)),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 20)
            };
            contentStack.Children.Add(description);
            
            // Guida
            var guideTitle = new TextBlock
            {
                Text = "📖 Come abilitare lo streaming:",
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0, 200, 100)),
                Margin = new Thickness(0, 0, 0, 10)
            };
            contentStack.Children.Add(guideTitle);
            
            var guideSteps = new TextBlock
            {
                Text = "1. Guarda in alto nella barra del titolo\n" +
                       "2. Trova il toggle \"🎬 Streaming: OFF\"\n" +
                       "3. Clicca sul toggle per attivarlo (diventerà verde)\n" +
                       "4. Ora puoi guardare gli eventi sportivi!",
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(180, 180, 180)),
                Margin = new Thickness(20, 0, 0, 20),
                LineHeight = 22
            };
            contentStack.Children.Add(guideSteps);
            
            var disclaimer = new TextBlock
            {
                Text = "⚠ Disclaimer: L'utente è responsabile dell'uso che fa di questa funzione.",
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(255, 193, 7)),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                FontStyle = FontStyles.Italic
            };
            contentStack.Children.Add(disclaimer);
            
            mainGrid.Children.Add(contentStack);
            
            // ========== PULSANTE CHIUDI ==========
            var closeButton = new Button
            {
                Content = "Ho capito",
                Width = 150,
                Height = 40,
                Margin = new Thickness(0, 25, 0, 0),
                Background = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                Foreground = Brushes.White,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            closeButton.Click += (s, ev) => dialog.Close();
            Grid.SetRow(closeButton, 2);
            mainGrid.Children.Add(closeButton);
            
            dialog.Content = mainGrid;
            dialog.ShowDialog();
        }
        
        // CHIUDI DIALOG (CLICK SU X)
        private void BtnCloseDialog_Click(object sender, RoutedEventArgs e)
        {
            DialogOverlay.Visibility = Visibility.Collapsed;
            currentDialogEvent = null;
            DebugWindow.AddDebugMessage($"❌ [TWEEST SPORT] Dialog chiuso");
        }
        
        // CHIUDI DIALOG (CLICK SU OVERLAY)
        private void DialogOverlay_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            DialogOverlay.Visibility = Visibility.Collapsed;
            currentDialogEvent = null;
            DebugWindow.AddDebugMessage($"❌ [TWEEST SPORT] Dialog chiuso (overlay)");
        }
        
        // PREVIENI CHIUSURA DIALOG QUANDO SI CLICCA SUL CONTAINER
        private void DialogContainer_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            e.Handled = true; // Blocca propagazione evento
        }

        // ========================================
        // 🤖 IA CHAT INTEGRATION
        // ========================================

        /// <summary>
        /// Apri chat IA
        /// </summary>
        private void BtnAIChat_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (chatWindow == null || !chatWindow.IsLoaded)
                {
                    chatWindow = new SportsChatWindow();
                    chatWindow.Closed += (s, args) => chatWindow = null;
                }

                // Passa gli eventi disponibili alla chat
                chatWindow.SetAvailableEvents(allEvents);
                
                if (chatWindow.Visibility == Visibility.Visible)
                {
                    chatWindow.Hide();
                }
                else
                {
                    chatWindow.Show();
                    chatWindow.Activate();
                }

                DebugWindow.AddDebugMessage($"🤖 [IA Chat] Finestra aperta ({allEvents.Count} eventi disponibili)");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [IA Chat] Errore: {ex.Message}");
                mainWindow?.ShowNotification("❌ Errore apertura chat IA", NotificationType.Error);
            }
        }

        /// <summary>
        /// Apri finestra notifiche live
        /// </summary>
        private void BtnNotifications_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (notificationsWindow == null || !notificationsWindow.IsLoaded)
                {
                    notificationsWindow = new LiveNotificationsWindow(notificationManager);
                    notificationsWindow.Closed += (s, args) => notificationsWindow = null;
                }

                if (notificationsWindow.Visibility == Visibility.Visible)
                {
                    notificationsWindow.Hide();
                }
                else
                {
                    notificationsWindow.Show();
                    notificationsWindow.Activate();
                    notificationsWindow.RefreshNotifications();
                }

                DebugWindow.AddDebugMessage($"🔔 [Notifiche] Finestra aperta");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Notifiche] Errore: {ex.Message}");
                mainWindow?.ShowNotification("❌ Errore apertura notifiche", NotificationType.Error);
            }
        }

        /// <summary>
        /// Gestisce nuova notifica
        /// </summary>
        private void OnNewNotification(LiveNotification notification)
        {
            Dispatcher.Invoke(() =>
            {
                // Aggiorna badge
                UpdateNotificationBadge();

                // Mostra toast notification
                mainWindow?.ShowNotification($"{notification.Title}\n{notification.Message}", NotificationType.Info);

                // Aggiorna finestra se aperta
                notificationsWindow?.RefreshNotifications();
            });
        }

        /// <summary>
        /// Aggiorna contatore notifiche
        /// </summary>
        private void OnNotificationCountChanged(int count)
        {
            Dispatcher.Invoke(() =>
            {
                UpdateNotificationBadge();
            });
        }

        /// <summary>
        /// Aggiorna badge notifiche sul FAB
        /// </summary>
        private void UpdateNotificationBadge()
        {
            try
            {
                var count = notificationManager.GetUnreadCount();
                
                // Trova il template del pulsante
                var template = BtnNotifications.Template;
                if (template != null)
                {
                    var badge = template.FindName("NotificationBadge", BtnNotifications) as Border;
                    var countText = template.FindName("NotificationCount", BtnNotifications) as TextBlock;

                    if (badge != null && countText != null)
                    {
                        if (count > 0)
                        {
                            badge.Visibility = Visibility.Visible;
                            countText.Text = count > 99 ? "99+" : count.ToString();
                        }
                        else
                        {
                            badge.Visibility = Visibility.Collapsed;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Badge] Errore aggiornamento: {ex.Message}");
            }
        }
    }
}
