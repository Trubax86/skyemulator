using System;

namespace SKYEmulator
{
    /// <summary>
    /// Quote scommesse per un match sportivo
    /// </summary>
    public class MatchOdds
    {
        public string Team1 { get; set; } = "";
        public string Team2 { get; set; } = "";
        public string Sport { get; set; } = "";
        
        // QUOTE 1X2 (Calcio, Hockey, etc.)
        public decimal? HomeWin { get; set; }      // 1
        public decimal? Draw { get; set; }         // X
        public decimal? AwayWin { get; set; }      // 2
        
        // QUOTE SPREAD (Basket, Football Americano)
        public decimal? HomeSpread { get; set; }
        public decimal? HomeSpreadOdds { get; set; }
        public decimal? AwaySpread { get; set; }
        public decimal? AwaySpreadOdds { get; set; }
        
        // QUOTE OVER/UNDER (Tutti gli sport)
        public decimal? OverUnderLine { get; set; }
        public decimal? OverOdds { get; set; }
        public decimal? UnderOdds { get; set; }
        
        // METADATA
        public string Bookmaker { get; set; } = "Bet365";
        public DateTime LastUpdate { get; set; } = DateTime.Now;
        public bool HasOdds { get; set; } = false;
        
        /// <summary>
        /// Verifica se ci sono quote disponibili
        /// </summary>
        public bool IsValid()
        {
            return HomeWin.HasValue || HomeSpread.HasValue || OverUnderLine.HasValue;
        }
        
        /// <summary>
        /// Ottiene descrizione quote per UI
        /// </summary>
        public string GetOddsDescription()
        {
            if (!IsValid())
                return "Quote non disponibili";
            
            // Per sport con 1X2
            if (HomeWin.HasValue && Draw.HasValue && AwayWin.HasValue)
            {
                return $"1: {HomeWin:F2} | X: {Draw:F2} | 2: {AwayWin:F2}";
            }
            
            // Per sport con Spread (NBA, NFL)
            if (HomeSpread.HasValue && AwaySpread.HasValue)
            {
                return $"Spread: {HomeSpread:+0.0;-0.0} ({HomeSpreadOdds:F2}) | {AwaySpread:+0.0;-0.0} ({AwaySpreadOdds:F2})";
            }
            
            // Per Over/Under
            if (OverUnderLine.HasValue)
            {
                return $"O/U {OverUnderLine:F1}: Over {OverOdds:F2} | Under {UnderOdds:F2}";
            }
            
            return "Quote disponibili";
        }
    }
}
