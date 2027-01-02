# Workaround for the VS Code C# extension not noticing added or removed source files (without C# Dev Kit).
# It does reload a project when its .csproj changes, so update the timestamp of the nearest one.
param(
    [string]$Root = (Split-Path -Parent $PSScriptRoot),
    [int]$DebounceMs = 500 # wait for things to settle, so that e.g. switching branches only causes one reload
)

$ErrorActionPreference = "Stop"
$Root = (Resolve-Path $Root).ProviderPath.TrimEnd('\')
$comparer = [StringComparer]::OrdinalIgnoreCase

function Test-Ignored([string]$Path) {
    return $Path.Substring($Root.Length) -match '[\\/](bin|obj|\.git|\.vs)[\\/]'
}

function Get-SourceFiles {
    $files = [System.Collections.Generic.HashSet[string]]::new($comparer)
    foreach ($f in [System.IO.Directory]::EnumerateFiles($Root, "*.cs", "AllDirectories")) {
        if (-not (Test-Ignored $f)) { [void]$files.Add($f) }
    }
    return , $files
}

function Find-Projects([string]$File) {
    $dir = Split-Path -Parent $File
    while ($dir -and $dir.Length -ge $Root.Length) {
        if (Test-Path -LiteralPath $dir) {
            $projects = [System.IO.Directory]::GetFiles($dir, "*.csproj")
            if ($projects) { return $projects }
        }
        $dir = Split-Path -Parent $dir
    }
}

$watcher = [System.IO.FileSystemWatcher]::new($Root, "*.cs")
$watcher.IncludeSubdirectories = $true
$watcher.InternalBufferSize = 65536
$watcher.NotifyFilter = "FileName"
foreach ($e in "Created", "Deleted", "Renamed", "Error") {
    Register-ObjectEvent $watcher $e -SourceIdentifier "cs$e"
}

try {
    $watcher.EnableRaisingEvents = $true
    $known = Get-SourceFiles
    Write-Host "Watching $($known.Count) source files in $Root"

    while ($true) {
        $changed = [System.Collections.Generic.HashSet[string]]::new($comparer)
        $rescan = $false

        $evt = Wait-Event
        while ($evt) {
            foreach ($e in @($evt)) {
                Remove-Event -EventIdentifier $e.EventIdentifier
                if ($e.SourceIdentifier -eq "csError") { $rescan = $true; continue } # too many events at once, some were lost
                foreach ($p in $e.SourceEventArgs.FullPath, $e.SourceEventArgs.OldFullPath) {
                    # renames are also reported if only one of the names matches the filter
                    if ($p -and $p.EndsWith(".cs", "OrdinalIgnoreCase") -and -not (Test-Ignored $p)) { [void]$changed.Add($p) }
                }
            }
            Start-Sleep -Milliseconds $DebounceMs
            $evt = Get-Event
        }

        if ($rescan) {
            $current = Get-SourceFiles
            $changed = [System.Collections.Generic.HashSet[string]]::new($known, $comparer)
            $changed.SymmetricExceptWith($current)
        }

        # git and some editors replace files by deleting and recreating them, that doesn't need a reload
        $projects = [System.Collections.Generic.HashSet[string]]::new($comparer)
        foreach ($f in $changed) {
            $exists = [System.IO.File]::Exists($f)
            if ($exists -eq $known.Contains($f)) { continue }
            if ($exists) { [void]$known.Add($f) } else { [void]$known.Remove($f) }
            Write-Host "$(Get-Date -Format T) $($exists ? 'added' : 'removed') $($f.Substring($Root.Length + 1))"
            foreach ($p in Find-Projects $f) { [void]$projects.Add($p) }
        }

        foreach ($p in $projects) {
            try {
                [System.IO.File]::SetLastWriteTime($p, [DateTime]::Now)
                Write-Host "  reloading $($p.Substring($Root.Length + 1))"
            }
            catch {
                Write-Host "  failed to update $p`: $_" -ForegroundColor Red
            }
        }
    }
}
finally {
    $watcher.Dispose()
}
