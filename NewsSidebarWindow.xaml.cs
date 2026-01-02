using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace SKYEmulator
{
    public partial class NewsSidebarWindow : Window
    {
        private DispatcherTimer? _scrollTimer;
        private double _scrollOffset = 0;
        private string _newsText = "🎬 TWEEST 3";

        public NewsSidebarWindow()
        {
            InitializeComponent();
            
            // Posiziona la finestra sotto la TitleBar (40px)
            this.Left = 0;
            this.Top = 40;
            
            // Imposta larghezza schermo
            this.Width = SystemParameters.PrimaryScreenWidth;
            
            // Inizialmente nascosta (verrà mostrata con le barre)
            this.Opacity = 0;
            
            // Avvia scorrimento
            StartScrolling();
            
            DebugWindow.AddDebugMessage("📰 [NewsSidebarWindow] Finestra news sidebar creata (sotto TitleBar)");
        }

        public void UpdateNewsText(string text)
        {
            _newsText = text;
            
            if (_scrollTimer != null && _scrollTimer.IsEnabled)
            {
                // Riavvia scorrimento con nuovo testo
                StartScrolling();
            }
        }

        private void StartScrolling()
        {
            try
            {
                // Ferma timer precedente
                _scrollTimer?.Stop();
                
                // DUPLICA il testo per loop continuo
                NewsScrollingText.Text = _newsText + "     •••     " + _newsText;
                
                // Reset offset
                _scrollOffset = 0;
                Canvas.SetLeft(NewsScrollingText, 0);
                
                // Timer per scorrimento fluido (ogni 50ms)
                _scrollTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(50)
                };
                
                _scrollTimer.Tick += (s, e) =>
                {
                    try
                    {
                        // Calcola larghezza testo COMPLETO (con duplicato)
                        NewsScrollingText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                        double fullTextWidth = NewsScrollingText.DesiredSize.Width;
                        
                        // Larghezza di UNA SINGOLA copia (metà del totale)
                        double singleTextWidth = fullTextWidth / 2;
                        
                        // Incrementa offset per scorrimento da destra a sinistra
                        _scrollOffset += 2.0; // Velocità scorrimento
                        
                        // Reset quando la PRIMA copia è completamente uscita a SINISTRA
                        if (_scrollOffset >= singleTextWidth)
                        {
                            _scrollOffset = 0; // Reset seamless
                        }
                        
                        // Applica trasformazione
                        Canvas.SetLeft(NewsScrollingText, -_scrollOffset);
                    }
                    catch (Exception ex)
                    {
                        DebugWindow.AddDebugMessage($"❌ [NewsSidebarWindow] Errore scroll tick: {ex.Message}");
                    }
                };
                
                _scrollTimer.Start();
                DebugWindow.AddDebugMessage("📰 [NewsSidebarWindow] Scorrimento avviato");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [NewsSidebarWindow] Errore avvio scorrimento: {ex.Message}");
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _scrollTimer?.Stop();
            base.OnClosed(e);
        }
    }
}
