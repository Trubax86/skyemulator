using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

namespace SKYEmulator
{
    public partial class DisclaimerDialog : Window
    {
        public bool Accepted { get; private set; } = false;
        private bool _canClose = false;
        private bool _hasScrolledToBottom = false;

        public DisclaimerDialog()
        {
            InitializeComponent();
        }
        
        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            // Verifica se il contenuto è già tutto visibile (non serve scroll)
            if (ContentScroller.ScrollableHeight == 0)
            {
                // Contenuto già tutto visibile, abilita subito checkbox
                _hasScrolledToBottom = true;
                ChkAccept.IsEnabled = true;
                ChkAccept.ToolTip = null;
                DebugWindow.AddDebugMessage("✅ [Disclaimer] Contenuto già visibile, checkbox abilitata");
            }
            else
            {
                DebugWindow.AddDebugMessage("📜 [Disclaimer] Scroll richiesto per abilitare checkbox");
            }
        }
        
        private void ContentScroller_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (_hasScrolledToBottom) return;
            
            // Verifica se l'utente ha scrollato fino in fondo
            var scroller = sender as ScrollViewer;
            if (scroller != null)
            {
                // Considera "in fondo" quando mancano meno di 10px
                if (scroller.VerticalOffset >= scroller.ScrollableHeight - 10)
                {
                    _hasScrolledToBottom = true;
                    ChkAccept.IsEnabled = true;
                    ChkAccept.ToolTip = null;
                    DebugWindow.AddDebugMessage("✅ [Disclaimer] Utente ha scrollato fino in fondo, checkbox abilitata");
                }
            }
        }

        private void ChkAccept_Changed(object sender, RoutedEventArgs e)
        {
            BtnAccept.IsEnabled = ChkAccept.IsChecked == true;
            
            // ✅ ABILITA "NON MOSTRARE PIÙ" SOLO SE HA ACCETTATO
            ChkDontShowAgain.IsEnabled = ChkAccept.IsChecked == true;
            if (ChkAccept.IsChecked == false)
            {
                ChkDontShowAgain.IsChecked = false;
            }
        }

        private void BtnAccept_Click(object sender, RoutedEventArgs e)
        {
            Accepted = true;
            _canClose = true;
            
            // Salva accettazione
            Properties.Settings.Default.DisclaimerAccepted = true;
            
            // ✅ SALVA PREFERENZA "NON MOSTRARE PIÙ"
            if (ChkDontShowAgain.IsChecked == true)
            {
                Properties.Settings.Default.DontShowDisclaimerAgain = true;
                DebugWindow.AddDebugMessage("✅ [Disclaimer] Utente ha scelto di non mostrare più il disclaimer");
            }
            
            Properties.Settings.Default.Save();
            
            // ✅ IMPOSTA DialogResult per far funzionare ShowDialog()
            DialogResult = true;
            
            DebugWindow.AddDebugMessage("✅ [Disclaimer] Utente ha accettato il disclaimer");
            Close();
        }

        private void BtnDecline_Click(object sender, RoutedEventArgs e)
        {
            Accepted = false;
            _canClose = true;
            
            // ✅ IMPOSTA DialogResult per far funzionare ShowDialog()
            DialogResult = false;
            
            DebugWindow.AddDebugMessage("❌ [Disclaimer] Utente ha rifiutato il disclaimer");
            Close();
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            // Impedisci chiusura con X se non ha accettato/rifiutato
            if (!_canClose)
            {
                e.Cancel = true;
                MessageBox.Show(
                    "Devi accettare o rifiutare il disclaimer per continuare.",
                    "Azione Richiesta",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
    }
}
