using System;
using System.IO;

namespace SKYEmulator
{
    /// <summary>
    /// 🌐 CONFIGURAZIONE CB01 - Gestisce dominio personalizzato
    /// </summary>
    public static class CB01Config
    {
        private static readonly string CONFIG_FILE = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SKYEmulator", "cb01_config.txt");
        
        private static readonly string IP_CONFIG_FILE = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SKYEmulator", "cb01_ip.txt");
        
        private static readonly string AUTO_RESOLVED_IP_FILE = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SKYEmulator", "cb01_auto_ip.txt");
        
        private const string DEFAULT_DOMINIO = "https://cb01net.baby"; // ✅ Dominio principale CB01 verificato (Gennaio 2026)
        
        /// <summary>
        /// Ottieni dominio CB01 (da config o default)
        /// </summary>
        public static string GetDominio()
        {
            try
            {
                if (File.Exists(CONFIG_FILE))
                {
                    var dominio = File.ReadAllText(CONFIG_FILE).Trim();
                    if (!string.IsNullOrEmpty(dominio))
                    {
                        // ✅ NORMALIZZA: Rimuovi slash finale per evitare doppie barre
                        dominio = dominio.TrimEnd('/');
                        DebugWindow.AddDebugMessage($"🌐 [Config] Dominio CB01: {dominio}");
                        return dominio;
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Config] Errore lettura: {ex.Message}");
            }
            
            DebugWindow.AddDebugMessage($"🌐 [Config] Uso dominio default: {DEFAULT_DOMINIO}");
            return DEFAULT_DOMINIO;
        }
        
        /// <summary>
        /// Salva dominio CB01 personalizzato
        /// </summary>
        public static void SaveDominio(string dominio)
        {
            try
            {
                var dir = Path.GetDirectoryName(CONFIG_FILE);
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir!);
                }
                
                // ✅ NORMALIZZA: Rimuovi slash finale prima di salvare
                var normalizedDominio = dominio.Trim().TrimEnd('/');
                File.WriteAllText(CONFIG_FILE, normalizedDominio);
                DebugWindow.AddDebugMessage($"✅ [Config] Dominio salvato: {dominio}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Config] Errore salvataggio: {ex.Message}");
                throw;
            }
        }
        
        /// <summary>
        /// Ottieni IP manuale CB01 (se configurato)
        /// </summary>
        public static string? GetIpManuale()
        {
            try
            {
                if (File.Exists(IP_CONFIG_FILE))
                {
                    var ip = File.ReadAllText(IP_CONFIG_FILE).Trim();
                    if (!string.IsNullOrEmpty(ip) && DnsResolver.IsValidIp(ip))
                    {
                        DebugWindow.AddDebugMessage($"🌐 [Config] IP manuale CB01: {ip}");
                        return ip;
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Config] Errore lettura IP: {ex.Message}");
            }
            
            return null;
        }
        
        /// <summary>
        /// Salva IP manuale CB01
        /// </summary>
        public static void SaveIpManuale(string? ip)
        {
            try
            {
                var dir = Path.GetDirectoryName(IP_CONFIG_FILE);
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir!);
                }
                
                if (string.IsNullOrWhiteSpace(ip))
                {
                    // Rimuovi IP se vuoto
                    if (File.Exists(IP_CONFIG_FILE))
                    {
                        File.Delete(IP_CONFIG_FILE);
                        DebugWindow.AddDebugMessage($"🗑️ [Config] IP manuale rimosso");
                    }
                }
                else if (DnsResolver.IsValidIp(ip))
                {
                    File.WriteAllText(IP_CONFIG_FILE, ip.Trim());
                    DebugWindow.AddDebugMessage($"✅ [Config] IP manuale salvato: {ip}");
                }
                else
                {
                    throw new ArgumentException($"IP non valido: {ip}");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Config] Errore salvataggio IP: {ex.Message}");
                throw;
            }
        }
        
        /// <summary>
        /// 🔍 Auto-risolvi IP da dominio (con fallback Cloudflare/Google DNS)
        /// </summary>
        public static async System.Threading.Tasks.Task<string?> AutoResolveIpAsync()
        {
            var dominio = GetDominio();
            DebugWindow.AddDebugMessage($"🔍 [Config] Auto-resolve IP per: {dominio}");
            
            var ip = await DnsResolver.ResolveIpAsync(dominio);
            
            if (!string.IsNullOrEmpty(ip))
            {
                DebugWindow.AddDebugMessage($"✅ [Config] IP auto-risolto: {ip}");
                
                // Salva IP auto-risolto per mostrarlo nel dialog
                SaveAutoResolvedIp(ip);
                
                return ip;
            }
            
            DebugWindow.AddDebugMessage($"❌ [Config] Impossibile auto-risolvere IP");
            return null;
        }
        
        /// <summary>
        /// Ottieni ultimo IP auto-risolto (se disponibile)
        /// </summary>
        public static string? GetAutoResolvedIp()
        {
            try
            {
                if (File.Exists(AUTO_RESOLVED_IP_FILE))
                {
                    var ip = File.ReadAllText(AUTO_RESOLVED_IP_FILE).Trim();
                    if (!string.IsNullOrEmpty(ip) && DnsResolver.IsValidIp(ip))
                    {
                        return ip;
                    }
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Config] Errore lettura IP auto-risolto: {ex.Message}");
            }
            
            return null;
        }
        
        /// <summary>
        /// Salva ultimo IP auto-risolto
        /// </summary>
        private static void SaveAutoResolvedIp(string ip)
        {
            try
            {
                var dir = Path.GetDirectoryName(AUTO_RESOLVED_IP_FILE);
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir!);
                }
                
                File.WriteAllText(AUTO_RESOLVED_IP_FILE, ip.Trim());
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Config] Errore salvataggio IP auto-risolto: {ex.Message}");
            }
        }
    }
}
