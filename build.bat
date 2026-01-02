@echo off
echo ========================================
echo    SKY EMULATOR - BUILD RELEASE
echo ========================================
echo.

dotnet build SKYEmulator.csproj --configuration Release

echo.
echo ========================================
echo    BUILD COMPLETATO
echo ========================================
pause
