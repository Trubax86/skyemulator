using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace SKYEmulator
{
    /// <summary>
    /// Gestisce il download e lo streaming di video YouTube
    /// </summary>
    public class YouTubeDownloadManager
    {
        private static readonly string CACHE_FOLDER = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SKYEmulator",
            "VideoCache"
        );

        // Sincronizzazione globale per evitare download multipli dello stesso video
        private static readonly object _downloadLock = new object();
        private static readonly System.Collections.Generic.HashSet<string> _downloadingVideos = 
            new System.Collections.Generic.HashSet<string>();
        // Mappa globale di tutti i download manager attivi per video ID
        private static readonly System.Collections.Generic.Dictionary<string, YouTubeDownloadManager> _activeManagers =
            new System.Collections.Generic.Dictionary<string, YouTubeDownloadManager>();

        private string _videoId = "";
        private string _outputPath = "";
        private CancellationTokenSource _cancellationTokenSource;
        private long _totalBytes = 0;
        private long _downloadedBytes = 0;
        private Process _currentProcess = null;

        public event Action<int> OnProgressChanged;  // Percentuale 0-100
        public event Action<string> OnStatusChanged;
        public event Action<string> OnPlayReady;     // Quando il video è pronto per il play
        public event Action<Exception> OnError;

        public Process CurrentProcess => _currentProcess;

        public YouTubeDownloadManager(string videoId)
        {
            _videoId = videoId;
            _outputPath = Path.Combine(CACHE_FOLDER, $"{videoId}.mp4");
            _cancellationTokenSource = new CancellationTokenSource();
            
            // Registra questo manager globalmente
            lock (_downloadLock)
            {
                _activeManagers[videoId] = this;
                DebugWindow.AddDebugMessage($"📝 [Download] Manager registrato per: {videoId}");
            }
        }

        /// <summary>
        /// Rileva la velocità di connessione
        /// </summary>
        public async Task<int> DetectBandwidthAsync()
        {
            try
            {
                OnStatusChanged?.Invoke("🔍 Rilevamento banda...");
                
                using (var client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(10);
                    
                    var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                    var response = await client.GetAsync("https://www.google.com/images/branding/googlelogo/1x/googlelogo_color_272x92dp.png");
                    stopwatch.Stop();
                    
                    var bytes = await response.Content.ReadAsByteArrayAsync();
                    var speedKbps = (bytes.Length * 8) / (stopwatch.ElapsedMilliseconds / 1000.0) / 1024;
                    
                    DebugWindow.AddDebugMessage($"📊 [Download] Velocità rilevata: {speedKbps:F2} Kbps");
                    return (int)speedKbps;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [Download] Errore rilevamento banda: {ex.Message}");
                return 1024; // Default 1 Mbps
            }
        }

        /// <summary>
        /// Sceglie la qualità in base alla banda (MAX 1080p)
        /// </summary>
        private string GetQualityByBandwidth(int bandwidthKbps)
        {
            if (bandwidthKbps > 5000)  // > 5 Mbps
                return "best[height<=1080]";  // 1080p MAX
            else if (bandwidthKbps > 2000)  // > 2 Mbps
                return "best[height<=720]";  // 720p
            else if (bandwidthKbps > 1000)  // > 1 Mbps
                return "best[height<=480]";  // 480p
            else
                return "best[height<=360]";  // 360p
        }

        /// <summary>
        /// Scarica il video YouTube (con sincronizzazione globale)
        /// </summary>
        public async Task<string> DownloadAsync()
        {
            try
            {
                // Crea cartella cache se non esiste
                if (!Directory.Exists(CACHE_FOLDER))
                {
                    Directory.CreateDirectory(CACHE_FOLDER);
                    DebugWindow.AddDebugMessage($"📁 [Download] Cartella cache creata: {CACHE_FOLDER}");
                }

                // Se il file esiste già, restituiscilo
                if (File.Exists(_outputPath))
                {
                    DebugWindow.AddDebugMessage($"✅ [Download] Video già in cache: {_outputPath}");
                    OnPlayReady?.Invoke(_outputPath);
                    return _outputPath;
                }

                // SINCRONIZZAZIONE GLOBALE: Se lo stesso video è già in download da un altro manager, collega gli eventi
                YouTubeDownloadManager? existingManager = null;
                bool shouldDownload = false;
                
                lock (_downloadLock)
                {
                    if (_activeManagers.ContainsKey(_videoId) && _activeManagers[_videoId] != this)
                    {
                        existingManager = _activeManagers[_videoId];
                        DebugWindow.AddDebugMessage($"🔗 [Download] Video {_videoId} già in download da altro manager, mi collego agli eventi");
                    }
                    else if (!_downloadingVideos.Contains(_videoId))
                    {
                        _downloadingVideos.Add(_videoId);
                        shouldDownload = true;
                        DebugWindow.AddDebugMessage($"🎬 [Download] Download avviato per: {_videoId}");
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage($"⏳ [Download] Video {_videoId} già in download, skip");
                    }
                }

                // Se esiste un manager già attivo, collega i suoi eventi a questo
                if (existingManager != null)
                {
                    DebugWindow.AddDebugMessage($"🔄 [Download] Collegamento eventi dal manager esistente");
                    if (existingManager.OnProgressChanged != null)
                        existingManager.OnProgressChanged += (progress) => OnProgressChanged?.Invoke(progress);
                    if (existingManager.OnStatusChanged != null)
                        existingManager.OnStatusChanged += (status) => OnStatusChanged?.Invoke(status);
                    if (existingManager.OnPlayReady != null)
                        existingManager.OnPlayReady += (filePath) => OnPlayReady?.Invoke(filePath);
                    if (existingManager.OnError != null)
                        existingManager.OnError += (ex) => OnError?.Invoke(ex);
                    return _outputPath;
                }

                if (!shouldDownload)
                {
                    return _outputPath; // Ritorna subito, il download è già in corso
                }

                // Esegui il download
                return await DownloadInternalAsync();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Download] Errore: {ex.Message}");
                OnError?.Invoke(ex);
                throw;
            }
            finally
            {
                // Rimuovi dal registro quando finito
                lock (_downloadLock)
                {
                    _downloadingVideos.Remove(_videoId);
                    _activeManagers.Remove(_videoId);
                }
            }
        }

        /// <summary>
        /// Logica interna di download (separata per sincronizzazione)
        /// </summary>
        private async Task<string> DownloadInternalAsync()
        {
            try
            {

                OnStatusChanged?.Invoke("🔄 Inizio download...");

                // Rileva la banda
                var bandwidth = await DetectBandwidthAsync();
                var quality = GetQualityByBandwidth(bandwidth);
                
                DebugWindow.AddDebugMessage($"📊 [Download] Qualità selezionata: {quality}");
                OnStatusChanged?.Invoke($"📊 Qualità: {quality}");

                // Usa yt-dlp per scaricare il video
                var ytDlpPath = GetYtDlpPath();
                if (!File.Exists(ytDlpPath))
                {
                    throw new FileNotFoundException("yt-dlp non trovato. Scaricarlo da: https://github.com/yt-dlp/yt-dlp");
                }

                // Dichiara variabili PRIMA di usarle negli handler
                bool playReadyTriggered = false;
                int lastProgress = 0;
                int lastReportedProgress = -1;
                int monitorCount = 0;
                bool ageRestrictedError = false;
                string lastErrorLine = string.Empty;

                _currentProcess = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = ytDlpPath,
                        // ✅ --no-part: scrive direttamente nel file finale (no .part), così possiamo iniziare a leggere mentre scarica
                        Arguments = $"--no-part -f \"{quality}\" -o \"{_outputPath}\" \"https://www.youtube.com/watch?v={_videoId}\"",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    }
                };

                // Leggi output e error in tempo reale
                _currentProcess.OutputDataReceived += (sender, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        DebugWindow.AddDebugMessage($"📤 [yt-dlp stdout] {e.Data}");
                        
                        // Parsa il progresso dall'output di yt-dlp
                        // Formato: [download]   5.3% of  151.52MiB at    5.71MiB/s ETA 00:25
                        if (e.Data.Contains("[download]") && e.Data.Contains("%"))
                        {
                            try
                            {
                                var match = System.Text.RegularExpressions.Regex.Match(e.Data, @"(\d+\.?\d*)%");
                                if (match.Success && double.TryParse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture, out double progressValue))
                                {
                                    int progress = (int)Math.Round(progressValue);
                                    lastProgress = progress; // ✅ AGGIORNA lastProgress

                                    // Notifica solo quando la percentuale cambia (evita flood sulla UI)
                                    if (progress != lastReportedProgress)
                                    {
                                        lastReportedProgress = progress;
                                        OnProgressChanged?.Invoke(progress);
                                        DebugWindow.AddDebugMessage($"📊 [Download] Progresso da yt-dlp: {progress}% (lastProgress aggiornato)");
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                };

                _currentProcess.ErrorDataReceived += (sender, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        DebugWindow.AddDebugMessage($"📤 [yt-dlp stderr] {e.Data}");

                        // Rileva errore di età / autenticazione
                        if (e.Data.Contains("Sign in to confirm your age", StringComparison.OrdinalIgnoreCase) ||
                            e.Data.Contains("age-restricted", StringComparison.OrdinalIgnoreCase))
                        {
                            ageRestrictedError = true;
                            lastErrorLine = e.Data;
                        }
                        else
                        {
                            lastErrorLine = e.Data;
                        }
                    }
                };

                _currentProcess.Start();
                _currentProcess.BeginOutputReadLine();
                _currentProcess.BeginErrorReadLine();
                
                OnStatusChanged?.Invoke("⏳ Download in corso...");
                DebugWindow.AddDebugMessage($"🎬 [Download] Download iniziato per: {_videoId}");
                DebugWindow.AddDebugMessage($"🎬 [Download] yt-dlp path: {ytDlpPath}");
                DebugWindow.AddDebugMessage($"🎬 [Download] Output path: {_outputPath}");
                DebugWindow.AddDebugMessage($"🎬 [Download] Qualità: {quality}");

                // ✅ MONITORA IL DOWNLOAD SENZA BLOCCARE L'UI
                var monitorTask = Task.Run(async () =>
                {
                    int retryCount = 0;
                    while (!_currentProcess.HasExited && retryCount < 300) // Max ~150 secondi
                    {
                        monitorCount++;
                        
                        // ✅ Riproduci quando raggiunge il 5% (basato su output yt-dlp)
                        // Non controlliamo qui File.Exists: ci pensa YouTubePlayerWindow.LoadVideoInWebView a fare retry.
                        if (lastProgress >= 5 && !playReadyTriggered)
                        {
                            DebugWindow.AddDebugMessage($"▶️ [Download] Video pronto al {lastProgress}%, avvio play (file verrà verificato dal player)...");
                            OnPlayReady?.Invoke(_outputPath);
                            playReadyTriggered = true;
                        }

                        await Task.Delay(500);
                        retryCount++;
                    }
                });

                // Aspetta il completamento del download
                await monitorTask;
                _currentProcess.WaitForExit();
                
                DebugWindow.AddDebugMessage($"🎬 [Download] Processo terminato. Exit code: {_currentProcess.ExitCode}");

                if (_currentProcess.ExitCode == 0 && File.Exists(_outputPath))
                {
                    var finalSize = new FileInfo(_outputPath).Length;
                    OnProgressChanged?.Invoke(100);
                    OnStatusChanged?.Invoke("✅ Download completato");
                    DebugWindow.AddDebugMessage($"✅ [Download] Download completato: {_outputPath} ({finalSize} bytes)");
                    return _outputPath;
                }
                else
                {
                    // Messaggio più chiaro per utente, in particolare per limiti di età
                    if (ageRestrictedError)
                    {
                        throw new Exception("Questo video è limitato per età su YouTube e richiede l'accesso con account. Non posso scaricarlo automaticamente.");
                    }
                    else if (!string.IsNullOrEmpty(lastErrorLine))
                    {
                        throw new Exception($"Download fallito. Dettaglio: {lastErrorLine}");
                    }
                    else
                    {
                        throw new Exception($"Download fallito. Exit code: {_currentProcess.ExitCode}");
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Download] Errore: {ex.Message}");
                // Non chiamare OnError qui: lo farà il chiamante (DownloadAsync) per evitare duplicati
                throw;
            }
        }

        /// <summary>
        /// Trova il percorso di yt-dlp
        /// </summary>
        private string GetYtDlpPath()
        {
            // 1. Prova nella cartella dell'app (bin/Release o bin/Debug)
            var appPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "yt-dlp.exe");
            if (File.Exists(appPath))
            {
                DebugWindow.AddDebugMessage($"✅ [Download] yt-dlp trovato in: {appPath}");
                return appPath;
            }

            // 2. Prova nella cartella bin/Release esplicitamente
            var releasePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin", "Release", "net8.0-windows", "yt-dlp.exe");
            if (File.Exists(releasePath))
            {
                DebugWindow.AddDebugMessage($"✅ [Download] yt-dlp trovato in: {releasePath}");
                return releasePath;
            }

            // 3. Prova nella cartella del progetto (radice)
            var projectPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "yt-dlp.exe");
            if (File.Exists(projectPath))
            {
                DebugWindow.AddDebugMessage($"✅ [Download] yt-dlp trovato in: {projectPath}");
                return Path.GetFullPath(projectPath);
            }

            // 3b. Prova nella cartella SKYEmulator (radice del progetto)
            var projectRootPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "yt-dlp.exe");
            if (File.Exists(projectRootPath))
            {
                DebugWindow.AddDebugMessage($"✅ [Download] yt-dlp trovato in: {projectRootPath}");
                return Path.GetFullPath(projectRootPath);
            }

            // 4. Prova nel PATH di sistema
            try
            {
                var processInfo = new ProcessStartInfo("where", "yt-dlp.exe")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };

                using (var process = Process.Start(processInfo))
                {
                    var output = process.StandardOutput.ReadToEnd().Trim();
                    if (!string.IsNullOrEmpty(output))
                    {
                        DebugWindow.AddDebugMessage($"✅ [Download] yt-dlp trovato in PATH: {output}");
                        return output;
                    }
                }
            }
            catch { }

            // 5. Prova in percorsi comuni
            var commonPaths = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "yt-dlp.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "yt-dlp.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "yt-dlp", "yt-dlp.exe"),
                "C:\\yt-dlp.exe"
            };

            foreach (var path in commonPaths)
            {
                if (File.Exists(path))
                {
                    DebugWindow.AddDebugMessage($"✅ [Download] yt-dlp trovato in: {path}");
                    return path;
                }
            }

            DebugWindow.AddDebugMessage($"❌ [Download] yt-dlp non trovato in nessun percorso");
            return "yt-dlp.exe";
        }

        /// <summary>
        /// Cancella il download
        /// </summary>
        public void Cancel()
        {
            _cancellationTokenSource?.Cancel();
            DebugWindow.AddDebugMessage($"⛔ [Download] Download cancellato");
        }

        /// <summary>
        /// Pulisce la cache
        /// </summary>
        public static void CleanCache()
        {
            try
            {
                if (Directory.Exists(CACHE_FOLDER))
                {
                    var files = Directory.GetFiles(CACHE_FOLDER, "*.mp4");
                    foreach (var file in files)
                    {
                        File.Delete(file);
                    }
                    DebugWindow.AddDebugMessage($"🧹 [Download] Cache pulita: {files.Length} file eliminati");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [Download] Errore pulizia cache: {ex.Message}");
            }
        }

        /// <summary>
        /// Ottiene la dimensione della cache
        /// </summary>
        public static long GetCacheSize()
        {
            try
            {
                if (!Directory.Exists(CACHE_FOLDER))
                    return 0;

                long size = 0;
                var files = Directory.GetFiles(CACHE_FOLDER, "*.mp4");
                foreach (var file in files)
                {
                    size += new FileInfo(file).Length;
                }
                return size;
            }
            catch
            {
                return 0;
            }
        }
    }
}
