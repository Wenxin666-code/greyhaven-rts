# Development builds only. Release archives use export-release.ps1.
[CmdletBinding(DefaultParameterSetName='Auto')]
param(
    [Parameter(ParameterSetName='Full')][switch]$Full,
    [Parameter(ParameterSetName='Adopt')][switch]$AdoptCurrent,
    [switch]$UI,
    [string]$ToolsRoot = $env:GREYHAVEN_TOOLS_ROOT
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath "$PSScriptRoot\..").ProviderPath
$game = Join-Path $repo 'game'
$exports = Join-Path $game 'exports'
$current = Join-Path $exports 'windows'
$stage = Join-Path $exports ('windows-stage-' + [guid]::NewGuid().ToString('N'))
$stateDir = Join-Path $repo '.cache'
$stateFile = Join-Path $stateDir 'windows-local.sha256'
$runtime = 'data_Greyhaven.Godot_windows_x86_64'
$compiled = Join-Path $game '.godot\mono\temp\bin\ExportRelease\win-x64'
$assemblies = 'Greyhaven.Core.dll','Greyhaven.Godot.dll'
if (!$ToolsRoot) {
    $ToolsRoot = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'ChatGPT\个人创新项目探究\.cache\greyhaven-godot-tools'
}
$ToolsRoot = (Resolve-Path -LiteralPath $ToolsRoot).ProviderPath

function Assert-LocalBundle([string]$Path) {
    $dir = Get-Item -LiteralPath $Path -Force
    if (!$dir.PSIsContainer -or $dir.Parent.FullName -ne $exports -or
        $dir.Name -notmatch '^windows(-stage-[0-9a-f]{32}|-backup-(local-\d{17}|before-[\w-]+-\d{8}-\d{6}))?$' -or
        (Resolve-Path -LiteralPath $Path).ProviderPath -ne $dir.FullName -or
        ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        (Get-ChildItem -LiteralPath $Path -Recurse -Force -Attributes ReparsePoint)) {
        throw "Unsafe bundle path: $Path"
    }
}

function Get-BundleFiles([string]$Path) {
    Assert-LocalBundle $Path
    $files = @(Get-ChildItem -LiteralPath $Path -Recurse -File -Force | ForEach-Object {
        $_.FullName.Substring($Path.Length + 1)
    } | Sort-Object)
    foreach ($file in 'Greyhaven.exe','Greyhaven.pck',"$runtime\Greyhaven.Godot.dll","$runtime\Greyhaven.Core.dll",
        "$runtime\Greyhaven.Godot.deps.json","$runtime\Greyhaven.Godot.runtimeconfig.json","$runtime\coreclr.dll",
        "$runtime\hostfxr.dll","$runtime\hostpolicy.dll") {
        if ($file -notin $files -or !(Get-Item -LiteralPath (Join-Path $Path $file)).Length) {
            throw "Incomplete build: $Path\$file"
        }
    }
    $files
}

function Get-ExportKey {
    # Script content lives in DLLs. Script paths, UIDs, scenes, imports, fonts
    # and build configuration affect the package and require a Godot export.
    $inputs = Get-ChildItem -LiteralPath $game -Force | Where-Object {
        $_.Name -notin '.godot','exports','bin','obj'
    } | ForEach-Object {
        if ($_.PSIsContainer) { Get-ChildItem -LiteralPath $_.FullName -Recurse -File -Force }
        else { $_ }
    } | Sort-Object FullName
    $rows = foreach ($file in $inputs) {
        $name = $file.FullName.Substring($game.Length + 1)
        if ($file.Extension -eq '.cs') {
            if ($name.StartsWith('scripts\')) { $name }
        } else { $name + ':' + (Get-FileHash -LiteralPath $file.FullName).Hash }
    }
    foreach ($file in 'Greyhaven.exe','Greyhaven.pck') {
        $rows += (Get-FileHash -LiteralPath (Join-Path $current $file)).Hash
    }
    $sha = [Security.Cryptography.SHA256]::Create()
    try { [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes(($rows -join '|')))).Replace('-','') }
    finally { $sha.Dispose() }
}

function New-CompleteExport {
    $godot = Join-Path $ToolsRoot 'Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe'
    $env:APPDATA = Join-Path $ToolsRoot 'appdata-staging'
    $log = Join-Path $stateDir 'windows-export.log'
    $options = '--headless --audio-driver Dummy --log-file "' + $log + '" --path "' + $game +
        '" --export-release "Windows x64" "' + $stage + '\Greyhaven.exe"'
    Write-Host 'Exporting Windows x64 (headless)...'
    $p = Start-Process -FilePath $godot -WorkingDirectory $game -ArgumentList $options -WindowStyle Hidden -PassThru
    # Wait for the exporter itself, not a reusable compiler server.
    try {
        [void]$p.Handle
        $p.WaitForExit()
        if ($p.ExitCode -ne 0) { throw "Godot export failed. See $log" }
    } finally { $p.Dispose() }
}

function New-AssemblyUpdate([string[]]$Files, [string[]]$Changed) {
    # Never write through a shared file. A changed DLL has its own new file.
    # Everything else is immutable between local versions.
    [void][IO.Directory]::CreateDirectory((Join-Path $stage $runtime))
    foreach ($name in $Files) {
        $to = Join-Path $stage $name
        $from = Join-Path $current $name
        if ($name -in $Changed) {
            Copy-Item -LiteralPath (Join-Path $compiled ([IO.Path]::GetFileName($name))) -Destination $to
        } else {
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))
            [void](New-Item -ItemType HardLink -Path $to -Target $from -ErrorAction Stop)
        }
    }
}

