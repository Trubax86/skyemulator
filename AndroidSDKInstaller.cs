using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;

namespace SKYEmulator
{
    /// <summary>
    /// 🤖 Android SDK Auto-Installer
    /// Scarica, installa e configura Android SDK automaticamente
    /// </summary>
    public class AndroidSDKInstaller
    {
        private const string SDK_URL = "https://dl.google.com/android/repository/commandlinetools-win-11076708_latest.zip";
        private const string SDK_PATH = @"C:\SKYEmulator\AndroidSDK";
        private const string CMDLINE_TOOLS_PATH = @"C:\SKYEmulator\AndroidSDK\cmdline-tools\latest";
        private const string EMULATOR_PATH = @"C:\SKYEmulator\AndroidSDK\emulator\emulator.exe";
        private const string ADB_PATH = @"C:\SKYEmulator\AndroidSDK\platform-tools\adb.exe";
        private const string AVD_NAME = "SKYEmulator_Android";

        private Action<string> progressCallback;
        private Action<int> percentCallback;

        public AndroidSDKInstaller(Action<string> onProgress = null, Action<int> onPercent = null)
        {
            progressCallback = onProgress ?? ((msg) => { });
            percentCallback = onPercent ?? ((pct) => { });
        }

        // ✅ VERIFICA SE SDK È GIÀ INSTALLATO
        public bool IsSDKInstalled()
        {
            return File.Exists(EMULATOR_PATH) && File.Exists(ADB_PATH);
        }

        // ✅ VERIFICA SE AVD È CREATO
        public bool IsAVDCreated()
        {
            var avdPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".android", "avd", $"{AVD_NAME}.avd"
            );
            return Directory.Exists(avdPath);
        }

        // 🚀 INSTALLAZIONE COMPLETA AUTOMATICA
        public async Task<bool> InstallAndroidSDK()
        {
            try
            {
                progressCallback("🤖 Installazione Android SDK...");
                percentCallback(0);

                // 1. Crea cartella SDK
                progressCallback("📁 Creazione cartelle...");
                try
                {
                    Directory.CreateDirectory(SDK_PATH);
                    Directory.CreateDirectory(Path.Combine(SDK_PATH, "cmdline-tools"));
                    Directory.CreateDirectory(CMDLINE_TOOLS_PATH);
                    progressCallback($"✅ Cartelle create in: {SDK_PATH}");
                }
                catch (Exception ex)
                {
                    progressCallback($"❌ Errore creazione cartelle: {ex.Message}");
                    return false;
                }
                percentCallback(5);

                // 2. Download Command Line Tools
                progressCallback("📥 Download Android SDK (700MB)...");
                var zipPath = Path.Combine(Path.GetTempPath(), "android-cmdline-tools.zip");
                
                if (!await DownloadFile(SDK_URL, zipPath))
                {
                    progressCallback("❌ Errore download");
                    return false;
                }
                percentCallback(30);

                // 3. Estrazione
                progressCallback("📦 Estrazione Android SDK...");
                
                try
                {
                    // Crea directory temporanea per estrazione
                    var tempExtractPath = Path.Combine(Path.GetTempPath(), "android-sdk-temp");
                    if (Directory.Exists(tempExtractPath))
                    {
                        Directory.Delete(tempExtractPath, true);
                    }
                    Directory.CreateDirectory(tempExtractPath);
                    
                    progressCallback("📦 Estrazione ZIP in corso...");
                    await Task.Run(() =>
                    {
                        ZipFile.ExtractToDirectory(zipPath, tempExtractPath, true);
                    });
                    
                    progressCallback("📦 Organizzazione file...");
                    
                    // Sposta i file nella posizione corretta
                    var extractedCmdlineTools = Path.Combine(tempExtractPath, "cmdline-tools");
                    if (Directory.Exists(extractedCmdlineTools))
                    {
                        // Sposta tutto in cmdline-tools/latest
                        var binPath = Path.Combine(extractedCmdlineTools, "bin");
                        var libPath = Path.Combine(extractedCmdlineTools, "lib");
                        
                        if (Directory.Exists(binPath))
                        {
                            var destBin = Path.Combine(CMDLINE_TOOLS_PATH, "bin");
                            if (Directory.Exists(destBin))
                            {
                                Directory.Delete(destBin, true);
                            }
                            Directory.Move(binPath, destBin);
                        }
                        if (Directory.Exists(libPath))
                        {
                            var destLib = Path.Combine(CMDLINE_TOOLS_PATH, "lib");
                            if (Directory.Exists(destLib))
                            {
                                Directory.Delete(destLib, true);
                            }
                            Directory.Move(libPath, destLib);
                        }
                        
                        // Copia altri file
                        foreach (var file in Directory.GetFiles(extractedCmdlineTools))
                        {
                            var fileName = Path.GetFileName(file);
                            File.Copy(file, Path.Combine(CMDLINE_TOOLS_PATH, fileName), true);
                        }
                        
                        progressCallback("✅ Estrazione completata");
                    }
                    else
                    {
                        progressCallback($"❌ Cartella cmdline-tools non trovata in {tempExtractPath}");
                        return false;
                    }
                    
                    // Pulizia
                    File.Delete(zipPath);
                    Directory.Delete(tempExtractPath, true);
                }
                catch (Exception ex)
                {
                    progressCallback($"❌ Errore estrazione: {ex.Message}");
                    return false;
                }
                
                percentCallback(40);

                // 4. Installazione componenti SDK
                progressCallback("📦 Installazione componenti (può richiedere 10-15 minuti)...");
                
                if (!await InstallSDKComponents())
                {
                    progressCallback("❌ Errore installazione componenti");
                    return false;
                }
                percentCallback(70);

                // 5. Creazione AVD
                progressCallback("📱 Creazione emulatore Android...");
                
                if (!await CreateAVD())
                {
                    progressCallback("❌ Errore creazione AVD");
                    return false;
                }
                percentCallback(90);

                // 6. Configurazione finale
                progressCallback("⚙️ Configurazione finale...");
                ConfigureEnvironment();
                percentCallback(100);

                progressCallback("✅ Android SDK installato con successo!");
                return true;
            }
            catch (Exception ex)
            {
                progressCallback($"❌ Errore: {ex.Message}");
                return false;
            }
        }

