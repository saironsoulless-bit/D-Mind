# Надёжный запуск обучения: гасит старые процессы, ждёт освобождения порта 5004.
param(
    [Parameter(Mandatory=$true)][string]$RunId,
    [string]$Config = "Roxy\config\roxy_varC.yaml",
    [string]$InitFrom = "",
    [switch]$Resume
)

$ErrorActionPreference = "Continue"

# 1. Погасить всё, что может держать порт
Get-Process RoxyTrain -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Get-Process python -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -like "*_mlagents_env*" } |
    Stop-Process -Force -ErrorAction SilentlyContinue
& taskkill /F /IM RoxyTrain.exe 2>&1 | Out-Null

# 2. Дождаться, пока порт реально освободится (до 60 с)
$free = $false
for ($i = 0; $i -lt 60; $i++) {
    $conn = Get-NetTCPConnection -LocalPort 5004 -ErrorAction SilentlyContinue
    if (-not $conn) { $free = $true; break }
    # добить владельца порта
    foreach ($c in $conn) {
        if ($c.OwningProcess) {
            $pr = Get-Process -Id $c.OwningProcess -ErrorAction SilentlyContinue
            if ($pr -and $pr.ProcessName -match 'Roxy|python') { Stop-Process -Id $pr.Id -Force -ErrorAction SilentlyContinue }
        }
    }
    Start-Sleep -Seconds 1
}
if (-not $free) {
    $free = -not (Get-NetTCPConnection -LocalPort 5004 -ErrorAction SilentlyContinue)
}
Write-Output "PORT_FREE=$free"
if (-not $free) { Write-Output "ABORT: порт 5004 занят"; exit 1 }

# 3. Каталог прогона
$runDir = "C:\SAIRON\results\$RunId"
if (-not $Resume) { Remove-Item $runDir -Recurse -Force -ErrorAction SilentlyContinue }

# 4. Запуск
$env:PYTHONIOENCODING = "utf-8"
$args = @($Config, "--run-id=$RunId",
          "--env=C:\SAIRON\Roxy\Stage19_Train\RoxyTrain.exe",
          "--no-graphics", "--timeout-wait=300", "--seed=424242", "--force")
if ($Resume) { $args += "--resume" }
elseif ($InitFrom) { $args += "--initialize-from=$InitFrom" }

$logOut = "C:\SAIRON\Roxy\Docs\night\$RunId.out"
$logErr = "C:\SAIRON\Roxy\Docs\night\$RunId.err"
$p = Start-Process -FilePath "C:\SAIRON\_mlagents_env\Scripts\mlagents-learn.exe" `
     -ArgumentList $args -RedirectStandardOutput $logOut -RedirectStandardError $logErr `
     -NoNewWindow -PassThru
Write-Output "MLAGENTS_PID=$($p.Id)"

# 5. Проверить, что обучение реально пошло
$ok = $false
for ($i = 0; $i -lt 90; $i++) {
    Start-Sleep -Seconds 2
    if (Test-Path $logOut) {
        $txt = Get-Content $logOut -Encoding UTF8 -ErrorAction SilentlyContinue
        if ($txt | Select-String -Pattern 'Step: \d+') { $ok = $true; break }
        if ($txt | Select-String -Pattern 'in use|Traceback') { break }
    }
}
Write-Output "TRAINING_STARTED=$ok"
if (Test-Path $logErr) {
    Get-Content $logErr -Encoding UTF8 -ErrorAction SilentlyContinue |
        Select-String -Pattern 'in use|Error' | Select-Object -Last 2 | ForEach-Object { Write-Output $_.Line }
}
