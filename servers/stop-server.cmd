@echo off
rem Stops Dark Space master+relay server.
powershell.exe -NoProfile -Command "Get-Process -Name 'DarkSpace.Servers' -ErrorAction SilentlyContinue | ForEach-Object { Write-Host ('Stopping PID ' + $_.Id); Stop-Process -Id $_.Id -Force }"
pause
