@echo off
setlocal
cd /d "%~dp0"
if not exist "%~dp0allow-firewall-ports.ps1" (
  echo [ERROR] allow-firewall-ports.ps1 not found next to this .cmd
  pause
  exit /b 1
)
rem Self-elevating launcher: the .ps1 requests UAC (Start-Process -Verb RunAs) and asks
rem the Russian confirmation prompt [Д/н] before adding the Dark Space firewall rule.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0allow-firewall-ports.ps1" %*
if errorlevel 1 (
  echo.
  echo [ERROR] Firewall rule was not added. See messages above.
  pause
)
exit /b %errorlevel%
