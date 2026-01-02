@echo off
echo ========================================
echo    SKY EMULATOR - CLEAN AND BUILD
echo ========================================
echo.

echo [1/5] Killing processi residui...
taskkill /F /IM SKYEmulator.exe 2>nul
if %ERRORLEVEL% EQU 0 (
    echo ✅ Processo SKYEmulator.exe terminato
    timeout /t 2 /nobreak >nul
) else (
    echo ℹ️  Nessun processo SKYEmulator.exe in esecuzione
)

echo.
echo [2/5] Attesa rilascio file...
timeout /t 2 /nobreak >nul
echo ✅ File rilasciati

echo.
echo [3/5] Pulizia cartelle bin e obj...
if exist "bin" (
    rmdir /S /Q "bin" 2>nul
    if exist "bin" (
        echo ⚠️  Impossibile eliminare bin, forzo...
        rd /S /Q "bin" 2>nul
    )
    echo ✅ Cartella bin eliminata
)
if exist "obj" (
    rmdir /S /Q "obj" 2>nul
    if exist "obj" (
        echo ⚠️  Impossibile eliminare obj, forzo...
        rd /S /Q "obj" 2>nul
    )
    echo ✅ Cartella obj eliminata
)

echo.
echo [4/5] Pulizia file temporanei...
del /F /Q *.tmp 2>nul
del /F /Q *_wpftmp.csproj 2>nul
echo ✅ File temporanei eliminati

echo.
echo [5/5] Compilazione Release...
dotnet build SKYEmulator.csproj --configuration Release

if %ERRORLEVEL% NEQ 0 (
    echo.
    echo ❌ ERRORE COMPILAZIONE!
    pause
    exit /b 1
)

echo.
echo ========================================
echo    ✅ BUILD COMPLETATO CON SUCCESSO
echo ========================================
echo.
echo Avvio applicazione...
timeout /t 2 /nobreak >nul
start "" "bin\Release\net8.0-windows\SKYEmulator.exe"
echo.
echo ✅ Applicazione avviata!
pause
