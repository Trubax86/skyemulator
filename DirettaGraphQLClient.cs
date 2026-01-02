using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SKYEmulator
{
    /// <summary>
    /// 🔥 DIRETTA.IT GRAPHQL CLIENT - REVERSE ENGINEERING
    /// Endpoint: https://400.ds.lsapp.eu/pq_graphql
    /// Estrae dati live real-time: goal, punteggi, minuti, eventi
    /// </summary>
    public class DirettaGraphQLClient
    {
        private static readonly HttpClient httpClient;
        
        // 🔥 ENDPOINT GRAPHQL DIRETTA.IT (FlashScore) - CONFERMATO!
        private const string GRAPHQL_ENDPOINT = "https://400.ds.lsapp.eu/pq_graphql";
        
        static DirettaGraphQLClient()
        {
            // Decompressione automatica GZIP
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate
            };
            
            httpClient = new HttpClient(handler);
            
            // 🎭 BROWSER SPOOFING - Headers Diretta.it
            httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            httpClient.DefaultRequestHeaders.Add("Accept", "application/json, text/plain, */*");
            httpClient.DefaultRequestHeaders.Add("Accept-Language", "it-IT,it;q=0.9,en-US;q=0.8,en;q=0.7");
            httpClient.DefaultRequestHeaders.Add("Origin", "https://www.diretta.it");
            httpClient.DefaultRequestHeaders.Add("Referer", "https://www.diretta.it/calcio/");
            httpClient.DefaultRequestHeaders.Add("sec-ch-ua", "\"Not_A Brand\";v=\"8\", \"Chromium\";v=\"120\", \"Google Chrome\";v=\"120\"");
            httpClient.DefaultRequestHeaders.Add("sec-ch-ua-mobile", "?0");
            httpClient.DefaultRequestHeaders.Add("sec-ch-ua-platform", "\"Windows\"");
            httpClient.DefaultRequestHeaders.Add("sec-fetch-dest", "empty");
            httpClient.DefaultRequestHeaders.Add("sec-fetch-mode", "cors");
            httpClient.DefaultRequestHeaders.Add("sec-fetch-site", "cross-site");
            httpClient.DefaultRequestHeaders.Add("DNT", "1");
        }
        
        /// <summary>
        /// 🔥 TEST ENDPOINT - Prova richiesta GraphQL base
        /// </summary>
        public async Task<string> TestGraphQLEndpoint()
        {
            try
            {
                DebugWindow.AddDebugMessage($"🔥 [Diretta GraphQL] Test endpoint: {GRAPHQL_ENDPOINT}");
                
                // Query di test minimale
                // NOTA: Questa query è un esempio e deve essere sostituita con quella reale
                var testQuery = new
                {
                    operationName = "LiveEvents",
                    variables = new { },
                    query = "{ __typename }" // Query minima per testare connessione
                };
                
                var json = JsonConvert.SerializeObject(testQuery);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                
                DebugWindow.AddDebugMessage($"📤 [Diretta GraphQL] Invio query test...");
                
                var response = await httpClient.PostAsync(GRAPHQL_ENDPOINT, content);
                
                DebugWindow.AddDebugMessage($"📥 [Diretta GraphQL] Status: {response.StatusCode}");
                
                var responseText = await response.Content.ReadAsStringAsync();
                
                // Salva risposta per debug
                var debugPath = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                    "diretta_graphql_test.json"
                );
                System.IO.File.WriteAllText(debugPath, responseText);
                
                DebugWindow.AddDebugMessage($"💾 [Diretta GraphQL] Risposta salvata: {debugPath}");
                DebugWindow.AddDebugMessage($"📋 [Diretta GraphQL] Risposta: {responseText.Substring(0, Math.Min(500, responseText.Length))}");
                
                return responseText;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Diretta GraphQL] Errore: {ex.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// 🔥 ESTRAE MATCH LIVE CON PUNTEGGI E EVENTI REAL-TIME
        /// NOTA: Query GraphQL da completare con quella reale da DevTools
        /// </summary>
        public async Task<List<LiveMatch>> GetLiveMatchesWithEvents()
        {
            try
            {
                DebugWindow.AddDebugMessage($"🔥 [Diretta GraphQL] Richiesta dati live...");
                
                // ⚠️ QUESTA QUERY DEVE ESSERE SOSTITUITA CON QUELLA REALE DA DEVTOOLS!
                // Apri Chrome DevTools → Network → Cerca "pq_graphql" → Tab Payload
                var graphqlQuery = new
                {
                    operationName = "LiveEvents", // DA VERIFICARE
                    variables = new 
                    { 
                        // Variabili da scoprire
                    },
                    query = @"
                        query LiveEvents {
                            liveEvents {
                                id
                                homeTeam { name }
                                awayTeam { name }
                                score { home away }
                            }
                        }"
                };
                
                var json = JsonConvert.SerializeObject(graphqlQuery);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                
                DebugWindow.AddDebugMessage($"📤 [Diretta GraphQL] Query: {json.Substring(0, Math.Min(200, json.Length))}...");
                
                var response = await httpClient.PostAsync(GRAPHQL_ENDPOINT, content);
                
                DebugWindow.AddDebugMessage($"📥 [Diretta GraphQL] Status: {response.StatusCode}");
                
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    DebugWindow.AddDebugMessage($"❌ [Diretta GraphQL] Errore HTTP: {errorContent}");
                    
                    // Salva errore per debug
                    var errorPath = System.IO.Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                        "diretta_graphql_error.json"
                    );
                    System.IO.File.WriteAllText(errorPath, errorContent);
                    DebugWindow.AddDebugMessage($"💾 [Diretta GraphQL] Errore salvato: {errorPath}");
                    
                    return new List<LiveMatch>();
                }
                
                var responseJson = await response.Content.ReadAsStringAsync();
                
                DebugWindow.AddDebugMessage($"✅ [Diretta GraphQL] Risposta: {responseJson.Length} caratteri");
                
                // Salva risposta completa per debug
                var responsePath = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                    "diretta_graphql_response.json"
                );
                System.IO.File.WriteAllText(responsePath, responseJson);
                DebugWindow.AddDebugMessage($"💾 [Diretta GraphQL] Risposta salvata: {responsePath}");
                
                // Parse risposta
                var matches = ParseGraphQLResponse(responseJson);
                
                DebugWindow.AddDebugMessage($"🎯 [Diretta GraphQL] Estratti {matches.Count} match live!");
                
                return matches;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Diretta GraphQL] Eccezione: {ex.Message}");
                DebugWindow.AddDebugMessage($"📋 [Diretta GraphQL] Stack: {ex.StackTrace}");
                return new List<LiveMatch>();
            }
        }
        
        /// <summary>
        /// Parse risposta GraphQL e converti in LiveMatch
        /// </summary>
        private List<LiveMatch> ParseGraphQLResponse(string responseJson)
        {
            var matches = new List<LiveMatch>();
            
            try
            {
                DebugWindow.AddDebugMessage($"🔍 [Diretta GraphQL] Parsing risposta JSON...");
                
                var response = JObject.Parse(responseJson);
                
                // Log struttura risposta per debug
                DebugWindow.AddDebugMessage($"📋 [Diretta GraphQL] Campi root: {string.Join(", ", response.Properties().Select(p => p.Name))}");
                
                // Struttura tipica GraphQL: { "data": { ... } }
                var data = response["data"];
                if (data == null)
                {
                    DebugWindow.AddDebugMessage("⚠️ [Diretta GraphQL] Nessun campo 'data' nella risposta");
                    
                    // Controlla se ci sono errori GraphQL
                    var errors = response["errors"];
                    if (errors != null)
                    {
                        DebugWindow.AddDebugMessage($"❌ [Diretta GraphQL] Errori: {errors.ToString()}");
                    }
                    
                    return matches;
                }
                
                DebugWindow.AddDebugMessage($"📋 [Diretta GraphQL] Campi data: {string.Join(", ", data.Children().Select(c => ((JProperty)c).Name))}");
                
                // Cerca eventi live (il nome del campo può variare)
                JToken events = null;
                var possibleFields = new[] { "liveEvents", "events", "matches", "games", "fixtures" };
                
                foreach (var field in possibleFields)
                {
                    events = data[field];
                    if (events != null)
                    {
                        DebugWindow.AddDebugMessage($"✅ [Diretta GraphQL] Trovato campo: {field}");
                        break;
                    }
                }
                
                if (events == null)
                {
                    DebugWindow.AddDebugMessage("⚠️ [Diretta GraphQL] Nessun campo eventi trovato");
                    return matches;
                }
                
                if (!events.HasValues)
                {
                    DebugWindow.AddDebugMessage("⚠️ [Diretta GraphQL] Campo eventi vuoto");
                    return matches;
                }
                
                DebugWindow.AddDebugMessage($"📊 [Diretta GraphQL] Trovati {events.Count()} eventi");
                
                // Parse ogni evento
                int parsed = 0;
                foreach (var evt in events)
                {
                    try
                    {
                        // Log struttura evento per debug (solo primo evento)
                        if (parsed == 0)
                        {
                            DebugWindow.AddDebugMessage($"📋 [Diretta GraphQL] Campi evento: {string.Join(", ", evt.Children().Select(c => ((JProperty)c).Name))}");
                        }
                        
                        var match = new LiveMatch
                        {
                            MatchId = evt["id"]?.ToString() ?? Guid.NewGuid().ToString(),
                            HomeTeam = evt["homeTeam"]?["name"]?.ToString() ?? "Unknown",
                            AwayTeam = evt["awayTeam"]?["name"]?.ToString() ?? "Unknown",
                            HomeScore = (int?)(evt["score"]?["home"]) ?? 0,
                            AwayScore = (int?)(evt["score"]?["away"]) ?? 0,
                            League = evt["tournament"]?["name"]?.ToString() ?? evt["league"]?["name"]?.ToString() ?? "",
                            Sport = "Calcio",
                            IsLive = true,
                            LastUpdate = DateTime.Now
                        };
                        
                        // Estrai minuto di gioco
                        var time = evt["time"];
                        if (time != null)
                        {
                            var minute = (int?)(time["minute"]) ?? (int?)(time["currentPeriodStartTimestamp"]) ?? 0;
                            match.Status = $"{minute}'";
                        }
                        else
                        {
                            match.Status = evt["status"]?.ToString() ?? "LIVE";
                        }
                        
                        matches.Add(match);
                        parsed++;
                        
                        if (parsed <= 3)
                        {
                            DebugWindow.AddDebugMessage($"✅ [Diretta GraphQL] Match {parsed}: {match.HomeTeam} {match.HomeScore}-{match.AwayScore} {match.AwayTeam} ({match.Status})");
                        }
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [Diretta GraphQL] Errore parsing evento: {ex.Message}");
                    }
                }
                
                DebugWindow.AddDebugMessage($"✅ [Diretta GraphQL] Parsed {parsed} match su {events.Count()}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Diretta GraphQL] Errore parsing: {ex.Message}");
            }
            
            return matches;
        }
    }
}
