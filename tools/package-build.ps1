# Dark Space — local artifact builder (Windows x64).
#
# Mirrors .github/workflows/release.yml but runs locally:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/package-build.ps1
# or simply:
#   tools\build-artifacts.cmd
# Usage / parameters:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/package-build.ps1 -Help
#
# Outputs (artifacts/ is git-ignored):
#   artifacts/DarkSpace-client-windows-x64.zip
#   artifacts/DarkSpace-servers-win-x64.zip
#   artifacts/DarkSpace-client-windows-x64-<version>.zip   (only with -VersionedCopies)
#   artifacts/DarkSpace-servers-win-x64-<version>.zip      (only with -VersionedCopies)
#   artifacts/SHA256SUMS.txt, artifacts/build-info.txt
#
# Both archives are flat: exported game files (client) / servers publish output
# (servers) sit at the archive root, exactly like the GitHub release assets. They
# are built and verified by tools/package-archive.ps1, which fails the build on a
# nested .zip or on dist/servers/build leftovers in the staging directory.
#
# Does NOT touch the default Release server build output (so a running
# play.dartpower.xyz master/relay is not disturbed): servers are built with
# dotnet publish -r win-x64 into build/servers.

param(
    [string]$Version = "",
    [string]$Configuration = "Release",
    [string]$Output = "artifacts",
    [string]$Godot = "",
    [string]$GodotVersion = "",
    [switch]$SkipClient,
    [switch]$SkipServers,
    [switch]$SkipTests,
    [switch]$DownloadTemplates,
    [switch]$VersionedCopies,
    [switch]$Help
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

if ($Help) {
    Write-Host @'
Dark Space - local Windows x64 artifact builder (mirrors .github/workflows/release.yml).

Usage:
  powershell -NoProfile -ExecutionPolicy Bypass -File tools/package-build.ps1 [options]
  tools\build-artifacts.cmd [options]

Options:
  -Version <string>         Version label for -VersionedCopies (default: GameVersion.cs, then project.godot).
  -Configuration <string>   Build configuration (default: Release).
  -Output <string>          Output folder, relative to the repo root (default: artifacts).
  -Godot <path>             Godot .NET executable; overrides DARKSPACE_GODOT and tools/godot-path.txt.
  -GodotVersion <string>    Engine version for export templates (default: detected from the Godot
                            executable name, then DarkSpace.csproj, else 4.7.1).
  -SkipClient               Do not build/export/package the client zip.
  -SkipServers              Do not publish/package the servers zip.
  -SkipTests                Do not run unit and integration tests first.
  -DownloadTemplates        Allow the full ~1.2 GB export templates download when the
                            Windows-only partial download is not possible.
  -VersionedCopies          Also write *-<version>.zip copies next to the stable names.
  -Help                     Show this help and exit.

Archive layout:
  Each zip is flat (no wrapper folder): DarkSpace.exe + DarkSpace.pck + data_*/ +
  README.txt for the client, DarkSpace.Servers.exe + README.md for the servers.
  Packaging fails if the staging directory holds a previous .zip or a dist/servers
  tree, so a release archive can never contain another archive.

Environment:
  DARKSPACE_GODOT           Godot .NET executable path.
  DARKSPACE_GODOT_VERSION   Engine version override for export templates.
'@
    exit 0
}

$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

# Shared archive builder/verifier (same code path as the CI "Package zips" step).
. (Join-Path $PSScriptRoot "package-archive.ps1")

# Top-level entries that must never appear inside a shipped archive: they mean the
# staging directory still holds a previous package, an export scratch tree or the
# other half of the build ("zip in zip", client zip carrying servers/dist files).
$ClientForbiddenRoots = @('dist', 'artifacts', 'build', 'servers', 'windows', '.git')
$ServersForbiddenRoots = @('dist', 'artifacts', 'build', 'windows', '.git')

function Write-Step([string]$message) {
    Write-Host ""
    Write-Host "[build-artifacts] $message" -ForegroundColor Cyan
}

function Fail([string]$message) {
    Write-Host "[build-artifacts] ERROR: $message" -ForegroundColor Red
    throw $message
}

function Resolve-Version {
    if ($Version) { return $Version }
    $gv = Join-Path $root "src/Core/Versioning/GameVersion.cs"
    if (Test-Path $gv) {
        $match = [regex]::Match((Get-Content $gv -Raw -Encoding UTF8), 'const\s+string\s+Version\s*=\s*"([^"]+)"')
        if ($match.Success) { return $match.Groups[1].Value }
    }
    $project = Join-Path $root "project.godot"
    if (Test-Path $project) {
        $match = [regex]::Match((Get-Content $project -Raw -Encoding UTF8), 'config/version="([^"]+)"')
        if ($match.Success) { return $match.Groups[1].Value }
    }
    return "dev"
}

function Resolve-Godot {
    $candidates = New-Object System.Collections.Generic.List[string]
    if ($Godot) { $candidates.Add($Godot) }
    if ($env:DARKSPACE_GODOT) { $candidates.Add($env:DARKSPACE_GODOT) }
    $pathFile = Join-Path $root "tools/godot-path.txt"
    if (Test-Path $pathFile) {
        $line = (Get-Content $pathFile -Encoding UTF8 | Where-Object { $_.Trim() } | Select-Object -First 1)
        if ($line) { $candidates.Add($line.Trim().Trim('"')) }
    }
    $localGodot = Join-Path $root ".local/Godot_v4.7.1-stable_mono_win64/Godot_v4.7.1-stable_mono_win64.exe"
    $candidates.Add($localGodot)
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path $candidate)) {
            $console = $candidate -replace '(?i)\.exe$', '_console.exe'
            if ((-not $candidate.ToLowerInvariant().EndsWith('_console.exe')) -and (Test-Path $console)) { return $console }
            return $candidate
        }
    }
    $command = Get-Command "godot*" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($command) { return $command.Source }
    return $null
}

