using System;
using System.Windows;
using System.Windows.Input;

namespace SKYEmulator
{
    public partial class TriggerWindow : Window
    {
        public event Action? TriggerActivated;
        
        public TriggerWindow()
        {
            InitializeComponent();
            DebugWindow.AddDebugMessage("✅ [TriggerWindow] Finestra trigger SEMPLICE creata");
        }
        
        private void TriggerWindow_MouseEnter(object sender, MouseEventArgs e)
        {
            try
            {
                DebugWindow.AddDebugMessage("🖱️ [TriggerWindow] Mouse ENTRA nell'area trigger");
                TriggerActivated?.Invoke();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TriggerWindow] Errore trigger: {ex.Message}");
            }
        }
        
        private void TriggerWindow_MouseLeave(object sender, MouseEventArgs e)
        {
            DebugWindow.AddDebugMessage("🖱️ [TriggerWindow] Mouse ESCE dall'area trigger");
        }
        
        private void Grid_MouseMove(object sender, MouseEventArgs e)
        {
            // Trigger su movimento per maggiore affidabilità
            try
            {
                TriggerActivated?.Invoke();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TriggerWindow] Errore trigger movimento: {ex.Message}");
            }
        }
        
        private void Grid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Trigger su click per emergenza
            try
            {
                DebugWindow.AddDebugMessage("🖱️ [TriggerWindow] CLICK - Trigger emergenza");
                TriggerActivated?.Invoke();
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [TriggerWindow] Errore click: {ex.Message}");
            }
        }
        
        private void TriggerWindow_Activated(object sender, EventArgs e)
        {
            DebugWindow.AddDebugMessage("🔥 [TriggerWindow] Finestra attivata");
        }
        
        private void TriggerWindow_Deactivated(object sender, EventArgs e)
        {
            DebugWindow.AddDebugMessage("⚠️ [TriggerWindow] Finestra disattivata");
        }
    }
}
