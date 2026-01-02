using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace SKYEmulator
{
    /// <summary>
    /// 🌐 DNS RESOLVER INTELLIGENTE - Risolve IP automaticamente con fallback multipli
    /// </summary>
    public static class DnsResolver
    {
        /// <summary>
        /// 🔍 Risolvi IP da dominio con fallback multipli
        /// </summary>
        public static async Task<string?> ResolveIpAsync(string domain)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🔍 [DNS] Risoluzione IP per: {domain}");
                
                // Rimuovi protocollo se presente
                var cleanDomain = domain.Replace("https://", "").Replace("http://", "").Split('/')[0];
                
                // METODO 1: DNS Sistema (più veloce)
                try
                {
                    var hostEntry = await Dns.GetHostEntryAsync(cleanDomain);
                    if (hostEntry.AddressList.Length > 0)
                    {
                        var ip = hostEntry.AddressList.First(a => a.AddressFamily == AddressFamily.InterNetwork).ToString();
                        DebugWindow.AddDebugMessage($"✅ [DNS] IP risolto (Sistema): {ip}");
                        return ip;
                    }
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [DNS] Sistema fallito: {ex.Message}");
                }
                
                // METODO 2: Cloudflare DNS over HTTPS (1.1.1.1)
                try
                {
                    var ip = await ResolveViaCloudflare(cleanDomain);
                    if (!string.IsNullOrEmpty(ip))
                    {
                        DebugWindow.AddDebugMessage($"✅ [DNS] IP risolto (Cloudflare): {ip}");
                        return ip;
                    }
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [DNS] Cloudflare fallito: {ex.Message}");
                }
                
                // METODO 3: Google DNS over HTTPS (8.8.8.8)
                try
                {
                    var ip = await ResolveViaGoogle(cleanDomain);
                    if (!string.IsNullOrEmpty(ip))
                    {
                        DebugWindow.AddDebugMessage($"✅ [DNS] IP risolto (Google): {ip}");
                        return ip;
                    }
                }
                catch (Exception ex)
                {
                    DebugWindow.AddDebugMessage($"⚠️ [DNS] Google fallito: {ex.Message}");
                }
                
                DebugWindow.AddDebugMessage($"❌ [DNS] Impossibile risolvere: {domain}");
                return null;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [DNS] Errore generale: {ex.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// 🌐 Risolvi via Cloudflare DNS over HTTPS (1.1.1.1)
        /// </summary>
        private static async Task<string?> ResolveViaCloudflare(string domain)
        {
            using var client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(5);
            
            // API Cloudflare DNS: https://cloudflare-dns.com/dns-query
            var url = $"https://cloudflare-dns.com/dns-query?name={domain}&type=A";
            client.DefaultRequestHeaders.Add("Accept", "application/dns-json");
            
            var response = await client.GetStringAsync(url);
            
            // Parse JSON manualmente (evita dipendenza Newtonsoft)
            if (response.Contains("\"Answer\""))
            {
                var answerSection = response.Split(new[] { "\"Answer\"" }, StringSplitOptions.None)[1];
                var dataField = answerSection.Split(new[] { "\"data\":\"" }, StringSplitOptions.None);
                
                if (dataField.Length > 1)
                {
                    var ip = dataField[1].Split('"')[0];
                    if (IPAddress.TryParse(ip, out _))
                    {
                        return ip;
                    }
                }
            }
            
            return null;
        }
        
        /// <summary>
        /// 🌐 Risolvi via Google DNS over HTTPS (8.8.8.8)
        /// </summary>
        private static async Task<string?> ResolveViaGoogle(string domain)
        {
            using var client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(5);
            
            // API Google DNS: https://dns.google/resolve
            var url = $"https://dns.google/resolve?name={domain}&type=A";
            
            var response = await client.GetStringAsync(url);
            
            // Parse JSON manualmente
            if (response.Contains("\"Answer\""))
            {
                var answerSection = response.Split(new[] { "\"Answer\"" }, StringSplitOptions.None)[1];
                var dataField = answerSection.Split(new[] { "\"data\":\"" }, StringSplitOptions.None);
                
                if (dataField.Length > 1)
                {
                    var ip = dataField[1].Split('"')[0];
                    if (IPAddress.TryParse(ip, out _))
                    {
                        return ip;
                    }
                }
            }
            
            return null;
        }
        
        /// <summary>
        /// ✅ Verifica se una stringa è un IP valido
        /// </summary>
        public static bool IsValidIp(string? ip)
        {
            if (string.IsNullOrWhiteSpace(ip))
                return false;
                
            return IPAddress.TryParse(ip, out _);
        }
        
        /// <summary>
        /// 🔧 Testa connessione a dominio/IP
        /// </summary>
        public static async Task<bool> TestConnectionAsync(string domainOrIp, int port = 443)
        {
            try
            {
                using var client = new TcpClient();
                await client.ConnectAsync(domainOrIp, port);
                return client.Connected;
            }
            catch
            {
                return false;
            }
        }
    }
}
