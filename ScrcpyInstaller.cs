using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Threading.Tasks;

namespace SKYEmulator
{
    /// <summary>
    /// 📱 Scrcpy Auto-Installer - Download e installazione automatica di scrcpy
    /// </summary>
    public class ScrcpyInstaller
    {
        private const string SCRCPY_INSTALL_PATH = @"C:\SKYEmulator\scrcpy";
        private const string SCRCPY_EXE_PATH = @"C:\SKYEmulator\scrcpy\scrcpy.exe";
        private const string SCRCPY_DOWNLOAD_URL = "https://github.com/Genymobile/scrcpy/releases/download/v2.4/scrcpy-win64-v2.4.zip";
        private const string SCRCPY_ZIP_PATH = @"C:\SKYEmulator\scrcpy-temp.zip";

        public delegate void ProgressCallback(int percentage, string message);

        // ✅ VERIFICA SE SCRCPY È INSTALLATO
        public bool IsScrcpyInstalled()
        {
            return File.Exists(SCRCPY_EXE_PATH);
        }

        // 📥 INSTALLA SCRCPY AUTOMATICAMENTE
        public async Task<bool> InstallScrcpy(ProgressCallback? progressCallback = null)
        {
            try
            {
                DebugWindow.AddDebugMessage("📱 [scrcpy] Inizio installazione scrcpy...");
                progressCallback?.Invoke(0, "Preparazione download scrcpy...");

                // Crea directory di installazione
                if (!Directory.Exists(SCRCPY_INSTALL_PATH))
                {
                    Directory.CreateDirectory(SCRCPY_INSTALL_PATH);
                }

                // Download scrcpy
                DebugWindow.AddDebugMessage($"📥 [scrcpy] Download da: {SCRCPY_DOWNLOAD_URL}");
                progressCallback?.Invoke(10, "Download scrcpy (circa 30 MB)...");

                using (var client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromMinutes(10);

                    var response = await client.GetAsync(SCRCPY_DOWNLOAD_URL, HttpCompletionOption.ResponseHeadersRead);
                    response.EnsureSuccessStatusCode();

                    var totalBytes = response.Content.Headers.ContentLength ?? 0;
                    var downloadedBytes = 0L;

                    using (var contentStream = await response.Content.ReadAsStreamAsync())
                    using (var fileStream = new FileStream(SCRCPY_ZIP_PATH, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true))
                    {
                        var buffer = new byte[8192];
                        int bytesRead;

                        while ((bytesRead = await contentStream.ReadAsync(buffer, 0, buffer.Length)) > 0)
                        {
                            await fileStream.WriteAsync(buffer, 0, bytesRead);
                            downloadedBytes += bytesRead;

                            if (totalBytes > 0)
                            {
                                var percentage = (int)((downloadedBytes * 40) / totalBytes) + 10; // 10-50%
                                progressCallback?.Invoke(percentage, $"Download scrcpy: {downloadedBytes / 1024 / 1024} MB / {totalBytes / 1024 / 1024} MB");
                            }
                        }
                    }
                }

                DebugWindow.AddDebugMessage("✅ [scrcpy] Download completato");
                progressCallback?.Invoke(50, "Estrazione scrcpy...");

                // Estrai ZIP
                DebugWindow.AddDebugMessage($"📦 [scrcpy] Estrazione in: {SCRCPY_INSTALL_PATH}");

                // Estrai in una cartella temporanea prima
                var tempExtractPath = Path.Combine(Path.GetTempPath(), "scrcpy_extract");
                if (Directory.Exists(tempExtractPath))
                {
                    Directory.Delete(tempExtractPath, true);
                }
                Directory.CreateDirectory(tempExtractPath);

                ZipFile.ExtractToDirectory(SCRCPY_ZIP_PATH, tempExtractPath);
                progressCallback?.Invoke(70, "Installazione file scrcpy...");

                // Trova la cartella estratta (es. scrcpy-win64-v2.4)
                var extractedFolders = Directory.GetDirectories(tempExtractPath);
                if (extractedFolders.Length == 0)
                {
                    throw new Exception("Cartella scrcpy non trovata nell'archivio ZIP");
                }

                var scrcpyFolder = extractedFolders[0];
                DebugWindow.AddDebugMessage($"📂 [scrcpy] Cartella trovata: {scrcpyFolder}");

                // Copia tutti i file nella destinazione finale
                CopyDirectory(scrcpyFolder, SCRCPY_INSTALL_PATH);
                progressCallback?.Invoke(90, "Pulizia file temporanei...");

                // Pulizia
                File.Delete(SCRCPY_ZIP_PATH);
                Directory.Delete(tempExtractPath, true);

                DebugWindow.AddDebugMessage("✅ [scrcpy] Installazione completata!");
                progressCallback?.Invoke(100, "scrcpy installato con successo!");

                return true;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [scrcpy] Errore installazione: {ex.Message}");
                progressCallback?.Invoke(0, $"Errore: {ex.Message}");
                return false;
            }
        }

        // 📁 COPIA DIRECTORY RICORSIVA
        private void CopyDirectory(string sourceDir, string destDir)
        {
            // Crea directory di destinazione
            Directory.CreateDirectory(destDir);

            // Copia tutti i file
            foreach (var file in Directory.GetFiles(sourceDir))
            {
                var destFile = Path.Combine(destDir, Path.GetFileName(file));
                File.Copy(file, destFile, true);
            }

            // Copia tutte le sottodirectory
            foreach (var dir in Directory.GetDirectories(sourceDir))
            {
                var destSubDir = Path.Combine(destDir, Path.GetFileName(dir));
                CopyDirectory(dir, destSubDir);
            }
        }

        // 🗑️ DISINSTALLA SCRCPY
        public bool UninstallScrcpy()
        {
            try
            {
                if (Directory.Exists(SCRCPY_INSTALL_PATH))
                {
                    DebugWindow.AddDebugMessage("🗑️ [scrcpy] Disinstallazione scrcpy...");
                    Directory.Delete(SCRCPY_INSTALL_PATH, true);
                    DebugWindow.AddDebugMessage("✅ [scrcpy] Disinstallato");
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [scrcpy] Errore disinstallazione: {ex.Message}");
                return false;
            }
        }

        // 📊 OTTIENI VERSIONE SCRCPY
        public string GetScrcpyVersion()
        {
            try
            {
                if (!IsScrcpyInstalled())
                    return "Non installato";

                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = SCRCPY_EXE_PATH,
                        Arguments = "--version",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                var output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();

                return output.Trim();
            }
            catch
            {
                return "Errore versione";
            }
        }
    }
}