function Remove-ExpiredBackups([string[]]$Layout) {
    $backups = Get-ChildItem -LiteralPath $exports -Directory -Force | Where-Object {
        $_.Name -match '^windows-backup-(local-\d{17}|before-[\w-]+-\d{8}-\d{6})$'
    } | Sort-Object -Property {
        # Renaming keeps the old directory time. The backup name already
        # records the swap, and Explorer may hold the directory open.
        if ($_.Name -match '^windows-backup-local-(\d{17})$') {
            [DateTime]::ParseExact($Matches[1], 'yyyyMMddHHmmssfff', [Globalization.CultureInfo]::InvariantCulture)
        } else { $_.LastWriteTime }
    } -Descending | Select-Object -Skip 3
    foreach ($old in $backups) {
        $files = @(Get-BundleFiles $old.FullName)
        if ((Compare-Object $Layout $files) -or ($files | Where-Object {
            $_ -notin @('Greyhaven.exe','Greyhaven.pck') -and (!$_.StartsWith($runtime + '\') -or $_ -notmatch '\.(dll|exe|json)$')
        })) {
            Write-Warning "Unrecognized files; kept $($old.FullName)"
            continue
        }
        Assert-LocalBundle $old.FullName
        Remove-Item -LiteralPath $old.FullName -Recurse -Force
    }
}

[void][IO.Directory]::CreateDirectory($stateDir)
[void][IO.Directory]::CreateDirectory($exports)
foreach ($path in $stateDir,$game,$exports) {
    if ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected link: $path" }
}
$original = @{}
foreach ($key in 'APPDATA','DOTNET_ROOT','PATH','NUGET_PACKAGES','DOTNET_CLI_HOME','DOTNET_NOLOGO') {
    $original[$key] = [Environment]::GetEnvironmentVariable($key)
}
$lock = [IO.File]::Open((Join-Path $stateDir 'windows-update.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
try {
    $env:DOTNET_ROOT = Join-Path $ToolsRoot 'dotnet'
    $env:PATH = $env:DOTNET_ROOT + ';' + $env:PATH
    $env:NUGET_PACKAGES = Join-Path $ToolsRoot 'packages'
    $env:DOTNET_CLI_HOME = Join-Path $ToolsRoot 'cli'
    $env:DOTNET_NOLOGO = '1'
    $exists = Test-Path -LiteralPath $current -PathType Container
    if ($exists) { $layout = @(Get-BundleFiles $current) }
    $incremental = $exists -and !$Full -and ($AdoptCurrent -or (
        (Test-Path -LiteralPath $stateFile) -and (Get-Content -LiteralPath $stateFile -Raw).Trim() -eq (Get-ExportKey)
    ))
    if ($incremental) {
        & "$env:DOTNET_ROOT\dotnet.exe" build "$game\Greyhaven.Godot.csproj" -c ExportRelease -r win-x64 --self-contained true -p:GodotTargetPlatform=windows -p:DebugType=None -p:DebugSymbols=false -p:UseSharedCompilation=false --no-restore --nologo -v:q
        if ($LASTEXITCODE -ne 0) { throw 'Incremental build failed. For an empty or changed SDK cache, use -Full.' }
        $changed = @(foreach ($file in $assemblies + @('Greyhaven.Godot.deps.json','Greyhaven.Godot.runtimeconfig.json')) {
            if ((Get-FileHash -LiteralPath "$compiled\$file").Hash -ne (Get-FileHash -LiteralPath "$current\$runtime\$file").Hash) {
                "$runtime\$file"
            }
        })
        if ($changed -match '\.json$') { $incremental = $false }
    }
    if ($AdoptCurrent -and (!$incremental -or $changed.Count)) { throw 'The installed build does not match the compiled project.' }
    if ($incremental -and !$changed.Count) {
        if ($UI -or $AdoptCurrent) { & "$PSScriptRoot\test-windows.ps1" -BuildDirectory $current -UI:$UI }
        if ($AdoptCurrent) { Set-Content -LiteralPath $stateFile -Value (Get-ExportKey) -Encoding Ascii }
        Write-Host 'Already current. No installation or backup needed.'
        return
    }

    [void][IO.Directory]::CreateDirectory($stage)
    if ($incremental) {
        Write-Host "Updating $($changed -join ', ')"
        New-AssemblyUpdate $layout $changed
    } else { New-CompleteExport }
    $newLayout = @(Get-BundleFiles $stage)
    & "$PSScriptRoot\test-windows.ps1" -BuildDirectory $stage -UI:$UI
    if (Get-Process -Name Greyhaven -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq "$current\Greyhaven.exe" }) {
        throw 'Game is in use. Current build left unchanged.'
    }

    Assert-LocalBundle $stage
    if ($exists) {
        Assert-LocalBundle $current
        $backup = Join-Path $exports ('windows-backup-local-' + (Get-Date -Format yyyyMMddHHmmssfff))
        Rename-Item -LiteralPath $current -NewName ([IO.Path]::GetFileName($backup))
    }
    try { Rename-Item -LiteralPath $stage -NewName 'windows' }
    catch {
        if ($exists) {
            Assert-LocalBundle $backup
            Rename-Item -LiteralPath $backup -NewName 'windows'
        }
        throw
    }
    Set-Content -LiteralPath $stateFile -Value (Get-ExportKey) -Encoding Ascii
    Write-Host 'Local Windows build installed.'
    Remove-ExpiredBackups $newLayout
} finally {
    $lock.Dispose()
    foreach ($key in $original.Keys) { [Environment]::SetEnvironmentVariable($key, $original[$key]) }
    if (Test-Path -LiteralPath $stage -PathType Container) {
        Assert-LocalBundle $stage
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}
