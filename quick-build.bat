@echo off
echo Compilazione rapida...
dotnet build SKYEmulator.csproj --configuration Release --no-incremental
if %ERRORLEVEL% EQU 0 (
    echo ✅ BUILD OK
) else (
    echo ❌ ERRORE
)
pause
