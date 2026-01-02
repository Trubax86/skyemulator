using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;

namespace SKYEmulator
{
    /// <summary>
    /// 🔍 CB01 DOMAIN CHECKER - Verifica automatica dominio e redirect
    /// Rileva automaticamente il nuovo dominio CB01 seguendo i redirect
    /// </summary>
    public static class CB01DomainChecker
    {
        // Lista di domini CB01 VERIFICATI (fallback) - Ordinati per probabilità di funzionamento
        // IMPORTANTE: Questi domini usano la stessa struttura HTML di CB01 originale:
        // - Titoli in <h3><a href="...">
        // - Immagini in .card/.article/.post con <img src="...">
        // - Sezione serie TV: /serietv/
        // - Paginazione: /page/N/
        // - Ricerca: /?s=query
        // ULTIMO AGGIORNAMENTO: Gennaio 2026
        private static readonly string[] KNOWN_CB01_DOMAINS = new[]
        {
            // Domini CB01 VERIFICATI ATTIVI
            "https://cb01net.baby",     // ✅ Dominio principale attuale (verificato)
            "https://cb01net.autos",    // ✅ Mirror che redirect a baby (verificato)
            // Domini con SSL issues ma potenzialmente funzionanti (bypass SSL attivo)
            "https://cb01.rip",         // ⚠️ Potrebbe funzionare con bypass SSL
            "https://cb01.plus",        // ⚠️ Potrebbe funzionare con bypass SSL
        };
        
        /// <summary>
        /// 🔍 Verifica dominio CB01 e rileva eventuale nuovo dominio tramite redirect
        /// </summary>
        /// <returns>Risultato verifica con nuovo dominio se rilevato</returns>
        public static async Task<DomainCheckResult> CheckAndDetectNewDomainAsync()
        {
            var currentDomain = CB01Config.GetDominio();
            DebugWindow.AddDebugMessage($"🔍 [DomainChecker] Verifica dominio attuale: {currentDomain}");
            
            var result = new DomainCheckResult
            {
                OriginalDomain = currentDomain,
                IsReachable = false,
                NewDomainDetected = null,
                RequiresDnsResolve = false
            };
            
            try
            {
                // STEP 1: Prova a raggiungere il dominio attuale seguendo i redirect
                var (isReachable, finalUrl, statusCode) = await CheckDomainWithRedirectAsync(currentDomain);
                
                DebugWindow.AddDebugMessage($"🔍 [DomainChecker] Risultato: Raggiungibile={isReachable}, FinalURL={finalUrl}, Status={statusCode}");
                
                if (isReachable)
                {
                    result.IsReachable = true;
                    
                    // Controlla se c'è stato un redirect a un nuovo dominio
                    if (!string.IsNullOrEmpty(finalUrl))
                    {
                        var finalDomain = ExtractDomain(finalUrl);
                        var currentDomainClean = ExtractDomain(currentDomain);
                        
                        if (!string.Equals(finalDomain, currentDomainClean, StringComparison.OrdinalIgnoreCase))
                        {
                            // NUOVO DOMINIO RILEVATO!
                            result.NewDomainDetected = $"https://{finalDomain}";
                            DebugWindow.AddDebugMessage($"🆕 [DomainChecker] NUOVO DOMINIO RILEVATO: {result.NewDomainDetected}");
                        }
                    }
                    
                    return result;
                }
                
                // STEP 2: Dominio non raggiungibile - prova DNS resolve
                DebugWindow.AddDebugMessage($"⚠️ [DomainChecker] Dominio non raggiungibile, provo DNS resolve...");
                
                var resolvedIp = await DnsResolver.ResolveIpAsync(currentDomain);
                if (!string.IsNullOrEmpty(resolvedIp))
                {
                    DebugWindow.AddDebugMessage($"✅ [DomainChecker] IP risolto: {resolvedIp}");
                    result.RequiresDnsResolve = true;
                    result.ResolvedIp = resolvedIp;
                    
                    // Prova a connettersi tramite IP
                    var ipReachable = await DnsResolver.TestConnectionAsync(resolvedIp, 443);
                    if (ipReachable)
                    {
                        result.IsReachable = true;
                        DebugWindow.AddDebugMessage($"✅ [DomainChecker] Raggiungibile tramite IP: {resolvedIp}");
                        return result;
                    }
                }
                
                // STEP 3: Prova domini alternativi noti
                DebugWindow.AddDebugMessage($"⚠️ [DomainChecker] Provo domini alternativi...");
                
                foreach (var altDomain in KNOWN_CB01_DOMAINS)
                {
                    if (altDomain.Equals(currentDomain, StringComparison.OrdinalIgnoreCase))
                        continue;
                    
                    var (altReachable, altFinalUrl, altStatus) = await CheckDomainWithRedirectAsync(altDomain);
                    
                    if (altReachable)
                    {
                        DebugWindow.AddDebugMessage($"✅ [DomainChecker] Dominio alternativo funzionante: {altDomain}");
                        
                        // Se c'è redirect, usa il dominio finale
                        if (!string.IsNullOrEmpty(altFinalUrl))
                        {
                            var finalDomain = ExtractDomain(altFinalUrl);
                            result.NewDomainDetected = $"https://{finalDomain}";
                        }
                        else
                        {
                            result.NewDomainDetected = altDomain;
                        }
                        
                        result.AlternativeDomainFound = altDomain;
                        return result;
                    }
                }
                
                // STEP 4: Nessun dominio raggiungibile
                DebugWindow.AddDebugMessage($"❌ [DomainChecker] Nessun dominio CB01 raggiungibile!");
                result.IsReachable = false;
                
                return result;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [DomainChecker] Errore: {ex.Message}");
                result.ErrorMessage = ex.Message;
                return result;
            }
        }
        
