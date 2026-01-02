using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace SKYEmulator
{
    /// <summary>
    /// Temi disponibili per il WelcomeDialog
    /// </summary>
    public enum DialogTheme
    {
        SkyEmulator,    // Blu SKY (#0EA5FF)
        TweestSport,    // Verde Sport (#00C853)
        Tweest3         // Rosso Netflix (#E50914)
    }

    public partial class WelcomeDialog : Window
    {
        public string UserName { get; private set; } = "";
        private static readonly string USER_SETTINGS_FILE = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SKYEmulator",
            "tweest_user.txt"
        );
        private DialogTheme currentTheme = DialogTheme.SkyEmulator;
        private bool isFirstRun = true;

        public WelcomeDialog(DialogTheme theme = DialogTheme.SkyEmulator, bool firstRun = true)
        {
            InitializeComponent();
            currentTheme = theme;
            isFirstRun = firstRun;
            ApplyTheme(theme);
            SetupDialog();
            TxtUserName.Focus();
        }
        
        /// <summary>
        /// Configura il dialog in base al contesto (primo avvio o cambio nome)
        /// </summary>
        private void SetupDialog()
        {
            if (isFirstRun)
            {
                TxtTitle.Text = "🎉 Benvenuto in SKY Emulator!";
                BtnConfirm.Content = "🚀 Iniziamo!";
                BtnCancel.Content = "❌ Salta";
                TxtUserName.Text = "Inserisci il tuo nome...";
            }
            else
            {
                TxtTitle.Text = "✏️ Aggiorna Nome Utente";
                BtnConfirm.Content = "💾 Salva";
                BtnCancel.Content = "❌ Annulla";
                
                // Carica il nome esistente
                var existingName = LoadUserName();
                if (!string.IsNullOrWhiteSpace(existingName) && existingName != "Utente")
                {
                    TxtUserName.Text = existingName;
                    TxtUserName.SelectAll();
                }
                else
                {
                    TxtUserName.Text = "Inserisci il tuo nome...";
                }
            }
        }
        
        /// <summary>
        /// Applica il tema al dialog
        /// </summary>
        private void ApplyTheme(DialogTheme theme)
        {
            try
            {
                Color primaryColor;
                Color secondaryColor;
                string themeName;
                
                switch (theme)
                {
                    case DialogTheme.SkyEmulator:
                        primaryColor = Color.FromRgb(14, 165, 255);    // #0EA5FF - Blu SKY
                        secondaryColor = Color.FromRgb(51, 181, 255);  // Blu più chiaro
                        themeName = "SKY EMULATOR";
                        break;
                        
                    case DialogTheme.TweestSport:
                        primaryColor = Color.FromRgb(0, 200, 83);      // #00C853 - Verde Sport
                        secondaryColor = Color.FromRgb(51, 220, 103);  // Verde più chiaro
                        themeName = "TWEEST SPORT";
                        break;
                        
                    case DialogTheme.Tweest3:
                        primaryColor = Color.FromRgb(229, 9, 20);      // #E50914 - Rosso Netflix
                        secondaryColor = Color.FromRgb(249, 51, 62);   // Rosso più chiaro
                        themeName = "TWEEST 3";
                        break;
                        
                    default:
                        primaryColor = Color.FromRgb(14, 165, 255);
                        secondaryColor = Color.FromRgb(51, 181, 255);
                        themeName = "SKY EMULATOR";
                        break;
                }
                
                // Applica i colori agli elementi
                var primaryBrush = new SolidColorBrush(primaryColor);
                var secondaryBrush = new SolidColorBrush(secondaryColor);
                
                // Bordo principale
                MainBorder.BorderBrush = primaryBrush;
                
                // Header background
                HeaderBorder.Background = primaryBrush;
                
                // Titolo
                TxtTitle.Text = $"👋 BENVENUTO IN {themeName}";
                
                // Bordo input
                InputBorder.BorderBrush = primaryBrush;
                
                // Pulsante conferma
                BtnConfirm.Background = primaryBrush;
                
                // Aggiorna hover del pulsante conferma
                var confirmStyle = new Style(typeof(Button));
                confirmStyle.Setters.Add(new Setter(Button.TemplateProperty, CreateButtonTemplate(primaryColor, secondaryColor)));
                BtnConfirm.Style = confirmStyle;
                
                DebugWindow.AddDebugMessage($"🎨 [WelcomeDialog] Tema applicato: {theme}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [WelcomeDialog] Errore applicazione tema: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Crea un template per il pulsante con colori personalizzati
        /// </summary>
        private ControlTemplate CreateButtonTemplate(Color primaryColor, Color hoverColor)
        {
            var template = new ControlTemplate(typeof(Button));
            
            var border = new FrameworkElementFactory(typeof(System.Windows.Controls.Border));
            border.Name = "border";
            border.SetBinding(System.Windows.Controls.Border.BackgroundProperty, new Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
            border.SetValue(System.Windows.Controls.Border.CornerRadiusProperty, new CornerRadius(8));
            border.SetBinding(System.Windows.Controls.Border.PaddingProperty, new Binding("Padding") { RelativeSource = RelativeSource.TemplatedParent });
            
            var contentPresenter = new FrameworkElementFactory(typeof(ContentPresenter));
            contentPresenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentPresenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            
            border.AppendChild(contentPresenter);
            template.VisualTree = border;
            
            // Trigger per hover
            var hoverTrigger = new Trigger();
            hoverTrigger.Property = Button.IsMouseOverProperty;
            hoverTrigger.Value = true;
            hoverTrigger.Setters.Add(new Setter(System.Windows.Controls.Border.BackgroundProperty, new SolidColorBrush(hoverColor), "border"));
            
            template.Triggers.Add(hoverTrigger);
            
            return template;
        }

        /// <summary>
        /// Controlla se è il primo avvio o se il nome utente non è valido
        /// </summary>
        public static bool IsFirstRun()
        {
            if (!File.Exists(USER_SETTINGS_FILE))
                return true;
                
            try
            {
                var userName = LoadUserName();
                return string.IsNullOrWhiteSpace(userName) || userName == "Utente";
            }
            catch
            {
                return true;
            }
        }

        /// <summary>
        /// Carica il nome utente salvato
        /// </summary>
        public static string LoadUserName()
        {
            try
            {
                if (File.Exists(USER_SETTINGS_FILE))
                {
                    var content = File.ReadAllText(USER_SETTINGS_FILE).Trim();
                    return string.IsNullOrEmpty(content) ? "Utente" : content;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"⚠️ [User] Errore caricamento nome: {ex.Message}");
            }
            return "Utente";
        }

        /// <summary>
        /// Salva il nome utente
        /// </summary>
        private void SaveUserName(string name)
        {
            try
            {
                // Crea la cartella se non esiste
                var directory = Path.GetDirectoryName(USER_SETTINGS_FILE);
                if (!Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                
                File.WriteAllText(USER_SETTINGS_FILE, name.Trim());
                DebugWindow.AddDebugMessage($"✅ [User] Nome salvato in: {USER_SETTINGS_FILE}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [User] Errore salvataggio: {ex.Message}");
            }
        }

        /// <summary>
        /// Conferma nome utente
        /// </summary>
        private void BtnConfirm_Click(object sender, RoutedEventArgs e)
        {
            var name = TxtUserName.Text.Trim();
            
            if (string.IsNullOrEmpty(name) || name == "Inserisci il tuo nome...")
            {
                MessageBox.Show("⚠️ Inserisci un nome valido!", "Nome richiesto", 
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                TxtUserName.Focus();
                return;
            }

            if (name.Length < 2)
            {
                MessageBox.Show("⚠️ Il nome deve essere di almeno 2 caratteri!", "Nome troppo corto", 
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                TxtUserName.Focus();
                return;
            }

            if (name.Length > 20)
            {
                MessageBox.Show("⚠️ Il nome deve essere massimo 20 caratteri!", "Nome troppo lungo", 
                               MessageBoxButton.OK, MessageBoxImage.Warning);
                TxtUserName.Focus();
                return;
            }

            UserName = name;
            SaveUserName(name);
            
            MessageBox.Show($"🎉 Perfetto {name}!\n\nOra TWEEST ti conoscerà e potrà offrirti un'esperienza personalizzata.", 
                           "Benvenuto!", MessageBoxButton.OK, MessageBoxImage.Information);
            
            DialogResult = true;
            Close();
        }

        /// <summary>
        /// Salta configurazione nome
        /// </summary>
        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            if (isFirstRun)
            {
                // Primo avvio: permetti di saltare salvando valore di default
                UserName = "Utente";
                SaveUserName(UserName);
            }
            else
            {
                // Cambio nome: non modificare il valore salvato
                UserName = LoadUserName();
            }

            DialogResult = false;
            Close();
        }

        /// <summary>
        /// Gestisce focus textbox
        /// </summary>
        private void TxtUserName_GotFocus(object sender, RoutedEventArgs e)
        {
            if (TxtUserName.Text == "Inserisci il tuo nome...")
            {
                TxtUserName.Text = "";
            }
        }

        /// <summary>
        /// Gestisce perdita focus textbox
        /// </summary>
        private void TxtUserName_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtUserName.Text))
            {
                TxtUserName.Text = "Inserisci il tuo nome...";
            }
        }

        /// <summary>
        /// Gestisce tasti premuti
        /// </summary>
        private void TxtUserName_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                BtnConfirm_Click(sender, e);
            }
            else if (e.Key == Key.Escape)
            {
                BtnCancel_Click(sender, e);
            }
        }
    }
}
