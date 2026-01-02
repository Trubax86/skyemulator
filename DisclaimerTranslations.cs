using System.Collections.Generic;

namespace SKYEmulator
{
    public static class DisclaimerTranslations
    {
        public static Dictionary<string, DisclaimerTexts> Translations = new Dictionary<string, DisclaimerTexts>
        {
            ["it"] = new DisclaimerTexts
            {
                // GENERALE
                GeneralTitle = "📋 DISCLAIMER GENERALE",
                GeneralText = "SKY Emulator è un'applicazione sviluppata a scopo educativo e dimostrativo.\n\n" +
                             "L'applicazione fornisce un'interfaccia Smart TV per organizzare e accedere a contenuti multimediali. " +
                             "Gli sviluppatori non sono affiliati con SKY Italia, Netflix, Prime Video o altri servizi menzionati.\n\n" +
                             "L'utente è l'unico responsabile dell'uso che fa dell'applicazione e dei contenuti a cui accede.",
                
                // TWEEST
                TweestTitle = "🎬 DISCLAIMER TWEEST",
                TweestText = "TWEEST è un'interfaccia di ricerca e organizzazione di contenuti multimediali.\n\n" +
                            "Funzionamento Tecnico:\n" +
                            "• Utilizza API pubbliche TMDb per metadata e immagini\n" +
                            "• Effettua ricerche web su siti pubblicamente accessibili\n" +
                            "• Estrae URL di streaming già presenti su tali siti\n" +
                            "• Visualizza i link in un browser integrato (WebView2)\n" +
                            "• NON ospita, NON memorizza, NON distribuisce contenuti\n\n" +
                            "IMPORTANTE:\n" +
                            "Gli sviluppatori non hanno controllo sui contenuti linkati e non sono responsabili della loro legalità, qualità o disponibilità.\n\n" +
                            "L'utente è responsabile di:\n" +
                            "• Verificare la legalità dei contenuti nel proprio paese\n" +
                            "• Rispettare le leggi sul copyright\n" +
                            "• Non utilizzare TWEEST per accedere a contenuti protetti illegalmente",
                
                // TWEEST SPORT
                TweestSportTitle = "🏆 DISCLAIMER TWEEST SPORT",
                TweestSportText = "TWEEST SPORT è un aggregatore di link a eventi sportivi live.\n\n" +
                                 "Funzionamento Tecnico:\n" +
                                 "• Aggrega link da siti pubblicamente accessibili (es. Rojadirecta)\n" +
                                 "• Mostra orari e informazioni sugli eventi sportivi\n" +
                                 "• Visualizza i link in un browser integrato (WebView2)\n" +
                                 "• NON trasmette, NON registra, NON redistribuisce stream\n\n" +
                                 "IMPORTANTE:\n" +
                                 "Gli sviluppatori non hanno controllo sui contenuti linkati e non sono responsabili della loro legalità, qualità o disponibilità.\n\n" +
                                 "L'utente è responsabile di:\n" +
                                 "• Verificare la legalità dei contenuti nel proprio paese\n" +
                                 "• Rispettare i diritti di trasmissione degli eventi sportivi\n" +
                                 "• Non utilizzare TWEEST SPORT per accedere a stream non autorizzati",
                
                // TWEEST DOCUMENTARY
                TweestDocumentaryTitle = "📚 DISCLAIMER TWEEST DOCUMENTARY",
                TweestDocumentaryText = "TWEEST DOCUMENTARY è un'interfaccia per documentari da YouTube.\n\n" +
                                       "Funzionamento Tecnico:\n" +
                                       "• Utilizza API YouTube per cercare documentari\n" +
                                       "• Mostra solo contenuti pubblici disponibili su YouTube\n" +
                                       "• Riproduce video tramite player YouTube integrato\n" +
                                       "• NON scarica, NON memorizza, NON redistribuisce video\n\n" +
                                       "IMPORTANTE:\n" +
                                       "Tutti i contenuti sono ospitati su YouTube e soggetti ai termini di servizio di YouTube.\n\n" +
                                       "L'utente è responsabile di:\n" +
                                       "• Rispettare i termini di servizio di YouTube\n" +
                                       "• Verificare i diritti d'autore dei contenuti\n" +
                                       "• Non utilizzare l'app per scaricare contenuti protetti",
                
                // IPTV
                IptvTitle = "📺 DISCLAIMER IPTV PLAYER",
                IptvText = "IPTV Player è un lettore di playlist M3U fornite dall'utente.\n\n" +
                          "Funzionamento Tecnico:\n" +
                          "• Legge file playlist M3U forniti dall'utente\n" +
                          "• Analizza gli URL dei canali contenuti nel file\n" +
                          "• Passa gli URL al player video di sistema\n" +
                          "• NON trasmette, NON registra, NON redistribuisce stream\n\n" +
                          "IMPORTANTE:\n" +
                          "L'applicazione non fornisce liste IPTV. L'utente deve procurarsi autonomamente playlist M3U legali e autorizzate.\n\n" +
                          "L'utente è responsabile di:\n" +
                          "• Procurarsi playlist IPTV legali e autorizzate\n" +
                          "• Verificare di avere i diritti per visualizzare i canali\n" +
                          "• Rispettare i termini di servizio dei fornitori IPTV\n" +
                          "• Non utilizzare playlist pirata o non autorizzate",
                
                // LIMITAZIONE
                LimitationTitle = "⚖️ LIMITAZIONE DI RESPONSABILITÀ",
                LimitationText = "IN NESSUN CASO gli sviluppatori saranno responsabili per:\n" +
                                "• Danni diretti, indiretti, incidentali o consequenziali\n" +
                                "• Perdita di dati o profitti\n" +
                                "• Interruzione del servizio\n" +
                                "• Contenuti accessibili tramite l'applicazione\n\n" +
                                "L'applicazione è fornita \"COSÌ COM'È\" senza garanzie di alcun tipo.",
                
                // COPYRIGHT
                CopyrightTitle = "© COPYRIGHT E MARCHI",
                CopyrightText = "Tutti i marchi, loghi e nomi di prodotti menzionati sono proprietà dei rispettivi titolari.\n\n" +
                               "• SKY® è un marchio registrato di Sky Limited\n" +
                               "• Netflix® è un marchio registrato di Netflix, Inc.\n" +
                               "• Prime Video® è un marchio registrato di Amazon.com, Inc.\n" +
                               "• TMDb è un marchio registrato di The Movie Database\n\n" +
                               "Questa applicazione non è affiliata, approvata o sponsorizzata da alcuna delle aziende sopra menzionate."
            },
            
            ["en"] = new DisclaimerTexts
            {
                // GENERAL
                GeneralTitle = "📋 GENERAL DISCLAIMER",
                GeneralText = "SKY Emulator is an application developed for educational and demonstrative purposes.\n\n" +
                             "The application provides a Smart TV interface to organize and access multimedia content. " +
                             "The developers are not affiliated with SKY Italia, Netflix, Prime Video or other mentioned services.\n\n" +
                             "The user is solely responsible for the use of the application and the content accessed.",
                
                // TWEEST
                TweestTitle = "🎬 TWEEST DISCLAIMER",
                TweestText = "TWEEST is a search and organization interface for multimedia content.\n\n" +
                            "Technical Operation:\n" +
                            "• Uses public TMDb APIs for metadata and images\n" +
                            "• Performs web searches on publicly accessible sites\n" +
                            "• Extracts streaming URLs already present on such sites\n" +
                            "• Displays links in an integrated browser (WebView2)\n" +
                            "• Does NOT host, store, or distribute content\n\n" +
                            "IMPORTANT:\n" +
                            "Developers have no control over linked content and are not responsible for its legality, quality or availability.\n\n" +
                            "The user is responsible for:\n" +
                            "• Verifying the legality of content in their country\n" +
                            "• Respecting copyright laws\n" +
                            "• Not using TWEEST to access illegally protected content",
                
                // TWEEST SPORT
                TweestSportTitle = "🏆 TWEEST SPORT DISCLAIMER",
                TweestSportText = "TWEEST SPORT is a link aggregator for live sports events.\n\n" +
                                 "Technical Operation:\n" +
                                 "• Aggregates links from publicly accessible sites (e.g. Rojadirecta)\n" +
                                 "• Shows schedules and information about sports events\n" +
                                 "• Displays links in an integrated browser (WebView2)\n" +
                                 "• Does NOT broadcast, record, or redistribute streams\n\n" +
                                 "IMPORTANT:\n" +
                                 "Developers have no control over linked content and are not responsible for its legality, quality or availability.\n\n" +
                                 "The user is responsible for:\n" +
                                 "• Verifying the legality of content in their country\n" +
                                 "• Respecting sports event broadcast rights\n" +
                                 "• Not using TWEEST SPORT to access unauthorized streams",
                
                // TWEEST DOCUMENTARY
                TweestDocumentaryTitle = "📚 TWEEST DOCUMENTARY DISCLAIMER",
                TweestDocumentaryText = "TWEEST DOCUMENTARY is an interface for YouTube documentaries.\n\n" +
                                       "Technical Operation:\n" +
                                       "• Uses YouTube API to search for documentaries\n" +
                                       "• Shows only public content available on YouTube\n" +
                                       "• Plays videos through integrated YouTube player\n" +
                                       "• Does NOT download, store, or redistribute videos\n\n" +
                                       "IMPORTANT:\n" +
                                       "All content is hosted on YouTube and subject to YouTube's terms of service.\n\n" +
                                       "The user is responsible for:\n" +
                                       "• Respecting YouTube's terms of service\n" +
                                       "• Verifying content copyrights\n" +
                                       "• Not using the app to download protected content",
                
                // IPTV
                IptvTitle = "📺 IPTV PLAYER DISCLAIMER",
                IptvText = "IPTV Player is a reader for user-provided M3U playlists.\n\n" +
                          "Technical Operation:\n" +
                          "• Reads M3U playlist files provided by the user\n" +
                          "• Parses channel URLs contained in the file\n" +
                          "• Passes URLs to the system video player\n" +
                          "• Does NOT broadcast, record, or redistribute streams\n\n" +
                          "IMPORTANT:\n" +
                          "The application does not provide IPTV lists. Users must obtain legal and authorized M3U playlists independently.\n\n" +
                          "The user is responsible for:\n" +
                          "• Obtaining legal and authorized IPTV playlists\n" +
                          "• Verifying rights to view channels\n" +
                          "• Respecting IPTV provider terms of service\n" +
                          "• Not using pirated or unauthorized playlists",
                
                // LIMITATION
                LimitationTitle = "⚖️ LIMITATION OF LIABILITY",
                LimitationText = "IN NO EVENT shall developers be liable for:\n" +
                                "• Direct, indirect, incidental or consequential damages\n" +
                                "• Loss of data or profits\n" +
                                "• Service interruption\n" +
                                "• Content accessible through the application\n\n" +
                                "The application is provided \"AS IS\" without warranties of any kind.",
                
                // COPYRIGHT
                CopyrightTitle = "© COPYRIGHT AND TRADEMARKS",
                CopyrightText = "All trademarks, logos and product names mentioned are property of their respective owners.\n\n" +
                               "• SKY® is a registered trademark of Sky Limited\n" +
                               "• Netflix® is a registered trademark of Netflix, Inc.\n" +
                               "• Prime Video® is a registered trademark of Amazon.com, Inc.\n" +
                               "• TMDb is a registered trademark of The Movie Database\n\n" +
                               "This application is not affiliated, endorsed or sponsored by any of the companies mentioned above."
            },
            
            ["es"] = new DisclaimerTexts
            {
                // GENERAL
                GeneralTitle = "📋 DESCARGO DE RESPONSABILIDAD GENERAL",
                GeneralText = "SKY Emulator es una aplicación desarrollada con fines educativos y demostrativos.\n\n" +
                             "La aplicación proporciona una interfaz Smart TV para organizar y acceder a contenido multimedia. " +
                             "Los desarrolladores no están afiliados con SKY Italia, Netflix, Prime Video u otros servicios mencionados.\n\n" +
                             "El usuario es el único responsable del uso que hace de la aplicación y del contenido al que accede.",
                
                // TWEEST
                TweestTitle = "🎬 DESCARGO DE TWEEST",
                TweestText = "TWEEST es una interfaz de búsqueda y organización de contenido multimedia.\n\n" +
                            "Funcionamiento Técnico:\n" +
                            "• Utiliza APIs públicas de TMDb para metadatos e imágenes\n" +
                            "• Realiza búsquedas web en sitios públicamente accesibles\n" +
                            "• Extrae URLs de streaming ya presentes en dichos sitios\n" +
                            "• Muestra enlaces en un navegador integrado (WebView2)\n" +
                            "• NO aloja, almacena ni distribuye contenido\n\n" +
                            "IMPORTANTE:\n" +
                            "Los desarrolladores no tienen control sobre el contenido enlazado y no son responsables de su legalidad, calidad o disponibilidad.\n\n" +
                            "El usuario es responsable de:\n" +
                            "• Verificar la legalidad del contenido en su país\n" +
                            "• Respetar las leyes de derechos de autor\n" +
                            "• No usar TWEEST para acceder a contenido protegido ilegalmente",
                
                // TWEEST SPORT
                TweestSportTitle = "🏆 DESCARGO DE TWEEST SPORT",
                TweestSportText = "TWEEST SPORT es un agregador de enlaces a eventos deportivos en vivo.\n\n" +
                                 "Funcionamiento Técnico:\n" +
                                 "• Agrega enlaces de sitios públicamente accesibles (ej. Rojadirecta)\n" +
                                 "• Muestra horarios e información sobre eventos deportivos\n" +
                                 "• Muestra enlaces en un navegador integrado (WebView2)\n" +
                                 "• NO transmite, graba ni redistribuye streams\n\n" +
                                 "IMPORTANTE:\n" +
                                 "Los desarrolladores no tienen control sobre el contenido enlazado y no son responsables de su legalidad, calidad o disponibilidad.\n\n" +
                                 "El usuario es responsable de:\n" +
                                 "• Verificar la legalidad del contenido en su país\n" +
                                 "• Respetar los derechos de transmisión de eventos deportivos\n" +
                                 "• No usar TWEEST SPORT para acceder a streams no autorizados",
                
                // TWEEST DOCUMENTARY
                TweestDocumentaryTitle = "📚 DESCARGO DE TWEEST DOCUMENTARY",
                TweestDocumentaryText = "TWEEST DOCUMENTARY es una interfaz para documentales de YouTube.\n\n" +
                                       "Funcionamiento Técnico:\n" +
                                       "• Utiliza API de YouTube para buscar documentales\n" +
                                       "• Muestra solo contenido público disponible en YouTube\n" +
                                       "• Reproduce videos a través del reproductor de YouTube integrado\n" +
                                       "• NO descarga, almacena ni redistribuye videos\n\n" +
                                       "IMPORTANTE:\n" +
                                       "Todo el contenido está alojado en YouTube y sujeto a los términos de servicio de YouTube.\n\n" +
                                       "El usuario es responsable de:\n" +
                                       "• Respetar los términos de servicio de YouTube\n" +
                                       "• Verificar los derechos de autor del contenido\n" +
                                       "• No usar la app para descargar contenido protegido",
                
                // IPTV
                IptvTitle = "📺 DESCARGO DE IPTV PLAYER",
                IptvText = "IPTV Player es un reproductor de listas M3U proporcionadas por el usuario.\n\n" +
                          "Funcionamiento Técnico:\n" +
                          "• Lee archivos de lista M3U proporcionados por el usuario\n" +
                          "• Analiza las URLs de canales contenidas en el archivo\n" +
                          "• Pasa las URLs al reproductor de video del sistema\n" +
                          "• NO transmite, graba ni redistribuye streams\n\n" +
                          "IMPORTANTE:\n" +
                          "La aplicación no proporciona listas IPTV. El usuario debe obtener listas M3U legales y autorizadas de forma independiente.\n\n" +
                          "El usuario es responsable de:\n" +
                          "• Obtener listas IPTV legales y autorizadas\n" +
                          "• Verificar los derechos para ver canales\n" +
                          "• Respetar los términos de servicio del proveedor IPTV\n" +
                          "• No usar listas piratas o no autorizadas",
                
                // LIMITATION
                LimitationTitle = "⚖️ LIMITACIÓN DE RESPONSABILIDAD",
                LimitationText = "EN NINGÚN CASO los desarrolladores serán responsables de:\n" +
                                "• Daños directos, indirectos, incidentales o consecuentes\n" +
                                "• Pérdida de datos o beneficios\n" +
                                "• Interrupción del servicio\n" +
                                "• Contenido accesible a través de la aplicación\n\n" +
                                "La aplicación se proporciona \"TAL CUAL\" sin garantías de ningún tipo.",
                
                // COPYRIGHT
                CopyrightTitle = "© DERECHOS DE AUTOR Y MARCAS",
                CopyrightText = "Todas las marcas, logotipos y nombres de productos mencionados son propiedad de sus respectivos dueños.\n\n" +
                               "• SKY® es una marca registrada de Sky Limited\n" +
                               "• Netflix® es una marca registrada de Netflix, Inc.\n" +
                               "• Prime Video® es una marca registrada de Amazon.com, Inc.\n" +
                               "• TMDb es una marca registrada de The Movie Database\n\n" +
                               "Esta aplicación no está afiliada, respaldada ni patrocinada por ninguna de las empresas mencionadas."
            },
            
            ["fr"] = new DisclaimerTexts
            {
                // GENERAL
                GeneralTitle = "📋 AVERTISSEMENT GÉNÉRAL",
                GeneralText = "SKY Emulator est une application développée à des fins éducatives et démonstratives.\n\n" +
                             "L'application fournit une interface Smart TV pour organiser et accéder au contenu multimédia. " +
                             "Les développeurs ne sont pas affiliés à SKY Italia, Netflix, Prime Video ou d'autres services mentionnés.\n\n" +
                             "L'utilisateur est seul responsable de l'utilisation qu'il fait de l'application et du contenu auquel il accède.",
                
                // TWEEST
                TweestTitle = "🎬 AVERTISSEMENT TWEEST",
                TweestText = "TWEEST est une interface de recherche et d'organisation de contenu multimédia.\n\n" +
                            "Fonctionnement Technique:\n" +
                            "• Utilise les API publiques TMDb pour les métadonnées et les images\n" +
                            "• Effectue des recherches web sur des sites publiquement accessibles\n" +
                            "• Extrait les URL de streaming déjà présentes sur ces sites\n" +
                            "• Affiche les liens dans un navigateur intégré (WebView2)\n" +
                            "• N'héberge PAS, ne stocke PAS, ne distribue PAS de contenu\n\n" +
                            "IMPORTANT:\n" +
                            "Les développeurs n'ont aucun contrôle sur le contenu lié et ne sont pas responsables de sa légalité, qualité ou disponibilité.\n\n" +
                            "L'utilisateur est responsable de:\n" +
                            "• Vérifier la légalité du contenu dans son pays\n" +
                            "• Respecter les lois sur le droit d'auteur\n" +
                            "• Ne pas utiliser TWEEST pour accéder à du contenu protégé illégalement",
                
                // TWEEST SPORT
                TweestSportTitle = "🏆 AVERTISSEMENT TWEEST SPORT",
                TweestSportText = "TWEEST SPORT est un agrégateur de liens vers des événements sportifs en direct.\n\n" +
                                 "Fonctionnement Technique:\n" +
                                 "• Agrège des liens de sites publiquement accessibles (ex. Rojadirecta)\n" +
                                 "• Affiche les horaires et informations sur les événements sportifs\n" +
                                 "• Affiche les liens dans un navigateur intégré (WebView2)\n" +
                                 "• NE diffuse PAS, n'enregistre PAS, ne redistribue PAS les flux\n\n" +
                                 "IMPORTANT:\n" +
                                 "Les développeurs n'ont aucun contrôle sur le contenu lié et ne sont pas responsables de sa légalité, qualité ou disponibilité.\n\n" +
                                 "L'utilisateur est responsable de:\n" +
                                 "• Vérifier la légalité du contenu dans son pays\n" +
                                 "• Respecter les droits de diffusion des événements sportifs\n" +
                                 "• Ne pas utiliser TWEEST SPORT pour accéder à des flux non autorisés",
                
                // TWEEST DOCUMENTARY
                TweestDocumentaryTitle = "📚 AVERTISSEMENT TWEEST DOCUMENTARY",
                TweestDocumentaryText = "TWEEST DOCUMENTARY est une interface pour les documentaires YouTube.\n\n" +
                                       "Fonctionnement Technique:\n" +
                                       "• Utilise l'API YouTube pour rechercher des documentaires\n" +
                                       "• Affiche uniquement le contenu public disponible sur YouTube\n" +
                                       "• Lit les vidéos via le lecteur YouTube intégré\n" +
                                       "• NE télécharge PAS, ne stocke PAS, ne redistribue PAS de vidéos\n\n" +
                                       "IMPORTANT:\n" +
                                       "Tout le contenu est hébergé sur YouTube et soumis aux conditions d'utilisation de YouTube.\n\n" +
                                       "L'utilisateur est responsable de:\n" +
                                       "• Respecter les conditions d'utilisation de YouTube\n" +
                                       "• Vérifier les droits d'auteur du contenu\n" +
                                       "• Ne pas utiliser l'application pour télécharger du contenu protégé",
                
                // IPTV
                IptvTitle = "📺 AVERTISSEMENT IPTV PLAYER",
                IptvText = "IPTV Player est un lecteur de listes de lecture M3U fournies par l'utilisateur.\n\n" +
                          "Fonctionnement Technique:\n" +
                          "• Lit les fichiers de liste de lecture M3U fournis par l'utilisateur\n" +
                          "• Analyse les URL des chaînes contenues dans le fichier\n" +
                          "• Transmet les URL au lecteur vidéo du système\n" +
                          "• NE diffuse PAS, n'enregistre PAS, ne redistribue PAS les flux\n\n" +
                          "IMPORTANT:\n" +
                          "L'application ne fournit pas de listes IPTV. L'utilisateur doit obtenir des listes de lecture M3U légales et autorisées de manière indépendante.\n\n" +
                          "L'utilisateur est responsable de:\n" +
                          "• Obtenir des listes de lecture IPTV légales et autorisées\n" +
                          "• Vérifier les droits de visualisation des chaînes\n" +
                          "• Respecter les conditions de service du fournisseur IPTV\n" +
                          "• Ne pas utiliser de listes piratées ou non autorisées",
                
                // LIMITATION
                LimitationTitle = "⚖️ LIMITATION DE RESPONSABILITÉ",
                LimitationText = "EN AUCUN CAS les développeurs ne seront responsables de:\n" +
                                "• Dommages directs, indirects, accessoires ou consécutifs\n" +
                                "• Perte de données ou de bénéfices\n" +
                                "• Interruption de service\n" +
                                "• Contenu accessible via l'application\n\n" +
                                "L'application est fournie \"EN L'ÉTAT\" sans garanties d'aucune sorte.",
                
                // COPYRIGHT
                CopyrightTitle = "© DROITS D'AUTEUR ET MARQUES",
                CopyrightText = "Toutes les marques, logos et noms de produits mentionnés sont la propriété de leurs propriétaires respectifs.\n\n" +
                               "• SKY® est une marque déposée de Sky Limited\n" +
                               "• Netflix® est une marque déposée de Netflix, Inc.\n" +
                               "• Prime Video® est une marque déposée d'Amazon.com, Inc.\n" +
                               "• TMDb est une marque déposée de The Movie Database\n\n" +
                               "Cette application n'est pas affiliée, approuvée ou sponsorisée par l'une des sociétés mentionnées ci-dessus."
            },
            
            ["de"] = new DisclaimerTexts
            {
                // GENERAL
                GeneralTitle = "📋 ALLGEMEINER HAFTUNGSAUSSCHLUSS",
                GeneralText = "SKY Emulator ist eine zu Bildungs- und Demonstrationszwecken entwickelte Anwendung.\n\n" +
                             "Die Anwendung bietet eine Smart-TV-Oberfläche zum Organisieren und Zugreifen auf Multimedia-Inhalte. " +
                             "Die Entwickler sind nicht mit SKY Italia, Netflix, Prime Video oder anderen genannten Diensten verbunden.\n\n" +
                             "Der Benutzer ist allein verantwortlich für die Nutzung der Anwendung und die aufgerufenen Inhalte.",
                
                // TWEEST
                TweestTitle = "🎬 TWEEST HAFTUNGSAUSSCHLUSS",
                TweestText = "TWEEST ist eine Such- und Organisationsschnittstelle für Multimedia-Inhalte.\n\n" +
                            "Technische Funktionsweise:\n" +
                            "• Verwendet öffentliche TMDb-APIs für Metadaten und Bilder\n" +
                            "• Führt Websuchen auf öffentlich zugänglichen Websites durch\n" +
                            "• Extrahiert Streaming-URLs, die bereits auf solchen Websites vorhanden sind\n" +
                            "• Zeigt Links in einem integrierten Browser an (WebView2)\n" +
                            "• Hostet NICHT, speichert NICHT, verteilt KEINE Inhalte\n\n" +
                            "WICHTIG:\n" +
                            "Entwickler haben keine Kontrolle über verlinkte Inhalte und sind nicht verantwortlich für deren Rechtmäßigkeit, Qualität oder Verfügbarkeit.\n\n" +
                            "Der Benutzer ist verantwortlich für:\n" +
                            "• Überprüfung der Rechtmäßigkeit von Inhalten in seinem Land\n" +
                            "• Einhaltung der Urheberrechtsgesetze\n" +
                            "• Keine Verwendung von TWEEST für den Zugriff auf illegal geschützte Inhalte",
                
                // TWEEST SPORT
                TweestSportTitle = "🏆 TWEEST SPORT HAFTUNGSAUSSCHLUSS",
                TweestSportText = "TWEEST SPORT ist ein Link-Aggregator für Live-Sportveranstaltungen.\n\n" +
                                 "Technische Funktionsweise:\n" +
                                 "• Aggregiert Links von öffentlich zugänglichen Websites (z.B. Rojadirecta)\n" +
                                 "• Zeigt Zeitpläne und Informationen zu Sportveranstaltungen\n" +
                                 "• Zeigt Links in einem integrierten Browser an (WebView2)\n" +
                                 "• Überträgt NICHT, zeichnet NICHT auf, verteilt KEINE Streams\n\n" +
                                 "WICHTIG:\n" +
                                 "Entwickler haben keine Kontrolle über verlinkte Inhalte und sind nicht verantwortlich für deren Rechtmäßigkeit, Qualität oder Verfügbarkeit.\n\n" +
                                 "Der Benutzer ist verantwortlich für:\n" +
                                 "• Überprüfung der Rechtmäßigkeit von Inhalten in seinem Land\n" +
                                 "• Einhaltung der Übertragungsrechte für Sportveranstaltungen\n" +
                                 "• Keine Verwendung von TWEEST SPORT für den Zugriff auf nicht autorisierte Streams",
                
                // TWEEST DOCUMENTARY
                TweestDocumentaryTitle = "📚 TWEEST DOCUMENTARY HAFTUNGSAUSSCHLUSS",
                TweestDocumentaryText = "TWEEST DOCUMENTARY ist eine Schnittstelle für YouTube-Dokumentationen.\n\n" +
                                       "Technische Funktionsweise:\n" +
                                       "• Verwendet YouTube-API zur Suche nach Dokumentationen\n" +
                                       "• Zeigt nur öffentliche Inhalte an, die auf YouTube verfügbar sind\n" +
                                       "• Spielt Videos über den integrierten YouTube-Player ab\n" +
                                       "• Lädt NICHT herunter, speichert NICHT, verteilt KEINE Videos\n\n" +
                                       "WICHTIG:\n" +
                                       "Alle Inhalte werden auf YouTube gehostet und unterliegen den Nutzungsbedingungen von YouTube.\n\n" +
                                       "Der Benutzer ist verantwortlich für:\n" +
                                       "• Einhaltung der Nutzungsbedingungen von YouTube\n" +
                                       "• Überprüfung der Urheberrechte von Inhalten\n" +
                                       "• Keine Verwendung der App zum Herunterladen geschützter Inhalte",
                
                // IPTV
                IptvTitle = "📺 IPTV PLAYER HAFTUNGSAUSSCHLUSS",
                IptvText = "IPTV Player ist ein Leser für vom Benutzer bereitgestellte M3U-Playlists.\n\n" +
                          "Technische Funktionsweise:\n" +
                          "• Liest vom Benutzer bereitgestellte M3U-Playlist-Dateien\n" +
                          "• Analysiert in der Datei enthaltene Kanal-URLs\n" +
                          "• Übergibt URLs an den System-Videoplayer\n" +
                          "• Überträgt NICHT, zeichnet NICHT auf, verteilt KEINE Streams\n\n" +
                          "WICHTIG:\n" +
                          "Die Anwendung stellt keine IPTV-Listen bereit. Benutzer müssen rechtmäßige und autorisierte M3U-Playlists unabhängig beschaffen.\n\n" +
                          "Der Benutzer ist verantwortlich für:\n" +
                          "• Beschaffung rechtmäßiger und autorisierter IPTV-Playlists\n" +
                          "• Überprüfung der Rechte zum Ansehen von Kanälen\n" +
                          "• Einhaltung der Nutzungsbedingungen des IPTV-Anbieters\n" +
                          "• Keine Verwendung von Raubkopien oder nicht autorisierten Playlists",
                
                // LIMITATION
                LimitationTitle = "⚖️ HAFTUNGSBESCHRÄNKUNG",
                LimitationText = "IN KEINEM FALL haften die Entwickler für:\n" +
                                "• Direkte, indirekte, zufällige oder Folgeschäden\n" +
                                "• Verlust von Daten oder Gewinnen\n" +
                                "• Dienstunterbrechung\n" +
                                "• Über die Anwendung zugängliche Inhalte\n\n" +
                                "Die Anwendung wird \"WIE BESEHEN\" ohne Garantien jeglicher Art bereitgestellt.",
                
                // COPYRIGHT
                CopyrightTitle = "© URHEBERRECHT UND MARKEN",
                CopyrightText = "Alle genannten Marken, Logos und Produktnamen sind Eigentum ihrer jeweiligen Inhaber.\n\n" +
                               "• SKY® ist eine eingetragene Marke von Sky Limited\n" +
                               "• Netflix® ist eine eingetragene Marke von Netflix, Inc.\n" +
                               "• Prime Video® ist eine eingetragene Marke von Amazon.com, Inc.\n" +
                               "• TMDb ist eine eingetragene Marke von The Movie Database\n\n" +
                               "Diese Anwendung ist nicht verbunden, unterstützt oder gesponsert von einem der oben genannten Unternehmen."
            }
        };
    }
    
    public class DisclaimerTexts
    {
        public string GeneralTitle { get; set; }
        public string GeneralText { get; set; }
        public string TweestTitle { get; set; }
        public string TweestText { get; set; }
        public string TweestSportTitle { get; set; }
        public string TweestSportText { get; set; }
        public string TweestDocumentaryTitle { get; set; }
        public string TweestDocumentaryText { get; set; }
        public string IptvTitle { get; set; }
        public string IptvText { get; set; }
        public string LimitationTitle { get; set; }
        public string LimitationText { get; set; }
        public string CopyrightTitle { get; set; }
        public string CopyrightText { get; set; }
    }
}
