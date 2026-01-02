using System;
using System.IO;
using System.Text.Json;

namespace SKYEmulator
{
    /// <summary>
    /// Gestisce il caricamento sicuro delle API keys da file esterno
    /// </summary>
    public static class ApiKeyManager
    {
        private static string? _groqApiKey = null;
        private const string API_KEYS_FILE = "api_keys.json";
        
        /// <summary>
        /// Ottiene la Groq API Key dal file di configurazione
        /// </summary>
        public static string GetGroqApiKey()
        {
            if (_groqApiKey != null)
                return _groqApiKey;
                
            try
            {
                // Cerca il file nella directory dell'applicazione
                var appDir = AppDomain.CurrentDomain.BaseDirectory;
                var configPath = Path.Combine(appDir, API_KEYS_FILE);
                
                if (File.Exists(configPath))
                {
                    var json = File.ReadAllText(configPath);
                    var config = JsonSerializer.Deserialize<ApiKeysConfig>(json);
                    
                    if (config != null && !string.IsNullOrEmpty(config.groq_api_key))
                    {
                        _groqApiKey = config.groq_api_key;
                        return _groqApiKey;
                    }
                }
                
                // Fallback: chiave di default (placeholder per sviluppo)
                return "YOUR_GROQ_API_KEY_HERE";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Errore caricamento API keys: {ex.Message}");
                return "YOUR_GROQ_API_KEY_HERE";
            }
        }
        
        private class ApiKeysConfig
        {
            public string groq_api_key { get; set; } = "";
        }
    }
}
