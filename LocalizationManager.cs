using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;

namespace SKYEmulator
{
    public class LocalizationManager
    {
        private static LocalizationManager? _instance;
        public static LocalizationManager Instance => _instance ??= new LocalizationManager();

        private Dictionary<string, Dictionary<string, string>> _translations;
        private string _currentLanguage = "it";

        public event EventHandler? LanguageChanged;

        private LocalizationManager()
        {
            InitializeTranslations();
            LoadSavedLanguage();
        }

        private void InitializeTranslations()
        {
            _translations = new Dictionary<string, Dictionary<string, string>>
            {
                // ITALIANO
                ["it"] = new Dictionary<string, string>
                {
                    // Menu principale
                    ["MyApps"] = "Le Mie App",
                    ["ChoosePlatform"] = "Scegli la tua piattaforma di streaming preferita",
                    ["Settings"] = "Impostazioni",
                    
                    // IPTV Player
                    ["Channels"] = "Canali",
                    ["Search"] = "Cerca",
                    ["SearchChannels"] = "Cerca canali...",
                    ["AllChannels"] = "Tutti i Canali",
                    ["Favorites"] = "Preferiti",
                    ["Recent"] = "Recenti",
                    ["AddToFavorites"] = "Aggiungi ai preferiti",
                    ["RemoveFromFavorites"] = "Rimuovi dai preferiti",
                    ["LoadM3U"] = "Carica M3U",
                    ["AutoLoadList"] = "Carica Lista Automatica",
                    ["Fullscreen"] = "Schermo Intero",
                    
                    // IPTV Manager
                    ["IPTVManager"] = "IPTV Manager",
                    ["SelectAutoList"] = "Seleziona Lista IPTV Automatica",
                    ["ChoosePredefinedList"] = "Scegli una lista predefinita o usa il sistema intelligente per trovare nuove liste",
                    ["SmartRefresh"] = "Smart",
                    ["DiscoverNew"] = "Cerca",
                    ["CleanDead"] = "Pulisci",
                    ["HealthCheck"] = "Test",
                    ["FilterByType"] = "Filtra per tipo:",
                    ["All"] = "Tutte",
                    ["Manual"] = "Manuali",
                    ["Safe"] = "Sicure",
                    ["Moderate"] = "Moderate",
                    ["Risky"] = "Rischiose",
                    ["AddManualList"] = "Aggiungi Lista Manuale",
                    ["EnterM3UUrl"] = "Inserisci URL lista M3U (http:// o https://)",
                    ["Add"] = "Aggiungi",
                    ["UseList"] = "Usa Lista",
                    ["Test"] = "Test",
                    ["Delete"] = "Elimina",
                    ["DisclaimerImportant"] = "DISCLAIMER IMPORTANTE",
                    
                    // TWEEST
                    ["Movies"] = "Film",
                    ["Series"] = "Serie TV",
                    ["Documentaries"] = "Documentari",
                    ["SearchContent"] = "Cerca film, serie TV...",
                    ["TopRated"] = "Top Rated",
                    ["Popular"] = "Popolari",
                    ["Trending"] = "Tendenze",
                    ["NewReleases"] = "Nuove Uscite",
                    ["Home"] = "Home",
                    ["Search"] = "Cerca",
                    ["Genres"] = "Generi",
                    ["RecentlyWatched"] = "Visti di Recente",
                    ["ContinueWatching"] = "Continua a Guardare",
                    ["Recommended"] = "Consigliati",
                    ["Favorites"] = "Preferiti",
                    ["ShowMore"] = "Mostra Altri",
                    ["Year"] = "Anno",
                    ["Duration"] = "Durata",
                    ["Seasons"] = "Stagioni",
                    ["Episodes"] = "Episodi",
                    ["Cast"] = "Cast",
                    ["Director"] = "Regia",
                    ["Plot"] = "Trama",
                    ["PlayTrailer"] = "Guarda Trailer",
                    ["WatchNow"] = "Guarda Ora",
                    ["AddToFavorites"] = "Aggiungi ai Preferiti",
                    ["RemoveFromFavorites"] = "Rimuovi dai Preferiti",
                    ["Rating"] = "Valutazione",
                    
                    // Impostazioni
                    ["SettingsTitle"] = "IMPOSTAZIONI",
                    ["Language"] = "LINGUA",
                    ["SelectLanguage"] = "Seleziona Lingua",
                    ["Transparency"] = "TRASPARENZA",
                    ["InterfaceOpacity"] = "Opacità interfaccia",
                    ["AppManagement"] = "Gestione App",
                    ["SelectAppsToShow"] = "Seleziona quali app mostrare nella home",
                    ["Disclaimer"] = "Disclaimer",
                    ["Info"] = "Info",
                    ["Close"] = "Chiudi",
                    ["SettingsSaved"] = "Impostazioni salvate automaticamente",
                    
                    // Gestione App
                    ["Visible"] = "Visibile",
                    ["Hidden"] = "Nascosta",
                    ["Show"] = "Mostra",
                    ["Hide"] = "Nascondi",
                    
                    // IPTV
                    ["IPTVLive"] = "IPTV Live",
                    ["NoIPTV"] = "Nessun canale IPTV",
                    ["AddM3UList"] = "Aggiungi una lista M3U",
                    ["ChannelsAvailable"] = "canali disponibili",
                    ["Categories"] = "categorie",
                    ["LoadList"] = "Carica una lista per vedere le categorie",
                    ["NoListLoaded"] = "Nessuna lista caricata",
                    
                    // Disclaimer
                    ["GeneralDisclaimer"] = "DISCLAIMER GENERALE",
                    ["TweestDisclaimer"] = "DISCLAIMER TWEEST",
                    ["IPTVDisclaimer"] = "DISCLAIMER IPTV PLAYER",
                    ["LiabilityLimitation"] = "LIMITAZIONE DI RESPONSABILITÀ",
                    
                    // Info
                    ["Version"] = "Versione",
                    ["Features"] = "Funzionalità:",
                    ["Technologies"] = "Tecnologie:",
                    ["AllRightsReserved"] = "Tutti i diritti riservati",
                    
                    // Notifiche
                    ["LanguageUpdated"] = "Lingua aggiornata",
                    ["RestartRequired"] = "Riavvio richiesto per applicare le modifiche",
                    ["TransparencyUpdated"] = "Trasparenza aggiornata",
                },

                // ENGLISH
                ["en"] = new Dictionary<string, string>
                {
                    ["MyApps"] = "My Apps",
                    ["ChoosePlatform"] = "Choose your favorite streaming platform",
                    ["Settings"] = "Settings",
                    
                    // IPTV Player
                    ["Channels"] = "Channels",
                    ["Search"] = "Search",
                    ["SearchChannels"] = "Search channels...",
                    ["AllChannels"] = "All Channels",
                    ["Favorites"] = "Favorites",
                    ["Recent"] = "Recent",
                    ["AddToFavorites"] = "Add to favorites",
                    ["RemoveFromFavorites"] = "Remove from favorites",
                    ["LoadM3U"] = "Load M3U",
                    ["AutoLoadList"] = "Auto Load List",
                    ["Fullscreen"] = "Fullscreen",
                    
                    // IPTV Manager
                    ["IPTVManager"] = "IPTV Manager",
                    ["SelectAutoList"] = "Select Automatic IPTV List",
                    ["ChoosePredefinedList"] = "Choose a predefined list or use the smart system to find new lists",
                    ["SmartRefresh"] = "Smart",
                    ["DiscoverNew"] = "Discover",
                    ["CleanDead"] = "Clean",
                    ["HealthCheck"] = "Test",
                    ["FilterByType"] = "Filter by type:",
                    ["All"] = "All",
                    ["Manual"] = "Manual",
                    ["Safe"] = "Safe",
                    ["Moderate"] = "Moderate",
                    ["Risky"] = "Risky",
                    ["AddManualList"] = "Add Manual List",
                    ["EnterM3UUrl"] = "Enter M3U list URL (http:// or https://)",
                    ["Add"] = "Add",
                    ["UseList"] = "Use List",
                    ["Test"] = "Test",
                    ["Delete"] = "Delete",
                    ["DisclaimerImportant"] = "IMPORTANT DISCLAIMER",
                    
                    // TWEEST
                    ["Movies"] = "Movies",
                    ["Series"] = "TV Series",
                    ["Documentaries"] = "Documentaries",
                    ["SearchContent"] = "Search movies, TV series...",
                    ["TopRated"] = "Top Rated",
                    ["Popular"] = "Popular",
                    ["Trending"] = "Trending",
                    ["NewReleases"] = "New Releases",
                    ["Home"] = "Home",
                    ["Search"] = "Search",
                    ["Genres"] = "Genres",
                    ["RecentlyWatched"] = "Recently Watched",
                    ["ContinueWatching"] = "Continue Watching",
                    ["Recommended"] = "Recommended",
                    ["Favorites"] = "Favorites",
                    ["ShowMore"] = "Show More",
                    ["Year"] = "Year",
                    ["Duration"] = "Duration",
                    ["Seasons"] = "Seasons",
                    ["Episodes"] = "Episodes",
                    ["Cast"] = "Cast",
                    ["Director"] = "Director",
                    ["Plot"] = "Plot",
                    ["PlayTrailer"] = "Play Trailer",
                    ["WatchNow"] = "Watch Now",
                    ["AddToFavorites"] = "Add to Favorites",
                    ["RemoveFromFavorites"] = "Remove from Favorites",
                    ["Rating"] = "Rating",
                    
                    ["SettingsTitle"] = "SETTINGS",
                    ["Language"] = "LANGUAGE",
                    ["SelectLanguage"] = "Select Language",
                    ["Transparency"] = "TRANSPARENCY",
                    ["InterfaceOpacity"] = "Interface opacity",
                    ["AppManagement"] = "App Management",
                    ["SelectAppsToShow"] = "Select which apps to show on home",
                    ["Disclaimer"] = "Disclaimer",
                    ["Info"] = "Info",
                    ["Close"] = "Close",
                    ["SettingsSaved"] = "Settings saved automatically",
                    
                    ["Visible"] = "Visible",
                    ["Hidden"] = "Hidden",
                    ["Show"] = "Show",
                    ["Hide"] = "Hide",
                    
                    ["IPTVLive"] = "IPTV Live",
                    ["NoIPTV"] = "No IPTV channels",
                    ["AddM3UList"] = "Add an M3U list",
                    ["ChannelsAvailable"] = "channels available",
                    ["Categories"] = "categories",
                    ["LoadList"] = "Load a list to see categories",
                    ["NoListLoaded"] = "No list loaded",
                    
                    ["GeneralDisclaimer"] = "GENERAL DISCLAIMER",
                    ["TweestDisclaimer"] = "TWEEST DISCLAIMER",
                    ["IPTVDisclaimer"] = "IPTV PLAYER DISCLAIMER",
                    ["LiabilityLimitation"] = "LIMITATION OF LIABILITY",
                    
                    ["Version"] = "Version",
                    ["Features"] = "Features:",
                    ["Technologies"] = "Technologies:",
                    ["AllRightsReserved"] = "All rights reserved",
                    
                    ["LanguageUpdated"] = "Language updated",
                    ["RestartRequired"] = "Restart required to apply changes",
                    ["TransparencyUpdated"] = "Transparency updated",
                },

                // DEUTSCH
                ["de"] = new Dictionary<string, string>
                {
                    ["MyApps"] = "Meine Apps",
                    ["ChoosePlatform"] = "Wählen Sie Ihre bevorzugte Streaming-Plattform",
                    ["Settings"] = "Einstellungen",
                    
                    ["SettingsTitle"] = "EINSTELLUNGEN",
                    ["Language"] = "SPRACHE",
                    ["SelectLanguage"] = "Schnittstellensprache auswählen",
                    ["Transparency"] = "TRANSPARENZ",
                    ["InterfaceOpacity"] = "Schnittstellendeckkraft",
                    ["AppManagement"] = "App-Verwaltung",
                    ["SelectAppsToShow"] = "Wählen Sie Apps für die Startseite",
                    ["Disclaimer"] = "Haftungsausschluss",
                    ["Info"] = "Info",
                    ["Close"] = "Schließen",
                    ["SettingsSaved"] = "Einstellungen automatisch gespeichert",
                    
                    ["Visible"] = "Sichtbar",
                    ["Hidden"] = "Versteckt",
                    ["Show"] = "Anzeigen",
                    ["Hide"] = "Verstecken",
                    
                    ["IPTVLive"] = "IPTV Live",
                    ["NoIPTV"] = "Keine IPTV-Kanäle",
                    ["AddM3UList"] = "M3U-Liste hinzufügen",
                    ["ChannelsAvailable"] = "Kanäle verfügbar",
                    ["Categories"] = "Kategorien",
                    ["LoadList"] = "Liste laden, um Kategorien zu sehen",
                    ["NoListLoaded"] = "Keine Liste geladen",
                    
                    ["GeneralDisclaimer"] = "ALLGEMEINER HAFTUNGSAUSSCHLUSS",
                    ["TweestDisclaimer"] = "TWEEST HAFTUNGSAUSSCHLUSS",
                    ["IPTVDisclaimer"] = "IPTV PLAYER HAFTUNGSAUSSCHLUSS",
                    ["LiabilityLimitation"] = "HAFTUNGSBESCHRÄNKUNG",
                    
                    ["Version"] = "Version",
                    ["Features"] = "Funktionen:",
                    ["Technologies"] = "Technologien:",
                    ["AllRightsReserved"] = "Alle Rechte vorbehalten",
                    
                    ["LanguageUpdated"] = "Sprache aktualisiert",
                    ["RestartRequired"] = "Neustart erforderlich",
                    ["TransparencyUpdated"] = "Transparenz aktualisiert",
                },

                // FRANÇAIS
                ["fr"] = new Dictionary<string, string>
                {
                    ["MyApps"] = "Mes Applications",
                    ["ChoosePlatform"] = "Choisissez votre plateforme de streaming préférée",
                    ["Settings"] = "Paramètres",
                    
                    ["SettingsTitle"] = "PARAMÈTRES",
                    ["Language"] = "LANGUE",
                    ["SelectLanguage"] = "Sélectionner la langue de l'interface",
                    ["Transparency"] = "TRANSPARENCE",
                    ["InterfaceOpacity"] = "Opacité de l'interface",
                    ["AppManagement"] = "Gestion des Applications",
                    ["SelectAppsToShow"] = "Sélectionner les apps à afficher",
                    ["Disclaimer"] = "Avertissement",
                    ["Info"] = "Info",
                    ["Close"] = "Fermer",
                    ["SettingsSaved"] = "Paramètres sauvegardés automatiquement",
                    
                    ["Visible"] = "Visible",
                    ["Hidden"] = "Masquée",
                    ["Show"] = "Afficher",
                    ["Hide"] = "Masquer",
                    
                    ["IPTVLive"] = "IPTV en Direct",
                    ["NoIPTV"] = "Aucune chaîne IPTV",
                    ["AddM3UList"] = "Ajouter une liste M3U",
                    ["ChannelsAvailable"] = "chaînes disponibles",
                    ["Categories"] = "catégories",
                    ["LoadList"] = "Charger une liste pour voir les catégories",
                    ["NoListLoaded"] = "Aucune liste chargée",
                    
                    ["GeneralDisclaimer"] = "AVERTISSEMENT GÉNÉRAL",
                    ["TweestDisclaimer"] = "AVERTISSEMENT TWEEST",
                    ["IPTVDisclaimer"] = "AVERTISSEMENT IPTV PLAYER",
                    ["LiabilityLimitation"] = "LIMITATION DE RESPONSABILITÉ",
                    
                    ["Version"] = "Version",
                    ["Features"] = "Fonctionnalités:",
                    ["Technologies"] = "Technologies:",
                    ["AllRightsReserved"] = "Tous droits réservés",
                    
                    ["LanguageUpdated"] = "Langue mise à jour",
                    ["RestartRequired"] = "Redémarrage requis",
                    ["TransparencyUpdated"] = "Transparence mise à jour",
                },

                // ESPAÑOL
                ["es"] = new Dictionary<string, string>
                {
                    ["MyApps"] = "Mis Aplicaciones",
                    ["ChoosePlatform"] = "Elige tu plataforma de streaming favorita",
                    ["Settings"] = "Configuración",
                    
                    ["SettingsTitle"] = "CONFIGURACIÓN",
                    ["Language"] = "IDIOMA",
                    ["SelectLanguage"] = "Seleccionar idioma de la interfaz",
                    ["Transparency"] = "TRANSPARENCIA",
                    ["InterfaceOpacity"] = "Opacidad de la interfaz",
                    ["AppManagement"] = "Gestión de Aplicaciones",
                    ["SelectAppsToShow"] = "Seleccionar apps para mostrar",
                    ["Disclaimer"] = "Aviso Legal",
                    ["Info"] = "Info",
                    ["Close"] = "Cerrar",
                    ["SettingsSaved"] = "Configuración guardada automáticamente",
                    
                    ["Visible"] = "Visible",
                    ["Hidden"] = "Oculta",
                    ["Show"] = "Mostrar",
                    ["Hide"] = "Ocultar",
                    
                    ["IPTVLive"] = "IPTV en Vivo",
                    ["NoIPTV"] = "Sin canales IPTV",
                    ["AddM3UList"] = "Agregar lista M3U",
                    ["ChannelsAvailable"] = "canales disponibles",
                    ["Categories"] = "categorías",
                    ["LoadList"] = "Cargar lista para ver categorías",
                    ["NoListLoaded"] = "Sin lista cargada",
                    
                    ["GeneralDisclaimer"] = "AVISO LEGAL GENERAL",
                    ["TweestDisclaimer"] = "AVISO LEGAL TWEEST",
                    ["IPTVDisclaimer"] = "AVISO LEGAL IPTV PLAYER",
                    ["LiabilityLimitation"] = "LIMITACIÓN DE RESPONSABILIDAD",
                    
                    ["Version"] = "Versión",
                    ["Features"] = "Características:",
                    ["Technologies"] = "Tecnologías:",
                    ["AllRightsReserved"] = "Todos los derechos reservados",
                    
                    ["LanguageUpdated"] = "Idioma actualizado",
                    ["RestartRequired"] = "Reinicio requerido",
                    ["TransparencyUpdated"] = "Transparencia actualizada",
                }
            };
        }

