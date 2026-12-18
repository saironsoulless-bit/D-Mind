$ErrorActionPreference = 'SilentlyContinue'
$u='C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe'
$root='C:\SAIRON\RoxyBase'
for ($k=1; $k -le 10; $k++) {
  $step = 200000 * $k
  # ждём onnx этого шага
  $onnx = $null
  for ($t=0; $t -lt 400; $t++) {
    $onnx = Get-ChildItem "$root\results\ran21b\RoxyStance" -Filter "RoxyStance-$($step - 2000)*.onnx" -ErrorAction SilentlyContinue | Sort-Object Name | Select-Object -First 1
    if (-not $onnx) { $onnx = Get-ChildItem "$root\results\ran21b\RoxyStance" -Filter 'RoxyStance-*.onnx' -ErrorAction SilentlyContinue | Where-Object { $_.Name -match 'RoxyStance-(\d+)\.onnx' -and [int]$Matches[1] -ge ($step-80000) -and [int]$Matches[1] -le $step } | Sort-Object Name | Select-Object -Last 1 }
    if ($onnx) { break }
    Start-Sleep -Seconds 30
  }
  if (-not $onnx) { "NО onnx for $step"; break }
  "=== $step : $($onnx.Name) ==="
  $log = "$root\Docs\build_r21b_$step.log"
  $args=@('-batchmode','-quit','-nographics','-projectPath',"$root\Unity\RoxyProject",'-logFile',$log,'-executeMethod','RoxyStanceBuild.BuildMeasure','-model',$onnx.FullName,'-stage','1','-dec','2','-humanhead','1')
  (Start-Process -FilePath $u -ArgumentList $args -PassThru -Wait).ExitCode | Out-Null
  for ($i=0; $i -lt 3; $i++) {
    Set-Location "$root\StageStance_Measure"
    & cmd /c "RoxyStanceMeasure.exe -batchmode -nographics -balls 0 -logFile $root\Docs\meas_r21b_${step}_$i.log" | Out-Null
    Copy-Item "$root\StageStance_Measure\stance_report.csv" "$root\Docs\PHASE2_RAN21b_${step}_$i.csv" -Force
  }
  "measured $step"
}
'done all'