function Resolve-GodotVersion([string]$godotExecutable) {
    if ($GodotVersion) { return $GodotVersion }
    if ($env:DARKSPACE_GODOT_VERSION) { return $env:DARKSPACE_GODOT_VERSION }
    if ($godotExecutable) {
        $match = [regex]::Match($godotExecutable, 'Godot_v([0-9]+\.[0-9]+(?:\.[0-9]+)?)')
        if ($match.Success) { return $match.Groups[1].Value }
    }
    $project = Join-Path $root "DarkSpace.csproj"
    if (Test-Path $project) {
        $match = [regex]::Match((Get-Content $project -Raw), 'Godot\.NET\.Sdk/([0-9]+\.[0-9]+(?:\.[0-9]+)?)')
        if ($match.Success) { return $match.Groups[1].Value }
    }
    return "4.7.1"
}

function Ensure-ExportTemplates([string]$godotVersion) {
    $templateDir = Join-Path $env:APPDATA "Godot/export_templates/$godotVersion.stable.mono"
    $hasWindows = (Test-Path $templateDir) -and ((Get-ChildItem $templateDir -Filter "windows_release_x86_64.exe" -ErrorAction SilentlyContinue | Measure-Object).Count -gt 0)
    if ($hasWindows) { return $templateDir }

    # Preferred: fetch only the Windows x86_64 release template via HTTP Range (~40 MB instead of ~1.2 GB).
    $python = Get-Command "python" -ErrorAction SilentlyContinue
    $partialHelper = Join-Path $root "tools/fetch-godot-templates.py"
    if ($python -and (Test-Path $partialHelper)) {
        Write-Step "Installing Windows x86_64 export templates (partial download, once)..."
        & $python.Source $partialHelper --version $godotVersion --dest $templateDir
        if ($LASTEXITCODE -eq 0 -and (Test-Path (Join-Path $templateDir "windows_release_x86_64.exe"))) {
            return $templateDir
        }
        Write-Warning "Partial template fetch failed; falling back to full archive (requires -DownloadTemplates)."
    }

    if (-not $DownloadTemplates) {
        Fail "Godot .NET export templates not found in '$templateDir'. Install them (Editor -> Manage Export Templates), install Python for the partial Windows helper, or re-run with -DownloadTemplates."
    }

    Write-Step "Downloading full Godot $godotVersion .NET export templates (~1.2 GB, once)..."
    $temp = Join-Path $env:TEMP "darkspace-templates"
    if (Test-Path $temp) { Remove-Item $temp -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $temp | Out-Null
    $zip = Join-Path $temp "templates.zip"
    $url = "https://github.com/godotengine/godot/releases/download/${godotVersion}-stable/Godot_v${godotVersion}-stable_mono_export_templates.tpz"
    $curl = Get-Command "curl.exe" -ErrorAction SilentlyContinue
    if ($curl) {
        & $curl.Source -L --fail --retry 3 -o $zip $url
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path $zip)) { Fail "Failed to download export templates from $url" }
    } else {
        Invoke-WebRequest -Uri $url -OutFile $zip
    }
    $extract = Join-Path $temp "extract"
    New-Item -ItemType Directory -Force -Path $extract | Out-Null
    $tar = Get-Command "tar.exe" -ErrorAction SilentlyContinue
    if ($tar) {
        & $tar.Source -xf $zip -C $extract
        if ($LASTEXITCODE -ne 0) { Fail "Failed to extract export templates." }
    } else {
        Expand-Archive -Path $zip -DestinationPath $extract -Force
    }
    New-Item -ItemType Directory -Force -Path $templateDir | Out-Null
    Copy-Item -Path (Join-Path $extract "templates/*") -Destination $templateDir -Recurse -Force
    Remove-Item $temp -Recurse -Force
    return $templateDir
}

