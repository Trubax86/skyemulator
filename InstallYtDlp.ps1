# Script per installare yt-dlp

$appPath = Split-Path -Parent $MyInvocation.MyCommand.Path
$ytDlpPath = Join-Path $appPath "yt-dlp.exe"

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  Installazione yt-dlp" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# Controlla se yt-dlp è già installato
if (Test-Path $ytDlpPath) {
    Write-Host "✅ yt-dlp è già installato in: $ytDlpPath" -ForegroundColor Green
    & $ytDlpPath --version
    exit 0
}

# Scarica yt-dlp
Write-Host "📥 Download di yt-dlp..." -ForegroundColor Yellow
$downloadUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe"

try {
    Invoke-WebRequest -Uri $downloadUrl -OutFile $ytDlpPath -ErrorAction Stop
    Write-Host "✅ Download completato!" -ForegroundColor Green
    Write-Host "📍 Percorso: $ytDlpPath" -ForegroundColor Green
    
    # Verifica l'installazione
    & $ytDlpPath --version
    Write-Host "✅ yt-dlp installato con successo!" -ForegroundColor Green
}
catch {
    Write-Host "❌ Errore durante il download: $_" -ForegroundColor Red
    Write-Host ""
    Write-Host "Scarica manualmente da:" -ForegroundColor Yellow
    Write-Host "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe" -ForegroundColor Cyan
    Write-Host ""
    Write-Host "E salva il file in: $ytDlpPath" -ForegroundColor Yellow
    exit 1
}

Write-Host ""
Write-Host "========================================" -ForegroundColor Green
Write-Host "  Installazione completata!" -ForegroundColor Green
Write-Host "========================================" -ForegroundColor Green
