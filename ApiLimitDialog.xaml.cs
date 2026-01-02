using System;
using System.Windows;
using System.Windows.Input;

namespace SKYEmulator
{
    public partial class ApiLimitDialog : Window
    {
        public bool OpenSettings { get; private set; } = false;

        public ApiLimitDialog()
        {
            InitializeComponent();
            DebugWindow.AddDebugMessage($"⚠️ [API Limit] Dialog limite API inizializzato");
        }

        /// <summary>
        /// Permette di trascinare la finestra
        /// </summary>
        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                this.DragMove();
        }

        /// <summary>
        /// Chiudi finestra
        /// </summary>
        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            OpenSettings = false;
            this.DialogResult = false;
            this.Close();
        }

        /// <summary>
        /// Più tardi - chiudi senza aprire impostazioni
        /// </summary>
        private void BtnLater_Click(object sender, RoutedEventArgs e)
        {
            OpenSettings = false;
            this.DialogResult = false;
            this.Close();
            DebugWindow.AddDebugMessage($"⏰ [API Limit] Utente ha scelto 'Più Tardi'");
        }

        /// <summary>
        /// Apri impostazioni
        /// </summary>
        private void BtnOpenSettings_Click(object sender, RoutedEventArgs e)
        {
            OpenSettings = true;
            this.DialogResult = true;
            this.Close();
            DebugWindow.AddDebugMessage($"⚙️ [API Limit] Utente ha scelto 'Apri Impostazioni'");
        }
    }
}
