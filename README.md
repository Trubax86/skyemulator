# SKY Emulator

Smart TV IPTV & Streaming Platform per Windows

## 🚀 Funzionalità

- **IPTV Player** - Supporto M3U/M3U8 con EPG
- **TWEEST 3** - Streaming CB01 con filtri avanzati
- **Cinema AI** - Chatbot per consigli cinematografici
- **Sport Live** - Aggregatore eventi sportivi
- **Android Apps** - Integrazione app Android
- **Auto-Update** - Sistema aggiornamenti automatico

## 📥 Download

Scarica l'ultima versione da [Releases](https://github.com/Trubax86/skyemulator/releases)

## 🔧 Requisiti

- Windows 10/11 (64-bit)
- .NET 8 Desktop Runtime
- 8GB RAM minimo
- 2GB spazio disco

## 🔑 Configurazione API Keys

Il progetto richiede una Groq API key per le funzionalità AI:

1. Ottieni una chiave gratuita da [console.groq.com](https://console.groq.com/)
2. Crea il file `api_keys.json` nella directory dell'app:
```json
{
  "groq_api_key": "YOUR_GROQ_API_KEY_HERE"
}
```

## 🛠️ Build da Sorgente

```bash
git clone https://github.com/Trubax86/skyemulator.git
cd skyemulator
dotnet build -c Release
```

## 📝 Licenza

Copyright © 2026 Trubax86

## 🔗 Link

- [Repository Updates](https://github.com/Trubax86/skyemulator-updates)
- [Issues](https://github.com/Trubax86/skyemulator/issues)
