# Mobile Stream Deck

Sistema di controllo remoto personale per PC Windows composto da:
- **PC Agent** (`src/MobileStreamDeck.Agent`): server locale ASP.NET Core + SignalR su porta `5284` che gestisce `Mode` esclusive (`Idle`, `Gaming`, `DEV`, `Studio`), `Clean` deterministico, switch audio Windows, avvio app/URL e `Full Reset (CHIUDI TUTTO)`.
- **App Android** (`android/`): client nativo Kotlin + Jetpack Compose per controllare il PC da Android Emulator o da telefono sulla stessa rete Wi-Fi.

---

## 1. Installazione e avvio automatico su Windows (Background)

Il `PC Agent` gira nella **sessione utente interattiva** senza finestra console (`WinExe`), così resta immune a `Clean`, cambio modalità e `CHIUDI TUTTO` e può aprire app GUI e cambiare i dispositivi audio di Windows.

Esegui questi comandi in **PowerShell** dalla root del repository (`d:\MATTEO\MOBILE_STREAM_DECK`):

### Prima installazione (pubblica + Task Scheduler al login + avvio immediato)
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\publish-and-install.ps1
```
Cosa fa:
- Pubblica l'agente in `Release` dentro `%LOCALAPPDATA%\MobileStreamDeck\app\`
- Registra il task `MobileStreamDeckAgent` in **Utilità di pianificazione** (`AtLogOn`, utente corrente)
- Avvia subito l'agente in ascolto su `http://0.0.0.0:5284`

### Aggiornare l'agente dopo modifiche al codice
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\update-agent.ps1
```

### Disinstallare l'avvio automatico
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\uninstall-autostart.ps1
```
Per rimuovere anche i file binari pubblicati (mantenendo configurazione e log):
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\uninstall-autostart.ps1 -RemoveFiles
```

---

## 2. Verifica stato, Pairing Token, Configurazione e Log

- **Health check (da browser o PowerShell):**
  ```powershell
  Invoke-WebRequest -Uri http://localhost:5284/health -UseBasicParsing
  ```
- **Web Tester locale:** apri `http://localhost:5284` nel browser.
- **Configurazione persistita e `Pairing Token`:**
  ```powershell
  notepad "$env:LOCALAPPDATA\MobileStreamDeck\deck-configuration.json"
  ```
  *(Alla prima esecuzione viene generato automaticamente un `pairingToken`: copialo nelle impostazioni del Web Tester o dell'app Android.)*
- **Log giornalieri dell'agente in background:**
  ```powershell
  Get-Content "$env:LOCALAPPDATA\MobileStreamDeck\logs\agent-$(Get-Date -Format 'yyyyMMdd').log" -Tail 50 -Wait
  ```
- **Controllare se il processo è attivo o fermarlo manualmente:**
  ```powershell
  Get-Process MobileStreamDeck.Agent -ErrorAction SilentlyContinue
  Stop-Process -Name MobileStreamDeck.Agent -Force
  ```

---

## 3. Comandi di Sviluppo & Test (.NET)

Nel repository il .NET 8 SDK è installato in `%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe`:

### Avvio manuale in debug (con finestra console visibile)
```powershell
& "$env:LocalAppData\Microsoft\dotnet\dotnet.exe" run --project src/MobileStreamDeck.Agent
```

### Eseguire i test .NET
```powershell
& "$env:LocalAppData\Microsoft\dotnet\dotnet.exe" test
```
*(Se il `PC Agent` è già in esecuzione in Debug e blocca l'eseguibile, esegui i test in Release con `test -c Release`.)*

---

## 4. App Android (`android/`)

Per avviare l'emulatore: & "$env:LOCALAPPDATA\Android\Sdk\emulator\emulator.exe" -avd Pixel_API_34

Dalla cartella `android/`:

### Eseguire i test unitari Android
```powershell
cd android
.\gradlew.bat testDebugUnitTest
```

### Compilare e installare sull'Emulatore / dispositivo collegato
```powershell
cd android
.\gradlew.bat installDebug
```

### Connessione dall'app Android
- **Da Android Emulator:** usa host `10.0.2.2` e porta `5284` (preset rapido nella schermata **Impostazioni**), più il `pairingToken` preso da `deck-configuration.json`.
- **Da telefono fisico in Wi-Fi locale:** inserisci l'IP LAN del PC (trovabile con `ipconfig`) e porta `5284`. Assicurati che Windows Firewall consenta il traffico sulla porta TCP `5284` sulla rete privata.

---

## 5. Documentazione e Tracker

- Vocabolario di dominio: [GLOSSARY.md](GLOSSARY.md)
- Decisioni architetturali (ADR): [docs/adr/](docs/adr/)
- Specifica e ticket: [.scratch/mobile-stream-deck/spec.md](.scratch/mobile-stream-deck/spec.md) e [.scratch/mobile-stream-deck/issues/](.scratch/mobile-stream-deck/issues/)
