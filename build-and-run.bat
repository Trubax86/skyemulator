@echo off
echo ========================================
echo    SKY EMULATOR - BUILD E RUN
echo ========================================
echo.

echo [1/2] Compilazione...
dotnet build SKYEmulator.csproj --configuration Release

if %ERRORLEVEL% NEQ 0 (
    echo.
    echo ❌ ERRORE COMPILAZIONE!
    pause
    exit /b 1
)

echo.
echo [2/2] Avvio applicazione...
cd bin\Release\net8.0-windows
start SKYEmulator.exe

echo.
echo ========================================
echo    ✅ SKY EMULATOR AVVIATO
echo ========================================
