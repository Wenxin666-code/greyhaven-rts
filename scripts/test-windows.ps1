# Local Windows regression tests. No test ever opens a window on the active desktop.
[CmdletBinding()]
param(
    [string]$BuildDirectory,
    [switch]$UI,
    # The battle suite now includes two unskipped runs of the 36-minute finale.
    [ValidateRange(10, 1800)][int]$TimeoutSeconds = 1200
)
$ErrorActionPreference = 'Stop'
if (!$BuildDirectory) { $BuildDirectory = "$PSScriptRoot\..\game\exports\windows" }
$gameDir = (Resolve-Path -LiteralPath $BuildDirectory).ProviderPath
$exe = Join-Path $gameDir 'Greyhaven.exe'
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Missing game: $exe" }

$repo = (Resolve-Path -LiteralPath "$PSScriptRoot\..").ProviderPath
$cache = Join-Path $repo '.cache'
$run = Join-Path $cache ('windows-check-' + [guid]::NewGuid().ToString('N'))
$checks = @('verify','verify-saves')
if ($UI) {
    if (!('GreyhavenTestDesktop' -as [type])) { Add-Type -Path "$PSScriptRoot\GreyhavenTestDesktop.cs" }
    $checks += 'verify-ui'
}

$initial = @{}
foreach ($key in 'APPDATA','LOCALAPPDATA','TEMP','TMP','GREYHAVEN_CAPTURE_DIR') {
    $initial[$key] = [Environment]::GetEnvironmentVariable($key)
}
try {
    foreach ($check in $checks) {
        $folder = Join-Path $run $check
        [void][IO.Directory]::CreateDirectory($folder)
        $env:APPDATA = $env:LOCALAPPDATA = $env:TEMP = $env:TMP = $folder
        $env:GREYHAVEN_CAPTURE_DIR = $folder
        $log = Join-Path $folder 'test.log'
        $options = '--audio-driver Dummy --log-file "' + $log + '" -- --' + $check
        if ($check -eq 'verify-ui') {
            # This check renders real frames and changes window mode.
            $code = [GreyhavenTestDesktop]::Run($exe, "--windowed --max-fps 60 $options", $TimeoutSeconds * 1000)
        } else {
            $process = Start-Process -FilePath $exe -WorkingDirectory $gameDir -WindowStyle Hidden -PassThru -ArgumentList "--headless $options"
            try {
                [void]$process.Handle
                if (!$process.WaitForExit($TimeoutSeconds * 1000)) {
                    $process.Kill()
                    $process.WaitForExit()
                    throw "$check timed out"
                }
                $code = $process.ExitCode
            } finally { $process.Dispose() }
        }
        if (!(Test-Path -LiteralPath $log -PathType Leaf)) { throw "$check produced no log (exit $code)" }
        $lines = @(Get-Content -LiteralPath $log -Encoding UTF8)
        $passed = @($lines -match '^PASS:').Count
        if ($code -ne 0 -or !$passed -or ($lines -match '(ERROR:|^FAIL:)')) {
            throw ("$check failed (exit $code)" + [Environment]::NewLine + (($lines | Select-Object -Last 12) -join [Environment]::NewLine))
        }
        Write-Host "$check passed ($passed groups)."
    }
} finally {
    foreach ($key in $initial.Keys) { [Environment]::SetEnvironmentVariable($key, $initial[$key]) }
    if (Test-Path -LiteralPath $run) {
        $dir = Get-Item -LiteralPath $run -Force
        # Shader-cache names can exceed MAX_PATH on Windows PowerShell 5.1.
        $longPath = '\\?\' + $dir.FullName
        if ($dir.Parent.FullName -ne $cache -or $dir.Name -notmatch '^windows-check-[0-9a-f]{32}$' -or
            (Resolve-Path -LiteralPath $run).ProviderPath -ne $dir.FullName -or
            ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            (Get-ChildItem -LiteralPath $longPath -Recurse -Force -Attributes ReparsePoint)) {
            throw "Unexpected test directory, leaving it intact: $run"
        }
        Remove-Item -LiteralPath $longPath -Recurse -Force
    }
}
