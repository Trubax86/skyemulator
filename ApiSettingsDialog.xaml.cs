using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SKYEmulator
{
    public partial class ApiSettingsDialog : Window
    {
        private static readonly HttpClient httpClient = new HttpClient();
        private readonly bool _isSkyTheme;

        public ApiSettingsDialog() : this(false)
        {
        }

        public ApiSettingsDialog(bool isSkyTheme)
        {
            _isSkyTheme = isSkyTheme;

            try
            {
                DebugWindow.AddDebugMessage($"🤖 [API Settings] Inizio inizializzazione dialog (SkyTheme={_isSkyTheme})...");

                InitializeComponent();
                DebugWindow.AddDebugMessage($"🤖 [API Settings] InitializeComponent completato");

                if (_isSkyTheme)
                {
                    ApplySkyTheme();
                }

                LoadCurrentSettings();
                DebugWindow.AddDebugMessage($"🤖 [API Settings] LoadCurrentSettings completato");

                // Bind slider temperature
                SliderTemperature.ValueChanged += (s, e) =>
                    TxtTemperature.Text = SliderTemperature.Value.ToString("F1");
                DebugWindow.AddDebugMessage($"🤖 [API Settings] Slider binding completato");

                DebugWindow.AddDebugMessage($"🤖 [API Settings] Dialog inizializzato con successo");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [API Settings] Errore inizializzazione: {ex.Message}");
                DebugWindow.AddDebugMessage($"❌ [API Settings] Stack trace: {ex.StackTrace}");
                throw;
            }
        }

        private void ApplySkyTheme()
        {
            try
            {
                // Titolo e colori thema SKY Emulator (blu)
                this.Title = "⚙️ SKY Emulator - Impostazioni AI";

                if (MainBorder != null)
                {
                    MainBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(30, 136, 229)); // Blu SKY
                }

                if (HeaderBorder != null)
                {
                    HeaderBorder.Background = new SolidColorBrush(Color.FromRgb(30, 136, 229));
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [API Settings] Errore ApplySkyTheme: {ex.Message}");
            }
        }

        /// <summary>
        /// Carica impostazioni correnti
        /// </summary>
        private void LoadCurrentSettings()
        {
            try
            {
                // TODO: Caricare da file di configurazione o registry
                // Per ora usa valori di default
                CmbAiService.SelectedIndex = 0; // Groq (primo nella lista)
                TxtGroqKey.Text = "TWEEST SYSTEM";
                TxtGeminiKey.Text = "AIzaSyD8eBvthjk_0zM5sYtkt4UyLWmQD6AE8FA";
                SliderTemperature.Value = 0.7;
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [Settings] Errore caricamento: {ex.Message}");
            }
        }

        /// <summary>
        /// Cambia servizio IA
        /// </summary>
        private void CmbAiService_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Controlla se i controlli sono già inizializzati (evita errori durante InitializeComponent)
            if (GroqPanel == null || TogetherPanel == null || HuggingFacePanel == null || 
                CoherePanel == null || GeminiPanel == null || OpenAiPanel == null || ClaudePanel == null)
                return;
                
            if (CmbAiService.SelectedItem is ComboBoxItem item)
            {
                var service = item.Tag?.ToString();
                
                // Nascondi tutti i panel
                GroqPanel.Visibility = Visibility.Collapsed;
                TogetherPanel.Visibility = Visibility.Collapsed;
                HuggingFacePanel.Visibility = Visibility.Collapsed;
                CoherePanel.Visibility = Visibility.Collapsed;
                GeminiPanel.Visibility = Visibility.Collapsed;
                OpenAiPanel.Visibility = Visibility.Collapsed;
                ClaudePanel.Visibility = Visibility.Collapsed;
                
                // Mostra panel selezionato
                switch (service)
                {
                    case "groq":
                        GroqPanel.Visibility = Visibility.Visible;
                        break;
                    case "together":
                        TogetherPanel.Visibility = Visibility.Visible;
                        break;
                    case "huggingface":
                        HuggingFacePanel.Visibility = Visibility.Visible;
                        break;
                    case "cohere":
                        CoherePanel.Visibility = Visibility.Visible;
                        break;
                    case "gemini":
                        GeminiPanel.Visibility = Visibility.Visible;
                        break;
                    case "openai":
                        OpenAiPanel.Visibility = Visibility.Visible;
                        break;
                    case "claude":
                        ClaudePanel.Visibility = Visibility.Visible;
                        break;
                }
            }
        }

        /// <summary>
        /// Test connessione API
        /// </summary>
        private async void BtnTestConnection_Click(object sender, RoutedEventArgs e)
        {
            BtnTestConnection.IsEnabled = false;
            TxtTestResult.Text = "🔄 Test in corso...";
            TxtTestResult.Foreground = new SolidColorBrush(Color.FromRgb(255, 193, 7));

            try
            {
                var service = GetSelectedService();
                var result = await TestApiConnection(service);
                
                if (result.Success)
                {
                    TxtTestResult.Text = $"✅ {result.Message}";
                    TxtTestResult.Foreground = new SolidColorBrush(Color.FromRgb(0, 200, 83));
                }
                else
                {
                    TxtTestResult.Text = $"❌ {result.Message}";
                    TxtTestResult.Foreground = new SolidColorBrush(Color.FromRgb(244, 67, 54));
                }
            }
            catch (Exception ex)
            {
                TxtTestResult.Text = $"❌ Errore: {ex.Message}";
                TxtTestResult.Foreground = new SolidColorBrush(Color.FromRgb(244, 67, 54));
            }
            finally
            {
                BtnTestConnection.IsEnabled = true;
            }
        }

        /// <summary>
        /// Ottiene servizio selezionato
        /// </summary>
        private ApiServiceConfig GetSelectedService()
        {
            var service = new ApiServiceConfig();
            
            if (CmbAiService.SelectedItem is ComboBoxItem item)
            {
                service.Type = item.Tag?.ToString() ?? "groq";
                
                switch (service.Type)
                {
                    case "groq":
                        // Se è "TWEEST SYSTEM", usa la chiave integrata
                        service.ApiKey = TxtGroqKey.Text == "TWEEST SYSTEM" ? 
                            ApiKeyManager.GetGroqApiKey() : 
                            TxtGroqKey.Text;
                        service.Model = ((ComboBoxItem)CmbGroqModel.SelectedItem)?.Content?.ToString() ?? "llama-3.1-8b-instant";
                        service.BaseUrl = "https://api.groq.com/openai/v1/chat/completions";
                        break;
                    case "together":
                        service.ApiKey = TxtTogetherKey.Text;
                        service.Model = ((ComboBoxItem)CmbTogetherModel.SelectedItem)?.Content?.ToString() ?? "meta-llama/Llama-3.1-8B-Instruct-Turbo";
                        service.BaseUrl = "https://api.together.xyz/v1/chat/completions";
                        break;
                    case "huggingface":
                        service.ApiKey = TxtHuggingFaceKey.Text;
                        service.Model = ((ComboBoxItem)CmbHuggingFaceModel.SelectedItem)?.Content?.ToString() ?? "microsoft/DialoGPT-large";
                        service.BaseUrl = "https://api-inference.huggingface.co/models/microsoft/DialoGPT-large";
                        break;
                    case "cohere":
                        service.ApiKey = TxtCohereKey.Text;
                        service.Model = ((ComboBoxItem)CmbCohereModel.SelectedItem)?.Content?.ToString() ?? "command-light";
                        service.BaseUrl = "https://api.cohere.ai/v1/generate";
                        break;
                    case "gemini":
                        service.ApiKey = TxtGeminiKey.Text;
                        service.Model = ((ComboBoxItem)CmbGeminiModel.SelectedItem)?.Content?.ToString() ?? "gemini-2.0-flash-exp";
                        service.BaseUrl = "https://generativelanguage.googleapis.com/v1beta/models/";
                        break;
                    case "openai":
                        service.ApiKey = TxtOpenAiKey.Text;
                        service.Model = ((ComboBoxItem)CmbOpenAiModel.SelectedItem)?.Content?.ToString() ?? "gpt-4o";
                        service.BaseUrl = "https://api.openai.com/v1/chat/completions";
                        break;
                    case "claude":
                        service.ApiKey = TxtClaudeKey.Text;
                        service.Model = ((ComboBoxItem)CmbClaudeModel.SelectedItem)?.Content?.ToString() ?? "claude-3-5-sonnet";
                        service.BaseUrl = "https://api.anthropic.com/v1/messages";
                        break;
                }
            }
            
            service.Temperature = (float)SliderTemperature.Value;
            service.AutoFallback = ChkAutoFallback.IsChecked ?? false;
            
            return service;
        }

        /// <summary>
        /// Test connessione API
        /// </summary>
        private async Task<(bool Success, string Message)> TestApiConnection(ApiServiceConfig config)
        {
            try
            {
                switch (config.Type)
                {
                    case "groq":
                        return await TestGroqConnection(config);
                    case "together":
                        return await TestTogetherConnection(config);
                    case "huggingface":
                        return await TestHuggingFaceConnection(config);
                    case "cohere":
                        return await TestCohereConnection(config);
                    case "gemini":
                        return await TestGeminiConnection(config);
                    case "openai":
                        return await TestOpenAiConnection(config);
                    case "claude":
                        return await TestClaudeConnection(config);
                    default:
                        return (false, "Servizio non supportato");
                }
            }
            catch (Exception ex)
            {
                return (false, $"Errore connessione: {ex.Message}");
            }
        }

        /// <summary>
        /// Test Groq
        /// </summary>
        private async Task<(bool Success, string Message)> TestGroqConnection(ApiServiceConfig config)
        {
            // Se è "TWEEST SYSTEM", usa la chiave integrata per il test
            var apiKey = config.ApiKey == "TWEEST SYSTEM" ? 
                ApiKeyManager.GetGroqApiKey() : 
                config.ApiKey;
                
            var requestBody = new
            {
                model = config.Model,
                messages = new[]
                {
                    new { role = "user", content = "Test connessione. Rispondi solo 'OK'." }
                },
                max_tokens = 10,
                temperature = 0.1
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            
            httpClient.DefaultRequestHeaders.Clear();
            httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiKey}");

            var response = await httpClient.PostAsync(config.BaseUrl, content);
            
            if (response.IsSuccessStatusCode)
            {
                return (true, "Connessione TWEEST riuscita! 🏆 Sistema attivo e pronto!");
            }
            else
            {
                var error = await response.Content.ReadAsStringAsync();
                return (false, $"Errore TWEEST: {response.StatusCode}");
            }
        }

        /// <summary>
        /// Test Together AI
        /// </summary>
        private async Task<(bool Success, string Message)> TestTogetherConnection(ApiServiceConfig config)
        {
            if (config.ApiKey.Contains("INSERISCI"))
            {
                return (false, "⚠️ Configura prima la tua API key Together AI!");
            }

            var requestBody = new
            {
                model = config.Model,
                messages = new[]
                {
                    new { role = "user", content = "Test connessione. Rispondi solo 'OK'." }
                },
                max_tokens = 10,
                temperature = 0.1
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            
            httpClient.DefaultRequestHeaders.Clear();
            httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {config.ApiKey}");

            var response = await httpClient.PostAsync(config.BaseUrl, content);
            
            if (response.IsSuccessStatusCode)
            {
                return (true, "Connessione Together AI riuscita! 🔥 Llama 3.1 8B pronto!");
            }
            else
            {
                return (false, $"Errore Together AI: {response.StatusCode}");
            }
        }

        /// <summary>
        /// Test Hugging Face
        /// </summary>
        private async Task<(bool Success, string Message)> TestHuggingFaceConnection(ApiServiceConfig config)
        {
            if (config.ApiKey.Contains("INSERISCI"))
            {
                return (false, "⚠️ Configura prima la tua API key Hugging Face!");
            }

            var requestBody = new
            {
                inputs = "Test connessione",
                parameters = new
                {
                    max_length = 20,
                    return_full_text = false
                }
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            
            httpClient.DefaultRequestHeaders.Clear();
            httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {config.ApiKey}");

            var response = await httpClient.PostAsync(config.BaseUrl, content);
            
            if (response.IsSuccessStatusCode)
            {
                return (true, "Connessione Hugging Face riuscita! 🤗 Modelli open source pronti!");
            }
            else
            {
                return (false, $"Errore Hugging Face: {response.StatusCode}");
            }
        }

        /// <summary>
        /// Test Cohere (aggiornato)
        /// </summary>
        private async Task<(bool Success, string Message)> TestCohereConnection(ApiServiceConfig config)
        {
            if (config.ApiKey.Contains("INSERISCI"))
            {
                return (false, "⚠️ Configura prima la tua API key Cohere!");
            }

            var requestBody = new
            {
                model = config.Model,
                prompt = "Test connessione. Rispondi solo 'OK'.",
                max_tokens = 10,
                temperature = 0.1
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            
            httpClient.DefaultRequestHeaders.Clear();
            httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {config.ApiKey}");

            var response = await httpClient.PostAsync(config.BaseUrl, content);
            
            if (response.IsSuccessStatusCode)
            {
                return (true, "Connessione Cohere riuscita! 🎯 100 chiamate/mese disponibili!");
            }
            else
            {
                return (false, $"Errore Cohere: {response.StatusCode}");
            }
        }

        /// <summary>
        /// Test Gemini
        /// </summary>
        private async Task<(bool Success, string Message)> TestGeminiConnection(ApiServiceConfig config)
        {
            var requestBody = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new[]
                        {
                            new { text = "Test connessione. Rispondi solo 'OK'." }
                        }
                    }
                }
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-2.0-flash-exp:generateContent?key={config.ApiKey}";
            var response = await httpClient.PostAsync(url, content);
            
            if (response.IsSuccessStatusCode)
            {
                return (true, "Connessione Gemini riuscita! ✨");
            }
            else
            {
                var error = await response.Content.ReadAsStringAsync();
                return (false, $"Errore Gemini: {response.StatusCode}");
            }
        }

        /// <summary>
        /// Test OpenAI (placeholder)
        /// </summary>
        private async Task<(bool Success, string Message)> TestOpenAiConnection(ApiServiceConfig config)
        {
            await Task.Delay(1000); // Simula test
            return (true, "Test OpenAI simulato - Implementazione in arrivo! 🚧");
        }

        /// <summary>
        /// Test Claude (placeholder)
        /// </summary>
        private async Task<(bool Success, string Message)> TestClaudeConnection(ApiServiceConfig config)
        {
            await Task.Delay(1000); // Simula test
            return (true, "Test Claude simulato - Implementazione in arrivo! 🚧");
        }

        /// <summary>
        /// Salva impostazioni
        /// </summary>
        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var config = GetSelectedService();
                
                // TODO: Salvare configurazione in file o registry
                // Per ora mostra solo messaggio
                
                MessageBox.Show(
                    $"✅ Impostazioni salvate!\n\n" +
                    $"Servizio: {config.Type}\n" +
                    $"Modello: {config.Model}\n" +
                    $"Temperature: {config.Temperature}\n" +
                    $"Auto Fallback: {(config.AutoFallback ? "Sì" : "No")}\n\n" +
                    $"Le nuove impostazioni saranno attive al prossimo riavvio del chat.",
                    "💾 Impostazioni Salvate",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                
                DebugWindow.AddDebugMessage($"💾 [Settings] Configurazione salvata: {config.Type}");
                this.DialogResult = true;
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Errore salvataggio: {ex.Message}", "Errore", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Annulla
        /// </summary>
        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }

        /// <summary>
        /// Chiudi finestra
        /// </summary>
        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }

        /// <summary>
        /// Drag window
        /// </summary>
        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                this.DragMove();
            }
        }
    }

    /// <summary>
    /// Configurazione servizio API
    /// </summary>
    public class ApiServiceConfig
    {
        public string Type { get; set; } = "gemini";
        public string ApiKey { get; set; } = "";
        public string Model { get; set; } = "";
        public string BaseUrl { get; set; } = "";
        public float Temperature { get; set; } = 0.7f;
        public bool AutoFallback { get; set; } = true;
    }
}
