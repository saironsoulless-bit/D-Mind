# Build-Stage01.ps1
# Полностью автоматическая сборка этапа 1: сцена физики + Windows-плеер.
# Запуск:  pwsh -File .\Build-Stage01.ps1
# Требует установленный Unity (см. UNITY_EXE ниже).

param(
    [string]$UnityExe = "C:\Program Files\Unity\Hub\Editor\6000.0.85f2\Editor\Unity.exe",
    [string]$ProjectPath = "C:\SAIRON\Unity\RoxyProject"
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $UnityExe)) {
    # Попробуем найти редактор автоматически
    $candidates = Get-ChildItem "C:\Program Files\Unity\Hub\Editor" -Directory -ErrorAction SilentlyContinue |
        Sort-Object Name -Descending |
        ForEach-Object { Join-Path $_.FullName "Editor\Unity.exe" } |
        Where-Object { Test-Path $_ }

    if ($candidates) {
        $UnityExe = $candidates | Select-Object -First 1
        Write-Host "[INFO] Unity найден автоматически: $UnityExe" -ForegroundColor Cyan
    } else {
        Write-Error "Unity.exe не найден. Установите редактор через Unity Hub и повторите."
    }
}

$logFile = Join-Path $ProjectPath "Build-Stage01.log"
Write-Host "[INFO] Unity:   $UnityExe" -ForegroundColor Cyan
Write-Host "[INFO] Проект:  $ProjectPath" -ForegroundColor Cyan
Write-Host "[INFO] Сборка... (первый запуск импортирует ассеты, 3-10 минут)" -ForegroundColor Yellow

& $UnityExe `
    -batchmode -nographics -quit `
    -projectPath $ProjectPath `
    -executeMethod RoxyBuild.BuildStage01 `
    -logFile $logFile

$code = $LASTEXITCODE
Write-Host "[INFO] Unity exit code: $code" -ForegroundColor Cyan

$exe = "C:\SAIRON\Roxy\Stage01_Physics_Player\RoxyPlayer.exe"
if (Test-Path $exe) {
    $mb = [math]::Round((Get-Item $exe).Length / 1MB, 1)
    Write-Host "[OK] Готово: $exe ($mb MB)" -ForegroundColor Green
    Write-Host "[OK] Запуск: Start-Process '$exe'" -ForegroundColor Green
} else {
    Write-Warning "EXE не создан. Смотрите лог: $logFile"
    if (Test-Path $logFile) {
        Get-Content $logFile -Tail 60
    }
    exit 1
}
