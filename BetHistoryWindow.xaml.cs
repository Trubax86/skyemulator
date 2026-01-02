using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SKYEmulator
{
    public partial class BetHistoryWindow : Window
    {
        private List<BetSlip> allBets;
        private string currentFilter = "All";
        private BetManager betManager;

        public BetHistoryWindow()
        {
            InitializeComponent();
            betManager = new BetManager();
            LoadSchedules();
            UpdateStatistics();
            UpdateFilterButtonStyles();
        }

        /// <summary>
        /// Carica tutte le schedine
        /// </summary>
        private void LoadSchedules()
        {
            allBets = betManager.GetBetHistory();
            DisplaySchedules(currentFilter);
        }

        /// <summary>
        /// Mostra schedine filtrate
        /// </summary>
        private void DisplaySchedules(string filter)
        {
            SchedulesPanel.Children.Clear();

            var filteredBets = filter switch
            {
                "Pending" => allBets.Where(s => s.Status == BetStatus.Pending).ToList(),
                "Won" => allBets.Where(s => s.Status == BetStatus.Won).ToList(),
                "Lost" => allBets.Where(s => s.Status == BetStatus.Lost).ToList(),
                _ => allBets
            };

            // Ordina per data (più recenti prima)
            filteredBets = filteredBets.OrderByDescending(s => s.CreatedAt).ToList();

            if (filteredBets.Count == 0)
            {
                EmptyState.Visibility = Visibility.Visible;
                return;
            }

            EmptyState.Visibility = Visibility.Collapsed;

            foreach (var bet in filteredBets)
            {
                var card = CreateScheduleCard(bet);
                SchedulesPanel.Children.Add(card);
            }
        }

        /// <summary>
        /// Crea card per schedina
        /// </summary>
        private Border CreateScheduleCard(BetSlip betSlip)
        {
            var card = new Border
            {
                Style = (Style)FindResource("ScheduleCardStyle")
            };

            var mainPanel = new StackPanel();

            // Header con data e status
            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Data
            var dateText = new TextBlock
            {
                Text = $"📅 {betSlip.CreatedAt:dd/MM/yyyy HH:mm}",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 170))
            };
            Grid.SetColumn(dateText, 0);
            headerGrid.Children.Add(dateText);

            // Status badge
            var statusBadge = CreateStatusBadge(betSlip.Status);
            Grid.SetColumn(statusBadge, 1);
            headerGrid.Children.Add(statusBadge);

            mainPanel.Children.Add(headerGrid);

            // Separatore
            var separator1 = new Border
            {
                Height = 1,
                Background = new SolidColorBrush(Color.FromRgb(50, 50, 50)),
                Margin = new Thickness(0, 10, 0, 10)
            };
            mainPanel.Children.Add(separator1);

            // Selezioni
            var betsPanel = new StackPanel();
            foreach (var selection in betSlip.Selections)
            {
                var betPanel = new StackPanel
                {
                    Margin = new Thickness(0, 5, 0, 5)
                };

                // Evento
                var eventText = new TextBlock
                {
                    Text = $"⚽ {selection.EventName}",
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    TextWrapping = TextWrapping.Wrap
                };
                betPanel.Children.Add(eventText);

                // Selezione + Quota + Fonte
                var quoteIcon = selection.IsRealOdds ? "✅" : "⚠️";
                var betInfo = new TextBlock
                {
                    Text = $"📌 {selection.Selection} | Quota: {selection.Odds:F2} {quoteIcon} | Fonte: {selection.Source}",
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 170)),
                    Margin = new Thickness(0, 2, 0, 0)
                };
                betPanel.Children.Add(betInfo);

                betsPanel.Children.Add(betPanel);
            }
            mainPanel.Children.Add(betsPanel);

            // Separatore
            var separator2 = new Border
            {
                Height = 1,
                Background = new SolidColorBrush(Color.FromRgb(50, 50, 50)),
                Margin = new Thickness(0, 10, 0, 10)
            };
            mainPanel.Children.Add(separator2);

            // Info schedina
            var infoGrid = new Grid();
            infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var leftPanel = new StackPanel();
            leftPanel.Children.Add(new TextBlock
            {
                Text = $"💰 Puntata: €{betSlip.BetAmount:F2}",
                FontSize = 12,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 2, 0, 0)
            });
            leftPanel.Children.Add(new TextBlock
            {
                Text = $"📊 Quota Totale: {betSlip.TotalOdds:F2}",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(0, 200, 83)),
                Margin = new Thickness(0, 2, 0, 0)
            });
            
            // Info quote reali/stimate
            var quoteTypeText = betSlip.HasRealOdds ? "✅ Quote REALI" : "⚠️ Quote STIMATE";
            var quoteColor = betSlip.HasRealOdds ? Color.FromRgb(0, 200, 83) : Color.FromRgb(255, 193, 7);
            leftPanel.Children.Add(new TextBlock
            {
                Text = quoteTypeText,
                FontSize = 10,
                Foreground = new SolidColorBrush(quoteColor),
                Margin = new Thickness(0, 2, 0, 0)
            });
            Grid.SetColumn(leftPanel, 0);
            infoGrid.Children.Add(leftPanel);

            var rightPanel = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Right
            };
            rightPanel.Children.Add(new TextBlock
            {
                Text = $"🎯 Vincita Potenziale: €{betSlip.PotentialWinning:F2}",
                FontSize = 12,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 2, 0, 0)
            });

            if (betSlip.Status == BetStatus.Won)
            {
                rightPanel.Children.Add(new TextBlock
                {
                    Text = $"✅ Vincita Effettiva: €{betSlip.PotentialWinning:F2}",
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(0, 200, 83)),
                    Margin = new Thickness(0, 2, 0, 0)
                });
            }
            else if (betSlip.Status == BetStatus.Lost)
            {
                rightPanel.Children.Add(new TextBlock
                {
                    Text = $"❌ Perso: €{betSlip.BetAmount:F2}",
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(255, 68, 68)),
                    Margin = new Thickness(0, 2, 0, 0)
                });
            }

            Grid.SetColumn(rightPanel, 1);
            infoGrid.Children.Add(rightPanel);

            mainPanel.Children.Add(infoGrid);

            // Pulsanti azione (solo per pending)
            if (betSlip.Status == BetStatus.Pending)
            {
                var actionsPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 10, 0, 0)
                };

                var btnWon = new Button
                {
                    Content = "✅ Vinta",
                    Background = new SolidColorBrush(Color.FromRgb(0, 200, 83)),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(15, 5, 15, 5),
                    Margin = new Thickness(5, 0, 0, 0),
                    Cursor = Cursors.Hand,
                    Tag = betSlip.Id
                };
                btnWon.Click += (s, e) => MarkScheduleAsWon(betSlip.Id);

                var btnLost = new Button
                {
                    Content = "❌ Persa",
                    Background = new SolidColorBrush(Color.FromRgb(255, 68, 68)),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(15, 5, 15, 5),
                    Margin = new Thickness(5, 0, 0, 0),
                    Cursor = Cursors.Hand,
                    Tag = betSlip.Id
                };
                btnLost.Click += (s, e) => MarkScheduleAsLost(betSlip.Id);

                actionsPanel.Children.Add(btnWon);
                actionsPanel.Children.Add(btnLost);
                mainPanel.Children.Add(actionsPanel);
            }

            // Pulsante elimina
            var deleteButton = new Button
            {
                Content = "🗑️ Elimina",
                Background = Brushes.Transparent,
                Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 170)),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(5),
                Margin = new Thickness(0, 5, 0, 0),
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Right,
                FontSize = 11,
                Tag = betSlip.Id
            };
            deleteButton.Click += (s, e) => DeleteSchedule(betSlip.Id);
            mainPanel.Children.Add(deleteButton);

            card.Child = mainPanel;
            return card;
        }

        /// <summary>
        /// Crea badge status
        /// </summary>
        private Border CreateStatusBadge(BetStatus status)
        {
            var badge = new Border
            {
                Style = (Style)FindResource("StatusBadgeStyle")
            };

            var text = new TextBlock
            {
                FontSize = 11,
                FontWeight = FontWeights.Bold
            };

            switch (status)
            {
                case BetStatus.Pending:
                    badge.Background = new SolidColorBrush(Color.FromRgb(255, 193, 7));
                    text.Text = "⏳ IN ATTESA";
                    text.Foreground = Brushes.Black;
                    break;
                case BetStatus.Won:
                    badge.Background = new SolidColorBrush(Color.FromRgb(0, 200, 83));
                    text.Text = "✅ VINTA";
                    text.Foreground = Brushes.White;
                    break;
                case BetStatus.Lost:
                    badge.Background = new SolidColorBrush(Color.FromRgb(255, 68, 68));
                    text.Text = "❌ PERSA";
                    text.Foreground = Brushes.White;
                    break;
            }

            badge.Child = text;
            return badge;
        }

        /// <summary>
        /// Segna schedina come vinta
        /// </summary>
        private void MarkScheduleAsWon(string betId)
        {
            var bet = betManager.GetBetById(betId);
            if (bet == null) return;

            bet.Status = BetStatus.Won;
            if (betManager.UpdateBet(bet))
            {
                LoadSchedules();
                UpdateStatistics();
            }
        }

        /// <summary>
        /// Segna schedina come persa
        /// </summary>
        private void MarkScheduleAsLost(string betId)
        {
            var bet = betManager.GetBetById(betId);
            if (bet == null) return;

            bet.Status = BetStatus.Lost;
            if (betManager.UpdateBet(bet))
            {
                LoadSchedules();
                UpdateStatistics();
            }
        }

        /// <summary>
        /// Elimina schedina
        /// </summary>
        private void DeleteSchedule(string betId)
        {
            var result = MessageBox.Show("Sei sicuro di voler eliminare questa schedina?", 
                                        "Conferma Eliminazione", 
                                        MessageBoxButton.YesNo, 
                                        MessageBoxImage.Question);
            
            if (result == MessageBoxResult.Yes)
            {
                if (betManager.DeleteBet(betId))
                {
                    allBets.RemoveAll(b => b.Id == betId);
                    LoadSchedules();
                    UpdateStatistics();
                }
            }
        }

        /// <summary>
        /// Aggiorna statistiche
        /// </summary>
        private void UpdateStatistics()
        {
            var stats = betManager.GetBetStats();

            TxtTotalSchedules.Text = stats.TotalBets.ToString();
            TxtWonSchedules.Text = stats.WonBets.ToString();
            TxtLostSchedules.Text = stats.LostBets.ToString();
            TxtPendingSchedules.Text = stats.PendingBets.ToString();
            TxtWinRate.Text = $"{stats.WinRate:F1}%";
            
            // Calcola profitto (vincite - perdite)
            var wonBets = allBets.Where(b => b.Status == BetStatus.Won);
            var lostBets = allBets.Where(b => b.Status == BetStatus.Lost);
            var totalWinnings = wonBets.Sum(b => b.PotentialWinning);
            var totalLosses = lostBets.Sum(b => b.BetAmount);
            var netProfit = totalWinnings - totalLosses;
            
            TxtNetProfit.Text = $"€{netProfit:F2}";
            
            // ROI
            var totalInvested = stats.TotalAmount;
            var roi = totalInvested > 0 ? (netProfit / totalInvested) * 100 : 0;
            TxtROI.Text = $"ROI: {roi:F1}%";

            // Colora profitto
            TxtNetProfit.Foreground = netProfit >= 0
                ? new SolidColorBrush(Color.FromRgb(0, 200, 83))
                : new SolidColorBrush(Color.FromRgb(255, 68, 68));
        }

        /// <summary>
        /// Filtro click
        /// </summary>
        private void BtnFilter_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string filter)
            {
                currentFilter = filter;
                DisplaySchedules(filter);
                UpdateFilterButtonStyles();
            }
        }

        /// <summary>
        /// Aggiorna stili pulsanti filtro
        /// </summary>
        private void UpdateFilterButtonStyles()
        {
            var buttons = new[] { BtnFilterAll, BtnFilterPending, BtnFilterWon, BtnFilterLost };
            var tags = new[] { "All", "Pending", "Won", "Lost" };

            for (int i = 0; i < buttons.Length; i++)
            {
                if (tags[i] == currentFilter)
                {
                    buttons[i].Background = new SolidColorBrush(Color.FromRgb(0, 200, 83));
                    buttons[i].Foreground = Brushes.White;
                    buttons[i].BorderBrush = new SolidColorBrush(Color.FromRgb(0, 200, 83));
                }
                else
                {
                    buttons[i].Background = new SolidColorBrush(Color.FromRgb(26, 26, 26));
                    buttons[i].Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 170));
                    buttons[i].BorderBrush = new SolidColorBrush(Color.FromRgb(51, 51, 51));
                }
            }
        }

        /// <summary>
        /// Ottiene emoji sport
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
        /// Chiudi finestra
        /// </summary>
        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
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
        /// Porta finestra in primo piano quando attivata
        /// </summary>
        private void Window_Activated(object sender, EventArgs e)
        {
            this.Topmost = true;
            this.Activate();
        }
    }
}
