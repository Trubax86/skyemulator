using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SKYEmulator
{
    public partial class AndroidDeviceSelectorDialog : Window
    {
        private const string ADB_PATH = @"C:\SKYEmulator\AndroidSDK\platform-tools\adb.exe";
        
        public string? SelectedDeviceId { get; private set; }
        public bool IsEmulator { get; private set; }

        public AndroidDeviceSelectorDialog()
        {
            InitializeComponent();
            Loaded += AndroidDeviceSelectorDialog_Loaded;
        }

        private async void AndroidDeviceSelectorDialog_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadDevices();
        }

        private async Task LoadDevices()
        {
            try
            {
                LoadingPanel.Visibility = Visibility.Visible;
                NoDevicesPanel.Visibility = Visibility.Collapsed;
                DevicesList.Children.Clear();
                DevicesList.Visibility = Visibility.Collapsed;

                DebugWindow.AddDebugMessage("🔍 [Device Selector] Ricerca dispositivi Android...");

                // Ottieni lista dispositivi da ADB
                var devices = await GetAdbDevices();

                LoadingPanel.Visibility = Visibility.Collapsed;

                if (devices.Count == 0)
                {
                    NoDevicesPanel.Visibility = Visibility.Visible;
                    DebugWindow.AddDebugMessage("❌ [Device Selector] Nessun dispositivo trovato");
                }
                else
                {
                    DevicesList.Visibility = Visibility.Visible;
                    
                    foreach (var device in devices)
                    {
                        var deviceCard = CreateDeviceCard(device);
                        DevicesList.Children.Add(deviceCard);
                    }

                    DebugWindow.AddDebugMessage($"✅ [Device Selector] Trovati {devices.Count} dispositivi");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Device Selector] Errore: {ex.Message}");
                LoadingPanel.Visibility = Visibility.Collapsed;
                NoDevicesPanel.Visibility = Visibility.Visible;
            }
        }

        private async Task<List<AndroidDevice>> GetAdbDevices()
        {
            var devices = new List<AndroidDevice>();

            try
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = ADB_PATH,
                        Arguments = "devices -l",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                var output = await process.StandardOutput.ReadToEndAsync();
                await process.WaitForExitAsync();

                var lines = output.Split('\n');
                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line) || line.Contains("List of devices"))
                        continue;

                    var parts = line.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2 && parts[1] == "device")
                    {
                        var deviceId = parts[0];
                        var isEmulator = deviceId.StartsWith("emulator-");
                        
                        // Ottieni info dispositivo
                        var model = await GetDeviceProperty(deviceId, "ro.product.model");
                        var manufacturer = await GetDeviceProperty(deviceId, "ro.product.manufacturer");
                        var androidVersion = await GetDeviceProperty(deviceId, "ro.build.version.release");

                        devices.Add(new AndroidDevice
                        {
                            DeviceId = deviceId,
                            IsEmulator = isEmulator,
                            Model = model,
                            Manufacturer = manufacturer,
                            AndroidVersion = androidVersion
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Device Selector] Errore ADB: {ex.Message}");
            }

            return devices;
        }

        private async Task<string> GetDeviceProperty(string deviceId, string property)
        {
            try
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = ADB_PATH,
                        Arguments = $"-s {deviceId} shell getprop {property}",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                var output = await process.StandardOutput.ReadToEndAsync();
                await process.WaitForExitAsync();

                return output.Trim();
            }
            catch
            {
                return "Unknown";
            }
        }

        private Border CreateDeviceCard(AndroidDevice device)
        {
            var card = new Border
            {
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF2A2A2A")),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(20),
                Margin = new Thickness(0, 0, 0, 15),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Icona
            var icon = new TextBlock
            {
                Text = device.IsEmulator ? "💻" : "📱",
                FontSize = 48,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Grid.SetColumn(icon, 0);
            grid.Children.Add(icon);

            // Info
            var infoStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(20, 0, 0, 0)
            };

            var titleText = new TextBlock
            {
                Text = device.IsEmulator ? "🖥️ Emulatore Android" : $"📱 {device.Manufacturer} {device.Model}",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White
            };
            infoStack.Children.Add(titleText);

            var detailsText = new TextBlock
            {
                Text = $"Android {device.AndroidVersion} • {device.DeviceId}",
                FontSize = 14,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFAAAAAA")),
                Margin = new Thickness(0, 5, 0, 0)
            };
            infoStack.Children.Add(detailsText);

            var typeText = new TextBlock
            {
                Text = device.IsEmulator ? "⚡ Velocità: Media | 📡 Connessione: Locale" : "⚡ Velocità: Alta | 📡 Connessione: USB",
                FontSize = 12,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF1E88E5")),
                Margin = new Thickness(0, 5, 0, 0)
            };
            infoStack.Children.Add(typeText);

            Grid.SetColumn(infoStack, 1);
            grid.Children.Add(infoStack);

            // Pulsante Seleziona
            var selectBtn = new Button
            {
                Content = "✅ Seleziona",
                Width = 120,
                Height = 40,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF1E88E5")),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            selectBtn.Click += (s, e) => SelectDevice(device);
            Grid.SetColumn(selectBtn, 2);
            grid.Children.Add(selectBtn);

            card.Child = grid;

            // Hover effect
            card.MouseEnter += (s, e) => {
                card.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF333333"));
            };
            card.MouseLeave += (s, e) => {
                card.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF2A2A2A"));
            };

            return card;
        }

        private void SelectDevice(AndroidDevice device)
        {
            SelectedDeviceId = device.DeviceId;
            IsEmulator = device.IsEmulator;
            
            DebugWindow.AddDebugMessage($"✅ [Device Selector] Selezionato: {device.DeviceId} (Emulator: {device.IsEmulator})");
            
            DialogResult = true;
            Close();
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadDevices();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }

    public class AndroidDevice
    {
        public string DeviceId { get; set; } = "";
        public bool IsEmulator { get; set; }
        public string Model { get; set; } = "Unknown";
        public string Manufacturer { get; set; } = "Unknown";
        public string AndroidVersion { get; set; } = "Unknown";
    }
}
