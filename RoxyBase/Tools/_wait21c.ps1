for ($i=0; $i -lt 700; $i++) {
  $done = (Get-ChildItem 'C:\SAIRON\RoxyBase\Docs' -Filter 'PHASE2_RAN21c_*_2.csv' -ErrorAction SilentlyContinue | Measure-Object).Count
  $step = (Select-String -Path 'C:\SAIRON\RoxyBase\Docs\ran21c.out' -Pattern 'Step: \d+' | Select-Object -Last 1).Line
  "measured=$done/20 | $step"
  if ($done -ge 20) { break }
  Start-Sleep -Seconds 60
}
& 'C:\SAIRON\_mlagents_env\Scripts\python.exe' 'C:\SAIRON\RoxyBase\Docs\_tab21c.py'
