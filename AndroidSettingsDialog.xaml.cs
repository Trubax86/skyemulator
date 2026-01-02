using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Newtonsoft.Json;

namespace SKYEmulator
{
    public partial class AndroidSettingsDialog : Window
    {
        private const string SETTINGS_FILE = @"C:\SKYEmulator\android_settings.json";

        public class AndroidSettings
        {
            public int RAM { get; set; } = 4096;
            public int Cores { get; set; } = 4;
            public string GPU { get; set; } = "host";
            public string Resolution { get; set; } = "1920x1080";
        }

        public AndroidSettings Settings { get; private set; }

        public AndroidSettingsDialog()
        {
            InitializeComponent();
            
            // Carica impostazioni salvate
            LoadSettings();
            
            // Event handlers per aggiornare i label
            SliderRAM.ValueChanged += (s, e) => {
                TxtRAM.Text = $"{(int)SliderRAM.Value} MB";
            };
            
            SliderCores.ValueChanged += (s, e) => {
                TxtCores.Text = $"{(int)SliderCores.Value} cores";
            };
        }

        private void LoadSettings()
        {
            try
            {
                if (File.Exists(SETTINGS_FILE))
                {
                    var json = File.ReadAllText(SETTINGS_FILE);
                    Settings = JsonConvert.DeserializeObject<AndroidSettings>(json) ?? new AndroidSettings();
                }
                else
                {
                    Settings = new AndroidSettings();
                }

                // Applica impostazioni ai controlli
                SliderRAM.Value = Settings.RAM;
                SliderCores.Value = Settings.Cores;
                
                // GPU
                switch (Settings.GPU)
                {
                    case "auto": CmbGPU.SelectedIndex = 0; break;
                    case "host": CmbGPU.SelectedIndex = 1; break;
                    case "swiftshader_indirect": CmbGPU.SelectedIndex = 2; break;
                    case "guest": CmbGPU.SelectedIndex = 3; break;
                    default: CmbGPU.SelectedIndex = 1; break;
                }
                
                // Risoluzione
                switch (Settings.Resolution)
                {
                    case "1280x720": CmbResolution.SelectedIndex = 0; break;
                    case "1920x1080": CmbResolution.SelectedIndex = 1; break;
                    case "2560x1440": CmbResolution.SelectedIndex = 2; break;
                    default: CmbResolution.SelectedIndex = 1; break;
                }

                DebugWindow.AddDebugMessage($"⚙️ [Settings] Impostazioni caricate: RAM={Settings.RAM}MB, Cores={Settings.Cores}, GPU={Settings.GPU}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Settings] Errore caricamento: {ex.Message}");
                Settings = new AndroidSettings();
            }
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Leggi valori dai controlli
                Settings.RAM = (int)SliderRAM.Value;
                Settings.Cores = (int)SliderCores.Value;
                
                // GPU
                var gpuItem = (ComboBoxItem)CmbGPU.SelectedItem;
                Settings.GPU = gpuItem.Content.ToString().Split(' ')[0];
                
                // Risoluzione
                var resItem = (ComboBoxItem)CmbResolution.SelectedItem;
                Settings.Resolution = resItem.Content.ToString().Split(' ')[0];

                // Salva su file
                var json = JsonConvert.SerializeObject(Settings, Formatting.Indented);
                Directory.CreateDirectory(Path.GetDirectoryName(SETTINGS_FILE));
                File.WriteAllText(SETTINGS_FILE, json);

                DebugWindow.AddDebugMessage($"✅ [Settings] Impostazioni salvate: RAM={Settings.RAM}MB, Cores={Settings.Cores}, GPU={Settings.GPU}, Res={Settings.Resolution}");

                MessageBox.Show(
                    "✅ Impostazioni salvate con successo!\n\n" +
                    "Le nuove impostazioni saranno applicate al prossimo avvio dell'emulatore.\n\n" +
                    "Riavvia SKY Emulator per applicare i cambiamenti.",
                    "Impostazioni Salvate",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Settings] Errore salvataggio: {ex.Message}");
                MessageBox.Show(
                    $"❌ Errore salvataggio impostazioni:\n\n{ex.Message}",
                    "Errore",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        // Metodo statico per caricare le impostazioni
        public static AndroidSettings LoadEmulatorSettings()
        {
            try
            {
                if (File.Exists(SETTINGS_FILE))
                {
                    var json = File.ReadAllText(SETTINGS_FILE);
                    return JsonConvert.DeserializeObject<AndroidSettings>(json) ?? new AndroidSettings();
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Settings] Errore caricamento: {ex.Message}");
            }

            return new AndroidSettings();
        }
    }
}
