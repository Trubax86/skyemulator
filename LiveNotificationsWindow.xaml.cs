using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SKYEmulator
{
    public partial class LiveNotificationsWindow : Window
    {
        private LiveNotificationManager notificationManager;

        public LiveNotificationsWindow(LiveNotificationManager manager)
        {
            InitializeComponent();
            notificationManager = manager;

            // Carica notifiche esistenti
            LoadNotifications();

            // Aggiorna contatore
            UpdateInfo();
        }

        /// <summary>
        /// Carica e mostra notifiche
        /// </summary>
        private void LoadNotifications()
        {
            NotificationsPanel.Children.Clear();

            var notifications = notificationManager.GetNotifications();

            if (notifications.Count == 0)
            {
                EmptyMessage.Visibility = Visibility.Visible;
                return;
            }

            EmptyMessage.Visibility = Visibility.Collapsed;

            foreach (var notification in notifications)
            {
                var card = CreateNotificationCard(notification);
                NotificationsPanel.Children.Add(card);
            }
        }

        /// <summary>
        /// Crea card notifica
        /// </summary>
        private Border CreateNotificationCard(LiveNotification notification)
        {
            var card = new Border
            {
                Background = notification.IsRead 
                    ? new SolidColorBrush(Color.FromRgb(26, 26, 26)) 
                    : new SolidColorBrush(Color.FromRgb(40, 40, 26)), // Giallo scuro per non lette
                BorderBrush = notification.IsRead
                    ? new SolidColorBrush(Color.FromRgb(60, 60, 60))
                    : new SolidColorBrush(Color.FromRgb(255, 215, 0)), // Bordo oro per non lette
                BorderThickness = new Thickness(notification.IsRead ? 1 : 2),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(15),
                Margin = new Thickness(5),
                Cursor = Cursors.Hand
            };

            var stackPanel = new StackPanel();

            // Header con tipo e tempo
            var headerPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 8)
            };

            var typeIcon = new TextBlock
            {
                Text = GetNotificationIcon(notification.Type),
                FontSize = 20,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            var titleText = new TextBlock
            {
                Text = notification.Title,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center
            };

            var timeText = new TextBlock
            {
                Text = GetTimeAgo(notification.Timestamp),
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(150, 150, 150)),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0)
            };

            headerPanel.Children.Add(typeIcon);
            headerPanel.Children.Add(titleText);
            
            var headerGrid = new Grid();
            headerGrid.Children.Add(headerPanel);
            headerGrid.Children.Add(timeText);

            stackPanel.Children.Add(headerGrid);

            // Messaggio principale
            var messageText = new TextBlock
            {
                Text = notification.Message,
                FontSize = 13,
                Foreground = Brushes.White,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 5)
            };
            stackPanel.Children.Add(messageText);

            // Giocatore (se disponibile)
            if (!string.IsNullOrEmpty(notification.Player) && notification.Player != "Sconosciuto")
            {
                var playerText = new TextBlock
                {
                    Text = $"⚽ {notification.Player}",
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromRgb(255, 215, 0)),
                    Margin = new Thickness(0, 0, 0, 5)
                };
                stackPanel.Children.Add(playerText);
            }

            // Info aggiuntive (minuto + lega)
            var infoPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 5, 0, 0)
            };

            if (!string.IsNullOrEmpty(notification.Minute))
            {
                var minuteText = new TextBlock
                {
                    Text = $"⏱️ {notification.Minute}'",
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(150, 150, 150)),
                    Margin = new Thickness(0, 0, 10, 0)
                };
                infoPanel.Children.Add(minuteText);
            }

            if (!string.IsNullOrEmpty(notification.League))
            {
                var leagueText = new TextBlock
                {
                    Text = $"🏆 {notification.League}",
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(150, 150, 150))
                };
                infoPanel.Children.Add(leagueText);
            }

            if (infoPanel.Children.Count > 0)
            {
                stackPanel.Children.Add(infoPanel);
            }

            card.Child = stackPanel;

            // Click per segnare come letta
            card.MouseLeftButtonDown += (s, e) =>
            {
                if (!notification.IsRead)
                {
                    notificationManager.MarkAsRead(notification.Id);
                    LoadNotifications();
                    UpdateInfo();
                }
            };

            return card;
        }

        /// <summary>
        /// Ottiene icona per tipo notifica
        /// </summary>
        private string GetNotificationIcon(LiveEventType type)
        {
            return type switch
            {
                LiveEventType.Goal => "⚽",
                LiveEventType.RedCard => "🟥",
                LiveEventType.YellowCard => "🟨",
                LiveEventType.Substitution => "🔄",
                LiveEventType.MatchStart => "▶️",
                LiveEventType.MatchEnd => "⏹️",
                _ => "📢"
            };
        }

        /// <summary>
        /// Calcola tempo trascorso
        /// </summary>
        private string GetTimeAgo(DateTime timestamp)
        {
            var diff = DateTime.Now - timestamp;

            if (diff.TotalMinutes < 1)
                return "Ora";
            if (diff.TotalMinutes < 60)
                return $"{(int)diff.TotalMinutes}m fa";
            if (diff.TotalHours < 24)
                return $"{(int)diff.TotalHours}h fa";
            
            return timestamp.ToString("dd/MM HH:mm");
        }

        /// <summary>
        /// Aggiorna info footer
        /// </summary>
        private void UpdateInfo()
        {
            var unreadCount = notificationManager.GetUnreadCount();
            var totalCount = notificationManager.GetNotifications().Count;

            if (unreadCount > 0)
            {
                TxtInfo.Text = $"{unreadCount} non lette • {totalCount} totali • Aggiornamento ogni 30s";
            }
            else
            {
                TxtInfo.Text = $"{totalCount} notifiche • Aggiornamento ogni 30s";
            }
        }

        // ========================================
        // EVENTI UI
        // ========================================

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            DragMove();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Hide();
        }

        private void BtnMarkAllRead_Click(object sender, RoutedEventArgs e)
        {
            notificationManager.MarkAllAsRead();
            LoadNotifications();
            UpdateInfo();
        }

        private void BtnClearAll_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "Vuoi cancellare tutte le notifiche?",
                "Conferma",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question
            );

            if (result == MessageBoxResult.Yes)
            {
                notificationManager.ClearAll();
                LoadNotifications();
                UpdateInfo();
            }
        }

        /// <summary>
        /// Ricarica notifiche (chiamato dall'esterno)
        /// </summary>
        public void RefreshNotifications()
        {
            Dispatcher.Invoke(() =>
            {
                LoadNotifications();
                UpdateInfo();
            });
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
