[CmdletBinding()]
param([switch]$VerifyLaunch)

$ErrorActionPreference = 'Stop'
$repository = (Get-Item -LiteralPath (Split-Path -Parent $PSScriptRoot)).FullName
$project = Join-Path $repository 'FeicuiCampus'
$builds = Join-Path $repository 'Builds'
$outputRoot = Join-Path $builds 'FeicuiCampus'
$logRoot = Join-Path $project 'Logs'
$playerName = 'Feicui Campus.exe'

function Get-VerifiedDirectory([string]$Path) {
    $expected = [IO.Path]::GetFullPath($Path)
    $item = Get-Item -LiteralPath $expected -Force
    if (!$item.PSIsContainer -or $item.FullName -ne $expected -or
        ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Unexpected directory: $Path"
    }
    return $item
}

function Remove-BuildDirectory([string]$Name) {
    $path = Join-Path $outputRoot $Name
    if (!(Test-Path -LiteralPath $path)) { return }
    $item = Get-VerifiedDirectory $path
    if ((Split-Path -Parent $item.FullName) -ne $outputRoot) { throw "Unexpected build directory: $path" }
    Remove-Item -LiteralPath $item.FullName -Recurse -Force
}

function Move-BuildDirectory([string]$From, [string]$To) {
    $source = Get-VerifiedDirectory (Join-Path $outputRoot $From)
    $target = [IO.Path]::GetFullPath((Join-Path $outputRoot $To))
    if ((Split-Path -Parent $source.FullName) -ne $outputRoot -or
        (Split-Path -Parent $target) -ne $outputRoot -or (Test-Path -LiteralPath $target)) {
        throw "Cannot replace the build at $target"
    }
    Move-Item -LiteralPath $source.FullName -Destination $target
}

function Read-PlayerLog([string]$Path) {
    # Unity writes this file while the player is running.
    $stream = [IO.File]::Open($Path, 'Open', 'Read', 'ReadWrite')
    try {
        $reader = [IO.StreamReader]::new($stream)
        try { return $reader.ReadToEnd() }
        finally { $reader.Dispose() }
    }
    finally { $stream.Dispose() }
}

function Test-PlayerLaunch([string]$Executable, [string]$Log) {
    if (Test-Path -LiteralPath $Log) { Remove-Item -LiteralPath $Log -Force }
    $player = Start-Process -FilePath $Executable -WorkingDirectory (Split-Path -Parent $Executable) `
        -ArgumentList ('-feicui-verify -screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile "{0}"' -f $Log) `
        -WindowStyle Hidden -PassThru
    try {
        $timer = [Diagnostics.Stopwatch]::StartNew()
        $startupError = '(?im)\b\w+Exception:|Failed to initialize player|Scene .* couldn.t be loaded|level0.*corrupt|CollisionMeshData couldn.t be created|Fallback handler could not load library.*Assembly-CSharp|Shader error in |ERROR: Shader .* is not supported'
        $loaded = $false
        while ($timer.Elapsed.TotalSeconds -lt 90 -and !$loaded) {
            if ($player.WaitForExit(600)) {
                throw "Smoke test: game closed during startup (exit $($player.ExitCode)). See $Log"
            }
            if (!(Test-Path -LiteralPath $Log -PathType Leaf)) { continue }
            $runtime = Read-PlayerLog $Log
            if ($runtime -match $startupError) {
                throw "Smoke test: Unity reported a startup error. See $Log"
            }
            $loaded = $runtime -match 'Initialize engine version:' -and $runtime -match 'Feicui Campus ready \S+ \| buildings=[1-9]\d* \| exteriorNPCs=[1-9]\d*'
        }
        if (!$loaded) { throw "Smoke test: campus, actors and HUD did not finish the first frame within 90 seconds. See $Log" }
        if ($player.WaitForExit(3500)) {
            throw "Smoke test: game closed after loading (exit $($player.ExitCode)). See $Log"
        }
        $runtime = Read-PlayerLog $Log
        if ($runtime -match $startupError) {
            throw "Smoke test: Unity reported an error after loading. See $Log"
        }
    }
    finally {
        $player.Refresh()
        if (!$player.HasExited) {
            if (!$player.CloseMainWindow() -or !$player.WaitForExit(4000)) { Stop-Process -InputObject $player }
            $player.WaitForExit(3000) | Out-Null
        }
        $player.Dispose()
    }
}

