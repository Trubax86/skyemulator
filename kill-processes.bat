@echo off
echo ========================================
echo    KILL PROCESSI SKY EMULATOR
echo ========================================
echo.

echo 🔪 Terminazione processi in corso...
echo.

taskkill /F /IM SKYEmulator.exe 2>nul
if %ERRORLEVEL% EQU 0 (
    echo ✅ SKYEmulator.exe terminato
) else (
    echo ℹ️  SKYEmulator.exe non in esecuzione
)

taskkill /F /IM dotnet.exe 2>nul
if %ERRORLEVEL% EQU 0 (
    echo ✅ dotnet.exe terminato
) else (
    echo ℹ️  dotnet.exe non in esecuzione
)

echo.
echo ========================================
echo    ✅ PULIZIA COMPLETATA
echo ========================================
pause
