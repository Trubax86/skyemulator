using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace SKYEmulator
{
    public partial class SettingsDialog : Window
    {
        private string _selectedLanguage = "it";
        private string _originalLanguage = "it";
        private bool _hasChanges = false;

        public SettingsDialog()
        {
            InitializeComponent();
            Loaded += SettingsDialog_Loaded;
            
            // Salva lingua originale
            _originalLanguage = LocalizationManager.Instance.CurrentLanguage;
            _selectedLanguage = _originalLanguage;
            
            // Sottoscrivi al cambio lingua
            LocalizationManager.Instance.LanguageChanged += OnLanguageChanged;
        }

        private void OnLanguageChanged(object? sender, EventArgs e)
        {
            ApplyTranslations();
        }

        private void ApplyTranslations()
        {
            var loc = LocalizationManager.Instance;
            
            // Titolo finestra
            this.Title = $"{loc.GetString("Settings")} - SKY Emulator";
            
            // Menu laterale
            BtnTabSettings.Content = $"⚙️ {loc.GetString("Settings")}";
            BtnTabApps.Content = $"📱 {loc.GetString("AppManagement")}";
            BtnTabDisclaimer.Content = $"⚠️ {loc.GetString("Disclaimer")}";
            BtnTabInfo.Content = $"ℹ️ {loc.GetString("Info")}";
            
            // Tab Impostazioni
            TxtSelectLanguage.Text = $"🌍 {loc.GetString("SelectLanguage")}";
            TxtLanguageDescription.Text = GetLanguageDescription();
            
            // Tab Gestione App
            TxtSelectApps.Text = loc.GetString("SelectAppsToShow");
            
            // Aggiorna anche le card app se il tab è aperto
            if (TabApps.Visibility == Visibility.Visible)
            {
                LoadAppsTab();
            }
            
            DebugWindow.AddDebugMessage($"🌍 [SettingsDialog] Traduzioni applicate: {loc.CurrentLanguage}");
        }

        private string GetLanguageDescription()
        {
            var lang = LocalizationManager.Instance.CurrentLanguage;
            return lang switch
            {
                "it" => "Scegli la lingua dell'interfaccia. Le modifiche verranno applicate immediatamente.",
                "en" => "Choose the interface language. Changes will be applied immediately.",
                "de" => "Wählen Sie die Schnittstellensprache. Änderungen werden sofort angewendet.",
                "fr" => "Choisissez la langue de l'interface. Les modifications seront appliquées immédiatement.",
                "es" => "Elige el idioma de la interfaz. Los cambios se aplicarán inmediatamente.",
                _ => "Scegli la lingua dell'interfaccia. Le modifiche verranno applicate immediatamente."
            };
        }

        private string GetSaveButtonText()
        {
            var lang = LocalizationManager.Instance.CurrentLanguage;
            return lang switch
            {
                "it" => "Salva e Applica",
                "en" => "Save and Apply",
                "de" => "Speichern und Anwenden",
                "fr" => "Enregistrer et Appliquer",
                "es" => "Guardar y Aplicar",
                _ => "Salva e Applica"
            };
        }

        private void SettingsDialog_Loaded(object sender, RoutedEventArgs e)
        {
            LoadSettings();
            UpdateLanguageSelection();
            ApplyTranslations();
        }

        private void LoadSettings()
        {
            try
            {
                // Carica lingua corrente
                _selectedLanguage = LocalizationManager.Instance.CurrentLanguage;
                DebugWindow.AddDebugMessage($"🌍 [Settings] Lingua caricata: {_selectedLanguage}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Settings] Errore caricamento: {ex.Message}");
                _selectedLanguage = "it";
            }
        }

        // =====================================================
        // SELEZIONE LINGUA CON BANDIERE
        // =====================================================

        private void LangIT_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            _selectedLanguage = "it";
            UpdateLanguageSelection();
        }

        private void LangEN_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            _selectedLanguage = "en";
            UpdateLanguageSelection();
        }

        private void LangDE_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            _selectedLanguage = "de";
            UpdateLanguageSelection();
        }

        private void LangFR_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            _selectedLanguage = "fr";
            UpdateLanguageSelection();
        }

        private void LangES_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            _selectedLanguage = "es";
            UpdateLanguageSelection();
        }

        private void UpdateLanguageSelection()
        {
            // Controlla se ci sono modifiche
            CheckForChanges();
            
            // Reset tutti i bordi e check
            LangIT.BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(80, 255, 255, 255));
            LangIT.BorderThickness = new Thickness(1);
            LangIT.Effect = null;
            CheckIT.Visibility = Visibility.Collapsed;

            LangEN.BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(80, 255, 255, 255));
            LangEN.BorderThickness = new Thickness(1);
            LangEN.Effect = null;
            CheckEN.Visibility = Visibility.Collapsed;

            LangDE.BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(80, 255, 255, 255));
            LangDE.BorderThickness = new Thickness(1);
            LangDE.Effect = null;
            CheckDE.Visibility = Visibility.Collapsed;

            LangFR.BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(80, 255, 255, 255));
            LangFR.BorderThickness = new Thickness(1);
            LangFR.Effect = null;
            CheckFR.Visibility = Visibility.Collapsed;

            LangES.BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(80, 255, 255, 255));
            LangES.BorderThickness = new Thickness(1);
            LangES.Effect = null;
            CheckES.Visibility = Visibility.Collapsed;

            // Evidenzia lingua selezionata
            Border selectedBorder = null;
            TextBlock selectedCheck = null;

            switch (_selectedLanguage)
            {
                case "it":
                    selectedBorder = LangIT;
                    selectedCheck = CheckIT;
                    break;
                case "en":
                    selectedBorder = LangEN;
                    selectedCheck = CheckEN;
                    break;
                case "de":
                    selectedBorder = LangDE;
                    selectedCheck = CheckDE;
                    break;
                case "fr":
                    selectedBorder = LangFR;
                    selectedCheck = CheckFR;
                    break;
                case "es":
                    selectedBorder = LangES;
                    selectedCheck = CheckES;
                    break;
            }

            if (selectedBorder != null && selectedCheck != null)
            {
                selectedBorder.BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(14, 165, 255));
                selectedBorder.BorderThickness = new Thickness(3);
                selectedBorder.Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = System.Windows.Media.Color.FromRgb(14, 165, 255),
                    BlurRadius = 15,
                    ShadowDepth = 0,
                    Opacity = 0.5
                };
                selectedCheck.Visibility = Visibility.Visible;
            }
            
            // Aggiorna i disclaimer con la lingua selezionata
            UpdateDisclaimers();
        }
        
        private void CheckForChanges()
        {
            // Controlla se la lingua è cambiata
            _hasChanges = _selectedLanguage != _originalLanguage;
            
            // Aggiorna UI pulsanti
            UpdateFooterButtons();
        }
        
        private void UpdateFooterButtons()
        {
            if (_hasChanges)
            {
                // Mostra pulsante Annulla e cambia testo Chiudi
                BtnCancel.Visibility = Visibility.Visible;
                BtnClose.Content = "💾 Salva e Chiudi";
                BtnClose.Width = 180;
            }
            else
            {
                // Nascondi pulsante Annulla e ripristina testo Chiudi
                BtnCancel.Visibility = Visibility.Collapsed;
                BtnClose.Content = "Chiudi";
                BtnClose.Width = 150;
            }
        }
        
        private void UpdateDisclaimers()
        {
            if (!DisclaimerTranslations.Translations.ContainsKey(_selectedLanguage))
                return;
                
            var texts = DisclaimerTranslations.Translations[_selectedLanguage];
            
            try
            {
                // Aggiorna i disclaimer cercando i TextBlock nel TabDisclaimer
                UpdateDisclaimerTextBlocks(TabDisclaimer, texts);
                
                DebugWindow.AddDebugMessage($"✅ [Settings] Disclaimer aggiornati per lingua: {_selectedLanguage}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Settings] Errore aggiornamento disclaimer: {ex.Message}");
            }
        }
        
        private void UpdateDisclaimerTextBlocks(StackPanel parent, DisclaimerTexts texts)
        {
            int disclaimerIndex = 0; // 0=General, 1=Tweest, 2=IPTV, 3=Limitation
            
            foreach (var child in parent.Children)
            {
                if (child is Border border && border.Child is StackPanel stack)
                {
                    bool titleUpdated = false;
                    bool textUpdated = false;
                    
                    foreach (var item in stack.Children)
                    {
                        if (item is TextBlock tb)
                        {
                            // Primo TextBlock = Titolo, Secondo = Testo
                            if (!titleUpdated)
                            {
                                // Aggiorna titolo
                                switch (disclaimerIndex)
                                {
                                    case 0: tb.Text = texts.GeneralTitle; break;
                                    case 1: tb.Text = texts.TweestTitle; break;
                                    case 2: tb.Text = texts.IptvTitle; break;
                                    case 3: tb.Text = texts.LimitationTitle; break;
                                }
                                titleUpdated = true;
                            }
                            else if (!textUpdated && tb.TextWrapping == TextWrapping.Wrap)
                            {
                                // Aggiorna testo
                                switch (disclaimerIndex)
                                {
                                    case 0: tb.Text = texts.GeneralText; break;
                                    case 1: tb.Text = texts.TweestText; break;
                                    case 2: tb.Text = texts.IptvText; break;
                                    case 3: tb.Text = texts.LimitationText; break;
                                }
                                textUpdated = true;
                            }
                        }
                    }
                    
                    if (titleUpdated && textUpdated)
                    {
                        disclaimerIndex++;
                    }
                }
            }
        }


        private string GetLanguageName(string code)
        {
            return code switch
            {
                "it" => "Italiano",
                "en" => "English",
                "de" => "Deutsch",
                "fr" => "Français",
                "es" => "Español",
                _ => "Italiano"
            };
        }


        private void ShowStatus(string message)
        {
            StatusText.Text = $"✓ {message}";
            
            var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300));
            StatusText.BeginAnimation(OpacityProperty, fadeIn);

            var timer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(3)
            };
            timer.Tick += (s, e) =>
            {
                var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(300));
                StatusText.BeginAnimation(OpacityProperty, fadeOut);
                timer.Stop();
            };
            timer.Start();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            if (_hasChanges)
            {
                // Salva e applica la lingua prima di chiudere
                LocalizationManager.Instance.SetLanguage(_selectedLanguage);
                DebugWindow.AddDebugMessage($"💾 [Settings] Lingua salvata e applicata: {_selectedLanguage}");
                DialogResult = true;
            }
            else
            {
                // Nessuna modifica, chiudi semplicemente
                DialogResult = false;
            }
            
            Close();
        }
        
        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            // Ripristina lingua originale
            _selectedLanguage = _originalLanguage;
            _hasChanges = false;
            
            // Aggiorna UI
            UpdateLanguageSelection();
            UpdateFooterButtons();
            
            DebugWindow.AddDebugMessage($"❌ [Settings] Modifiche annullate, lingua ripristinata: {_originalLanguage}");
            
            // Mostra notifica
            ShowStatus("Modifiche annullate");
        }


        // =====================================================
        // GESTIONE TAB
        // =====================================================

        private void BtnTabSettings_Click(object sender, RoutedEventArgs e)
        {
            ShowTab("Settings");
        }

        private void BtnTabApps_Click(object sender, RoutedEventArgs e)
        {
            ShowTab("Apps");
            LoadAppsTab();
        }

        private void BtnTabDisclaimer_Click(object sender, RoutedEventArgs e)
        {
            ShowTab("Disclaimer");
        }

        private void BtnTabInfo_Click(object sender, RoutedEventArgs e)
        {
            ShowTab("Info");
        }

        private void BtnTabUpdates_Click(object sender, RoutedEventArgs e)
        {
            ShowTab("Updates");
            LoadUpdatesTab();
        }

        private void ShowTab(string tabName)
        {
            // Nascondi tutti i tab
            TabSettings.Visibility = Visibility.Collapsed;
            TabApps.Visibility = Visibility.Collapsed;
            TabDisclaimer.Visibility = Visibility.Collapsed;
            TabInfo.Visibility = Visibility.Collapsed;
            TabUpdates.Visibility = Visibility.Collapsed;

            // Reset stili pulsanti
            BtnTabSettings.Background = System.Windows.Media.Brushes.Transparent;
            BtnTabSettings.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(170, 170, 170));
            BtnTabSettings.FontWeight = FontWeights.Normal;
            
            BtnTabApps.Background = System.Windows.Media.Brushes.Transparent;
            BtnTabApps.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(170, 170, 170));
            BtnTabApps.FontWeight = FontWeights.Normal;
            
            BtnTabDisclaimer.Background = System.Windows.Media.Brushes.Transparent;
            BtnTabDisclaimer.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(170, 170, 170));
            BtnTabDisclaimer.FontWeight = FontWeights.Normal;
            
            BtnTabInfo.Background = System.Windows.Media.Brushes.Transparent;
            BtnTabInfo.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(170, 170, 170));
            BtnTabInfo.FontWeight = FontWeights.Normal;
            
            BtnTabUpdates.Background = System.Windows.Media.Brushes.Transparent;
            BtnTabUpdates.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(170, 170, 170));
            BtnTabUpdates.FontWeight = FontWeights.Normal;

            // Mostra tab selezionato e aggiorna stile
            switch (tabName)
            {
                case "Settings":
                    TabSettings.Visibility = Visibility.Visible;
                    BtnTabSettings.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(14, 165, 255));
                    BtnTabSettings.Foreground = System.Windows.Media.Brushes.White;
                    BtnTabSettings.FontWeight = FontWeights.SemiBold;
                    break;
                case "Apps":
                    TabApps.Visibility = Visibility.Visible;
                    BtnTabApps.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(14, 165, 255));
                    BtnTabApps.Foreground = System.Windows.Media.Brushes.White;
                    BtnTabApps.FontWeight = FontWeights.SemiBold;
                    break;
                case "Disclaimer":
                    TabDisclaimer.Visibility = Visibility.Visible;
                    BtnTabDisclaimer.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(14, 165, 255));
                    BtnTabDisclaimer.Foreground = System.Windows.Media.Brushes.White;
                    BtnTabDisclaimer.FontWeight = FontWeights.SemiBold;
                    break;
                case "Info":
                    TabInfo.Visibility = Visibility.Visible;
                    BtnTabInfo.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(14, 165, 255));
                    BtnTabInfo.Foreground = System.Windows.Media.Brushes.White;
                    BtnTabInfo.FontWeight = FontWeights.SemiBold;
                    break;
                case "Updates":
                    TabUpdates.Visibility = Visibility.Visible;
                    BtnTabUpdates.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(14, 165, 255));
                    BtnTabUpdates.Foreground = System.Windows.Media.Brushes.White;
                    BtnTabUpdates.FontWeight = FontWeights.SemiBold;
                    break;
            }
        }

        // =====================================================
        // TAB AGGIORNAMENTI
        // =====================================================

        private void LoadUpdatesTab()
        {
            // Mostra versione corrente
            TxtCurrentVersion.Text = UpdateChecker.GetCurrentVersion();
            TxtUpdateStatus.Text = "✅ Applicazione aggiornata";
            TxtUpdateStatus.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(76, 175, 80));
        }

        private async void BtnCheckUpdates_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Disabilita pulsante durante il controllo
                BtnCheckUpdates.IsEnabled = false;
                BtnCheckUpdates.Content = "🔄 Verifica in corso...";
                TxtUpdateStatus.Text = "🔄 Verifica aggiornamenti in corso...";
                TxtUpdateStatus.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(14, 165, 255));

                DebugWindow.AddDebugMessage("🔄 [Update] Verifica manuale aggiornamenti dal dialog impostazioni...");

                var updateInfo = await UpdateChecker.CheckForUpdatesAsync();

                if (updateInfo != null)
                {
                    DebugWindow.AddDebugMessage($"🔄 [Update] Aggiornamento trovato: v{updateInfo.Version} ({updateInfo.Type})");
                    
                    TxtUpdateStatus.Text = $"🔄 Aggiornamento disponibile: v{updateInfo.Version}";
                    TxtUpdateStatus.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 152, 0));

                    // Mostra dialog aggiornamento
                    var updateDialog = new UpdateDialog(updateInfo);
                    updateDialog.Owner = this;
                    updateDialog.ShowDialog();
                }
                else
                {
                    DebugWindow.AddDebugMessage($"✅ [Update] Nessun aggiornamento disponibile (v{UpdateChecker.GetCurrentVersion()})");
                    
                    TxtUpdateStatus.Text = "✅ Applicazione aggiornata";
                    TxtUpdateStatus.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(76, 175, 80));

                    MessageBox.Show(
                        $"SKY Emulator è aggiornato!\n\nVersione corrente: {UpdateChecker.GetCurrentVersion()}",
                        "Verifica Aggiornamenti",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Update] Errore verifica aggiornamenti: {ex.Message}");
                
                TxtUpdateStatus.Text = "❌ Errore verifica aggiornamenti";
                TxtUpdateStatus.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(244, 67, 54));

                MessageBox.Show(
                    $"Impossibile verificare gli aggiornamenti.\n\nErrore: {ex.Message}",
                    "Errore",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );
            }
            finally
            {
                // Riabilita pulsante
                BtnCheckUpdates.IsEnabled = true;
                BtnCheckUpdates.Content = "🔄 Verifica Aggiornamenti Ora";
            }
        }

        private void LoadAppsTab()
        {
            AppsListPanel.Children.Clear();

            var allApps = AppManager.Instance.GetAllApps();
            
            foreach (var app in allApps)
            {
                var appCard = CreateAppCard(app);
                AppsListPanel.Children.Add(appCard);
            }
        }

        private Border CreateAppCard(AppInfo app)
        {
            var card = new Border
            {
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(170, 22, 33, 62)), // #AA16213E
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(20),
                Margin = new Thickness(0, 0, 0, 15),
                BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(80, 14, 165, 255)),
                BorderThickness = new Thickness(1),
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = System.Windows.Media.Color.FromRgb(14, 165, 255),
                    BlurRadius = 10,
                    ShadowDepth = 0,
                    Opacity = 0.2
                }
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Icona app
            var iconBorder = new Border
            {
                Width = 60,
                Height = 60,
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 0, 15, 0)
            };

            if (!string.IsNullOrEmpty(app.ImagePath))
            {
                var rectangle = new System.Windows.Shapes.Rectangle
                {
                    Width = 60,
                    Height = 60,
                    RadiusX = 8,
                    RadiusY = 8,
                    Fill = new System.Windows.Media.ImageBrush
                    {
                        ImageSource = new System.Windows.Media.Imaging.BitmapImage(new Uri($"pack://application:,,,/{app.ImagePath}")),
                        Stretch = System.Windows.Media.Stretch.UniformToFill
                    }
                };
                iconBorder.Child = rectangle;
            }
            else
            {
                iconBorder.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(30, 136, 229));
                iconBorder.Child = new TextBlock
                {
                    Text = app.Icon,
                    FontSize = 32,
                    Foreground = System.Windows.Media.Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }

            Grid.SetColumn(iconBorder, 0);
            grid.Children.Add(iconBorder);

            // Info app
            var infoStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center
            };

            var nameText = new TextBlock
            {
                Text = app.Name,
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = System.Windows.Media.Brushes.White,
                Margin = new Thickness(0, 0, 0, 4)
            };
            infoStack.Children.Add(nameText);

            var descText = new TextBlock
            {
                Text = app.Description,
                FontSize = 12,
                Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(170, 170, 170)),
                TextWrapping = TextWrapping.Wrap
            };
            infoStack.Children.Add(descText);

            var statusText = new TextBlock
            {
                Text = app.IsVisible ? "✓ Visibile" : "○ Nascosta",
                FontSize = 11,
                Foreground = app.IsVisible ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(76, 175, 80)) : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(150, 150, 150)),
                Margin = new Thickness(0, 6, 0, 0)
            };
            infoStack.Children.Add(statusText);

            Grid.SetColumn(infoStack, 1);
            grid.Children.Add(infoStack);

            // Pulsante toggle
            var toggleBtn = new Button
            {
                Content = app.IsVisible ? "👁️ Nascondi" : "👁️ Mostra",
                Background = new System.Windows.Media.SolidColorBrush(app.IsVisible ? System.Windows.Media.Color.FromRgb(255, 152, 0) : System.Windows.Media.Color.FromRgb(76, 175, 80)),
                Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(15, 8, 15, 8),
                FontSize = 12,
                Cursor = System.Windows.Input.Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            
            // Template con hover scuro
            var toggleTemplate = new ControlTemplate(typeof(Button));
            var toggleFactory = new FrameworkElementFactory(typeof(Border));
            toggleFactory.Name = "border";
            toggleFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            toggleFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            toggleFactory.SetValue(Border.PaddingProperty, new Thickness(15, 8, 15, 8));
            var toggleContent = new FrameworkElementFactory(typeof(ContentPresenter));
            toggleContent.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            toggleContent.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            toggleFactory.AppendChild(toggleContent);
            toggleTemplate.VisualTree = toggleFactory;
            
            // Trigger hover (più scuro)
            var toggleHoverTrigger = new System.Windows.Trigger { Property = Button.IsMouseOverProperty, Value = true };
            var hoverColor = app.IsVisible 
                ? System.Windows.Media.Color.FromRgb(200, 120, 0)  // Arancione più scuro
                : System.Windows.Media.Color.FromRgb(60, 140, 65);  // Verde più scuro
            toggleHoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new System.Windows.Media.SolidColorBrush(hoverColor), "border"));
            toggleTemplate.Triggers.Add(toggleHoverTrigger);
            
            // Trigger pressed (ancora più scuro)
            var togglePressedTrigger = new System.Windows.Trigger { Property = Button.IsPressedProperty, Value = true };
            var pressedColor = app.IsVisible 
                ? System.Windows.Media.Color.FromRgb(170, 100, 0)  // Arancione ancora più scuro
                : System.Windows.Media.Color.FromRgb(50, 120, 55);  // Verde ancora più scuro
            togglePressedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new System.Windows.Media.SolidColorBrush(pressedColor), "border"));
            toggleTemplate.Triggers.Add(togglePressedTrigger);
            
            toggleBtn.Template = toggleTemplate;

            toggleBtn.Click += (s, e) =>
            {
                bool newVisibility = !app.IsVisible;
                AppManager.Instance.SetAppVisibility(app.Id, newVisibility);
                AppManager.Instance.SaveSettings();
                ShowStatus($"{app.Name} {(newVisibility ? "mostrata" : "nascosta")}");
                LoadAppsTab();
                
                // Aggiorna anche la HomePage se è aperta
                if (Application.Current.MainWindow is MainWindow mainWindow)
                {
                    mainWindow.RefreshHomePage();
                }
            };

            Grid.SetColumn(toggleBtn, 2);
            grid.Children.Add(toggleBtn);

            card.Child = grid;
            return card;
        }
        
        // =====================================================
        // HOVER BANDIERE
        // =====================================================
        
        private void Flag_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (sender is Border border)
            {
                border.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(30, 40, 70)); // Più chiaro
            }
        }
        
        private void Flag_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (sender is Border border)
            {
                border.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(22, 33, 62)); // Colore originale #AA16213E
            }
        }
    }
}
