$ErrorActionPreference='SilentlyContinue'
$root='C:\SAIRON\RoxyBase'
$m=$null
for ($i=0; $i -lt 240; $i++) {
  $f = Get-ChildItem "$root\results\ran21c\RoxyStance" -Filter 'RoxyStance-*.onnx' | Where-Object { $_.Name -match 'RoxyStance-(\d+)\.onnx' -and [int]$Matches[1] -ge 9900000 } | Sort-Object Name | Select-Object -Last 1
  if ($f) { $m=$f.FullName; break }
  Start-Sleep -Seconds 30
}
"model: $m"
# дождаться, пока старый measure-цикл закончит 10M (сэмплирование, как предыдущие точки)
for ($i=0; $i -lt 240; $i++) {
  $done = (Get-ChildItem "$root\Docs" -Filter 'PHASE2_RAN21c_10000000_2.csv').Count
  if ($done -ge 1) { "old-protocol 10M measured"; break }
  Start-Sleep -Seconds 30
}
Start-Sleep -Seconds 10
$u='C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe'
$args=@('-batchmode','-quit','-nographics','-projectPath',"$root\Unity\RoxyProject",'-logFile',"$root\Docs\build_r21c_det_10m.log",'-executeMethod','RoxyStanceBuild.BuildMeasure','-model',$m,'-stage','1','-dec','2','-humanhead','1')
(Start-Process -FilePath $u -ArgumentList $args -PassThru -Wait).ExitCode | Out-Null
"built measure (det opt-in)"
for ($i=0; $i -lt 3; $i++) {
  Set-Location "$root\StageStance_Measure"
  & cmd /c "RoxyStanceMeasure.exe -batchmode -nographics -balls 0 -det 1 -logFile $root\Docs\meas_r21c_det_10m_$i.log" | Out-Null
  Copy-Item "$root\StageStance_Measure\stance_report.csv" "$root\Docs\PHASE2_RAN21c_DET_10000000_$i.csv" -Force
}
"det 10M measured"
foreach ($ref in 0,1) {
  Set-Location "$root\StageStance_Measure"
  Remove-Item 'pose_means.csv' -ErrorAction SilentlyContinue
  & cmd /c "RoxyStanceMeasure.exe -batchmode -nographics -balls 0 -det 1 -ref $ref -logFile $root\Docs\meas_r21c_pose_ref$ref.log" | Out-Null
  Copy-Item "$root\StageStance_Measure\pose_means.csv" "$root\Docs\POSEMEANS_RAN21c_10M_REF$ref.csv" -Force
  Copy-Item "$root\StageStance_Measure\stance_report.csv" "$root\Docs\PHASE2_RAN21c_POSE_10M_REF$ref.csv" -Force
}
"pose means done"
