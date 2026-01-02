using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace SKYEmulator
{
    public partial class FullscreenChannelSidebar : UserControl
    {
        private List<IPTVChannel> _channels = new List<IPTVChannel>();
        private IPTVChannel? _selectedChannel;
        private bool _isVisible = false;
        
        public event Action<IPTVChannel>? ChannelSelected;
        
        public FullscreenChannelSidebar()
        {
            InitializeComponent();
            
            // Inizialmente nascosta - posizionata fuori schermo a sinistra
            Canvas.SetLeft(this, -300);
            Canvas.SetTop(this, 0);
            Canvas.SetZIndex(this, 2000); // Z-Index molto alto per essere sopra tutto
            Opacity = 0;
            Visibility = Visibility.Visible; // Sempre visibile ma trasparente
            
            // Debug posizionamento
            DebugWindow.AddDebugMessage($"🎯 [FullscreenSidebar] Posizionamento iniziale: Left={Canvas.GetLeft(this)}, Top={Canvas.GetTop(this)}, ZIndex={Canvas.GetZIndex(this)}, Opacity={Opacity}");
            
            Loaded += FullscreenChannelSidebar_Loaded;
        }
        
        private void FullscreenChannelSidebar_Loaded(object sender, RoutedEventArgs e)
        {
            LoadChannels();
            SetupMouseHandlers();
        }
        
        private void LoadChannels()
        {
            try
            {
                // Carica canali dal manager IPTV tramite MainWindow
                if (Application.Current.MainWindow is MainWindow mainWindow)
                {
                    var iptvManager = mainWindow.GetIPTVManager();
                    if (iptvManager != null)
                    {
                        _channels = iptvManager.AllChannels.ToList();
                        ChannelsItemsControl.ItemsSource = _channels;
                        
                        DebugWindow.AddDebugMessage($"📺 [FullscreenSidebar] Caricati {_channels.Count} canali");
                    }
                    else
                    {
                        DebugWindow.AddDebugMessage("❌ [FullscreenSidebar] IPTVManager è null");
                    }
                }
                else
                {
                    DebugWindow.AddDebugMessage("❌ [FullscreenSidebar] MainWindow non trovato");
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [FullscreenSidebar] Errore caricamento canali: {ex.Message}");
            }
        }
        
        private void SetupMouseHandlers()
        {
            // Handler per click sui canali
            ChannelsItemsControl.MouseLeftButtonUp += (s, e) =>
            {
                var border = FindAncestor<Border>(e.OriginalSource as DependencyObject);
                if (border?.DataContext is IPTVChannel channel)
                {
                    SelectChannel(channel);
                }
            };
        }
        
        private void SelectChannel(IPTVChannel channel)
        {
            try
            {
                _selectedChannel = channel;
                DebugWindow.AddDebugMessage($"📺 [FullscreenSidebar] Canale selezionato: {channel.Name}");
                
                // Notifica la selezione
                ChannelSelected?.Invoke(channel);
                
                // Nascondi sidebar dopo selezione
                HideSidebar();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [FullscreenSidebar] Errore selezione canale: {ex.Message}");
            }
        }
        
        public void ShowSidebar()
        {
            DebugWindow.AddDebugMessage($"🎬 [FullscreenSidebar] ShowSidebar chiamato. _isVisible: {_isVisible}");
            DebugWindow.AddDebugMessage($"🎯 [FullscreenSidebar] Posizione attuale: Left={Canvas.GetLeft(this)}, Opacity={Opacity}, Visibility={Visibility}");
            
            if (_isVisible) 
            {
                DebugWindow.AddDebugMessage("⚠️ [FullscreenSidebar] Sidebar già visibile, esco");
                return;
            }
            
            try
            {
                DebugWindow.AddDebugMessage("🎬 [FullscreenSidebar] Impostando _isVisible = true");
                _isVisible = true;
                
                // FORZA VISIBILITÀ IMMEDIATA (senza animazione per debug)
                DebugWindow.AddDebugMessage("🔄 [FullscreenSidebar] FORZO visibilità immediata per debug");
                Visibility = Visibility.Visible;
                Canvas.SetZIndex(this, 2000);
                Canvas.SetLeft(this, 0);
                Opacity = 1;
                
                DebugWindow.AddDebugMessage($"🎯 [FullscreenSidebar] FORZATO: Left={Canvas.GetLeft(this)}, Opacity={Opacity}, Visibility={Visibility}, ZIndex={Canvas.GetZIndex(this)}");
                
                // Verifica se è effettivamente visibile
                DebugWindow.AddDebugMessage($"🎯 [FullscreenSidebar] Controllo finale: ActualWidth={ActualWidth}, ActualHeight={ActualHeight}");
                
                DebugWindow.AddDebugMessage("✅ [FullscreenSidebar] Sidebar FORZATA visibile (senza animazione)");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [FullscreenSidebar] Errore mostra sidebar: {ex.Message}");
                DebugWindow.AddDebugMessage($"❌ [FullscreenSidebar] Stack trace: {ex.StackTrace}");
            }
        }
        
        public void HideSidebar()
        {
            if (!_isVisible) return;
            
            try
            {
                _isVisible = false;
                var storyboard = (Storyboard)Resources["HideSidebar"];
                storyboard.Begin(this);
                
                DebugWindow.AddDebugMessage("🫥 [FullscreenSidebar] Sidebar nascosta");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [FullscreenSidebar] Errore nascondi sidebar: {ex.Message}");
            }
        }
        
        public void SetSelectedChannel(IPTVChannel? channel)
        {
            _selectedChannel = channel;
            
            // Aggiorna visualmente il canale selezionato
            UpdateSelectedChannelVisual();
        }
        
        // ✅ METODO PER OTTENERE IL CANALE CORRENTE
        public IPTVChannel? GetSelectedChannel()
        {
            return _selectedChannel;
        }
        
        private void UpdateSelectedChannelVisual()
        {
            // TODO: Implementare evidenziazione visiva del canale selezionato
            // Per ora solo log
            if (_selectedChannel != null)
            {
                DebugWindow.AddDebugMessage($"🎯 [FullscreenSidebar] Canale corrente: {_selectedChannel.Name}");
            }
        }
        
        public void RefreshChannels()
        {
            LoadChannels();
        }
        
        // Utility per trovare ancestor di tipo T
        private static T? FindAncestor<T>(DependencyObject? current) where T : class
        {
            while (current != null)
            {
                if (current is T ancestor)
                    return ancestor;
                current = System.Windows.Media.VisualTreeHelper.GetParent(current);
            }
            return null;
        }
    }
}
