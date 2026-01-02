using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace SKYEmulator
{
    /// <summary>
    /// 🤖 Android Emulator Manager - Emulatore Android Integrato
    /// Gestisce Android SDK Emulator direttamente in SKY Emulator
    /// </summary>
    public class AndroidEmulatorManager
    {
        private const string ANDROID_SDK_PATH = @"C:\SKYEmulator\AndroidSDK";
        private const string EMULATOR_PATH = @"C:\SKYEmulator\AndroidSDK\emulator\emulator.exe";
        private const string AVD_NAME = "SKYEmulator_Android";
        private const string ADB_PATH = @"C:\SKYEmulator\AndroidSDK\platform-tools\adb.exe";
        private string deviceId = "emulator-5554"; // ID dispositivo (emulatore o reale)
        
        private Process? emulatorProcess;
        private bool isRunning = false;
        
        // 📱 IMPOSTA DEVICE ID (per dispositivi reali USB)
        public void SetDeviceId(string newDeviceId)
        {
            deviceId = newDeviceId;
            DebugWindow.AddDebugMessage($"📱 [Android] Device ID impostato: {deviceId}");
        }
        
        // 📱 OTTIENI DEVICE ID CORRENTE
        public async Task<string> GetCurrentDeviceId()
        {
            return await Task.FromResult(deviceId);
        }
        
        // Proprietà pubblica per ottenere il PID dell'emulatore
        public int EmulatorProcessId => emulatorProcess?.Id ?? 0;

        // 🚀 AVVIA EMULATORE ANDROID
        public async Task<bool> StartEmulator()
        {
            try
            {
                DebugWindow.AddDebugMessage("🚀 [Android] Avvio emulatore...");

                // Verifica che l'emulatore esista
                if (!File.Exists(EMULATOR_PATH))
                {
                    DebugWindow.AddDebugMessage("❌ [Android] Emulatore non trovato");
                    DebugWindow.AddDebugMessage($"💡 [Android] Installa Android SDK in: {ANDROID_SDK_PATH}");
                    return false;
                }
                
                // Avvia ADB server
                DebugWindow.AddDebugMessage("🔧 [Android] Avvio ADB server...");
                await RunAdbCommand("start-server");
                await Task.Delay(2000); // Attendi che ADB si avvii

                // Imposta variabili ambiente di sistema temporaneamente
                Environment.SetEnvironmentVariable("ANDROID_HOME", ANDROID_SDK_PATH, EnvironmentVariableTarget.Process);
                Environment.SetEnvironmentVariable("ANDROID_SDK_ROOT", ANDROID_SDK_PATH, EnvironmentVariableTarget.Process);
                
                // Carica impostazioni utente
                var settings = AndroidSettingsDialog.LoadEmulatorSettings();
                DebugWindow.AddDebugMessage($"⚙️ [Android] Impostazioni: RAM={settings.RAM}MB, Cores={settings.Cores}, GPU={settings.GPU}");

                // Avvia emulatore HEADLESS (senza finestra, solo per scrcpy)
                emulatorProcess = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = EMULATOR_PATH,
                        Arguments = $"-avd {AVD_NAME} " +
                                  "-no-window " +                    // HEADLESS - nessuna finestra
                                  $"-gpu {settings.GPU} " +          // GPU dalle impostazioni
                                  "-accel auto " +                   // Accelerazione automatica
                                  "-no-snapshot-load " +             // No snapshot per avvio veloce
                                  "-no-boot-anim " +                 // No animazione boot
                                  $"-memory {settings.RAM} " +       // RAM dalle impostazioni
                                  $"-cores {settings.Cores}",        // CPU cores dalle impostazioni
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = false,
                        RedirectStandardError = false,
                        WorkingDirectory = Path.GetDirectoryName(EMULATOR_PATH)
                    }
                };

                emulatorProcess.Start();
                isRunning = true;

                DebugWindow.AddDebugMessage($"✅ [Android] Emulatore avviato in modalità headless (PID: {emulatorProcess.Id})");

                // Attendi che l'emulatore sia pronto
                await WaitForEmulatorReady();

                return true;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore avvio: {ex.Message}");
                return false;
            }
        }

        // ⏳ ATTENDI CHE L'EMULATORE SIA PRONTO
        private async Task WaitForEmulatorReady()
        {
            DebugWindow.AddDebugMessage("⏳ [Android] Attesa connessione ADB...");

            // FASE 1: Attendi che ADB veda il dispositivo (max 30 secondi)
            bool deviceFound = false;
            for (int i = 0; i < 30; i++)
            {
                await Task.Delay(1000);
                
                var devices = await RunAdbCommand("devices");
                DebugWindow.AddDebugMessage($"[Android] ADB devices output: {devices}");
                
                if (devices.Contains("emulator-") && devices.Contains("device"))
                {
                    DebugWindow.AddDebugMessage("✅ [Android] Dispositivo rilevato da ADB!");
                    deviceFound = true;
                    break;
                }
            }

            if (!deviceFound)
            {
                DebugWindow.AddDebugMessage("⚠️ [Android] Timeout: ADB non vede il dispositivo");
                DebugWindow.AddDebugMessage("💡 [Android] Prova: adb kill-server && adb start-server");
                return;
            }

            // FASE 2: Attendi boot completo (max 60 secondi)
            DebugWindow.AddDebugMessage("⏳ [Android] Attesa boot completo...");
            for (int i = 0; i < 60; i++)
            {
                await Task.Delay(1000);

                var result = await RunAdbCommand("shell getprop sys.boot_completed");
                if (result.Contains("1"))
                {
                    DebugWindow.AddDebugMessage("✅ [Android] Emulatore pronto!");
                    
                    // Verifica Play Store
                    await Task.Delay(2000);
                    var packages = await RunAdbCommand("shell pm list packages");
                    if (packages.Contains("com.android.vending"))
                    {
                        DebugWindow.AddDebugMessage("✅ [Android] Play Store trovato!");
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage("⚠️ [Android] Play Store non trovato nell'AVD");
                    }
                    
                    return;
                }
            }

            DebugWindow.AddDebugMessage("⚠️ [Android] Timeout boot emulatore");
        }

        // 🛑 FERMA EMULATORE
        public void StopEmulator()
        {
            try
            {
                if (emulatorProcess != null && !emulatorProcess.HasExited)
                {
                    DebugWindow.AddDebugMessage("🛑 [Android] Chiusura emulatore...");
                    emulatorProcess.Kill();
                    emulatorProcess.Dispose();
                    isRunning = false;
                    DebugWindow.AddDebugMessage("✅ [Android] Emulatore chiuso");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore chiusura: {ex.Message}");
            }
        }

        // 📦 INSTALLA APK
        public async Task<bool> InstallAPK(string apkPath)
        {
            try
            {
                if (!File.Exists(apkPath))
                {
                    DebugWindow.AddDebugMessage($"❌ [Android] APK non trovato: {apkPath}");
                    return false;
                }

                DebugWindow.AddDebugMessage($"📦 [Android] Installazione APK: {Path.GetFileName(apkPath)}");

                var result = await RunAdbCommand($"install \"{apkPath}\"");

                if (result.Contains("Success"))
                {
                    DebugWindow.AddDebugMessage("✅ [Android] APK installato con successo");
                    return true;
                }
                else
                {
                    DebugWindow.AddDebugMessage($"❌ [Android] Installazione fallita: {result}");
                    return false;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore installazione: {ex.Message}");
                return false;
            }
        }

        // 🚀 LANCIA APP
        public async Task<bool> LaunchApp(string packageName)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🚀 [Android] Lancio app: {packageName}");

                // Usa am start invece di monkey per lanciare l'app
                var result = await RunAdbCommand($"shell am start -n {packageName}/.MainActivity");
                
                // Se MainActivity non esiste, prova con il launcher activity
                if (result.Contains("Error") || result.Contains("does not exist"))
                {
                    DebugWindow.AddDebugMessage($"💡 [Android] MainActivity non trovata, cerco launcher activity...");
                    
                    // Ottieni il launcher activity
                    var launcherResult = await RunAdbCommand($"shell cmd package resolve-activity --brief {packageName} | tail -n 1");
                    
                    if (!string.IsNullOrEmpty(launcherResult) && launcherResult.Contains("/"))
                    {
                        var activity = launcherResult.Trim();
                        DebugWindow.AddDebugMessage($"💡 [Android] Trovata activity: {activity}");
                        result = await RunAdbCommand($"shell am start -n {activity}");
                    }
                    else
                    {
                        // Fallback: usa monkey come ultima risorsa
                        DebugWindow.AddDebugMessage($"💡 [Android] Uso monkey come fallback...");
                        result = await RunAdbCommand($"shell monkey -p {packageName} 1");
                    }
                }

                if (result.Contains("Starting") || result.Contains("Events injected") || !result.Contains("Error"))
                {
                    DebugWindow.AddDebugMessage("✅ [Android] App lanciata");
                    return true;
                }
                else
                {
                    DebugWindow.AddDebugMessage($"❌ [Android] Lancio fallito: {result}");
                    return false;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore lancio: {ex.Message}");
                return false;
            }
        }

        // 📱 OTTIENI LISTA APP INSTALLATE
        public async Task<string[]> GetInstalledApps()
        {
            try
            {
                DebugWindow.AddDebugMessage($"📱 [Android] Esecuzione: adb -s {deviceId} shell pm list packages -3");
                var result = await RunAdbCommand("shell pm list packages -3");
                
                DebugWindow.AddDebugMessage($"📱 [Android] Risultato ADB ({result.Length} caratteri): {result.Substring(0, Math.Min(200, result.Length))}...");
                
                var lines = result.Split('\n');
                var packages = new System.Collections.Generic.List<string>();

                foreach (var line in lines)
                {
                    if (line.StartsWith("package:"))
                    {
                        packages.Add(line.Replace("package:", "").Trim());
                    }
                }

                DebugWindow.AddDebugMessage($"📱 [Android] Trovati {packages.Count} package");
                return packages.ToArray();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore lista app: {ex.Message}");
                return new string[0];
            }
        }

        // 🖼️ CATTURA SCREENSHOT
        public async Task<string> CaptureScreenshot()
        {
            try
            {
                var screenshotPath = Path.Combine(Path.GetTempPath(), $"android_screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png");

                await RunAdbCommand($"shell screencap -p /sdcard/screenshot.png");
                await RunAdbCommand($"pull /sdcard/screenshot.png \"{screenshotPath}\"");
                await RunAdbCommand("shell rm /sdcard/screenshot.png");

                return screenshotPath;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore screenshot: {ex.Message}");
                return null;
            }
        }

        // 🎮 INVIA INPUT TOUCH
        public async Task SendTouchInput(int x, int y)
        {
            try
            {
                await RunAdbCommand($"shell input tap {x} {y}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore touch: {ex.Message}");
            }
        }

        // ⌨️ INVIA TESTO
        public async Task SendText(string text)
        {
            try
            {
                var escapedText = text.Replace(" ", "%s");
                await RunAdbCommand($"shell input text {escapedText}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore testo: {ex.Message}");
            }
        }

        // 🔙 PULSANTE BACK
        public async Task SendBackButton()
        {
            await RunAdbCommand("shell input keyevent 4");
        }

        // 🏠 PULSANTE HOME
        public async Task SendHomeButton()
        {
            await RunAdbCommand("shell input keyevent 3");
        }

        // 📋 PULSANTE MENU
        public async Task SendMenuButton()
        {
            await RunAdbCommand("shell input keyevent 82");
        }

        // 🔧 ESEGUI COMANDO ADB (pubblico per FullscreenAndroidPage)
        public async Task<string> ExecuteAdbCommand(string arguments)
        {
            return await RunAdbCommand(arguments);
        }

        // 🪟 MOSTRA FINESTRA EMULATORE
        public void ShowEmulatorWindow()
        {
            try
            {
                if (emulatorProcess != null && !emulatorProcess.HasExited)
                {
                    // Trova la finestra dell'emulatore e portala in primo piano
                    var handle = emulatorProcess.MainWindowHandle;
                    if (handle != IntPtr.Zero)
                    {
                        ShowWindow(handle, 9); // SW_RESTORE = 9
                        SetForegroundWindow(handle);
                        DebugWindow.AddDebugMessage("🪟 [Android] Finestra emulatore mostrata");
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage("⚠️ [Android] Handle finestra emulatore non trovato");
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore mostra finestra: {ex.Message}");
            }
        }

        // 🪟 NASCONDI FINESTRA EMULATORE
        public void HideEmulatorWindow()
        {
            try
            {
                if (emulatorProcess != null && !emulatorProcess.HasExited)
                {
                    var handle = emulatorProcess.MainWindowHandle;
                    if (handle != IntPtr.Zero)
                    {
                        ShowWindow(handle, 6); // SW_MINIMIZE = 6
                        DebugWindow.AddDebugMessage("🪟 [Android] Finestra emulatore nascosta");
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore nascondi finestra: {ex.Message}");
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        // 🔧 ESEGUI COMANDO ADB (privato interno)
        private async Task<string> RunAdbCommand(string arguments)
        {
            try
            {
                // Aggiungi -s deviceId per specificare quale dispositivo usare
                // (tranne per comandi globali come start-server e devices)
                if (!arguments.StartsWith("start-server") && 
                    !arguments.StartsWith("devices") && 
                    !arguments.StartsWith("kill-server"))
                {
                    arguments = $"-s {deviceId} {arguments}";
                }

                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = ADB_PATH,
                        Arguments = arguments,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                var output = await process.StandardOutput.ReadToEndAsync();
                var error = await process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync();

                if (!string.IsNullOrEmpty(error))
                {
                    DebugWindow.AddDebugMessage($"⚠️ [ADB] Errore stderr: {error}");
                }

                return output;
            }
            catch (Exception ex)
            {
                return $"Error: {ex.Message}";
            }
        }

        // ✅ VERIFICA SE EMULATORE È IN ESECUZIONE
        public bool IsRunning()
        {
            return isRunning && emulatorProcess != null && !emulatorProcess.HasExited;
        }

        // 📊 OTTIENI INFO EMULATORE
        public async Task<string> GetEmulatorInfo()
        {
            try
            {
                var model = await RunAdbCommand("shell getprop ro.product.model");
                var version = await RunAdbCommand("shell getprop ro.build.version.release");
                var api = await RunAdbCommand("shell getprop ro.build.version.sdk");

                return $"Model: {model.Trim()}\nAndroid: {version.Trim()}\nAPI: {api.Trim()}";
            }
            catch
            {
                return "Info non disponibili";
            }
        }
    }
}
