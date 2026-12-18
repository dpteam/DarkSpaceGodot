# Dark Space - shared release-archive helpers (Windows x64).
#
# Dot-source this file (no execution on load):
#   . ./tools/package-archive.ps1
#
# It is used by tools/package-build.ps1 (local) and by the "Package zips" step of
# .github/workflows/release.yml, so the local and the CI archive have exactly the
# same layout and the same safety checks.
#
# Why not Compress-Archive: it has no notion of layout. Whatever sits in the staging
# directory - a previously built zip, an old `dist`/`servers` tree, an export scratch
# folder - is packaged as-is, and the resulting nesting is only noticed after someone
# unzips the release ("zip in zip"). The helpers below build the archive entry by
# entry from exported game files only, always at the archive root, and then verify
# the result before it reaches dist/, a release asset or GitHub Actions.
#
# Compatible with PowerShell 5.1 (local, Windows PowerShell) and PowerShell 7 (CI, pwsh).

Add-Type -AssemblyName System.IO.Compression | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem | Out-Null

# Extensions that must never appear inside a release archive (nested archives).
# A function (not a script-scope variable) so the check also works when the file is
# dot-sourced into an interactive session or a CI step.
function Get-ArchiveExtensions {
    return @('.zip', '.7z', '.rar', '.tar', '.gz', '.tgz', '.bz2', '.xz')
}

function Get-ArchiveRoot([string]$entryName) {
    $normalized = $entryName -replace '\\', '/'
    return ($normalized -split '/')[0]
}

