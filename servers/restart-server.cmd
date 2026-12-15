@echo off
rem Restarts Dark Space master+relay server (TCP 27500/27501) in background.
setlocal
cd /d "%~dp0.."
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0restart-server.ps1" %*
pause