try {
    $version = Resolve-Version
    $commit = "unknown"
    try { $commit = (git rev-parse --short HEAD).Trim() } catch { }
    $fullCommit = "unknown"
    try { $fullCommit = (git rev-parse HEAD).Trim() } catch { }
    $artifacts = Join-Path $root $Output
    New-Item -ItemType Directory -Force -Path $artifacts | Out-Null
    $buildDir = Join-Path $root "build"

    Write-Host "[build-artifacts] Dark Space $version ($commit), configuration=$Configuration"

    if (-not $SkipTests) {
        Write-Step "Tests (Debug, does not touch Release server output)"
        dotnet test tests/UnitTests/UnitTests.csproj -c Debug -v q --nologo
        if ($LASTEXITCODE -ne 0) { Fail "Unit tests failed." }
        dotnet test tests/IntegrationTests/IntegrationTests.csproj -c Debug -v q --nologo
        if ($LASTEXITCODE -ne 0) { Fail "Integration tests failed." }
    }

    $clientZip = Join-Path $artifacts "DarkSpace-client-windows-x64.zip"
    $serversZip = Join-Path $artifacts "DarkSpace-servers-win-x64.zip"
    $builtClient = $false
    $builtServers = $false

    if (-not $SkipClient) {
        Write-Step "Building C# client ($Configuration)"
        dotnet build DarkSpace.csproj -c $Configuration --nologo
        if ($LASTEXITCODE -ne 0) { Fail "Client build failed." }

        $godotExe = Resolve-Godot
        if (-not $godotExe) { Fail "Godot .NET executable not found. Pass -Godot <path>, set DARKSPACE_GODOT or create tools/godot-path.txt." }
        Write-Host "[build-artifacts] Godot: $godotExe"
        $engineVersion = Resolve-GodotVersion $godotExe
        Write-Host "[build-artifacts] Godot version: $engineVersion"
        $templates = Ensure-ExportTemplates $engineVersion
        Write-Host "[build-artifacts] Export templates: $templates"

        $windowsDir = Join-Path $buildDir "windows"
        if (Test-Path $windowsDir) { Remove-Item $windowsDir -Recurse -Force }
        New-Item -ItemType Directory -Force -Path $windowsDir | Out-Null

        Write-Step "Godot import"
        & $godotExe --headless --path $root --import --quit
        if ($LASTEXITCODE -ne 0) { Fail "Godot import failed with exit code $LASTEXITCODE" }

        Write-Step "Godot export Windows Desktop"
        & $godotExe --headless --path $root --export-release "Windows Desktop" "build/windows/DarkSpace.exe"
        if ($LASTEXITCODE -ne 0) { Fail "Godot export failed with exit code $LASTEXITCODE" }
        if (-not (Test-Path (Join-Path $windowsDir "DarkSpace.exe"))) { Fail "Export produced no DarkSpace.exe" }
        Copy-Item (Join-Path $root "tools/RELEASE-README.txt") (Join-Path $windowsDir "README.txt") -Force

        Write-Step "Packaging client zip"
        # The archive is built from build/windows only, flat at the archive root,
        # and verified: no nested .zip, no dist/servers/build leftovers.
        if (Test-Path $clientZip) { Remove-Item $clientZip -Force }
        $clientArchive = New-DarkSpaceArchive -SourceDirectory $windowsDir -DestinationPath $clientZip `
            -ForbiddenRootNames $ClientForbiddenRoots -RequiredEntries @('DarkSpace.exe', 'README.txt') -Label 'client'
        Write-DarkSpaceArchiveSummary -Archive $clientArchive -Label 'client'
        $builtClient = $true
    }

    if (-not $SkipServers) {
        Write-Step "Publishing servers win-x64 self-contained"
        $serversDir = Join-Path $buildDir "servers"
        if (Test-Path $serversDir) { Remove-Item $serversDir -Recurse -Force }
        New-Item -ItemType Directory -Force -Path $serversDir | Out-Null
        dotnet publish servers/DarkSpace.Servers/DarkSpace.Servers.csproj -c $Configuration -r win-x64 --self-contained true `
            -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:DebugSymbols=false `
            -o $serversDir --nologo
        if ($LASTEXITCODE -ne 0) { Fail "Server publish failed." }
        if (-not (Test-Path (Join-Path $serversDir "DarkSpace.Servers.exe"))) { Fail "Publish produced no DarkSpace.Servers.exe" }
        Copy-Item (Join-Path $root "servers/README.md") (Join-Path $serversDir "README.md") -Force

        Write-Step "Servers selftest"
        & (Join-Path $serversDir "DarkSpace.Servers.exe") --selftest
        if ($LASTEXITCODE -ne 0) { Fail "Servers selftest failed with exit code $LASTEXITCODE" }

        Write-Step "Packaging servers zip"
        # Separate archive: only the published servers, never the client export.
        if (Test-Path $serversZip) { Remove-Item $serversZip -Force }
        $serversArchive = New-DarkSpaceArchive -SourceDirectory $serversDir -DestinationPath $serversZip `
            -ForbiddenRootNames $ServersForbiddenRoots -RequiredEntries @('DarkSpace.Servers.exe', 'README.md') -Label 'servers'
        Write-DarkSpaceArchiveSummary -Archive $serversArchive -Label 'servers'
        $builtServers = $true
    }

    $produced = @()
    if ($builtClient) { $produced += $clientZip }
    if ($builtServers) { $produced += $serversZip }

    if ($VersionedCopies) {
        if ($builtClient) {
            $versionedClient = Join-Path $artifacts "DarkSpace-client-windows-x64-$version.zip"
            Copy-Item $clientZip $versionedClient -Force
            $produced += $versionedClient
        }
        if ($builtServers) {
            $versionedServers = Join-Path $artifacts "DarkSpace-servers-win-x64-$version.zip"
            Copy-Item $serversZip $versionedServers -Force
            $produced += $versionedServers
        }
    }

    $hashLines = @()
    # Stale packages (an older layout, -VersionedCopies leftovers) can live next to
    # the fresh ones; they are never hashed or shipped, so say so instead of letting
    # them look current.
    $producedNames = @($produced | ForEach-Object { Split-Path -Leaf $_ })
    foreach ($old in @(Get-ChildItem -LiteralPath $artifacts -Filter '*.zip' -File -ErrorAction SilentlyContinue)) {
        if ($producedNames -notcontains $old.Name) {
            Write-Warning "Stale archive in $artifacts (not built by this run, not hashed): $($old.Name)"
        }
    }
    foreach ($file in $produced) {
        $hash = (Get-FileHash -Algorithm SHA256 -Path $file).Hash.ToLowerInvariant()
        $hashLines += "$hash  $(Split-Path -Leaf $file)"
        $size = [Math]::Round((Get-Item $file).Length / 1MB, 2)
        Write-Host ("  {0}  ({1} MB)" -f (Split-Path -Leaf $file), $size)
    }
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    # LF line endings so `sha256sum -c SHA256SUMS.txt` works on Linux/CI too.
    [System.IO.File]::WriteAllText((Join-Path $artifacts "SHA256SUMS.txt"), (($hashLines -join "`n") + "`n"), $utf8NoBom)

    $info = @(
        "Dark Space local artifacts",
        "Version: $version",
        "Commit: $fullCommit ($commit)",
        "Configuration: $Configuration",
        "Built (UTC): $([DateTime]::UtcNow.ToString('yyyy-MM-dd HH:mm:ss'))",
        "Client zip: $(if ($builtClient) { 'DarkSpace-client-windows-x64.zip' } else { 'skipped' })",
        "Servers zip: $(if ($builtServers) { 'DarkSpace-servers-win-x64.zip' } else { 'skipped' })",
        "Godot: $(if ($SkipClient) { 'skipped' } else { 'exported' })"
    )
    [System.IO.File]::WriteAllText((Join-Path $artifacts "build-info.txt"), (($info -join "`n") + "`n"), $utf8NoBom)

    Write-Step "Done. Artifacts in $artifacts"
    Write-Host "  Client:  $clientZip"
    Write-Host "  Servers: $serversZip"
}
finally {
    Pop-Location
}
