using System;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;

namespace SKYEmulator
{
    /// <summary>
    /// Tipo di aggiornamento disponibile
    /// </summary>
    public enum UpdateType
    {
        None,           // Nessun aggiornamento
        Optional,       // Aggiornamento facoltativo (bug fix minori)
        Mandatory       // Aggiornamento obbligatorio (necessario per funzionamento)
    }

    /// <summary>
    /// Informazioni sull'aggiornamento disponibile
    /// </summary>
    public class UpdateInfo
    {
        public string Version { get; set; } = "";
        public UpdateType Type { get; set; } = UpdateType.None;
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string DownloadUrl { get; set; } = "";
        public string ReleaseDate { get; set; } = "";
        public string[] ChangeLog { get; set; } = Array.Empty<string>();
    }

    /// <summary>
    /// Risposta JSON dal server di aggiornamenti
    /// </summary>
    public class UpdateResponse
    {
        public string latest_version { get; set; } = "";
        public string update_type { get; set; } = "none";
        public string title { get; set; } = "";
        public string description { get; set; } = "";
        public string download_url { get; set; } = "";
        public string release_date { get; set; } = "";
        public string[] changelog { get; set; } = Array.Empty<string>();
    }

    /// <summary>
    /// Servizio per controllare aggiornamenti disponibili
    /// </summary>
    public class UpdateChecker
    {
        // URL del file JSON con le informazioni sulla versione
        // Hostato su GitHub repository skyemulator-updates
        private const string UPDATE_URL = "https://raw.githubusercontent.com/Trubax86/skyemulator-updates/main/version.json";
        
        private static readonly HttpClient _httpClient = new HttpClient();

        /// <summary>
        /// Ottiene la versione corrente dell'applicazione
        /// </summary>
        public static string GetCurrentVersion()
        {
            var version = Assembly.GetExecutingAssembly().GetName().Version;
            return version != null ? $"{version.Major}.{version.Minor}.{version.Build}" : "1.0.0";
        }

        /// <summary>
        /// Controlla se è disponibile un aggiornamento
        /// </summary>
        public static async Task<UpdateInfo?> CheckForUpdatesAsync()
        {
            try
            {
                // Scarica il file JSON con le informazioni sulla versione
                var response = await _httpClient.GetStringAsync(UPDATE_URL);
                var updateResponse = JsonSerializer.Deserialize<UpdateResponse>(response);

                if (updateResponse == null)
                    return null;

                // Confronta versioni
                var currentVersion = GetCurrentVersion();
                var latestVersion = updateResponse.latest_version;

                if (IsNewerVersion(currentVersion, latestVersion))
                {
                    // Converti il tipo di aggiornamento
                    var updateType = updateResponse.update_type.ToLower() switch
                    {
                        "mandatory" => UpdateType.Mandatory,
                        "optional" => UpdateType.Optional,
                        _ => UpdateType.None
                    };

                    return new UpdateInfo
                    {
                        Version = latestVersion,
                        Type = updateType,
                        Title = updateResponse.title,
                        Description = updateResponse.description,
                        DownloadUrl = updateResponse.download_url,
                        ReleaseDate = updateResponse.release_date,
                        ChangeLog = updateResponse.changelog
                    };
                }

                return null; // Nessun aggiornamento disponibile
            }
            catch (Exception ex)
            {
                // Log errore ma non bloccare l'app
                System.Diagnostics.Debug.WriteLine($"Errore controllo aggiornamenti: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Confronta due versioni (formato: X.Y.Z)
        /// </summary>
        private static bool IsNewerVersion(string current, string latest)
        {
            try
            {
                var currentParts = current.Split('.').Select(int.Parse).ToArray();
                var latestParts = latest.Split('.').Select(int.Parse).ToArray();

                // Confronta major
                if (latestParts[0] > currentParts[0]) return true;
                if (latestParts[0] < currentParts[0]) return false;

                // Confronta minor
                if (latestParts[1] > currentParts[1]) return true;
                if (latestParts[1] < currentParts[1]) return false;

                // Confronta patch
                if (latestParts[2] > currentParts[2]) return true;

                return false;
            }
            catch
            {
                return false;
            }
        }
    }
}
