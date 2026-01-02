using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;

namespace SKYEmulator
{
    /// <summary>
    /// 🔄 AUTO UPDATE MANAGER - Gestisce download e installazione automatica aggiornamenti
    /// Stile Cursor/Windsurf: Download in background → Dialog "Installa ora" → Chiudi app → Installa → Riapri
    /// </summary>
    public class AutoUpdateManager
    {
        private static readonly HttpClient _httpClient = new HttpClient();
        private static string? _downloadedInstallerPath = null;
        
        /// <summary>
        /// Scarica l'installer dell'aggiornamento in background
        /// </summary>
        public static async Task<string?> DownloadUpdateAsync(string downloadUrl, IProgress<int>? progress = null)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📥 [AutoUpdate] Download aggiornamento da: {downloadUrl}");
                
                // Crea cartella temporanea per l'installer
                var tempFolder = Path.Combine(Path.GetTempPath(), "SKYEmulator_Updates");
                Directory.CreateDirectory(tempFolder);
                
                // Nome file installer
                var fileName = $"SKYEmulator_Setup_{DateTime.Now:yyyyMMdd_HHmmss}.exe";
                var installerPath = Path.Combine(tempFolder, fileName);
                
                // Scarica l'installer
                using (var response = await _httpClient.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead))
                {
                    response.EnsureSuccessStatusCode();
                    
                    var totalBytes = response.Content.Headers.ContentLength ?? 0;
                    var downloadedBytes = 0L;
                    
                    using (var contentStream = await response.Content.ReadAsStreamAsync())
                    using (var fileStream = new FileStream(installerPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true))
                    {
                        var buffer = new byte[8192];
                        int bytesRead;
                        
                        while ((bytesRead = await contentStream.ReadAsync(buffer, 0, buffer.Length)) > 0)
                        {
                            await fileStream.WriteAsync(buffer, 0, bytesRead);
                            downloadedBytes += bytesRead;
                            
                            // Report progress
                            if (totalBytes > 0 && progress != null)
                            {
                                var percentage = (int)((downloadedBytes * 100) / totalBytes);
                                progress.Report(percentage);
                            }
                        }
                    }
                }
                
                DebugWindow.AddDebugMessage($"✅ [AutoUpdate] Download completato: {installerPath}");
                _downloadedInstallerPath = installerPath;
                return installerPath;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [AutoUpdate] Errore download: {ex.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// Installa l'aggiornamento scaricato
        /// Chiude l'app, avvia l'installer con parametri per riaprire l'app dopo l'installazione
        /// </summary>
        public static void InstallUpdateAndRestart(string installerPath)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🔄 [AutoUpdate] Avvio installazione: {installerPath}");
                
                // Verifica che il file esista
                if (!File.Exists(installerPath))
                {
                    DebugWindow.AddDebugMessage($"❌ [AutoUpdate] File installer non trovato!");
                    MessageBox.Show("Errore: File di installazione non trovato.", "Errore Update", 
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                
                // Parametri Inno Setup:
                // /SILENT = Installazione silenziosa senza dialog
                // /VERYSILENT = Ancora più silenzioso
                // /SUPPRESSMSGBOXES = Sopprime messagebox
                // /NORESTART = Non riavviare il sistema
                // /RESTARTAPPLICATIONS = Riavvia le applicazioni chiuse
                // /CLOSEAPPLICATIONS = Chiudi automaticamente le applicazioni in uso
                
                var startInfo = new ProcessStartInfo
                {
                    FileName = installerPath,
                    Arguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /RESTARTAPPLICATIONS /CLOSEAPPLICATIONS",
                    UseShellExecute = true,
                    Verb = "runas" // Richiedi privilegi admin se necessario
                };
                
                DebugWindow.AddDebugMessage($"🚀 [AutoUpdate] Avvio installer con parametri silenziosi...");
                
                // Avvia l'installer
                Process.Start(startInfo);
                
                // Chiudi l'applicazione corrente
                DebugWindow.AddDebugMessage($"👋 [AutoUpdate] Chiusura applicazione per installazione...");
                Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [AutoUpdate] Errore installazione: {ex.Message}");
                MessageBox.Show($"Errore durante l'installazione dell'aggiornamento:\n{ex.Message}", 
                    "Errore Update", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// Ottiene il path dell'installer scaricato (se presente)
        /// </summary>
        public static string? GetDownloadedInstallerPath()
        {
            return _downloadedInstallerPath;
        }
        
        /// <summary>
        /// Pulisce i file temporanei degli aggiornamenti vecchi
        /// </summary>
        public static void CleanupOldUpdates()
        {
            try
            {
                var tempFolder = Path.Combine(Path.GetTempPath(), "SKYEmulator_Updates");
                if (Directory.Exists(tempFolder))
                {
                    var files = Directory.GetFiles(tempFolder, "SKYEmulator_Setup_*.exe");
                    foreach (var file in files)
                    {
                        try
                        {
                            // Elimina file più vecchi di 7 giorni
                            var fileInfo = new FileInfo(file);
                            if ((DateTime.Now - fileInfo.CreationTime).TotalDays > 7)
                            {
                                File.Delete(file);
                                DebugWindow.AddDebugMessage($"🗑️ [AutoUpdate] Eliminato installer vecchio: {Path.GetFileName(file)}");
                            }
                        }
                        catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [AutoUpdate] Errore pulizia file vecchi: {ex.Message}");
            }
        }
    }
}
