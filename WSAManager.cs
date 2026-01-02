using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace SKYEmulator
{
    /// <summary>
    /// 🤖 WSA Manager - Gestore Windows Subsystem for Android
    /// Gestisce connessione ADB, installazione APK e lancio app Android
    /// </summary>
    public class WSAManager
    {
        private const string ADB_PATH = @"C:\Program Files\platform-tools\adb.exe";
        private const string WSA_IP = "127.0.0.1:58526"; // WSABuilds
        private const string BLUESTACKS_IP = "127.0.0.1:5555"; // BlueStacks
        private string currentEmulatorIP = BLUESTACKS_IP; // Default BlueStacks
        private bool isConnected = false;

        // 🔌 CONNESSIONE EMULATORE ANDROID (BlueStacks o WSA)
        public async Task<bool> ConnectToWSA()
        {
            try
            {
                // Prova prima BlueStacks (più affidabile)
                DebugWindow.AddDebugMessage("🔌 [Android] Tentativo connessione a BlueStacks...");
                var result = await RunAdbCommand($"connect {BLUESTACKS_IP}");
                
                if (result.Contains("connected") || result.Contains("already connected"))
                {
                    isConnected = true;
                    currentEmulatorIP = BLUESTACKS_IP;
                    DebugWindow.AddDebugMessage($"✅ [Android] Connesso a BlueStacks ({BLUESTACKS_IP})");
                    return true;
                }
                
                // Se BlueStacks fallisce, prova WSA
                DebugWindow.AddDebugMessage("🔌 [Android] BlueStacks non trovato, provo WSA...");
                result = await RunAdbCommand($"connect {WSA_IP}");
                
                if (result.Contains("connected") || result.Contains("already connected"))
                {
                    isConnected = true;
                    currentEmulatorIP = WSA_IP;
                    DebugWindow.AddDebugMessage($"✅ [Android] Connesso a WSA ({WSA_IP})");
                    return true;
                }
                
                // Nessun emulatore trovato
                DebugWindow.AddDebugMessage($"❌ [Android] Nessun emulatore trovato");
                DebugWindow.AddDebugMessage($"💡 [Android] Installa BlueStacks o WSABuilds");
                isConnected = false;
                return false;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Android] Errore connessione: {ex.Message}");
                return false;
            }
        }

        // 📦 INSTALLAZIONE APK
        public async Task<bool> InstallAPK(string apkPath)
        {
            try
            {
                if (!File.Exists(apkPath))
                {
                    DebugWindow.AddDebugMessage($"❌ [WSA] APK non trovato: {apkPath}");
                    return false;
                }

                DebugWindow.AddDebugMessage($"📦 [WSA] Installazione APK: {Path.GetFileName(apkPath)}");
                
                var result = await RunAdbCommand($"install \"{apkPath}\"");
                bool success = result.Contains("Success");
                
                if (success)
                {
                    DebugWindow.AddDebugMessage($"✅ [WSA] APK installato con successo");
                }
                else
                {
                    DebugWindow.AddDebugMessage($"❌ [WSA] Installazione fallita: {result}");
                }
                
                return success;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [WSA] Errore installazione APK: {ex.Message}");
                return false;
            }
        }

        // 🚀 LANCIO APP ANDROID
        public async Task<bool> LaunchApp(string packageName, string appName = "")
        {
            try
            {
                DebugWindow.AddDebugMessage($"🚀 [WSA] Lancio app: {packageName}");
                
                // Metodo 1: Monkey (non richiede activity name)
                var result = await RunAdbCommand($"shell monkey -p {packageName} 1");
                
                if (!result.Contains("error") && !result.Contains("Error"))
                {
                    DebugWindow.AddDebugMessage($"✅ [WSA] App lanciata: {appName ?? packageName}");
                    return true;
                }
                else
                {
                    DebugWindow.AddDebugMessage($"❌ [WSA] Errore lancio: {result}");
                    return false;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [WSA] Errore lancio app: {ex.Message}");
                return false;
            }
        }

        // 📱 LISTA APP INSTALLATE
        public async Task<List<string>> GetInstalledApps()
        {
            try
            {
                DebugWindow.AddDebugMessage("📱 [WSA] Recupero lista app installate...");
                
                var result = await RunAdbCommand("shell pm list packages");
                var apps = new List<string>();

                foreach (var line in result.Split('\n'))
                {
                    if (line.StartsWith("package:"))
                    {
                        apps.Add(line.Replace("package:", "").Trim());
                    }
                }

                DebugWindow.AddDebugMessage($"✅ [WSA] Trovate {apps.Count} app installate");
                return apps;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [WSA] Errore lista app: {ex.Message}");
                return new List<string>();
            }
        }

        // 🗑️ DISINSTALLAZIONE APP
        public async Task<bool> UninstallApp(string packageName)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🗑️ [WSA] Disinstallazione: {packageName}");
                
                var result = await RunAdbCommand($"uninstall {packageName}");
                bool success = result.Contains("Success");
                
                if (success)
                {
                    DebugWindow.AddDebugMessage($"✅ [WSA] App disinstallata");
                }
                else
                {
                    DebugWindow.AddDebugMessage($"❌ [WSA] Disinstallazione fallita: {result}");
                }
                
                return success;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [WSA] Errore disinstallazione: {ex.Message}");
                return false;
            }
        }

        // 🛠️ ESECUZIONE COMANDO ADB
        private async Task<string> RunAdbCommand(string arguments)
        {
            return await Task.Run(() =>
            {
                try
                {
                    if (!File.Exists(ADB_PATH))
                    {
                        return "ERROR: ADB non trovato. Installa Android Platform Tools.";
                    }

                    var process = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = ADB_PATH,
                            Arguments = arguments,
                            RedirectStandardOutput = true,
                            RedirectStandardError = true,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        }
                    };

                    process.Start();
                    string output = process.StandardOutput.ReadToEnd();
                    string error = process.StandardError.ReadToEnd();
                    process.WaitForExit();

                    return string.IsNullOrEmpty(error) ? output : error;
                }
                catch (Exception ex)
                {
                    return $"ERROR: {ex.Message}";
                }
            });
        }

        // ✅ VERIFICA WSA INSTALLATO
        public bool IsWSAInstalled()
        {
            try
            {
                // Verifica processo WSA
                var wsaProcess = Process.GetProcessesByName("WsaClient");
                if (wsaProcess.Length > 0)
                {
                    DebugWindow.AddDebugMessage("✅ [WSA] WSA rilevato (processo attivo)");
                    return true;
                }

                // Verifica cartella installazione
                var wsaPath = @"C:\Program Files\WindowsApps";
                if (Directory.Exists(wsaPath))
                {
                    var wsaDirs = Directory.GetDirectories(wsaPath, "MicrosoftCorporationII.WindowsSubsystemForAndroid*");
                    if (wsaDirs.Length > 0)
                    {
                        DebugWindow.AddDebugMessage("✅ [WSA] WSA rilevato (installazione trovata)");
                        return true;
                    }
                }

                DebugWindow.AddDebugMessage("❌ [WSA] WSA non installato");
                return false;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [WSA] Errore verifica WSA: {ex.Message}");
                return false;
            }
        }

        // 🔧 AVVIA WSA
        public async Task<bool> StartWSA()
        {
            try
            {
                DebugWindow.AddDebugMessage("🔧 [WSA] Avvio Windows Subsystem for Android...");
                
                // Avvia WSA tramite protocollo URI
                Process.Start(new ProcessStartInfo
                {
                    FileName = "wsa://",
                    UseShellExecute = true
                });

                // Attendi avvio WSA
                DebugWindow.AddDebugMessage("⏳ [WSA] Attesa avvio (5 secondi)...");
                await Task.Delay(5000);

                // Tenta connessione
                return await ConnectToWSA();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [WSA] Errore avvio WSA: {ex.Message}");
                return false;
            }
        }

        // 🔍 VERIFICA ADB INSTALLATO
        public bool IsADBInstalled()
        {
            bool installed = File.Exists(ADB_PATH);
            
            if (installed)
            {
                DebugWindow.AddDebugMessage($"✅ [WSA] ADB trovato: {ADB_PATH}");
            }
            else
            {
                DebugWindow.AddDebugMessage($"❌ [WSA] ADB non trovato: {ADB_PATH}");
            }
            
            return installed;
        }

        // 📊 INFO WSA
        public async Task<string> GetWSAInfo()
        {
            try
            {
                var deviceInfo = await RunAdbCommand("shell getprop ro.build.version.release");
                var model = await RunAdbCommand("shell getprop ro.product.model");
                
                return $"Android {deviceInfo.Trim()} - {model.Trim()}";
            }
            catch
            {
                return "Informazioni non disponibili";
            }
        }

        // 🔄 STATO CONNESSIONE
        public bool IsConnected => isConnected;
    }
}
