using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Linq;

namespace SKYEmulator
{
    public partial class BetAmountDialog : Window
    {
        public decimal BetAmount { get; private set; } = 10.00m;
        public decimal PotentialWinning { get; private set; } = 0m;
        public decimal TotalOdds { get; private set; } = 1.0m;
        public bool HasRealOdds { get; private set; } = false;
        
        // Costruttore con BetSlip completa
        public BetAmountDialog(BetSlip betSlip)
        {
            try
            {
                InitializeComponent();
                TotalOdds = betSlip.TotalOdds;
                HasRealOdds = betSlip.HasRealOdds;
                
                // Popola le selezioni
                PopulateSelections(betSlip);
                
                // Imposta tipo schedina
                SetScheduleType(betSlip);
                
                // Imposta info quote
                SetQuoteInfo(betSlip);
                
                // Calcola vincita iniziale
                UpdateWinningPreview();
                
                // Focus sull'input
                if (TxtAmount != null)
                {
                    TxtAmount.Focus();
                    TxtAmount.SelectAll();
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetAmountDialog] Errore inizializzazione: {ex.Message}");
            }
        }
        
        // Costruttore legacy per compatibilità
        public BetAmountDialog(decimal totalOdds = 1.0m, bool hasRealOdds = false)
        {
            try
            {
                InitializeComponent();
                TotalOdds = totalOdds;
                HasRealOdds = hasRealOdds;
                
                // Imposta info quote con controllo null
                if (TxtQuoteInfo != null)
                {
                    TxtQuoteInfo.Text = hasRealOdds 
                        ? "Quote: ✅ REALI da TheOddsAPI" 
                        : "Quote: ⚠️ STIMA (dati reali non disponibili)";
                    TxtQuoteInfo.Foreground = hasRealOdds 
                        ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 200, 83))
                        : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 193, 7));
                }
                
                // Calcola vincita iniziale
                UpdateWinningPreview();
                
                // Focus sull'input con controllo null
                if (TxtAmount != null)
                {
                    TxtAmount.Focus();
                    TxtAmount.SelectAll();
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetAmountDialog] Errore inizializzazione: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Aggiorna l'anteprima della vincita
        /// </summary>
        private void UpdateWinningPreview()
        {
            try
            {
                // Controlli null per evitare errori
                if (TxtAmount == null || TxtPreviewAmount == null || TxtPreviewWinning == null)
                    return;
                
                // Prova diversi formati di parsing
                string amountText = TxtAmount.Text?.Replace("€", "").Replace(",", ".").Trim() ?? "0";
                if (decimal.TryParse(amountText, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal amount) && amount > 0)
                {
                    BetAmount = amount;
                    PotentialWinning = amount * TotalOdds;
                    
                    TxtPreviewAmount.Text = $"€{amount:F2}";
                    TxtPreviewWinning.Text = $"€{PotentialWinning:F2}";
                }
                else
                {
                    BetAmount = 0;
                    PotentialWinning = 0;
                    TxtPreviewAmount.Text = "€0.00";
                    TxtPreviewWinning.Text = "€0.00";
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetAmount] Errore calcolo vincita: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Gestisce il cambio di testo nell'input importo
        /// </summary>
        private void TxtAmount_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            UpdateWinningPreview();
        }
        
        /// <summary>
        /// Valida l'input per accettare solo numeri e virgole/punti
        /// </summary>
        private void TxtAmount_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            // Regex per accettare solo numeri, punto e virgola
            var regex = new Regex(@"^[0-9.,]+$");
            e.Handled = !regex.IsMatch(e.Text);
        }
        
        /// <summary>
        /// Gestisce i pulsanti importi rapidi
        /// </summary>
        private void QuickAmount_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.Button btn && btn.Tag is string amount)
            {
                TxtAmount.Text = amount;
                UpdateWinningPreview();
            }
        }
        
        /// <summary>
        /// Conferma la scommessa
        /// </summary>
        private void BtnConfirm_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (decimal.TryParse(TxtAmount.Text, NumberStyles.Currency, CultureInfo.InvariantCulture, out decimal amount))
                {
                    if (amount <= 0)
                    {
                        MessageBox.Show("L'importo deve essere maggiore di zero!", "Errore", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    
                    if (amount > 1000)
                    {
                        var result = MessageBox.Show($"Stai per scommettere €{amount:F2}. Sei sicuro?", 
                                                   "Conferma Importo Elevato", 
                                                   MessageBoxButton.YesNo, 
                                                   MessageBoxImage.Question);
                        if (result != MessageBoxResult.Yes)
                            return;
                    }
                    
                    BetAmount = amount;
                    PotentialWinning = amount * TotalOdds;
                    
                    DebugWindow.AddDebugMessage($"💰 [BetAmount] Scommessa confermata: €{BetAmount:F2} - Vincita potenziale: €{PotentialWinning:F2}");
                    
                    DialogResult = true;
                    Close();
                }
                else
                {
                    MessageBox.Show("Inserisci un importo valido!", "Errore", MessageBoxButton.OK, MessageBoxImage.Warning);
                    TxtAmount.Focus();
                }
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetAmount] Errore conferma: {ex.Message}");
                MessageBox.Show("Errore durante la conferma della scommessa.", "Errore", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// Annulla la scommessa
        /// </summary>
        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DebugWindow.AddDebugMessage("❌ [BetAmount] Scommessa annullata dall'utente");
            DialogResult = false;
            Close();
        }
        
        /// <summary>
        /// Popola le selezioni della schedina
        /// </summary>
        private void PopulateSelections(BetSlip betSlip)
        {
            try
            {
                if (SelectionsPanel == null) return;
                
                SelectionsPanel.Children.Clear();
                
                foreach (var selection in betSlip.Selections)
                {
                    var selectionBorder = new Border
                    {
                        Background = new SolidColorBrush(Color.FromRgb(26, 26, 26)),
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(12),
                        Margin = new Thickness(0, 0, 0, 8),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(51, 51, 51)),
                        BorderThickness = new Thickness(1)
                    };
                    
                    var grid = new Grid();
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    
                    // Colonna sinistra: evento e selezione
                    var leftPanel = new StackPanel();
                    
                    var eventText = new TextBlock
                    {
                        Text = selection.EventName,
                        FontSize = 14,
                        FontWeight = FontWeights.Bold,
                        Foreground = new SolidColorBrush(Colors.White),
                        Margin = new Thickness(0, 0, 0, 4)
                    };
                    
                    var selectionText = new TextBlock
                    {
                        Text = selection.Selection,
                        FontSize = 12,
                        Foreground = new SolidColorBrush(Color.FromRgb(204, 204, 204))
                    };
                    
                    leftPanel.Children.Add(eventText);
                    leftPanel.Children.Add(selectionText);
                    
                    // Colonna destra: quota e fonte
                    var rightPanel = new StackPanel
                    {
                        HorizontalAlignment = HorizontalAlignment.Right
                    };
                    
                    var oddsText = new TextBlock
                    {
                        Text = selection.Odds.ToString("F2"),
                        FontSize = 16,
                        FontWeight = FontWeights.Bold,
                        Foreground = new SolidColorBrush(Color.FromRgb(0, 200, 83)),
                        HorizontalAlignment = HorizontalAlignment.Right
                    };
                    
                    var sourceText = new TextBlock
                    {
                        Text = selection.IsRealOdds ? "✅ REALE" : "⚠️ STIMA",
                        FontSize = 10,
                        Foreground = selection.IsRealOdds 
                            ? new SolidColorBrush(Color.FromRgb(0, 200, 83))
                            : new SolidColorBrush(Color.FromRgb(255, 193, 7)),
                        HorizontalAlignment = HorizontalAlignment.Right
                    };
                    
                    rightPanel.Children.Add(oddsText);
                    rightPanel.Children.Add(sourceText);
                    
                    Grid.SetColumn(leftPanel, 0);
                    Grid.SetColumn(rightPanel, 1);
                    
                    grid.Children.Add(leftPanel);
                    grid.Children.Add(rightPanel);
                    
                    selectionBorder.Child = grid;
                    SelectionsPanel.Children.Add(selectionBorder);
                }
                
                DebugWindow.AddDebugMessage($"✅ [BetAmountDialog] Popolate {betSlip.Selections.Count} selezioni");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetAmountDialog] Errore popolamento selezioni: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Imposta il tipo di schedina
        /// </summary>
        private void SetScheduleType(BetSlip betSlip)
        {
            try
            {
                if (TxtScheduleType == null) return;
                
                string scheduleType = betSlip.Selections.Count switch
                {
                    1 => "Schedina Singola",
                    2 => "Schedina Doppia",
                    <= 5 => "Schedina Multipla",
                    _ => "Schedina Sistema"
                };
                
                TxtScheduleType.Text = $"{scheduleType} - {betSlip.Selections.Count} Eventi";
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetAmountDialog] Errore impostazione tipo: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Imposta le informazioni sulle quote
        /// </summary>
        private void SetQuoteInfo(BetSlip betSlip)
        {
            try
            {
                if (TxtQuoteInfo == null || TxtTotalOdds == null) return;
                
                var realCount = betSlip.Selections.Count(s => s.IsRealOdds);
                var totalCount = betSlip.Selections.Count;
                
                string quoteInfo;
                Color quoteColor;
                
                if (realCount == totalCount)
                {
                    quoteInfo = "Quote: ✅ TUTTE REALI da TheOddsAPI";
                    quoteColor = Color.FromRgb(0, 200, 83);
                }
                else if (realCount == 0)
                {
                    quoteInfo = "Quote: ⚠️ TUTTE STIMATE (AI)";
                    quoteColor = Color.FromRgb(255, 193, 7);
                }
                else
                {
                    quoteInfo = $"Quote: 🔀 MISTE ({realCount} reali, {totalCount - realCount} stimate)";
                    quoteColor = Color.FromRgb(255, 165, 0);
                }
                
                TxtQuoteInfo.Text = quoteInfo;
                TxtQuoteInfo.Foreground = new SolidColorBrush(quoteColor);
                TxtTotalOdds.Text = betSlip.TotalOdds.ToString("F2");
            }
            catch (Exception ex)
            {
                DebugWindow.AddDebugMessage($"❌ [BetAmountDialog] Errore impostazione quote info: {ex.Message}");
            }
        }
    }
}
