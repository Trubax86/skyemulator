# 🎯 THE ODDS API - SETUP QUOTE REALI

## 📋 COME OTTENERE LA API KEY (GRATUITA)

### **1. REGISTRATI SU THE ODDS API**
Vai su: https://the-odds-api.com/

### **2. CREA UN ACCOUNT GRATUITO**
- Click su "**Get Started**" o "**Sign Up**"
- Inserisci email e password
- Conferma email

### **3. OTTIENI LA TUA API KEY**
- Dopo il login, vai su **Dashboard**
- Troverai la tua **API Key** nella sezione "Your API Key"
- Copia la chiave (formato: `xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx`)

### **4. PIANO GRATUITO**
✅ **500 richieste/mese** GRATIS
✅ Quote da **100+ bookmaker** internazionali
✅ Aggiornamento **real-time**
✅ Tutti gli sport disponibili

---

## 🔧 CONFIGURAZIONE IN SKY EMULATOR

### **1. Apri il file:**
```
SKYEmulator\TheOddsAPIManager.cs
```

### **2. Trova questa riga (linea 13):**
```csharp
private const string API_KEY = "YOUR_API_KEY_HERE";
```

### **3. Sostituisci con la tua chiave:**
```csharp
private const string API_KEY = "la_tua_chiave_qui";
```

### **4. Salva e ricompila!**

---

## 📊 SPORT SUPPORTATI

The Odds API supporta quote per:

### **⚽ CALCIO:**
- Serie A (Italia)
- Premier League (Inghilterra)
- La Liga (Spagna)
- Bundesliga (Germania)
- Ligue 1 (Francia)
- Champions League
- Europa League

### **🏀 BASKET:**
- NBA
- Euroleague
- NCAA

### **🏈 FOOTBALL AMERICANO:**
- NFL
- NCAA

### **⚾ BASEBALL:**
- MLB

### **🏒 HOCKEY:**
- NHL

### **🎾 TENNIS:**
- ATP
- WTA
- Grand Slam

### **🥊 MMA/BOXING:**
- UFC
- Bellator

### **🏉 RUGBY:**
- NRL
- Super League

---

## 💡 COME FUNZIONA

### **1. Caricamento Automatico**
Quando apri la chat IA, il sistema:
1. Carica eventi da Rojadirecta
2. Cerca automaticamente quote reali per i primi 10 eventi
3. Mostra le migliori quote da tutti i bookmaker

### **2. Quote Visualizzate**
```
Inter vs Milan
Quote Reali: 1: 2.10 | X: 3.40 | 2: 3.80
```

- **1** = Vittoria squadra casa (Inter)
- **X** = Pareggio
- **2** = Vittoria squadra trasferta (Milan)

### **3. Migliori Quote**
Il sistema confronta automaticamente le quote di **100+ bookmaker** e ti mostra le **migliori disponibili**!

---

## 📈 GESTIONE RICHIESTE

### **Limite Mensile:**
- 500 richieste/mese (piano FREE)
- Contatore automatico integrato
- Reset automatico ogni mese

### **Ottimizzazione:**
Il sistema carica quote solo per i **primi 10 eventi** per non sprecare richieste.

### **Monitoraggio:**
Controlla le richieste rimanenti nel **DebugWindow**:
```
🎯 [Quote Reali] Richieste rimanenti: 485/500
```

---

## ⚠️ IMPORTANTE

### **SE NON CONFIGURI LA API KEY:**
- Il sistema funzionerà comunque
- Userà quote **stimate da Gemini AI**
- Quote realistiche ma non da bookmaker

### **CON API KEY CONFIGURATA:**
- Quote **100% REALI** da bookmaker
- Aggiornate in **tempo reale**
- Migliori quote disponibili sul mercato

---

## 🎉 VANTAGGI QUOTE REALI

✅ **Precisione assoluta** - Quote da bookmaker veri
✅ **Confronto automatico** - Migliori quote da 100+ siti
✅ **Aggiornamento real-time** - Quote sempre aggiornate
✅ **Tutti gli sport** - Calcio, Basket, Tennis, etc.
✅ **Gratuito** - 500 richieste/mese senza pagare

---

## 📞 SUPPORTO

**Sito ufficiale:** https://the-odds-api.com/
**Documentazione:** https://the-odds-api.com/liveapi/guides/v4/
**Email supporto:** support@the-odds-api.com

---

## 🚀 PRONTO!

Dopo aver configurato la API key:
1. Ricompila SKY Emulator
2. Apri TWEEST SPORT
3. Click sul FAB button 🤖
4. Le quote reali verranno caricate automaticamente!

**Buone scommesse! 🎯**