        private void LoadSavedLanguage()
        {
            try
            {
                var savedLang = Properties.Settings.Default.Language;
                if (!string.IsNullOrEmpty(savedLang) && _translations.ContainsKey(savedLang))
                {
                    _currentLanguage = savedLang;
                }
            }
            catch
            {
                _currentLanguage = "it";
            }
        }

        public string GetString(string key)
        {
            if (_translations.ContainsKey(_currentLanguage) && 
                _translations[_currentLanguage].ContainsKey(key))
            {
                return _translations[_currentLanguage][key];
            }
            
            // Fallback a italiano
            if (_translations["it"].ContainsKey(key))
            {
                return _translations["it"][key];
            }
            
            return key; // Ritorna la chiave se non trova traduzione
        }

        public void SetLanguage(string languageCode)
        {
            if (_translations.ContainsKey(languageCode))
            {
                _currentLanguage = languageCode;
                Properties.Settings.Default.Language = languageCode;
                Properties.Settings.Default.Save();
                
                DebugWindow.AddDebugMessage($"🌍 [Localization] Lingua cambiata: {languageCode}");
                
                // Notifica il cambio lingua
                LanguageChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string CurrentLanguage => _currentLanguage;

        public List<LanguageInfo> GetAvailableLanguages()
        {
            return new List<LanguageInfo>
            {
                new LanguageInfo { Code = "it", Name = "🇮🇹 Italiano", NativeName = "Italiano" },
                new LanguageInfo { Code = "en", Name = "🇬🇧 English", NativeName = "English" },
                new LanguageInfo { Code = "de", Name = "🇩🇪 Deutsch", NativeName = "Deutsch" },
                new LanguageInfo { Code = "fr", Name = "🇫🇷 Français", NativeName = "Français" },
                new LanguageInfo { Code = "es", Name = "🇪🇸 Español", NativeName = "Español" }
            };
        }
    }

    public class LanguageInfo
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public string NativeName { get; set; } = "";
    }
}
