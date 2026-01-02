using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace SKYEmulator
{
    /// <summary>
    /// Manager per recuperare loghi squadre, icone sport e bandiere nazioni da risorse SVG
    /// </summary>
    public static class LogoManager
    {
        // DIZIONARIO MAPPING NOMI SQUADRE → CHIAVI RISORSE
        private static readonly Dictionary<string, string> teamLogoKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // PREMIER LEAGUE
            { "Manchester United", "Logo_ManUtd" },
            { "Man United", "Logo_ManUtd" },
            { "ManUtd", "Logo_ManUtd" },
            { "Tottenham", "Logo_Tottenham" },
            { "Spurs", "Logo_Tottenham" },
            { "Everton", "Logo_Everton" },
            { "West Ham", "Logo_WestHam" },
            { "Fulham", "Logo_Fulham" },
            
            // LA LIGA
            { "Sevilla", "Logo_Sevilla" },
            { "Girona", "Logo_Girona" },
            { "Alaves", "Logo_Girona" }, // Usa Girona come fallback
            
            // SERIE A
            { "Como", "Logo_Como" },
            { "Cagliari", "Logo_Cagliari" },
            { "Lecce", "Logo_Lecce" },
            { "Verona", "Logo_Verona" },
            
            // BUNDESLIGA
            { "Bayern Munich", "Logo_Bayern" },
            { "Bayern", "Logo_Bayern" },
            { "B. Munich", "Logo_Bayern" },
            { "Borussia Dortmund", "Logo_Dortmund" },
            { "B. Dortmund", "Logo_Dortmund" },
            { "Dortmund", "Logo_Dortmund" },
            { "Bayer Leverkusen", "Logo_Leverkusen" },
            { "Leverkusen", "Logo_Leverkusen" },
            
            // NBA
            { "Lakers", "Logo_Lakers" },
            { "Warriors", "Logo_Warriors" },
            { "Golden State", "Logo_Warriors" },
            { "Celtics", "Logo_Celtics" },
            { "Bulls", "Logo_Bulls" },
            { "Heat", "Logo_Heat" },
            { "Miami", "Logo_Heat" },
            { "Nuggets", "Logo_Lakers" }, // Fallback
            { "Thunder", "Logo_Warriors" }, // Fallback
            { "Kings", "Logo_Lakers" }, // Fallback
            { "Bucks", "Logo_Celtics" }, // Fallback
            { "Grizzlies", "Logo_Bulls" }, // Fallback
            { "Mavericks", "Logo_Bulls" }, // Fallback
            { "Hornets", "Logo_Heat" }, // Fallback
            { "Jazz", "Logo_Warriors" }, // Fallback
            { "Timberwolves", "Logo_Celtics" }, // Fallback
            { "Spurs", "Logo_Bulls" }, // Fallback (NBA Spurs)
            { "Rockets", "Logo_Heat" }, // Fallback
            { "Hawks", "Logo_Bulls" }, // Fallback
            { "Raptors", "Logo_Heat" }, // Fallback
            { "Nets", "Logo_Celtics" }, // Fallback
            { "Pistons", "Logo_Bulls" }, // Fallback
            { "Magic", "Logo_Warriors" }, // Fallback
            { "Cavaliers", "Logo_Heat" }, // Fallback
            { "Wizards", "Logo_Celtics" }, // Fallback
        };

        // DIZIONARIO MAPPING SPORT → CHIAVI ICONE
        private static readonly Dictionary<string, string> sportIconKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Football", "Icon_Football" },
            { "Soccer", "Icon_Football" },
            { "Calcio", "Icon_Football" },
            { "Basketball", "Icon_Basketball" },
            { "Basket", "Icon_Basketball" },
            { "NBA", "Icon_Basketball" },
            { "Ice hockey", "Icon_Hockey" },
            { "Hockey", "Icon_Hockey" },
            { "NHL", "Icon_Hockey" },
            { "American football", "Icon_AmericanFootball" },
            { "NFL", "Icon_AmericanFootball" },
            { "Boxing", "Icon_Boxing" },
            { "MMA", "Icon_Boxing" },
            { "UFC", "Icon_Boxing" },
            { "Combat", "Icon_Boxing" },
            { "Tennis", "Icon_Tennis" },
            { "Baseball", "Icon_Baseball" },
            { "MLB", "Icon_Baseball" },
            { "Rugby", "Icon_Rugby" },
            { "Cricket", "Icon_Cricket" },
            { "Motorsport", "Icon_Motorsport" },
            { "F1", "Icon_Motorsport" },
            { "Formula 1", "Icon_Motorsport" },
            { "MotoGP", "Icon_Motorsport" },
        };

        // DIZIONARIO MAPPING NAZIONI → CHIAVI BANDIERE (da FlagIcons.xaml)
        private static readonly Dictionary<string, string> countryFlagKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // EUROPA
            { "Italy", "FlagIT" },
            { "Italia", "FlagIT" },
            { "England", "FlagUK" },
            { "UK", "FlagUK" },
            { "United Kingdom", "FlagUK" },
            { "Inghilterra", "FlagUK" },
            { "Spain", "FlagES" },
            { "Spagna", "FlagES" },
            { "Germany", "FlagDE" },
            { "Germania", "FlagDE" },
            { "France", "FlagFR" },
            { "Francia", "FlagFR" },
            { "Portugal", "FlagPT" },
            { "Portogallo", "FlagPT" },
            { "Netherlands", "FlagNL" },
            { "Olanda", "FlagNL" },
            { "Belgium", "FlagBE" },
            { "Belgio", "FlagBE" },
            { "Poland", "FlagPL" },
            { "Polonia", "FlagPL" },
            { "Turkey", "FlagTR" },
            { "Turchia", "FlagTR" },
            { "Greece", "FlagGR" },
            { "Grecia", "FlagGR" },
            { "Czech Republic", "FlagCZ" },
            { "Repubblica Ceca", "FlagCZ" },
            
            // AMERICHE
            { "USA", "FlagUS" },
            { "United States", "FlagUS" },
            { "Stati Uniti", "FlagUS" },
            { "Brazil", "FlagBR" },
            { "Brasile", "FlagBR" },
            { "Argentina", "FlagAR" },
            { "Mexico", "FlagMX" },
            { "Messico", "FlagMX" },
            { "Colombia", "FlagCO" },
            { "Peru", "FlagPE" },
            { "Perù", "FlagPE" },
            { "Chile", "FlagCL" },
            { "Cile", "FlagCL" },
            { "Uruguay", "FlagUY" },
            
            // ALTRI
            { "Australia", "FlagAU" },
            { "Saudi Arabia", "FlagSA" },
            { "Arabia Saudita", "FlagSA" },
        };

        /// <summary>
        /// Ottiene il logo SVG di una squadra
        /// </summary>
        public static ImageSource GetTeamLogo(string teamName)
        {
            if (string.IsNullOrWhiteSpace(teamName))
                return GetGenericLogo();

            // Cerca nel dizionario
            if (teamLogoKeys.TryGetValue(teamName.Trim(), out string resourceKey))
            {
                try
                {
                    var resource = Application.Current.TryFindResource(resourceKey);
                    if (resource is ImageSource imageSource)
                        return imageSource;
                }
                catch { }
            }

            // Fallback: logo generico
            return GetGenericLogo();
        }

        /// <summary>
        /// Ottiene l'icona SVG di uno sport
        /// </summary>
        public static ImageSource GetSportIcon(string sportName)
        {
            if (string.IsNullOrWhiteSpace(sportName))
                return GetGenericSportIcon();

            // Cerca nel dizionario
            if (sportIconKeys.TryGetValue(sportName.Trim(), out string resourceKey))
            {
                try
                {
                    var resource = Application.Current.TryFindResource(resourceKey);
                    if (resource is ImageSource imageSource)
                        return imageSource;
                }
                catch { }
            }

            // Fallback: icona generica
            return GetGenericSportIcon();
        }

        /// <summary>
        /// Ottiene il Canvas della bandiera (per ContentControl - come in SettingsDialog)
        /// </summary>
        public static System.Windows.Controls.Canvas GetCountryFlagCanvas(string countryName)
        {
            if (string.IsNullOrWhiteSpace(countryName))
                return null;

            // Verifica che Application.Current sia disponibile
            if (Application.Current == null)
            {
                System.Diagnostics.Debug.WriteLine("⚠️ Application.Current è null - risorse non ancora caricate");
                return null;
            }

            // Cerca nel dizionario
            if (countryFlagKeys.TryGetValue(countryName.Trim(), out string resourceKey))
            {
                try
                {
                    var resource = Application.Current.TryFindResource(resourceKey);
                    
                    // Ritorna Canvas direttamente (come in SettingsDialog)
                    if (resource is System.Windows.Controls.Canvas canvas)
                    {
                        return canvas;
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ Errore caricamento bandiera {countryName}: {ex.Message}");
                }
            }

            return null;
        }

        /// <summary>
        /// Ottiene la bandiera SVG di una nazione come VisualBrush (DEPRECATO - usa GetCountryFlagCanvas)
        /// </summary>
        public static System.Windows.Media.Brush GetCountryFlag(string countryName)
        {
            if (string.IsNullOrWhiteSpace(countryName))
                return null;

            // Cerca nel dizionario
            if (countryFlagKeys.TryGetValue(countryName.Trim(), out string resourceKey))
            {
                try
                {
                    var resource = Application.Current.TryFindResource(resourceKey);
                    
                    // Se è un Canvas, CLONA e crea VisualBrush
                    if (resource is System.Windows.Controls.Canvas originalCanvas)
                    {
                        // CLONA il Canvas usando XAML serialization
                        var xaml = System.Windows.Markup.XamlWriter.Save(originalCanvas);
                        var clonedCanvas = (System.Windows.Controls.Canvas)System.Windows.Markup.XamlReader.Parse(xaml);
                        
                        return new System.Windows.Media.VisualBrush
                        {
                            Visual = clonedCanvas,
                            Stretch = System.Windows.Media.Stretch.Uniform
                        };
                    }
                    
                    // Se è già un ImageSource
                    if (resource is ImageSource imageSource)
                    {
                        return new System.Windows.Media.ImageBrush(imageSource);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ Errore caricamento bandiera {countryName}: {ex.Message}");
                    System.Diagnostics.Debug.WriteLine($"   Stack: {ex.StackTrace}");
                }
            }

            return null;
        }

        /// <summary>
        /// Ottiene logo generico (fallback)
        /// </summary>
        private static ImageSource GetGenericLogo()
        {
            try
            {
                var resource = Application.Current.TryFindResource("Logo_Generic");
                if (resource is ImageSource imageSource)
                    return imageSource;
            }
            catch { }

            return null;
        }

        /// <summary>
        /// Ottiene icona sport generica (fallback)
        /// </summary>
        private static ImageSource GetGenericSportIcon()
        {
            try
            {
                var resource = Application.Current.TryFindResource("Icon_GenericSport");
                if (resource is ImageSource imageSource)
                    return imageSource;
            }
            catch { }

            return null;
        }

        /// <summary>
        /// Verifica se esiste un logo per una squadra
        /// </summary>
        public static bool HasTeamLogo(string teamName)
        {
            if (string.IsNullOrWhiteSpace(teamName))
                return false;

            return teamLogoKeys.ContainsKey(teamName.Trim());
        }

        /// <summary>
        /// Verifica se esiste un'icona per uno sport
        /// </summary>
        public static bool HasSportIcon(string sportName)
        {
            if (string.IsNullOrWhiteSpace(sportName))
                return false;

            return sportIconKeys.ContainsKey(sportName.Trim());
        }

        /// <summary>
        /// Verifica se esiste una bandiera per una nazione
        /// </summary>
        public static bool HasCountryFlag(string countryName)
        {
            if (string.IsNullOrWhiteSpace(countryName))
                return false;

            return countryFlagKeys.ContainsKey(countryName.Trim());
        }

        /// <summary>
        /// Deduce la nazione di una squadra dal nome (per bandiere squadre)
        /// </summary>
        public static string GetTeamCountry(string teamName, string leagueName)
        {
            if (string.IsNullOrWhiteSpace(teamName))
                return null;

            var team = teamName.ToLower();

            // SQUADRE INGLESI
            if (team.Contains("manchester") || team.Contains("liverpool") || team.Contains("chelsea") || 
                team.Contains("arsenal") || team.Contains("tottenham") || team.Contains("everton") || 
                team.Contains("west ham") || team.Contains("fulham") || team.Contains("brighton") ||
                team.Contains("newcastle") || team.Contains("aston villa") || team.Contains("leicester"))
                return "England";

            // SQUADRE ITALIANE
            if (team.Contains("juventus") || team.Contains("milan") || team.Contains("inter") || 
                team.Contains("roma") || team.Contains("napoli") || team.Contains("lazio") ||
                team.Contains("fiorentina") || team.Contains("atalanta") || team.Contains("bologna") ||
                team.Contains("torino") || team.Contains("como") || team.Contains("cagliari") ||
                team.Contains("lecce") || team.Contains("verona") || team.Contains("udinese"))
                return "Italy";

            // SQUADRE SPAGNOLE
            if (team.Contains("barcelona") || team.Contains("real madrid") || team.Contains("atletico") || 
                team.Contains("sevilla") || team.Contains("valencia") || team.Contains("villarreal") ||
                team.Contains("athletic") || team.Contains("betis") || team.Contains("girona") ||
                team.Contains("alaves") || team.Contains("espanyol"))
                return "Spain";

            // SQUADRE TEDESCHE
            if (team.Contains("bayern") || team.Contains("dortmund") || team.Contains("leverkusen") || 
                team.Contains("leipzig") || team.Contains("frankfurt") || team.Contains("wolfsburg") ||
                team.Contains("stuttgart") || team.Contains("hoffenheim") || team.Contains("gladbach"))
                return "Germany";

            // SQUADRE FRANCESI
            if (team.Contains("psg") || team.Contains("paris") || team.Contains("marseille") || 
                team.Contains("lyon") || team.Contains("monaco") || team.Contains("lille") ||
                team.Contains("nice") || team.Contains("lens") || team.Contains("rennes"))
                return "France";

            // SQUADRE PORTOGHESI
            if (team.Contains("benfica") || team.Contains("porto") || team.Contains("sporting"))
                return "Portugal";

            // SQUADRE OLANDESI
            if (team.Contains("ajax") || team.Contains("psv") || team.Contains("feyenoord"))
                return "Netherlands";

            // SQUADRE BRASILIANE
            if (team.Contains("flamengo") || team.Contains("palmeiras") || team.Contains("corinthians") ||
                team.Contains("sao paulo") || team.Contains("santos"))
                return "Brazil";

            // SQUADRE ARGENTINE
            if (team.Contains("boca") || team.Contains("river") || team.Contains("racing") ||
                team.Contains("independiente"))
                return "Argentina";

            // NBA/NFL/MLB = USA
            if (!string.IsNullOrEmpty(leagueName))
            {
                var league = leagueName.ToLower();
                if (league.Contains("nba") || league.Contains("nfl") || league.Contains("mlb") || league.Contains("nhl"))
                    return "USA";
            }

            // FALLBACK: usa nazione del campionato
            return GetCountryFromLeague(leagueName);
        }

        /// <summary>
        /// Estrae la nazione dal nome del campionato
        /// </summary>
        public static string GetCountryFromLeague(string leagueName)
        {
            if (string.IsNullOrWhiteSpace(leagueName))
                return null;

            var league = leagueName.ToLower();

            // EUROPA
            if (league.Contains("italy") || league.Contains("serie a") || league.Contains("serie b") || league.Contains("coppa italia"))
                return "Italy";
            if (league.Contains("england") || league.Contains("premier league") || league.Contains("championship") || league.Contains("efl"))
                return "England";
            if (league.Contains("spain") || league.Contains("la liga") || league.Contains("primera division") && league.Contains("spain"))
                return "Spain";
            if (league.Contains("germany") || league.Contains("bundesliga"))
                return "Germany";
            if (league.Contains("france") || league.Contains("ligue 1") || league.Contains("ligue 2"))
                return "France";
            if (league.Contains("portugal") || league.Contains("primeira liga"))
                return "Portugal";
            if (league.Contains("netherlands") || league.Contains("eredivisie"))
                return "Netherlands";
            if (league.Contains("belgium") || league.Contains("pro league") && league.Contains("belgium"))
                return "Belgium";
            if (league.Contains("poland") || league.Contains("ekstraklasa"))
                return "Poland";
            if (league.Contains("turkey") || league.Contains("super lig") || league.Contains("süper lig"))
                return "Turkey";
            if (league.Contains("greece") || league.Contains("super league") && league.Contains("greece"))
                return "Greece";
            if (league.Contains("czech") || league.Contains("chance liga"))
                return "Czech Republic";

            // AMERICHE
            if (league.Contains("nba") || league.Contains("nfl") || league.Contains("mlb") || league.Contains("nhl") || league.Contains("mls") || league.Contains("ncaa"))
                return "USA";
            if (league.Contains("brazil") || league.Contains("brasileirão") || league.Contains("serie a") && league.Contains("brazil"))
                return "Brazil";
            if (league.Contains("argentina") || league.Contains("primera division") && league.Contains("argentina"))
                return "Argentina";
            if (league.Contains("mexico") || league.Contains("liga mx") || league.Contains("expansion mx"))
                return "Mexico";
            if (league.Contains("colombia") || league.Contains("primera division") && league.Contains("colombia"))
                return "Colombia";
            if (league.Contains("peru") || league.Contains("liga 1") && league.Contains("peru"))
                return "Peru";
            if (league.Contains("chile") || league.Contains("primera division") && league.Contains("chile"))
                return "Chile";
            if (league.Contains("uruguay") || league.Contains("uruguaya"))
                return "Uruguay";

            // ALTRI
            if (league.Contains("australia") || league.Contains("a league") || league.Contains("a-league"))
                return "Australia";
            if (league.Contains("saudi") || league.Contains("professional league") && league.Contains("saudi"))
                return "Saudi Arabia";

            return null;
        }
    }
}