        // 📥 DOWNLOAD FILE CON PROGRESS
        private async Task<bool> DownloadFile(string url, string outputPath)
        {
            try
            {
                progressCallback($"🌐 Connessione a {url}...");
                
                using (var client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromMinutes(30);

                    using (var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
                    {
                        if (!response.IsSuccessStatusCode)
                        {
                            progressCallback($"❌ Errore HTTP: {response.StatusCode}");
                            return false;
                        }
                        
                        response.EnsureSuccessStatusCode();

                        var totalBytes = response.Content.Headers.ContentLength ?? -1L;
                        var canReportProgress = totalBytes != -1;

                        using (var contentStream = await response.Content.ReadAsStreamAsync())
                        using (var fileStream = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true))
                        {
                            var buffer = new byte[8192];
                            long totalRead = 0;
                            int bytesRead;

                            while ((bytesRead = await contentStream.ReadAsync(buffer, 0, buffer.Length)) > 0)
                            {
                                await fileStream.WriteAsync(buffer, 0, bytesRead);
                                totalRead += bytesRead;

                                if (canReportProgress)
                                {
                                    var progress = (int)((totalRead * 100) / totalBytes);
                                    var downloadedMB = totalRead / 1024 / 1024;
                                    var totalMB = totalBytes / 1024 / 1024;
                                    progressCallback($"📥 Download: {downloadedMB}MB / {totalMB}MB ({progress}%)");
                                }
                            }
                        }
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                progressCallback($"❌ Errore download: {ex.Message}");
                return false;
            }
        }

        // 📦 INSTALLAZIONE COMPONENTI SDK
        private async Task<bool> InstallSDKComponents()
        {
            try
            {
                var sdkmanagerPath = Path.Combine(CMDLINE_TOOLS_PATH, "bin", "sdkmanager.bat");

                if (!File.Exists(sdkmanagerPath))
                {
                    progressCallback("❌ sdkmanager non trovato");
                    return false;
                }

                // Accetta licenze
                progressCallback("📝 Accettazione licenze...");
                await RunCommand(sdkmanagerPath, "--licenses", "y\ny\ny\ny\ny\ny\ny\ny\n");

                // Installa componenti essenziali
                var components = new[]
                {
                    "platform-tools",
                    "platforms;android-34",
                    "system-images;android-34;google_apis_playstore;x86_64",
                    "emulator",
                    "build-tools;34.0.0"
                };

                foreach (var component in components)
                {
                    progressCallback($"📦 Installazione {component}...");
                    await RunCommand(sdkmanagerPath, $"\"{component}\"");
                }

                return true;
            }
            catch (Exception ex)
            {
                progressCallback($"❌ Errore installazione componenti: {ex.Message}");
                return false;
            }
        }

        // 📱 CREAZIONE AVD
        private async Task<bool> CreateAVD()
        {
            try
            {
                var avdmanagerPath = Path.Combine(CMDLINE_TOOLS_PATH, "bin", "avdmanager.bat");

                if (!File.Exists(avdmanagerPath))
                {
                    progressCallback("❌ avdmanager non trovato");
                    return false;
                }

                // Crea AVD
                var args = $"create avd -n \"{AVD_NAME}\" -k \"system-images;android-34;google_apis_playstore;x86_64\" -d \"pixel_5\" -f";
                await RunCommand(avdmanagerPath, args, "no\n");

                // Configura AVD per performance
                var avdConfigPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    ".android", "avd", $"{AVD_NAME}.avd", "config.ini"
                );

                if (File.Exists(avdConfigPath))
                {
                    var config = File.ReadAllText(avdConfigPath);
                    config += "\nhw.gpu.enabled=yes\nhw.gpu.mode=host\nhw.ramSize=4096\nhw.keyboard=yes\n";
                    File.WriteAllText(avdConfigPath, config);
                }

                return true;
            }
            catch (Exception ex)
            {
                progressCallback($"❌ Errore creazione AVD: {ex.Message}");
                return false;
            }
        }

        // ⚙️ CONFIGURAZIONE AMBIENTE
        private void ConfigureEnvironment()
        {
            try
            {
                // Imposta variabili ambiente (solo per processo corrente)
                Environment.SetEnvironmentVariable("ANDROID_HOME", SDK_PATH);
                Environment.SetEnvironmentVariable("ANDROID_SDK_ROOT", SDK_PATH);

                var pathAddition = $"{Path.Combine(SDK_PATH, "platform-tools")};{Path.Combine(SDK_PATH, "emulator")}";
                var currentPath = Environment.GetEnvironmentVariable("PATH") ?? "";
                
                if (!currentPath.Contains(pathAddition))
                {
                    Environment.SetEnvironmentVariable("PATH", $"{currentPath};{pathAddition}");
                }
            }
            catch (Exception ex)
            {
                progressCallback($"⚠️ Avviso configurazione: {ex.Message}");
            }
        }

        // 🔧 ESEGUI COMANDO
        private async Task<string> RunCommand(string fileName, string arguments, string input = null)
        {
            try
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = fileName,
                        Arguments = arguments,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        RedirectStandardInput = !string.IsNullOrEmpty(input),
                        CreateNoWindow = true,
                        WorkingDirectory = SDK_PATH
                    }
                };

