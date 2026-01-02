using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SKYEmulator
{
    public partial class AppManagerDialog : Window
    {
        private readonly Action? _onAppsChanged;

        public AppManagerDialog(Action? onAppsChanged = null)
        {
            InitializeComponent();
            _onAppsChanged = onAppsChanged;
            LoadApps();
        }

        private void LoadApps()
        {
            AppsContainer.Children.Clear();

            var allApps = AppManager.Instance.GetAllApps();

            foreach (var app in allApps)
            {
                var appCard = CreateAppCard(app);
                AppsContainer.Children.Add(appCard);
            }
        }

        private Border CreateAppCard(AppInfo app)
        {
            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(170, 22, 33, 62)), // #AA16213E
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(20),
                Margin = new Thickness(0, 0, 0, 15),
                BorderBrush = new SolidColorBrush(Color.FromArgb(80, 14, 165, 255)), // #500EA5FF
                BorderThickness = new Thickness(1),
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Color.FromRgb(14, 165, 255),
                    BlurRadius = 10,
                    ShadowDepth = 0,
                    Opacity = 0.2
                }
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Icona app
            var iconBorder = new Border
            {
                Width = 60,
                Height = 60,
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 0, 15, 0)
            };

            if (!string.IsNullOrEmpty(app.ImagePath))
            {
                var rectangle = new System.Windows.Shapes.Rectangle
                {
                    Width = 60,
                    Height = 60,
                    RadiusX = 8,
                    RadiusY = 8,
                    Fill = new ImageBrush
                    {
                        ImageSource = new BitmapImage(new Uri($"pack://application:,,,/{app.ImagePath}")),
                        Stretch = Stretch.UniformToFill
                    }
                };
                iconBorder.Child = rectangle;
            }
            else
            {
                iconBorder.Background = new SolidColorBrush(Color.FromRgb(30, 136, 229));
                iconBorder.Child = new TextBlock
                {
                    Text = app.Icon,
                    FontSize = 32,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }

            Grid.SetColumn(iconBorder, 0);
            grid.Children.Add(iconBorder);

            // Info app
            var infoStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center
            };

            var nameText = new TextBlock
            {
                Text = app.Name,
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 0, 4)
            };
            infoStack.Children.Add(nameText);

            var descText = new TextBlock
            {
                Text = app.Description,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 170)),
                TextWrapping = TextWrapping.Wrap
            };
            infoStack.Children.Add(descText);

            var statusText = new TextBlock
            {
                Text = app.IsVisible ? "✓ Visibile" : "○ Nascosta",
                FontSize = 11,
                Foreground = app.IsVisible ? new SolidColorBrush(Color.FromRgb(76, 175, 80)) : new SolidColorBrush(Color.FromRgb(150, 150, 150)),
                Margin = new Thickness(0, 6, 0, 0)
            };
            infoStack.Children.Add(statusText);

            Grid.SetColumn(infoStack, 1);
            grid.Children.Add(infoStack);

            // Pulsanti azione
            var actionsStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            // Pulsante Mostra/Nascondi
            var toggleBtn = new Button
            {
                Content = app.IsVisible ? "👁️ Nascondi" : "👁️ Mostra",
                Background = new SolidColorBrush(app.IsVisible ? Color.FromRgb(255, 152, 0) : Color.FromRgb(76, 175, 80)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(15, 8, 15, 8),
                FontSize = 12,
                Margin = new Thickness(0, 0, 10, 0),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            toggleBtn.Click += (s, e) =>
            {
                // ✅ SEMPLICE: Toggle visibilità senza disclaimer
                AppManager.Instance.SetAppVisibility(app.Id, !app.IsVisible);
                ShowStatus($"{app.Name} {(app.IsVisible ? "nascosta" : "mostrata")}");
                LoadApps();
                _onAppsChanged?.Invoke();
            };

            actionsStack.Children.Add(toggleBtn);

            // Pulsante Rimuovi (solo se può essere rimosso)
            if (app.CanBeRemoved)
            {
                var removeBtn = new Button
                {
                    Content = "🗑️",
                    Background = new SolidColorBrush(Color.FromRgb(229, 9, 20)),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(12, 8, 12, 8),
                    FontSize = 14,
                    Cursor = System.Windows.Input.Cursors.Hand
                };

                removeBtn.Click += (s, e) =>
                {
                    var result = MessageBox.Show(
                        $"Sei sicuro di voler rimuovere definitivamente {app.Name}?",
                        "Conferma Rimozione",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);

                    if (result == MessageBoxResult.Yes)
                    {
                        AppManager.Instance.RemoveApp(app.Id);
                        ShowStatus($"{app.Name} rimossa");
                        LoadApps();
                        _onAppsChanged?.Invoke();
                    }
                };

                actionsStack.Children.Add(removeBtn);
            }

            Grid.SetColumn(actionsStack, 2);
            grid.Children.Add(actionsStack);

            card.Child = grid;
            return card;
        }

        private void ShowStatus(string message)
        {
            StatusText.Text = message;
            var timer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(3)
            };
            timer.Tick += (s, e) =>
            {
                StatusText.Text = "";
                timer.Stop();
            };
            timer.Start();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
