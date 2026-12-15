param(
    [int]$MasterPort = 27500,
    [int]$RelayPort = 27501,
    [string]$PublicHost = 'play.dartpower.xyz',
    [switch]$NoBuild
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$projDir = Join-Path $root 'servers\DarkSpace.Servers'
$exe = Join-Path $projDir 'bin\Release\net8.0\DarkSpace.Servers.exe'

# Stop running instances.
Get-Process -Name 'DarkSpace.Servers' -ErrorAction SilentlyContinue | ForEach-Object {
    Write-Host "Stopping DarkSpace.Servers PID $($_.Id)..."
    Stop-Process -Id $_.Id -Force
}
Start-Sleep -Milliseconds 500

if (-not $NoBuild -or -not (Test-Path $exe)) {
    Write-Host 'Building DarkSpace.Servers (Release)...'
    dotnet build $projDir -c Release -v q | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Server build failed.' }
}

$logDir = Join-Path $root 'servers'
$out = Join-Path $logDir 'server.out.log'
$err = Join-Path $logDir 'server.err.log'
$p = Start-Process -FilePath $exe -ArgumentList '--mode','all','--public-host',$PublicHost,'--master-port',"$MasterPort",'--relay-port',"$RelayPort" `
    -WorkingDirectory $projDir -RedirectStandardOutput $out -RedirectStandardError $err -WindowStyle Hidden -PassThru
Start-Sleep -Seconds 2
if ($p.HasExited) {
    Write-Host "Server exited early. stderr:"
    Get-Content $err -ErrorAction SilentlyContinue | Select-Object -First 20
    exit 1
}
Write-Host "Dark Space servers started: PID=$($p.Id) master=http://${PublicHost}:$MasterPort relay=${PublicHost}:$RelayPort (local http://127.0.0.1:$MasterPort)"
try {
    $h = Invoke-WebRequest -Uri "http://127.0.0.1:$MasterPort/healthz" -UseBasicParsing -TimeoutSec 5
    Write-Host "healthz: $($h.Content)"
} catch {
    Write-Host "healthz failed: $($_.Exception.Message)"
}
