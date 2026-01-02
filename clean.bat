@echo off
echo ========================================
echo    SKY EMULATOR - CLEAN
echo ========================================
echo.

echo [1/3] Killing processi residui...
taskkill /F /IM SKYEmulator.exe 2>nul
taskkill /F /IM dotnet.exe 2>nul
echo ✅ Processi terminati

echo.
echo [2/3] Pulizia cartelle bin e obj...
if exist "bin" (
    rmdir /S /Q "bin"
    echo ✅ Cartella bin eliminata
)
if exist "obj" (
    rmdir /S /Q "obj"
    echo ✅ Cartella obj eliminata
)

echo.
echo [3/3] Pulizia file temporanei...
del /F /Q *.tmp 2>nul
del /F /Q *_wpftmp.csproj 2>nul
for /d %%i in (obj\*) do @rmdir /S /Q "%%i" 2>nul
echo ✅ File temporanei eliminati

echo.
echo ========================================
echo    ✅ PULIZIA COMPLETATA
echo ========================================
echo.
echo Ora puoi eseguire: dotnet build SKYEmulator.csproj --configuration Release
echo.
pause
