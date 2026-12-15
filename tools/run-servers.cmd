@echo off
setlocal
cd /d "%~dp0.."

where dotnet >nul 2>nul
if errorlevel 1 (
  echo [ERROR] dotnet not found in PATH. Install .NET 8 SDK: https://dotnet.microsoft.com/download/dotnet/8.0
  pause
  exit /b 1
)

set "SERVER_PROJECT=servers\DarkSpace.Servers\DarkSpace.Servers.csproj"
set "SERVER_DLL=servers\DarkSpace.Servers\bin\Release\net8.0\DarkSpace.Servers.dll"

echo Building Dark Space Servers (Release)...
dotnet build "%SERVER_PROJECT%" -c Release --nologo -v q
if errorlevel 1 (
  echo [ERROR] Build failed.
  pause
  exit /b 1
)
if not exist "%SERVER_DLL%" (
  echo [ERROR] Server assembly not found: %SERVER_DLL%
  pause
  exit /b 1
)

echo.
echo Starting Dark Space Servers: --mode all
echo   Default ports: master HTTP TCP 27500, relay TCP 27501, direct game host TCP 27502
echo   Local master URL: http://127.0.0.1:27500
echo   Extra arguments are passed through, e.g.:
echo     tools\run-servers.cmd --public-host play.example.com --verbose
echo   Or separate modes:
echo     tools\run-servers.cmd --mode master
echo     tools\run-servers.cmd --mode relay
echo.
dotnet "%SERVER_DLL%" --mode all %*
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" pause
exit /b %RC%