        /// <summary>
        /// 🌐 Verifica dominio seguendo i redirect HTTP
        /// </summary>
        private static async Task<(bool isReachable, string? finalUrl, int statusCode)> CheckDomainWithRedirectAsync(string domain)
        {
            try
            {
                // Configura HttpClient per seguire i redirect automaticamente
                var handler = new HttpClientHandler
                {
                    AllowAutoRedirect = true,
                    MaxAutomaticRedirections = 10,
                    ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true // Bypass SSL
                };
                
                using var client = new HttpClient(handler);
                client.Timeout = TimeSpan.FromSeconds(10);
                client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
                
                var response = await client.GetAsync(domain);
                
                // Ottieni URL finale dopo i redirect
                var finalUrl = response.RequestMessage?.RequestUri?.ToString();
                
                DebugWindow.AddDebugMessage($"🌐 [DomainChecker] {domain} -> Status: {(int)response.StatusCode}, Final: {finalUrl}");
                
                // Considera raggiungibile se status 2xx o 3xx
                var isReachable = (int)response.StatusCode >= 200 && (int)response.StatusCode < 400;
                
                return (isReachable, finalUrl, (int)response.StatusCode);
            }
            catch (HttpRequestException ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [DomainChecker] HTTP Error {domain}: {ex.Message}");
                return (false, null, 0);
            }
            catch (TaskCanceledException)
            {
                DebugWindow.AddDebugMessage($"⚠️ [DomainChecker] Timeout {domain}");
                return (false, null, 0);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [DomainChecker] Error {domain}: {ex.Message}");
                return (false, null, 0);
            }
        }
        
        /// <summary>
        /// 🔧 Estrae dominio da URL completo
        /// </summary>
        private static string ExtractDomain(string url)
        {
            try
            {
                var uri = new Uri(url);
                return uri.Host;
            }
            catch
            {
                return url.Replace("https://", "").Replace("http://", "").Split('/')[0];
            }
        }
        
        /// <summary>
        /// 💾 Applica nuovo dominio e auto-resolve DNS (salva anche IP manuale)
        /// </summary>
        public static async Task<bool> ApplyNewDomainAsync(string newDomain)
        {
            try
            {
                DebugWindow.AddDebugMessage($"💾 [DomainChecker] Applicazione nuovo dominio: {newDomain}");
                
                // Salva nuovo dominio
                CB01Config.SaveDominio(newDomain);
                
                // Auto-resolve DNS
                var ip = await CB01Config.AutoResolveIpAsync();
                
                if (!string.IsNullOrEmpty(ip))
                {
                    // IMPORTANTE: Salva IP anche come IP manuale per mostrarlo nel dialog
                    CB01Config.SaveIpManuale(ip);
                    DebugWindow.AddDebugMessage($"✅ [DomainChecker] Nuovo dominio applicato con IP salvato: {ip}");
                    return true;
                }
                
                DebugWindow.AddDebugMessage($"✅ [DomainChecker] Nuovo dominio applicato (senza IP specifico)");
                return true;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [DomainChecker] Errore applicazione: {ex.Message}");
                return false;
            }
        }
    }
    
    /// <summary>
    /// 📊 Risultato verifica dominio
    /// </summary>
    public class DomainCheckResult
    {
        public string OriginalDomain { get; set; } = "";
        public bool IsReachable { get; set; }
        public string? NewDomainDetected { get; set; }
        public string? AlternativeDomainFound { get; set; }
        public bool RequiresDnsResolve { get; set; }
        public string? ResolvedIp { get; set; }
        public string? ErrorMessage { get; set; }
        
        public bool HasNewDomain => !string.IsNullOrEmpty(NewDomainDetected);
        public bool HasAlternative => !string.IsNullOrEmpty(AlternativeDomainFound);
    }
}
