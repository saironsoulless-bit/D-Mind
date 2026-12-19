$ErrorActionPreference='SilentlyContinue'
$root='C:\SAIRON\RoxyBase'
$u='C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe'
# ручная точка 3M
$onnx=$null
for ($i=0; $i -lt 900; $i++) {
  $onnx = Get-ChildItem "$root\results\ran22\RoxyStance" -Filter 'RoxyStance-*.onnx' | Where-Object { $_.Name -match 'RoxyStance-(\d+)\.onnx' -and [int]$Matches[1] -ge 2900000 -and [int]$Matches[1] -le 3100000 } | Sort-Object Name | Select-Object -Last 1
  if ($onnx) { break }
  Start-Sleep -Seconds 20
}
if (-not $onnx) { 'no 3M onnx'; exit }
"3M onnx: $($onnx.Name)"
$args=@('-batchmode','-quit','-nographics','-projectPath',"$root\Unity\RoxyProject",'-logFile',"$root\Docs\build_r22_3000000.log",'-executeMethod','RoxyStanceBuild.BuildMeasure','-model',$onnx.FullName,'-stage','1','-ran19','1','-clip','1','-dec','2','-humanhead','1')
(Start-Process -FilePath $u -ArgumentList $args -PassThru -Wait).ExitCode | Out-Null
for ($i=0; $i -lt 3; $i++) {
  Set-Location "$root\StageStance_Measure"
  & cmd /c "RoxyStanceMeasure.exe -batchmode -nographics -balls 0 -logFile $root\Docs\meas_r22_3000000_$i.log" | Out-Null
  Copy-Item "$root\StageStance_Measure\stance_report.csv" "$root\Docs\PHASE2_RAN22_3000000_$i.csv" -Force
}
'measured 3M'
& 'C:\SAIRON\_mlagents_env\Scripts\python.exe' 'C:\SAIRON\RoxyBase\Docs\_tab22.py'
