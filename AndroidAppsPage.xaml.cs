using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace SKYEmulator
{
    public partial class AndroidAppsPage : UserControl
    {
        private AndroidEmulatorManager androidManager;
        private MainWindow mainWindow;
        private IntPtr emulatorWindowHandle = IntPtr.Zero;
        
        // Win32 API per embedare finestre
        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);
        
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);
        
        [DllImport("user32.dll")]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
        
        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc enumProc, IntPtr lParam);
        
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        
        [DllImport("user32.dll")]
        private static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder text, int count);
        
        [DllImport("user32.dll")]
        private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder text, int count);
        
        [DllImport("user32.dll")]
        private static extern long SetWindowLong(IntPtr hWnd, int nIndex, long dwNewLong);
        
        [DllImport("user32.dll")]
        private static extern long GetWindowLong(IntPtr hWnd, int nIndex);
        
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        
        private const int GWL_STYLE = -16;
        private const int SW_HIDE = 0;
        private const int SW_MINIMIZE = 6;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_FRAMECHANGED = 0x0020;
        private const long WS_CAPTION = 0x00C00000L;
        private const long WS_THICKFRAME = 0x00040000L;
        private const long WS_MINIMIZE = 0x20000000L;
        private const long WS_MAXIMIZE = 0x01000000L;
        private const long WS_SYSMENU = 0x00080000L;
        
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        // 📱 APP ANDROID PREDEFINITE
        private readonly Dictionary<string, AndroidAppInfo> androidApps = new()
        {
            { "Netflix", new AndroidAppInfo 
                { 
                    Name = "Netflix", 
                    PackageName = "com.netflix.mediaclient", 
                    Icon = "🎬",
                    Color = "#FFE50914",
                    Description = "Film e Serie TV in streaming",
                    WebUrl = "https://www.netflix.com"  // BROWSER FALLBACK per DRM
                } 
            },
            { "Prime Video", new AndroidAppInfo 
                { 
                    Name = "Prime Video", 
                    PackageName = "com.amazon.avod.thirdpartyclient", 
                    Icon = "📺",
                    Color = "#FF00A8E1",
                    Description = "Amazon Prime Video"
                } 
            },
            { "Disney+", new AndroidAppInfo 
                { 
                    Name = "Disney+", 
                    PackageName = "com.disney.disneyplus", 
                    Icon = "✨",
                    Color = "#FF113CCF",
                    Description = "Disney, Pixar, Marvel, Star Wars"
                } 
            },
            { "YouTube", new AndroidAppInfo 
                { 
                    Name = "YouTube", 
                    PackageName = "com.google.android.youtube", 
                    Icon = "▶️",
                    Color = "#FFFF0000",
                    Description = "Video e streaming live"
                } 
            },
            { "Spotify", new AndroidAppInfo 
                { 
                    Name = "Spotify", 
                    PackageName = "com.spotify.music", 
                    Icon = "🎵",
                    Color = "#FF1DB954",
                    Description = "Musica e podcast"
                } 
            },
            { "Twitch", new AndroidAppInfo 
                { 
                    Name = "Twitch", 
                    PackageName = "tv.twitch.android.app", 
                    Icon = "🎮",
                    Color = "#FF9146FF",
                    Description = "Live streaming gaming"
                } 
            }
        };

        public AndroidAppsPage(MainWindow window)
        {
            InitializeComponent();
            mainWindow = window;
            androidManager = new AndroidEmulatorManager();
            InitializeAndroidApps();
        }

        // 🔧 ACCESSO PUBBLICO ALL'EMULATOR MANAGER
        public AndroidEmulatorManager GetEmulatorManager()
        {
            return androidManager;
        }

        private async void InitializeAndroidApps()
        {
            try
            {
                DebugWindow.AddDebugMessage("🤖 [Android] Inizializzazione pagina Android Apps...");

                // Verifica se Android SDK è installato
                var installer = new AndroidSDKInstaller();
                
                if (!installer.IsSDKInstalled())
                {
                    TxtAndroidStatus.Text = "❌ Android SDK non installato";
                    TxtAndroidStatus.Foreground = new SolidColorBrush(Colors.Red);
                    
                    var result = MessageBox.Show(
                        "Android SDK non è installato!\n\n" +
                        "Vuoi installarlo ora?\n\n" +
                        "L'installazione richiede circa 3.5 GB di spazio e 10-15 minuti.",
                        "Android SDK Required",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question
                    );
                    
                    if (result == MessageBoxResult.Yes)
                    {
                        var dialog = new AndroidSetupDialog
                        {
                            Owner = Window.GetWindow(this)
                        };
                        
                        var dialogResult = dialog.ShowDialog();
                        
                        if (dialogResult == true && dialog.InstallationSuccessful)
                        {
                            // Riprova inizializzazione dopo installazione
                            InitializeAndroidApps();
                        }
                    }
                    return;
                }

                // MOSTRA DEVICE SELECTOR
                var deviceSelector = new AndroidDeviceSelectorDialog
                {
                    Owner = Window.GetWindow(this)
                };
                
                var selectorResult = deviceSelector.ShowDialog();
                
                if (selectorResult != true || string.IsNullOrEmpty(deviceSelector.SelectedDeviceId))
                {
                    TxtAndroidStatus.Text = "❌ Nessun dispositivo selezionato";
                    TxtAndroidStatus.Foreground = new SolidColorBrush(Colors.Red);
                    return;
                }

                // Salva device selezionato
                var selectedDeviceId = deviceSelector.SelectedDeviceId;
                var isEmulator = deviceSelector.IsEmulator;
                
                DebugWindow.AddDebugMessage($"📱 [Android] Dispositivo selezionato: {selectedDeviceId} (Emulator: {isEmulator})");

                bool started = false;
                
                if (isEmulator)
                {
                    // Avvia emulatore Android
                    TxtAndroidStatus.Text = "⏳ Avvio emulatore Android...";
                    TxtAndroidStatus.Foreground = new SolidColorBrush(Colors.Yellow);
                    
                    // Imposta device ID per emulatore (default: emulator-5554)
                    androidManager.SetDeviceId(selectedDeviceId);
                    
                    started = await androidManager.StartEmulator();
                }
                else
                {
                    // Dispositivo reale già connesso
                    TxtAndroidStatus.Text = $"📱 Connesso a {selectedDeviceId}";
                    TxtAndroidStatus.Foreground = new SolidColorBrush(Colors.Green);
                    started = true;
                    
                    // Imposta device ID per AndroidEmulatorManager
                    androidManager.SetDeviceId(selectedDeviceId);
                }
                
                if (started)
                {
                    if (isEmulator)
                    {
                        var emulatorInfo = await androidManager.GetEmulatorInfo();
                        TxtAndroidStatus.Text = $"✅ Emulatore - {emulatorInfo.Replace("\n", " | ")}";
                        DebugWindow.AddDebugMessage("💡 [Android] Emulatore headless pronto - usa le app dalla lista!");
                    }
                    else
                    {
                        TxtAndroidStatus.Text = $"✅ Dispositivo Reale - {selectedDeviceId}";
                        DebugWindow.AddDebugMessage($"💡 [Android] Dispositivo reale connesso: {selectedDeviceId}");
                    }
                    
                    TxtAndroidStatus.Foreground = new SolidColorBrush(Colors.LightGreen);
                    mainWindow?.ShowNotification("✅ Android pronto!", NotificationType.Success);
                    
                    await LoadAndroidApps();
                }
                else
                {
                    TxtAndroidStatus.Text = "❌ Errore avvio emulatore";
                    TxtAndroidStatus.Foreground = new SolidColorBrush(Colors.Red);
                    
                    MessageBox.Show(
                        "Impossibile avviare l'emulatore Android!\n\n" +
                        "Possibili cause:\n" +
                        "• Android SDK non installato correttamente\n" +
                        "• Emulatore non trovato\n" +
                        "• RAM insufficiente (minimo 8GB)\n\n" +
                        "Controlla DebugWindow per dettagli specifici.\n\n" +
                        "Se Android Studio funziona, l'emulatore dovrebbe funzionare anche qui.",
                        "Errore Emulatore",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error
                    );
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore inizializzazione: {ex.Message}");
                TxtAndroidStatus.Text = "❌ Errore inizializzazione";
                TxtAndroidStatus.Foreground = new SolidColorBrush(Colors.Red);
            }
        }

        private async System.Threading.Tasks.Task LoadAndroidApps()
        {
            try
            {
                AndroidAppsGrid.Children.Clear();

                // DEBUG: Verifica device ID corrente
                var currentDeviceId = await androidManager.GetCurrentDeviceId();
                DebugWindow.AddDebugMessage($"🔍 [Android] Caricamento app da dispositivo: {currentDeviceId}");

                // Ottieni app installate dal dispositivo
                var installedPackages = await androidManager.GetInstalledApps();
                
                DebugWindow.AddDebugMessage($"📱 [Android] Trovati {installedPackages.Length} package installati");

                // Filtra solo app utente (escludi system apps)
                var userApps = installedPackages.Where(pkg => 
                    !pkg.StartsWith("com.android.") &&
                    !pkg.StartsWith("com.google.android.") &&
                    !pkg.StartsWith("android.") &&
                    pkg.Contains(".")
                ).ToList();

                DebugWindow.AddDebugMessage($"📱 [Android] {userApps.Count} app utente trovate");

                // Mostra prima le app popolari predefinite
                foreach (var app in androidApps.Values)
                {
                    var isInstalled = installedPackages.Contains(app.PackageName);
                    var card = CreateAndroidAppCard(app, isInstalled);
                    AndroidAppsGrid.Children.Add(card);
                }

                // Poi mostra le altre app installate sul dispositivo
                foreach (var packageName in userApps)
                {
                    // Salta se già mostrata nelle app predefinite
                    if (androidApps.Values.Any(a => a.PackageName == packageName))
                        continue;

                    // Crea card generica per app non predefinite
                    var genericApp = new AndroidAppInfo
                    {
                        Name = packageName.Split('.').Last(),
                        PackageName = packageName,
                        Icon = "📱",
                        Color = "#FF1E88E5",
                        Description = packageName
                    };

                    var card = CreateAndroidAppCard(genericApp, true);
                    AndroidAppsGrid.Children.Add(card);
                }

                DebugWindow.AddDebugMessage($"✅ [Android] Lista completa caricata");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore caricamento app: {ex.Message}");
            }
        }

        private Border CreateAndroidAppCard(AndroidAppInfo app, bool isInstalled)
        {
            var card = new Border
            {
                Width = 250,
                Height = 300,
                Background = new SolidColorBrush(Color.FromRgb(26, 26, 26)),
                CornerRadius = new CornerRadius(15),
                Margin = new Thickness(15),
                Cursor = System.Windows.Input.Cursors.Hand,
                BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(app.Color)),
                BorderThickness = new Thickness(2)
            };

            var stack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(20)
            };

            // Icona
            var icon = new TextBlock
            {
                Text = app.Icon,
                FontSize = 72,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 20)
            };
            stack.Children.Add(icon);

            // Nome app
            var title = new TextBlock
            {
                Text = app.Name,
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10),
                TextAlignment = TextAlignment.Center
            };
            stack.Children.Add(title);

            // Descrizione
            var description = new TextBlock
            {
                Text = app.Description,
                FontSize = 14,
                Foreground = new SolidColorBrush(Color.FromRgb(180, 180, 180)),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 15)
            };
            stack.Children.Add(description);

            // Status
            var statusBorder = new Border
            {
                Background = new SolidColorBrush(isInstalled ? Color.FromRgb(34, 168, 83) : Color.FromRgb(102, 102, 102)),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(15, 8, 15, 8)
            };

            var status = new TextBlock
            {
                Text = isInstalled ? "✅ Installata" : "⬇️ Non installata",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            statusBorder.Child = status;
            stack.Children.Add(statusBorder);

            card.Child = stack;

            // Hover effects
            card.MouseEnter += (s, e) =>
            {
                card.Background = new SolidColorBrush(Color.FromRgb(40, 40, 40));
            };

            card.MouseLeave += (s, e) =>
            {
                card.Background = new SolidColorBrush(Color.FromRgb(26, 26, 26));
            };

            // Click handler - Avvia app a SCHERMO INTERO
            card.MouseLeftButtonUp += async (s, e) =>
            {
                if (isInstalled)
                {
                    DebugWindow.AddDebugMessage($"🚀 [Android] Click su {app.Name}, apertura fullscreen...");
                    
                    // Mostra la pagina fullscreen Android che gestirà l'avvio
                    mainWindow?.ShowFullscreenAndroid(app.PackageName, app.Name);
                }
                else
                {
                    var result = MessageBox.Show(
                        $"{app.Name} non è installata.\n\n" +
                        $"Vuoi aprire il Play Store per installarla?",
                        "App non installata",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question
                    );

                    if (result == MessageBoxResult.Yes)
                    {
                        await androidManager.LaunchApp("com.android.vending");
                    }
                }
            };

            return card;
        }

        private async void BtnPlayStore_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                mainWindow?.ShowNotification("📱 Apertura Play Store...", NotificationType.Loading);
                var success = await androidManager.LaunchApp("com.android.vending");
                
                if (!success)
                {
                    MessageBox.Show(
                        "Play Store non trovato!\n\n" +
                        "Potrebbe essere necessario attendere che l'emulatore sia completamente avviato.\n" +
                        "Il Play Store è integrato nell'emulatore Android.",
                        "Play Store non disponibile",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore Play Store: {ex.Message}");
                mainWindow?.ShowNotification("❌ Errore apertura Play Store", NotificationType.Error);
            }
        }

        private async void BtnInstallAPK_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var openFileDialog = new OpenFileDialog
                {
                    Filter = "Android APK|*.apk",
                    Title = "Seleziona APK da installare"
                };

                if (openFileDialog.ShowDialog() == true)
                {
                    mainWindow?.ShowNotification("📦 Installazione APK...", NotificationType.Loading);
                    
                    var success = await androidManager.InstallAPK(openFileDialog.FileName);
                    
                    if (success)
                    {
                        mainWindow?.ShowNotification("✅ APK installato con successo!", NotificationType.Success);
                        await LoadAndroidApps(); // Ricarica lista
                    }
                    else
                    {
                        mainWindow?.ShowNotification("❌ Errore installazione APK", NotificationType.Error);
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore installazione APK: {ex.Message}");
                mainWindow?.ShowNotification("❌ Errore installazione APK", NotificationType.Error);
            }
        }

        private void BtnShowScreen_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                DebugWindow.AddDebugMessage("📱 [Android] Mostra schermo dispositivo");
                
                // Mostra schermo senza avviare app specifica
                mainWindow?.ShowFullscreenAndroid("", "Schermo Android");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore mostra schermo: {ex.Message}");
                mainWindow?.ShowNotification("❌ Errore visualizzazione schermo", NotificationType.Error);
            }
        }

        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var settingsDialog = new AndroidSettingsDialog();
                settingsDialog.Owner = Window.GetWindow(this);
                settingsDialog.ShowDialog();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore apertura impostazioni: {ex.Message}");
                mainWindow?.ShowNotification("❌ Errore apertura impostazioni", NotificationType.Error);
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            mainWindow?.ShowNotification("🔄 Aggiornamento lista app...", NotificationType.Loading);
            await LoadAndroidApps();
            mainWindow?.ShowNotification("✅ Lista aggiornata!", NotificationType.Success);
        }
    }

    // 📱 CLASSE INFO APP ANDROID
    public class AndroidAppInfo
    {
        public string Name { get; set; } = "";
        public string PackageName { get; set; } = "";
        public string Icon { get; set; } = "";
        public string Color { get; set; } = "";
        public string Description { get; set; } = "";
        public string? WebUrl { get; set; }  // URL browser per DRM bypass
    }
}