function New-DarkSpaceArchive {
    <#
    .SYNOPSIS
        Builds a flat release archive from a staging directory.
    .DESCRIPTION
        Every file under -SourceDirectory becomes an archive entry at the archive
        root (no wrapper folder, no base directory). Entry names use forward
        slashes so `unzip` on Linux/macOS sees the same tree as Windows Explorer.
        Fails instead of packaging leftovers (nested archives, forbidden roots).
    #>
    param(
        [Parameter(Mandatory = $true)][string]$SourceDirectory,
        [Parameter(Mandatory = $true)][string]$DestinationPath,
        # Top-level names that must never be shipped inside this archive.
        [string[]]$ForbiddenRootNames = @(),
        # Entries the archive must contain (verified after creation).
        [string[]]$RequiredEntries = @(),
        [string]$Label = ''
    )

    if ($Label) { $Label = "$Label " }
    if (-not (Test-Path -LiteralPath $SourceDirectory -PathType Container)) {
        throw ("{0}staging directory '{1}' does not exist; nothing to package." -f $Label, $SourceDirectory)
    }
    $source = (Resolve-Path -LiteralPath $SourceDirectory).Path

    # Walk the tree with Directory::Enumerate* and build entry names from the file
    # names only: FullName-based prefix arithmetic breaks when the staging path is
    # a Windows 8.3 short path (DARTPO~1) while the children report long names.
    $files = New-Object System.Collections.Generic.List[object]
    $pending = New-Object System.Collections.Generic.Stack[object]
    $pending.Push([pscustomobject]@{ Path = $source; Prefix = '' })
    while ($pending.Count -gt 0) {
        $current = $pending.Pop()
        foreach ($childDir in [System.IO.Directory]::EnumerateDirectories($current.Path)) {
            $childName = [System.IO.Path]::GetFileName($childDir)
            $pending.Push([pscustomobject]@{ Path = $childDir; Prefix = ($current.Prefix + $childName + '/') })
        }
        foreach ($childFile in [System.IO.Directory]::EnumerateFiles($current.Path)) {
            $files.Add([pscustomobject]@{
                    FullName  = $childFile
                    EntryName = ($current.Prefix + [System.IO.Path]::GetFileName($childFile))
                })
        }
    }
    if ($files.Count -eq 0) {
        throw ("{0}staging directory '{1}' is empty; refusing to create an empty archive." -f $Label, $source)
    }

    # Guard 1: a previous archive in the staging tree must never be repackaged.
    $archiveExtensions = Get-ArchiveExtensions
    $nested = @($files | Where-Object { $archiveExtensions -contains ([System.IO.Path]::GetExtension($_.EntryName).ToLowerInvariant()) })
    if ($nested.Count -gt 0) {
        $names = ($nested | ForEach-Object { $_.EntryName }) -join ', '
        throw ("{0}staging directory '{1}' contains archive leftovers ({2}). Clean the staging directory before packaging." -f $Label, $source, $names)
    }

    $entries = New-Object System.Collections.Generic.List[object]
    foreach ($file in $files) {
        $root = ($file.EntryName -split '/')[0]
        if ($ForbiddenRootNames -contains $root) {
            throw ("{0}staging directory '{1}' contains a forbidden top-level entry '{2}': the archive would ship stale/foreign content. Clean the staging directory before packaging." -f $Label, $source, $root)
        }
        $entries.Add($file)
    }

    $parent = Split-Path -Parent $DestinationPath
    if ($parent -and (-not (Test-Path -LiteralPath $parent))) {
        New-Item -ItemType Directory -Force -Path $parent | Out-Null
    }
    if (Test-Path -LiteralPath $DestinationPath) {
        Remove-Item -LiteralPath $DestinationPath -Force
    }

    $stream = [System.IO.File]::Open($DestinationPath, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
    try {
        $archive = New-Object System.IO.Compression.ZipArchive($stream, [System.IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($entry in ($entries | Sort-Object -Property EntryName)) {
                $zipEntry = $archive.CreateEntry($entry.EntryName, [System.IO.Compression.CompressionLevel]::Optimal)
                $target = $zipEntry.Open()
                try {
                    $reader = [System.IO.File]::OpenRead($entry.FullName)
                    try {
                        $reader.CopyTo($target)
                    }
                    finally {
                        $reader.Dispose()
                    }
                }
                finally {
                    $target.Dispose()
                }
            }
        }
        finally {
            $archive.Dispose()
        }
    }
    finally {
        # ZipArchive closed the stream already (leaveOpen defaults to false);
        # Dispose is idempotent, so this only matters if the archive never opened.
        $stream.Dispose()
    }

    return (Test-DarkSpaceArchive -Path $DestinationPath -ForbiddenRootNames $ForbiddenRootNames -RequiredEntries $RequiredEntries -Label $Label)
}

function Test-DarkSpaceArchive {
    <#
    .SYNOPSIS
        Verifies that a release archive has a flat, expected layout.
    .DESCRIPTION
        Fails on: nested archives (.zip/.7z/...), absolute or parent-traversal
        entry names, forbidden top-level entries, missing required entries.
        Returns the entry list and the distinct top-level names for logging.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [string[]]$RequiredEntries = @(),
        [string[]]$ForbiddenRootNames = @(),
        [string]$Label = ''
    )

    if ($Label) { $Label = "$Label " }
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw ("{0}archive '{1}' does not exist." -f $Label, $Path)
    }
    if ((Get-Item -LiteralPath $Path).Length -le 0) {
        throw ("{0}archive '{1}' is empty." -f $Label, $Path)
    }

    $archive = [System.IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Path).Path)
    try {
        $names = @($archive.Entries | ForEach-Object { ($_.FullName -replace '\\', '/') } | Where-Object { $_ })
        $sizes = @{}
        foreach ($item in $archive.Entries) {
            $key = $item.FullName -replace '\\', '/'
            $sizes[$key] = $item.Length
        }
    }
    finally {
        $archive.Dispose()
    }

    if ($names.Count -eq 0) {
        throw ("{0}archive '{1}' contains no entries." -f $Label, $Path)
    }

    $archiveExtensions = Get-ArchiveExtensions
    $nested = @($names | Where-Object { $archiveExtensions -contains ([System.IO.Path]::GetExtension($_).ToLowerInvariant()) })
    if ($nested.Count -gt 0) {
        throw ("{0}archive '{1}' contains a nested archive: {2}. The release zip must contain only exported game files." -f $Label, $Path, ($nested -join ', '))
    }

    foreach ($name in $names) {
        if ($name.StartsWith('/') -or ($name -split '/') -contains '..') {
            throw ("{0}archive '{1}' has an unsafe entry name '{2}'." -f $Label, $Path, $name)
        }
    }

    $topLevel = @($names | ForEach-Object { Get-ArchiveRoot $_ } | Sort-Object -Unique)
    foreach ($root in $topLevel) {
        if ($ForbiddenRootNames -contains $root) {
            throw ("{0}archive '{1}' contains a forbidden top-level entry '{2}': stale or foreign content leaked into the package." -f $Label, $Path, $root)
        }
    }

    foreach ($required in $RequiredEntries) {
        if (-not ($names -contains $required)) {
            throw ("{0}archive '{1}' is missing the required entry '{2}'." -f $Label, $Path, $required)
        }
        if ($sizes[$required] -le 0) {
            throw ("{0}archive '{1}' has an empty required entry '{2}'." -f $Label, $Path, $required)
        }
    }

    return [pscustomobject]@{
        Path     = $Path
        Entries  = $names
        TopLevel = $topLevel
        Length   = (Get-Item -LiteralPath $Path).Length
    }
}

function Write-DarkSpaceArchiveSummary {
    <#
    .SYNOPSIS
        Prints size + top-level archive contents (used by CI logs and local builds).
    #>
    param(
        [Parameter(Mandatory = $true)][object]$Archive,
        [string]$Label = 'archive'
    )

    $sizeMb = [Math]::Round($Archive.Length / 1MB, 2)
    Write-Host ("  {0}: {1} entries, {2} MB" -f $Label, $Archive.Entries.Count, $sizeMb)
    Write-Host ("  {0} root: {1}" -f $Label, (($Archive.TopLevel | ForEach-Object { "$_/" }) -join ', '))
}