for ($i=0; $i -lt 220; $i++) {
  $done = (Get-ChildItem 'C:\SAIRON\RoxyBase\Docs' -Filter 'PHASE2_RAN21b_*_2.csv' -ErrorAction SilentlyContinue | Measure-Object).Count
  $step = (Select-String -Path 'C:\SAIRON\RoxyBase\Docs\ran21b.out' -Pattern 'Step: \d+' | Select-Object -Last 1).Line
  "progress: measured=$done/10 | $step"
  if ($done -ge 10) { break }
  Start-Sleep -Seconds 60
}
& 'C:\SAIRON\_mlagents_env\Scripts\python.exe' 'C:\SAIRON\RoxyBase\Docs\_tab21b.py'
