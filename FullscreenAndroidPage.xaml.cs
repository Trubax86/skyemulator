using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace SKYEmulator
{
    public partial class FullscreenAndroidPage : UserControl
    {
        private readonly AndroidEmulatorManager androidManager;
        private readonly string packageName;
        private readonly string appName;
        private readonly MainWindow? mainWindow;
        private Process? scrcpyProcess;

        // Win32 API per embedare finestre
        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);

        [DllImport("user32.dll")]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        public FullscreenAndroidPage(AndroidEmulatorManager manager, string packageName, string appName)
        {
            InitializeComponent();
            
            this.androidManager = manager;
            this.packageName = packageName;
            this.appName = appName;
            this.mainWindow = Application.Current.MainWindow as MainWindow;
            
            TxtAppName.Text = $"Avvio {appName}...";
            
            // Avvia app dopo caricamento pagina
            Loaded += FullscreenAndroidPage_Loaded;
            Unloaded += FullscreenAndroidPage_Unloaded;
        }

        private async void FullscreenAndroidPage_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🚀 [Android Fullscreen] Avvio app: {appName} ({packageName})");
                
                // VERIFICA E INSTALLA SCRCPY SE NECESSARIO
                var scrcpyInstaller = new ScrcpyInstaller();
                if (!scrcpyInstaller.IsScrcpyInstalled())
                {
                    DebugWindow.AddDebugMessage("📱 [scrcpy] scrcpy non trovato, installazione automatica...");
                    TxtAppName.Text = "Installazione scrcpy...";
                    mainWindow?.ShowNotification("📱 Installazione scrcpy...", NotificationType.Loading);
                    
                    var installSuccess = await scrcpyInstaller.InstallScrcpy(
                        (percent, message) => {
                            Dispatcher.Invoke(() => {
                                TxtAppName.Text = $"{message} ({percent}%)";
                            });
                        }
                    );

                    if (!installSuccess)
                    {
                        DebugWindow.AddDebugMessage("❌ [scrcpy] Installazione fallita");
                        mainWindow?.ShowNotification("❌ Errore installazione scrcpy", NotificationType.Error);
                        await Task.Delay(2000);
                        ExitFullscreen();
                        return;
                    }

                    DebugWindow.AddDebugMessage("✅ [scrcpy] Installato con successo!");
                    TxtAppName.Text = $"Avvio {appName}...";
                }
                
                bool success = true;
                
                // Avvia l'app Android SOLO se packageName non è vuoto
                if (!string.IsNullOrEmpty(packageName))
                {
                    success = await androidManager.LaunchApp(packageName);
                    
                    if (success)
                    {
                        DebugWindow.AddDebugMessage($"✅ [Android Fullscreen] App avviata: {appName}");
                        
                        // Attendi 2 secondi per permettere all'app di avviarsi
                        await Task.Delay(2000);
                        
                        // Abilita modalità immersiva (schermo intero)
                        await androidManager.ExecuteAdbCommand("shell settings put global policy_control immersive.full=*");
                    }
                }
                else
                {
                    DebugWindow.AddDebugMessage("📱 [Android Fullscreen] Mostra schermo senza avviare app");
                }
                
                if (success)
                {
                    // Avvia scrcpy per mostrare lo schermo Android
                    await StartScrcpy();
                    
                    DebugWindow.AddDebugMessage($"🎬 [Android Fullscreen] Modalità immersiva attivata per {appName}");
                }
                else
                {
                    DebugWindow.AddDebugMessage($"❌ [Android Fullscreen] Errore avvio app: {appName}");
                    mainWindow?.ShowNotification($"❌ Errore avvio {appName}", NotificationType.Error);
                    
                    // Torna alla lista app dopo 2 secondi
                    await Task.Delay(2000);
                    ExitFullscreen();
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android Fullscreen] Eccezione: {ex.Message}");
                mainWindow?.ShowNotification("❌ Errore avvio app Android", NotificationType.Error);
                ExitFullscreen();
            }
        }

        private async Task StartScrcpy()
        {
            try
            {
                DebugWindow.AddDebugMessage("📱 [scrcpy] Avvio scrcpy...");

                // Percorso scrcpy
                var scrcpyPath = @"C:\SKYEmulator\scrcpy\scrcpy.exe";

                if (!System.IO.File.Exists(scrcpyPath))
                {
                    DebugWindow.AddDebugMessage("❌ [scrcpy] scrcpy.exe non trovato!");
                    mainWindow?.ShowNotification("❌ scrcpy non installato", NotificationType.Error);
                    return;
                }

                // Ottieni posizione e dimensioni finestra SKY Emulator
                int windowX = 0, windowY = 0, windowWidth = 1920, windowHeight = 1080;
                
                mainWindow?.Dispatcher.Invoke(() => {
                    windowX = (int)mainWindow.Left;
                    windowY = (int)mainWindow.Top;
                    windowWidth = (int)mainWindow.ActualWidth;
                    windowHeight = (int)mainWindow.ActualHeight;
                    
                    DebugWindow.AddDebugMessage($"📱 [scrcpy] Finestra SKY: X={windowX}, Y={windowY}, W={windowWidth}, H={windowHeight}");
                });

                // Ottieni device ID dall'AndroidEmulatorManager
                var deviceId = await androidManager.GetCurrentDeviceId();
                DebugWindow.AddDebugMessage($"📱 [scrcpy] Connessione a dispositivo: {deviceId}");

                // Avvia scrcpy POSIZIONATO SOPRA SKY Emulator
                scrcpyProcess = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = scrcpyPath,
                        Arguments = $"-s {deviceId} " +              // SPECIFICA DISPOSITIVO
                                  "--window-title=\"SKY Android\" " +
                                  "--always-on-top " +
                                  "--window-borderless " +
                                  $"--window-x={windowX} " +         // Posizione X
                                  $"--window-y={windowY} " +         // Posizione Y
                                  $"--window-width={windowWidth} " + // Larghezza
                                  $"--window-height={windowHeight} " + // Altezza
                                  "--max-fps=60 " +                 // 60 FPS
                                  "--video-codec=h264 " +           // Codec ottimizzato
                                  "--max-size=1920 " +              // Risoluzione massima 1920
                                  "--video-bit-rate=8M " +          // Bitrate video (scrcpy 2.4+)
                                  "--display-buffer=50 " +          // Buffer display
                                  "--render-driver=direct3d",       // Direct3D per Windows
                        UseShellExecute = false,                    // Cambiato per catturare output
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true,
                        WorkingDirectory = System.IO.Path.GetDirectoryName(scrcpyPath)
                    }
                };

                scrcpyProcess.Start();
                DebugWindow.AddDebugMessage($"✅ [scrcpy] Avviato (PID: {scrcpyProcess.Id})");
                
                // Cattura output per debug
                _ = Task.Run(async () => {
                    var output = await scrcpyProcess.StandardOutput.ReadToEndAsync();
                    if (!string.IsNullOrEmpty(output))
                        DebugWindow.AddDebugMessage($"📱 [scrcpy] Output: {output}");
                });
                
                _ = Task.Run(async () => {
                    var error = await scrcpyProcess.StandardError.ReadToEndAsync();
                    if (!string.IsNullOrEmpty(error))
                        DebugWindow.AddDebugMessage($"❌ [scrcpy] Error: {error}");
                });

                // Monitora quando scrcpy viene chiuso
                scrcpyProcess.EnableRaisingEvents = true;
                scrcpyProcess.Exited += (s, e) => {
                    DebugWindow.AddDebugMessage("🔙 [scrcpy] scrcpy chiuso dall'utente");
                    Dispatcher.Invoke(() => {
                        ExitFullscreen();
                    });
                };

                // Attendi che la finestra scrcpy sia creata
                await Task.Delay(2000);

                // Nascondi loading
                LoadingPanel.Visibility = Visibility.Collapsed;

                DebugWindow.AddDebugMessage("✅ [scrcpy] Schermo Android visibile!");
                mainWindow?.ShowNotification($"✅ {appName} in esecuzione! Premi ESC per uscire", NotificationType.Success);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [scrcpy] Errore: {ex.Message}");
                mainWindow?.ShowNotification("❌ Errore avvio scrcpy", NotificationType.Error);
                
                // Ripristina finestra principale
                mainWindow?.Dispatcher.Invoke(() => {
                    mainWindow.WindowState = WindowState.Maximized;
                });
            }
        }

        private void FullscreenAndroidPage_Unloaded(object sender, RoutedEventArgs e)
        {
            // Chiudi scrcpy quando si esce
            StopScrcpy();
        }

        private void StopScrcpy()
        {
            try
            {
                if (scrcpyProcess != null && !scrcpyProcess.HasExited)
                {
                    DebugWindow.AddDebugMessage("🛑 [scrcpy] Chiusura scrcpy...");
                    scrcpyProcess.Kill();
                    scrcpyProcess.Dispose();
                    scrcpyProcess = null;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [scrcpy] Errore chiusura: {ex.Message}");
            }
        }

        private void BtnExit_Click(object sender, RoutedEventArgs e)
        {
            ExitFullscreen();
        }

        private void ExitFullscreen()
        {
            try
            {
                DebugWindow.AddDebugMessage($"🔙 [Android Fullscreen] Uscita da {appName}");
                
                // Chiudi scrcpy (ripristina anche la finestra)
                StopScrcpy();
                
                // Torna alla pagina Android Apps (MainWindow gestirà la rimozione)
                mainWindow?.ShowAndroidAppsPage();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android Fullscreen] Errore uscita: {ex.Message}");
            }
        }
    }
}
