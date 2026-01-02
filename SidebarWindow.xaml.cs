using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace SKYEmulator
{
    public partial class SidebarWindow : Window
    {
        private List<IPTVChannel> _channels = new List<IPTVChannel>();
        private IPTVChannel? _selectedChannel;
        private bool _isVisible = false;
        private System.Windows.Threading.DispatcherTimer? _hideTimer;
        
        public event Action<IPTVChannel>? ChannelSelected;
        
        public SidebarWindow()
        {
            InitializeComponent();
            
            // Inizialmente nascosta
            Left = -300;
            Opacity = 0;
            
            // Timer per nascondere automaticamente
            _hideTimer = new System.Windows.Threading.DispatcherTimer();
            _hideTimer.Interval = TimeSpan.FromSeconds(3);
            _hideTimer.Tick += (s, e) => {
                _hideTimer.Stop();
                HideSidebar();
            };
            
            // Gestisci mouse leave
            MouseLeave += (s, e) => {
                DebugWindow.AddDebugMessage("🖱️ [SidebarWindow] Mouse ESCE dalla sidebar - Avvio timer");
                _hideTimer.Start();
            };
            
            MouseEnter += (s, e) => {
                DebugWindow.AddDebugMessage("🖱️ [SidebarWindow] Mouse ENTRA nella sidebar - Stop timer");
                _hideTimer.Stop();
            };
            
            Loaded += SidebarWindow_Loaded;
            
            DebugWindow.AddDebugMessage("✅ [SidebarWindow] Finestra sidebar creata");
        }
        
        private void SidebarWindow_Loaded(object sender, RoutedEventArgs e)
        {
            LoadChannels();
            DebugWindow.AddDebugMessage($"🎯 [SidebarWindow] Caricata: Left={Left}, Opacity={Opacity}, Topmost={Topmost}");
        }
        
        private void LoadChannels()
        {
            try
            {
                // Ottieni canali dal IPTVManager tramite MainWindow
                if (Application.Current.MainWindow is MainWindow mainWindow)
                {
                    var iptvManager = mainWindow.GetIPTVManager();
                    if (iptvManager != null)
                    {
                        _channels = iptvManager.AllChannels.ToList();
                        DebugWindow.AddDebugMessage($"📺 [SidebarWindow] Caricati {_channels.Count} canali");
                        
                        // Recupera il canale corrente con ricerca accurata
                        RefreshCurrentChannel();
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage("⚠️ [SidebarWindow] IPTVManager non disponibile");
                    }
                }
                else
                {
                    DebugWindow.AddDebugMessage("⚠️ [SidebarWindow] MainWindow non disponibile");
                }
                
                UpdateChannelList();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarWindow] Errore caricamento canali: {ex.Message}");
            }
        }
        
        private void RefreshCurrentChannel()
        {
            try
            {
                // Ottieni il canale corrente dal SharedPlayerManager
                var currentChannel = SharedPlayerManager.Instance.CurrentChannel;
                if (currentChannel != null)
                {
                    DebugWindow.AddDebugMessage($"🔍 [SidebarWindow] Canale corrente da SharedPlayerManager: {currentChannel.Name}");
                    
                    // Trova il canale corrispondente nella lista IPTV
                    var matchingChannel = _channels.FirstOrDefault(c => 
                        c.Name.Equals(currentChannel.Name, StringComparison.OrdinalIgnoreCase) ||
                        c.Url.Equals(currentChannel.Url, StringComparison.OrdinalIgnoreCase));
                    
                    if (matchingChannel != null)
                    {
                        _selectedChannel = matchingChannel;
                        DebugWindow.AddDebugMessage($"✅ [SidebarWindow] Canale corrente trovato e impostato: {matchingChannel.Name}");
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage($"⚠️ [SidebarWindow] Canale corrente non trovato nella lista IPTV: {currentChannel.Name}");
                        
                        // Fallback: usa il canale dal SharedPlayerManager direttamente
                        _selectedChannel = currentChannel;
                        DebugWindow.AddDebugMessage($"🔄 [SidebarWindow] Uso canale corrente diretto come fallback");
                    }
                }
                else
                {
                    DebugWindow.AddDebugMessage("ℹ️ [SidebarWindow] Nessun canale corrente nel SharedPlayerManager");
                    _selectedChannel = null;
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarWindow] Errore recupero canale corrente: {ex.Message}");
            }
        }
        
        private void UpdateChannelList()
        {
            ChannelList.Children.Clear();
            
            if (_channels.Count == 0)
            {
                NoChannelsMessage.Visibility = Visibility.Visible;
                return;
            }
            
            NoChannelsMessage.Visibility = Visibility.Collapsed;
            
            Button? currentChannelButton = null;
            
            foreach (var channel in _channels)
            {
                var button = new Button
                {
                    Content = $"📺 {channel.Name}",
                    Background = System.Windows.Media.Brushes.Transparent,
                    Foreground = System.Windows.Media.Brushes.White,
                    BorderBrush = System.Windows.Media.Brushes.Gray,
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Padding = new Thickness(15, 12, 15, 12),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    FontSize = 14,
                    Cursor = Cursors.Hand,
                    Tag = channel // Salva riferimento al canale
                };
                
                // Template personalizzato per disabilitare hover di default WPF
                var template = new ControlTemplate(typeof(Button));
                var factory = new FrameworkElementFactory(typeof(Border));
                factory.Name = "border";
                factory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
                factory.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
                factory.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
                factory.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
                var content = new FrameworkElementFactory(typeof(ContentPresenter));
                content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Left);
                content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
                factory.AppendChild(content);
                template.VisualTree = factory;
                button.Template = template;
                
                button.Click += (s, e) => OnChannelSelected(channel);
                
                // Effetto hover con sfondo scuro (solo per canali non correnti)
                if (_selectedChannel?.Name != channel.Name)
                {
                    button.MouseEnter += (s, e) => {
                        var hoverButton = s as Button;
                        if (hoverButton != null && _selectedChannel?.Name != ((IPTVChannel)hoverButton.Tag).Name)
                        {
                            // Sfondo grigio scuro al hover
                            hoverButton.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(50, 50, 50));
                            
                            // Leggero ingrandimento al hover
                            var hoverScale = new System.Windows.Media.ScaleTransform(1.05, 1.05);
                            hoverButton.RenderTransform = hoverScale;
                            hoverButton.RenderTransformOrigin = new Point(0.5, 0.5);
                            
                            // Animazione smooth
                            var hoverAnimation = new System.Windows.Media.Animation.DoubleAnimation
                            {
                                From = 1.0,
                                To = 1.05,
                                Duration = TimeSpan.FromMilliseconds(150),
                                EasingFunction = new System.Windows.Media.Animation.QuadraticEase()
                            };
                            
                            hoverScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, hoverAnimation);
                            hoverScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, hoverAnimation);
                        }
                    };
                    
                    button.MouseLeave += (s, e) => {
                        var hoverButton = s as Button;
                        if (hoverButton != null && _selectedChannel?.Name != ((IPTVChannel)hoverButton.Tag).Name)
                        {
                            // Ritorna allo sfondo trasparente
                            hoverButton.Background = System.Windows.Media.Brushes.Transparent;
                            
                            // Ritorna alla dimensione normale
                            var normalAnimation = new System.Windows.Media.Animation.DoubleAnimation
                            {
                                From = 1.05,
                                To = 1.0,
                                Duration = TimeSpan.FromMilliseconds(150),
                                EasingFunction = new System.Windows.Media.Animation.QuadraticEase()
                            };
                            
                            var transform = (System.Windows.Media.ScaleTransform)hoverButton.RenderTransform;
                            transform.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, normalAnimation);
                            transform.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, normalAnimation);
                        }
                    };
                }
                
                // Evidenzia canale corrente con effetto dock Mac
                if (_selectedChannel?.Name == channel.Name)
                {
                    // Stile ingrandito per canale corrente (grigio più chiaro dell'hover)
                    button.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(70, 70, 70)); // Grigio medio
                    button.FontWeight = FontWeights.Bold;
                    button.BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(14, 165, 255)); // Bordo blu
                    button.BorderThickness = new Thickness(3);
                    button.FontSize = 18; // Ingrandito
                    button.Padding = new Thickness(20, 16, 20, 16); // Padding maggiore
                    
                    // Effetto ombra e rilievo
                    button.Effect = new System.Windows.Media.Effects.DropShadowEffect
                    {
                        Color = System.Windows.Media.Colors.Black,
                        Direction = 315,
                        ShadowDepth = 8,
                        Opacity = 0.6,
                        BlurRadius = 10
                    };
                    
                    // Trasformazione scale per effetto zoom
                    button.RenderTransform = new System.Windows.Media.ScaleTransform(1.1, 1.1);
                    button.RenderTransformOrigin = new Point(0.5, 0.5);
                    
                    // Animazione di ingresso
                    AnimateCurrentChannel(button);
                    
                    currentChannelButton = button;
                    DebugWindow.AddDebugMessage($"🎯 [SidebarWindow] Canale corrente con effetto dock: {channel.Name}");
                }
                else
                {
                    // Stile normale per altri canali
                    button.FontSize = 14;
                    button.Padding = new Thickness(15, 12, 15, 12);
                    button.RenderTransform = new System.Windows.Media.ScaleTransform(1.0, 1.0);
                    button.Effect = null;
                }
                
                ChannelList.Children.Add(button);
            }
            
            // Centra il canale corrente nella vista
            if (currentChannelButton != null)
            {
                Dispatcher.BeginInvoke(new Action(() => {
                    CenterCurrentChannel(currentChannelButton);
                }), System.Windows.Threading.DispatcherPriority.Loaded);
            }
        }
        
        private void AnimateCurrentChannel(Button button)
        {
            try
            {
                // Animazione di ingrandimento stile dock Mac
                var scaleAnimation = new System.Windows.Media.Animation.DoubleAnimation
                {
                    From = 1.0,
                    To = 1.1,
                    Duration = TimeSpan.FromMilliseconds(300),
                    EasingFunction = new System.Windows.Media.Animation.BackEase
                    {
                        EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut,
                        Amplitude = 0.3
                    }
                };
                
                // Animazione di fade-in per l'ombra
                var opacityAnimation = new System.Windows.Media.Animation.DoubleAnimation
                {
                    From = 0.0,
                    To = 1.0,
                    Duration = TimeSpan.FromMilliseconds(400)
                };
                
                // Applica le animazioni
                var scaleTransform = (System.Windows.Media.ScaleTransform)button.RenderTransform;
                scaleTransform.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, scaleAnimation);
                scaleTransform.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, scaleAnimation);
                
                button.BeginAnimation(OpacityProperty, opacityAnimation);
                
                DebugWindow.AddDebugMessage("🎬 [SidebarWindow] Animazione dock Mac avviata");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarWindow] Errore animazione: {ex.Message}");
            }
        }
        
        private void CenterCurrentChannel(Button currentButton)
        {
            try
            {
                DebugWindow.AddDebugMessage("🎯 [SidebarWindow] CENTRATURA CON ANIMAZIONE - Inizio");
                
                // METODO DIRETTO E SEMPLICE CON ANIMAZIONE
                currentButton.BringIntoView();
                
                DebugWindow.AddDebugMessage("✅ [SidebarWindow] BringIntoView con animazione - Canale centrato");
                
                // Aggiorna indicatore
                UpdatePositionIndicator("centro");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarWindow] Errore centratura con animazione: {ex.Message}");
            }
        }
        
        private void UpdatePositionIndicator(string position)
        {
            try
            {
                var indicator = position.ToLower() switch
                {
                    "centro" => "🎯 Centro",
                    "alto" => "⬆️ Alto",
                    "basso" => "⬇️ Basso", 
                    "alto forzato" => "⬆️ Fisso",
                    "basso forzato" => "⬇️ Fisso",
                    _ => "🎯 Visibile"
                };
                
                PositionIndicator.Text = indicator;
                
                // Animazione leggera dell'indicatore
                var fadeAnimation = new System.Windows.Media.Animation.DoubleAnimation
                {
                    From = 0.4,
                    To = 0.8,
                    Duration = TimeSpan.FromMilliseconds(300),
                    AutoReverse = true
                };
                
                PositionIndicator.BeginAnimation(OpacityProperty, fadeAnimation);
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarWindow] Errore aggiornamento indicatore: {ex.Message}");
            }
        }
        
        private void OnChannelSelected(IPTVChannel channel)
        {
            try
            {
                DebugWindow.AddDebugMessage($"📺 [SidebarWindow] Canale selezionato: {channel.Name}");
                _selectedChannel = channel;
                UpdateChannelList(); // Aggiorna evidenziazione
                
                ChannelSelected?.Invoke(channel);
                HideSidebar();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarWindow] Errore selezione canale: {ex.Message}");
            }
        }
        
        public void ShowSidebar()
        {
            DebugWindow.AddDebugMessage($"🎬 [SidebarWindow] ShowSidebar chiamato. _isVisible: {_isVisible}");
            
            if (_isVisible) 
            {
                DebugWindow.AddDebugMessage("⚠️ [SidebarWindow] Sidebar già visibile, esco");
                return;
            }
            
            try
            {
                _isVisible = true;
                
                // Assicurati che sia visibile
                Show();
                Topmost = true;
                
                // IMPORTANTE: Centra il canale corrente PRIMA dell'animazione
                EnsureCurrentChannelCentered();
                
                DebugWindow.AddDebugMessage("🎬 [SidebarWindow] Cercando Storyboard 'ShowSidebar'...");
                var storyboard = (Storyboard)Resources["ShowSidebar"];
                
                if (storyboard == null)
                {
                    DebugWindow.AddDebugMessage("❌ [SidebarWindow] Storyboard 'ShowSidebar' è NULL!");
                    
                    // Fallback: mostra manualmente
                    Left = 0;
                    Opacity = 1;
                    DebugWindow.AddDebugMessage($"🎯 [SidebarWindow] Fallback completato: Left={Left}, Opacity={Opacity}");
                    return;
                }
                
                DebugWindow.AddDebugMessage("✅ [SidebarWindow] Storyboard trovato, avvio animazione...");
                storyboard.Begin(this);
                
                DebugWindow.AddDebugMessage("👁️ [SidebarWindow] Sidebar mostrata con successo");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarWindow] Errore mostra sidebar: {ex.Message}");
                
                // Fallback in caso di errore
                try
                {
                    Left = 0;
                    Opacity = 1;
                    Show();
                    DebugWindow.AddDebugMessage("✅ [SidebarWindow] Fallback riuscito");
                }
                catch (Exception fallbackEx)
                {
                    DebugWindow.AddDebugMessage($"❌ [SidebarWindow] Anche fallback fallito: {fallbackEx.Message}");
                }
            }
        }
        
        public void HideSidebar()
        {
            if (!_isVisible) return;
            
            try
            {
                _isVisible = false;
                var storyboard = (Storyboard)Resources["HideSidebar"];
                
                if (storyboard != null)
                {
                    storyboard.Completed += (s, e) => Hide();
                    storyboard.Begin(this);
                }
                else
                {
                    Left = -300;
                    Opacity = 0;
                    Hide();
                }
                
                DebugWindow.AddDebugMessage("👁️ [SidebarWindow] Sidebar nascosta");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarWindow] Errore nascondi sidebar: {ex.Message}");
            }
        }
        
        private void EnsureCurrentChannelCentered()
        {
            try
            {
                DebugWindow.AddDebugMessage("🎯 [SidebarWindow] EnsureCurrentChannelCentered chiamato");
                
                // Aggiorna il canale corrente
                RefreshCurrentChannel();
                
                // Trova il bottone del canale corrente
                if (_selectedChannel != null)
                {
                    foreach (Button button in ChannelList.Children.OfType<Button>())
                    {
                        if (button.Tag is IPTVChannel channel && 
                            (channel.Name.Equals(_selectedChannel.Name, StringComparison.OrdinalIgnoreCase) ||
                             channel.Url.Equals(_selectedChannel.Url, StringComparison.OrdinalIgnoreCase)))
                        {
                            DebugWindow.AddDebugMessage($"🎯 [SidebarWindow] Trovato bottone canale corrente: {channel.Name}");
                            
                            // Forza il layout update
                            UpdateLayout();
                            
                            // Centra immediatamente senza animazione per l'apertura
                            Dispatcher.BeginInvoke(new Action(() => {
                                CenterCurrentChannelImmediate(button);
                            }), System.Windows.Threading.DispatcherPriority.Loaded);
                            
                            break;
                        }
                    }
                }
                else
                {
                    DebugWindow.AddDebugMessage("⚠️ [SidebarWindow] Nessun canale corrente da centrare");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarWindow] Errore EnsureCurrentChannelCentered: {ex.Message}");
            }
        }
        
        private void CenterCurrentChannelImmediate(Button currentButton)
        {
            try
            {
                DebugWindow.AddDebugMessage("🎯 [SidebarWindow] CENTRATURA SEMPLICE - Inizio");
                
                // METODO DIRETTO E SEMPLICE
                currentButton.BringIntoView();
                
                DebugWindow.AddDebugMessage("✅ [SidebarWindow] BringIntoView chiamato - Canale dovrebbe essere centrato");
                
                // Aggiorna indicatore
                UpdatePositionIndicator("centro");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarWindow] Errore centratura semplice: {ex.Message}");
            }
        }
        
        public void SetCurrentChannel(IPTVChannel channel)
        {
            try
            {
                DebugWindow.AddDebugMessage($"🎯 [SidebarWindow] SetCurrentChannel chiamato: {channel?.Name ?? "null"}");
                
                if (channel != null)
                {
                    // Trova il canale corrispondente nella lista
                    var matchingChannel = _channels.FirstOrDefault(c => 
                        c.Name.Equals(channel.Name, StringComparison.OrdinalIgnoreCase) ||
                        c.Url.Equals(channel.Url, StringComparison.OrdinalIgnoreCase));
                    
                    _selectedChannel = matchingChannel ?? channel;
                    DebugWindow.AddDebugMessage($"✅ [SidebarWindow] Canale corrente aggiornato: {_selectedChannel.Name}");
                    
                    UpdateChannelList();
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarWindow] Errore SetCurrentChannel: {ex.Message}");
            }
        }
        
        public void RefreshChannels()
        {
            LoadChannels();
        }
        
        public void ForceRefreshCurrentChannel()
        {
            try
            {
                DebugWindow.AddDebugMessage("🔄 [SidebarWindow] Refresh forzato canale corrente");
                RefreshCurrentChannel();
                UpdateChannelList();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [SidebarWindow] Errore refresh forzato: {ex.Message}");
            }
        }
    }
}
