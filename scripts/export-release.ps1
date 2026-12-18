[CmdletBinding()]
param(
    [string]$GodotPath = 'godot',
    [ValidateSet('Windows', 'Linux', 'macOS')]
    [string[]]$Platform = @('Windows', 'Linux', 'macOS'),
    [string]$ReleaseRoot,
    [switch]$PlanOnly
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$gamePath = Join-Path $repoRoot 'game'
$projectConfig = Get-Content -LiteralPath (Join-Path $gamePath 'project.godot') -Raw
if ($projectConfig -notmatch '(?m)^config/version="(?<version>\d+\.\d+\.\d+(?:-[A-Za-z0-9]+(?:[.-][A-Za-z0-9]+)*)?)"\s*$') {
    throw 'Set a release version such as 1.2.0 in game/project.godot before exporting.'
}
$version = $Matches.version
if (-not $ReleaseRoot) {
    $ReleaseRoot = Join-Path (Split-Path -Path $repoRoot -Parent) '断线前沿发布'
}
$releaseDirectory = [IO.Path]::GetFullPath((Join-Path $ReleaseRoot ('v' + $version)))
$artifactsDirectory = Join-Path $releaseDirectory 'artifacts'
$platforms = @{
    Windows = @{ Preset = 'Windows x64'; Output = 'windows/Greyhaven.exe' }
    Linux   = @{ Preset = 'Linux x64'; Output = 'linux/Greyhaven.x86_64' }
    macOS   = @{ Preset = 'macOS Universal'; Output = 'macos/Greyhaven.zip' }
}
$presets = Get-Content -LiteralPath (Join-Path $gamePath 'export_presets.cfg') -Raw
$exportPlan = foreach ($name in ($Platform | Select-Object -Unique)) {
    $preset = $platforms[$name].Preset
    if ($presets -notmatch ('(?m)^name="' + [regex]::Escape($preset) + '"\s*$')) {
        throw "Missing Godot export preset: $preset"
    }
    [pscustomobject]@{
        Preset = $preset
        Output = Join-Path (Join-Path $releaseDirectory 'exports') $platforms[$name].Output
    }
}

Write-Host "Source: $gamePath"
Write-Host "Release: $releaseDirectory"
Write-Host "Packages and checksums: $artifactsDirectory"
foreach ($entry in $exportPlan) { Write-Host "$($entry.Preset) -> $($entry.Output)" }
if ($PlanOnly) { return }

$godot = (Get-Command -Name $GodotPath -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
foreach ($entry in $exportPlan) {
    $outputDirectory = [IO.Path]::GetDirectoryName($entry.Output)
    if ((Test-Path -LiteralPath $outputDirectory) -and @(Get-ChildItem -LiteralPath $outputDirectory -Force).Count -gt 0) {
        throw "Export folder is not empty: $outputDirectory. Use a separate -ReleaseRoot for a rebuild."
    }
}
New-Item -ItemType Directory -Path $artifactsDirectory -Force | Out-Null
foreach ($entry in $exportPlan) {
    New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($entry.Output)) -Force | Out-Null
    if ($env:OS -eq 'Windows_NT') {
        # The GUI executable can return control to PowerShell before packaging
        # finishes. Wait for this process, not a reusable .NET compiler server.
        $log = Join-Path $releaseDirectory ($entry.Preset.Replace(' ', '-') + '.log')
        $options = '--headless --audio-driver Dummy --log-file "' + $log + '" --path "' + $gamePath +
            '" --export-release "' + $entry.Preset + '" "' + $entry.Output + '"'
        $process = Start-Process -FilePath $godot -WorkingDirectory $gamePath -WindowStyle Hidden -PassThru -ArgumentList $options
        try {
            [void]$process.Handle
            $process.WaitForExit()
            $code = $process.ExitCode
        } finally { $process.Dispose() }
    } else {
        & $godot --headless --audio-driver Dummy --path $gamePath --export-release $entry.Preset $entry.Output
        $code = $LASTEXITCODE
    }
    if ($code -ne 0 -or -not (Test-Path -LiteralPath $entry.Output -PathType Leaf)) {
        throw "Export failed for $($entry.Preset): $($entry.Output)"
    }
}
