using System;
using System.Windows;
using System.Windows.Media.Imaging;

namespace SKYEmulator
{
    public partial class DocumentaryDetailsDialog : Window
    {
        private DocumentaryItem _documentary;
        private Action<DocumentaryItem> _onPlayCallback;

        public DocumentaryDetailsDialog(DocumentaryItem documentary, Action<DocumentaryItem> onPlay)
        {
            InitializeComponent();
            _documentary = documentary;
            _onPlayCallback = onPlay;
            
            // Centraggio manuale perfetto
            this.Loaded += (s, e) =>
            {
                CenterDialogOnOwner();
            };
            
            // Ricentra anche quando la finestra owner cambia dimensioni
            if (this.Owner != null)
            {
                this.Owner.LocationChanged += (s, e) => CenterDialogOnOwner();
                this.Owner.SizeChanged += (s, e) => CenterDialogOnOwner();
            }
            
            LoadDocumentaryDetails();
        }

        private void LoadDocumentaryDetails()
        {
            try
            {
                // Titolo
                TxtTitle.Text = System.Net.WebUtility.HtmlDecode(_documentary.Title);
                
                // Thumbnail
                if (!string.IsNullOrEmpty(_documentary.ThumbnailUrl))
                {
                    try
                    {
                        ImgThumbnail.Source = new BitmapImage(new Uri(_documentary.ThumbnailUrl));
                    }
                    catch { }
                }
                
                // Anno
                TxtYear.Text = _documentary.PublishedAt.Year.ToString();
                
                // Durata
                TxtDuration.Text = DocumentarySearchManager.FormatDuration(_documentary.DurationSeconds);
                
                // Canale
                TxtChannel.Text = $"📺 {_documentary.ChannelTitle}";
                
                // Visualizzazioni
                TxtViewCount.Text = $"👁️ {FormatViewCount(_documentary.ViewCount)} visualizzazioni";
                
                // Descrizione
                if (!string.IsNullOrEmpty(_documentary.Description))
                {
                    TxtDescription.Text = System.Net.WebUtility.HtmlDecode(_documentary.Description);
                }
                else
                {
                    TxtDescription.Text = "Nessuna descrizione disponibile.";
                    TxtDescription.FontStyle = System.Windows.FontStyles.Italic;
                    TxtDescription.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(150, 150, 150));
                }

                DebugWindow.AddDebugMessage($"📋 [Dialog] Dettagli caricati: {_documentary.Title}");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Dialog] Errore caricamento dettagli: {ex.Message}");
            }
        }

        private string FormatViewCount(int views)
        {
            if (views >= 1000000)
                return $"{views / 1000000}M";
            else if (views >= 1000)
                return $"{views / 1000}K";
            else
                return views.ToString();
        }

        private void BtnPlay_Click(object sender, RoutedEventArgs e)
        {
            DebugWindow.AddDebugMessage($"▶️ [Dialog] Play: {_documentary.Title}");
            _onPlayCallback?.Invoke(_documentary);
            this.Close();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void CenterDialogOnOwner()
        {
            if (this.Owner == null) return;
            
            try
            {
                // Dimensioni ottimali
                double targetWidth = Math.Min(750, this.Owner.ActualWidth * 0.8);
                double targetHeight = Math.Min(600, this.Owner.ActualHeight * 0.8);
                
                // Imposta dimensioni
                this.Width = targetWidth;
                this.Height = targetHeight;
                
                // CENTRA PERFETTAMENTE
                this.Left = this.Owner.Left + (this.Owner.ActualWidth - this.Width) / 2;
                this.Top = this.Owner.Top + (this.Owner.ActualHeight - this.Height) / 2;
                
                // Assicurati che non esca dallo schermo
                if (this.Left < 0) this.Left = 0;
                if (this.Top < 0) this.Top = 0;

                DebugWindow.AddDebugMessage($"📐 [Dialog] Centrato: {this.Width:F0}x{this.Height:F0} @ ({this.Left:F0}, {this.Top:F0})");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [Dialog] Errore centraggio: {ex.Message}");
            }
        }
    }
}
