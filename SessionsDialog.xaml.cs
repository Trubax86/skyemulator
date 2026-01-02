using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SKYEmulator
{
    public partial class SessionsDialog : Window
    {
        private ChatSessionManager sessionManager;
        private ChatSession selectedSession;

        public ChatSession SelectedSession => selectedSession;

        public SessionsDialog(ChatSessionManager manager)
        {
            InitializeComponent();
            sessionManager = manager;
            LoadSessions();
            UpdateStats();
        }

        /// <summary>
        /// Carica le sessioni nella lista
        /// </summary>
        private void LoadSessions()
        {
            try
            {
                SessionsPanel.Children.Clear();
                var sessions = sessionManager.AllSessions;

                if (!sessions.Any())
                {
                    var emptyMessage = new TextBlock
                    {
                        Text = "📭 Nessuna conversazione salvata\n\nClicca 'Nuova Chat' per iniziare!",
                        Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 170)),
                        FontSize = 12,
                        TextAlignment = TextAlignment.Center,
                        Margin = new Thickness(10),
                        TextWrapping = TextWrapping.Wrap
                    };
                    SessionsPanel.Children.Add(emptyMessage);
                    return;
                }

                foreach (var session in sessions)
                {
                    var border = new Border
                    {
                        Style = (Style)FindResource("SessionListItem"),
                        Tag = session
                    };

                    var stackPanel = new StackPanel();

                    // Titolo sessione
                    var titleBlock = new TextBlock
                    {
                        Text = session.Title,
                        Foreground = Brushes.White,
                        FontWeight = FontWeights.Bold,
                        FontSize = 13,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    };

                    // Info sessione
                    var infoBlock = new TextBlock
                    {
                        Text = $"📅 {session.LastActivity:dd/MM/yyyy HH:mm} • 💬 {session.MessageCount} messaggi",
                        Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 170)),
                        FontSize = 10,
                        Margin = new Thickness(0, 3, 0, 0)
                    };

                    // Indicatore sessione corrente
                    if (session.Id == sessionManager.CurrentSession?.Id)
                    {
                        border.BorderBrush = new SolidColorBrush(Color.FromRgb(0, 200, 83));
                        border.BorderThickness = new Thickness(2);
                        
                        var currentIndicator = new TextBlock
                        {
                            Text = "🟢 Sessione corrente",
                            Foreground = new SolidColorBrush(Color.FromRgb(0, 200, 83)),
                            FontSize = 9,
                            FontWeight = FontWeights.Bold,
                            Margin = new Thickness(0, 2, 0, 0)
                        };
                        stackPanel.Children.Add(currentIndicator);
                    }

                    stackPanel.Children.Add(titleBlock);
                    stackPanel.Children.Add(infoBlock);
                    border.Child = stackPanel;

                    // Event handler per selezione
                    border.MouseLeftButtonDown += (s, e) => SelectSession(session);

                    SessionsPanel.Children.Add(border);
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SessionsDialog] Errore caricamento: {ex.Message}");
            }
        }

        /// <summary>
        /// Seleziona una sessione
        /// </summary>
        private void SelectSession(ChatSession session)
        {
            selectedSession = session;
            
            // Aggiorna UI
            foreach (Border border in SessionsPanel.Children.OfType<Border>())
            {
                if (border.Tag == session)
                {
                    border.Background = new SolidColorBrush(Color.FromRgb(0, 200, 83));
                }
                else if (border.Tag is ChatSession otherSession && otherSession.Id != sessionManager.CurrentSession?.Id)
                {
                    border.Background = new SolidColorBrush(Color.FromRgb(42, 42, 42));
                }
            }

            // Abilita pulsanti
            BtnRenameSession.IsEnabled = true;
            BtnDeleteSession.IsEnabled = session.Id != sessionManager.CurrentSession?.Id;
        }

        /// <summary>
        /// Aggiorna statistiche
        /// </summary>
        private void UpdateStats()
        {
            try
            {
                var sessions = sessionManager.AllSessions;
                var totalMessages = sessions.Sum(s => s.MessageCount);
                var totalSessions = sessions.Count;
                var oldestSession = sessions.OrderBy(s => s.CreatedAt).FirstOrDefault();

                var stats = $"📊 {totalSessions} conversazioni\n" +
                           $"💬 {totalMessages} messaggi totali\n";

                if (oldestSession != null)
                {
                    stats += $"📅 Prima chat: {oldestSession.CreatedAt:dd/MM/yyyy}";
                }

                TxtStats.Text = stats;
            }
            catch (Exception ex)
            {
                TxtStats.Text = "Errore caricamento statistiche";
                DebugWindow.AddDebugMessage($"❌ [SessionsDialog] Errore stats: {ex.Message}");
            }
        }

        /// <summary>
        /// Nuova sessione
        /// </summary>
        private void BtnNewSession_Click(object sender, RoutedEventArgs e)
        {
            var newSession = sessionManager.CreateNewSession();
            if (newSession != null)
            {
                selectedSession = newSession;
                DialogResult = true;
                Close();
            }
        }

        /// <summary>
        /// Rinomina sessione
        /// </summary>
        private void BtnRenameSession_Click(object sender, RoutedEventArgs e)
        {
            if (selectedSession == null) return;

            // Usa un dialog personalizzato invece di Microsoft.VisualBasic
            var inputDialog = new Window
            {
                Title = "Rinomina Conversazione",
                Width = 400,
                Height = 200,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize
            };

            var stackPanel = new StackPanel { Margin = new Thickness(20) };
            
            stackPanel.Children.Add(new TextBlock 
            { 
                Text = "Inserisci il nuovo nome per la conversazione:",
                Margin = new Thickness(0, 0, 0, 10)
            });

            var textBox = new TextBox 
            { 
                Text = selectedSession.Title,
                Margin = new Thickness(0, 0, 0, 20)
            };
            stackPanel.Children.Add(textBox);

            var buttonPanel = new StackPanel 
            { 
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var okButton = new Button 
            { 
                Content = "OK", 
                Width = 75, 
                Margin = new Thickness(0, 0, 10, 0),
                IsDefault = true
            };
            okButton.Click += (s, args) => { inputDialog.DialogResult = true; inputDialog.Close(); };

            var cancelButton = new Button 
            { 
                Content = "Annulla", 
                Width = 75,
                IsCancel = true
            };
            cancelButton.Click += (s, args) => { inputDialog.DialogResult = false; inputDialog.Close(); };

            buttonPanel.Children.Add(okButton);
            buttonPanel.Children.Add(cancelButton);
            stackPanel.Children.Add(buttonPanel);

            inputDialog.Content = stackPanel;
            textBox.Focus();
            textBox.SelectAll();

            if (inputDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(textBox.Text))
            {
                selectedSession.Title = textBox.Text.Trim();
                LoadSessions();
                UpdateStats();
            }
        }

        /// <summary>
        /// Elimina sessione
        /// </summary>
        private void BtnDeleteSession_Click(object sender, RoutedEventArgs e)
        {
            if (selectedSession == null) return;

            var result = MessageBox.Show(
                $"Sei sicuro di voler eliminare la conversazione '{selectedSession.Title}'?\n\nQuesta azione non può essere annullata.",
                "Conferma Eliminazione",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                if (sessionManager.DeleteSession(selectedSession.Id))
                {
                    selectedSession = null;
                    LoadSessions();
                    UpdateStats();
                    BtnRenameSession.IsEnabled = false;
                    BtnDeleteSession.IsEnabled = false;
                }
            }
        }

        /// <summary>
        /// Chiudi dialog
        /// </summary>
        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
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
    }
}