                process.Start();

                if (!string.IsNullOrEmpty(input))
                {
                    await process.StandardInput.WriteAsync(input);
                    process.StandardInput.Close();
                }

                var output = await process.StandardOutput.ReadToEndAsync();
                var error = await process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync();

                return string.IsNullOrEmpty(error) ? output : error;
            }
            catch (Exception ex)
            {
                return $"Error: {ex.Message}";
            }
        }

        // 🗑️ DISINSTALLA SDK
        public async Task<bool> UninstallSDK()
        {
            try
            {
                progressCallback("🗑️ Disinstallazione Android SDK...");

                if (Directory.Exists(SDK_PATH))
                {
                    await Task.Run(() => Directory.Delete(SDK_PATH, true));
                }

                progressCallback("✅ Android SDK disinstallato");
                return true;
            }
            catch (Exception ex)
            {
                progressCallback($"❌ Errore disinstallazione: {ex.Message}");
                return false;
            }
        }

        // 📊 OTTIENI SPAZIO RICHIESTO
        public string GetRequiredSpace()
        {
            return "~3.5 GB";
        }

        // 📊 OTTIENI SPAZIO DISPONIBILE
        public string GetAvailableSpace()
        {
            try
            {
                var drive = new DriveInfo("C");
                var freeGB = drive.AvailableFreeSpace / 1024 / 1024 / 1024;
                return $"{freeGB} GB";
            }
            catch
            {
                return "N/A";
            }
        }
    }
}