function Get-UnitySettingSnapshot {
    $snapshot = @{}
    foreach ($path in @(
        'FeicuiCampus/Assets/Settings/PC_RPAsset.asset'
        'FeicuiCampus/Assets/Settings/UniversalRenderPipelineGlobalSettings.asset'
        'FeicuiCampus/ProjectSettings/EditorBuildSettings.asset'
        'FeicuiCampus/ProjectSettings/GraphicsSettings.asset'
        'FeicuiCampus/ProjectSettings/ProjectAuditorSettings.asset'
        'FeicuiCampus/ProjectSettings/ProjectSettings.asset'
    )) {
        $file = Join-Path $repository $path
        if (!(Test-Path -LiteralPath $file -PathType Leaf)) { continue }
        $indexHash = & $git -C $repository rev-parse --verify ":${path}" 2>$null
        if ($LASTEXITCODE -ne 0) { continue }
        $fileHash = & $git -C $repository hash-object --no-filters -- $file
        if ($LASTEXITCODE -eq 0 -and $fileHash -eq $indexHash) {
            $snapshot[$path] = $indexHash
        }
    }
    return $snapshot
}

function Update-UnitySettingStatus([hashtable]$Snapshot) {
    foreach ($path in $Snapshot.Keys) {
        $status = & $git -C $repository --no-optional-locks status --porcelain=v1 -- $path
        if ($LASTEXITCODE -ne 0 -or $status -cne " M $path") { continue }
        $indexHash = & $git -C $repository rev-parse --verify ":${path}" 2>$null
        if ($LASTEXITCODE -ne 0 -or $indexHash -ne $Snapshot[$path]) { continue }
        $fileHash = & $git -C $repository hash-object --no-filters -- (Join-Path $repository $path)
        if ($LASTEXITCODE -ne 0 -or $fileHash -ne $indexHash) {
            Write-Warning "Unity setting has content changes and was kept: $path"
            continue
        }
        & $git -C $repository restore --worktree -- $path
        if ($LASTEXITCODE -ne 0) { Write-Warning "Could not refresh Git status for $path" }
    }
}

$unity = (Get-Command unity -CommandType Application | Select-Object -First 1).Source
$git = (Get-Command git -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1).Source
$null = Get-VerifiedDirectory $repository
$null = Get-VerifiedDirectory $project
if (!(Test-Path -LiteralPath (Join-Path $project 'ProjectSettings\ProjectVersion.txt') -PathType Leaf)) {
    throw "Unity project not found in $project"
}
foreach ($path in @($builds, $outputRoot, $logRoot)) {
    if (!(Test-Path -LiteralPath $path)) { New-Item -ItemType Directory -Path $path | Out-Null }
    $null = Get-VerifiedDirectory $path
}

$current = 'Windows'
$pending = '.windows-pending'
$previous = '.windows-previous'
$currentPath = Join-Path $outputRoot $current
$pendingPath = Join-Path $outputRoot $pending
$previousPath = Join-Path $outputRoot $previous
$lock = [IO.File]::Open((Join-Path $logRoot 'WindowsBuild.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
$settingSnapshot = @{}
try {
    if ($git -and (Test-Path -LiteralPath (Join-Path $repository '.git'))) {
        $settingSnapshot = Get-UnitySettingSnapshot
    }
    if (Test-Path -LiteralPath $previousPath) {
        if (Test-Path -LiteralPath $currentPath) { Remove-BuildDirectory $previous }
        else { Move-BuildDirectory $previous $current }
    }
    Remove-BuildDirectory $pending
    New-Item -ItemType Directory -Path $pendingPath | Out-Null
    $exe = Join-Path $pendingPath $playerName
    $log = Join-Path $logRoot 'WindowsBuild.log'
    & $unity build $project --target StandaloneWindows64 --output $exe --log-file $log `
        --allow-dirty-build --non-interactive --no-tail
    if ($LASTEXITCODE -ne 0) { throw "Unity build failed (exit $LASTEXITCODE). See $log" }
    foreach ($file in @($playerName, 'UnityPlayer.dll', 'Feicui Campus_Data\globalgamemanagers', 'Feicui Campus_Data\level0')) {
        if (!(Test-Path -LiteralPath (Join-Path $pendingPath $file) -PathType Leaf)) { throw "Missing from build: $file" }
    }
    if ($VerifyLaunch) { Test-PlayerLaunch $exe (Join-Path $logRoot 'WindowsPlayer-Smoke.log') }

    if (Test-Path -LiteralPath $currentPath) { Move-BuildDirectory $current $previous }
    try { Move-BuildDirectory $pending $current }
    catch {
        if (Test-Path -LiteralPath $previousPath) { Move-BuildDirectory $previous $current }
        throw
    }
    Remove-BuildDirectory $previous
    Write-Output (Join-Path $currentPath $playerName)
}
finally {
    try { Remove-BuildDirectory $pending }
    finally {
        try { Update-UnitySettingStatus $settingSnapshot }
        catch { Write-Warning "Could not refresh Unity settings in Git: $_" }
        finally { $lock.Dispose() }
    }
}
