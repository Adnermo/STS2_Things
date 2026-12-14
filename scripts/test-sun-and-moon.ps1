[CmdletBinding()]
param(
    [ValidateSet('v111.1', 'v115.0')][string]$TargetVersion = 'v115.0',
    [string]$DataDir = '',
    [string]$RuntimeDependencyDir = '',
    [string]$ImplementationDll = '',
    [string]$PackagePck = '',
    [string]$OutputDir = 'build\sun-and-moon-actions',
    [string]$GodotExe = '',
    [switch]$RenderPreview
)
$ErrorActionPreference = 'Stop'
$taskRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$taskProbe = Join-Path $taskRoot 'tools\CaveGodProbe'
$taskEvidence = if ([IO.Path]::IsPathRooted($OutputDir)) { [IO.Path]::GetFullPath($OutputDir) } else { [IO.Path]::GetFullPath((Join-Path $taskRoot $OutputDir)) }
$subDir = if ($RenderPreview) { 'preview' } else { 'actions' }
$taskOutput = Join-Path $taskEvidence $subDir
New-Item -ItemType Directory -Path $taskOutput -Force | Out-Null

if ([string]::IsNullOrWhiteSpace($DataDir)) {
    if ($TargetVersion -eq 'v111.1') {
        $DataDir = 'D:\Things\Things-Workspace\STS2-MCP\.state\runtimes\v111.1\b0460083b012\game\data_sts2_windows_x86_64'
    }
    else {
        $v1150Data = 'D:\Things\Things-Workspace\STS2-MCP\.state\runtimes\v115\00ba6d0a8508\game\data_sts2_windows_x86_64'
        if (Test-Path -LiteralPath $v1150Data -PathType Container) {
            $DataDir = $v1150Data
        }
        else {
            $DataDir = 'D:\Steam\steamapps\common\Slay the Spire 2\data_sts2_windows_x86_64'
        }
    }
}
$DataDir = [IO.Path]::GetFullPath($DataDir)
$candidateGamePck = Join-Path (Split-Path $DataDir -Parent) 'SlayTheSpire2.pck'
if (Test-Path -LiteralPath $candidateGamePck) {
    $env:THINGS_PROBE_GAME_PCK = $candidateGamePck
}

if ([string]::IsNullOrWhiteSpace($RuntimeDependencyDir)) {
    $RuntimeDependencyDir = $DataDir
}
$RuntimeDependencyDir = [IO.Path]::GetFullPath($RuntimeDependencyDir)

if ([string]::IsNullOrWhiteSpace($ImplementationDll)) {
    $ImplementationDll = Join-Path $taskRoot "build\$TargetVersion\STS2_Things.dll"
}
$taskImplementation = if ([IO.Path]::IsPathRooted($ImplementationDll)) { [IO.Path]::GetFullPath($ImplementationDll) } else { [IO.Path]::GetFullPath((Join-Path $taskRoot $ImplementationDll)) }

if ($PackagePck) {
    $env:THINGS_PROBE_PCK = [IO.Path]::GetFullPath($PackagePck)
}
elseif (-not $env:THINGS_PROBE_PCK) {
    foreach ($candidateModPck in @(
        (Join-Path $taskRoot "build\$TargetVersion\STS2_Things.pck"),
        (Join-Path $taskRoot 'build\unified\STS2_Things.pck')
    )) {
        if (Test-Path -LiteralPath $candidateModPck -PathType Leaf) {
            $env:THINGS_PROBE_PCK = [IO.Path]::GetFullPath($candidateModPck)
            break
        }
    }
}

if ([string]::IsNullOrWhiteSpace($GodotExe)) {
    $GodotExe = $env:GODOT_4_5_1_MONO
}
if ([string]::IsNullOrWhiteSpace($GodotExe) -or -not (Test-Path -LiteralPath $GodotExe -PathType Leaf)) {
    if (Test-Path -LiteralPath 'D:\Godot\Godot_v4.5.1-stable_mono_win64_console.exe' -PathType Leaf) {
        $GodotExe = 'D:\Godot\Godot_v4.5.1-stable_mono_win64_console.exe'
    }
    else {
        $GodotExe = 'D:\Download\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64_console.exe'
    }
}
$GodotExe = [IO.Path]::GetFullPath($GodotExe)

Remove-Item Env:DOTNET_ROOT, Env:DOTNET_MULTILEVEL_LOOKUP -ErrorAction SilentlyContinue
& 'C:\Program Files\dotnet\dotnet.exe' build (Join-Path $taskProbe 'CaveGodProbe.csproj') -c Debug --nologo "/p:Sts2TargetVersion=$TargetVersion" "/p:Sts2DataDir=$DataDir" "/p:RuntimeDependencyDir=$RuntimeDependencyDir" "/p:ImplementationDll=$taskImplementation"
if ($LASTEXITCODE -ne 0) { throw 'SunAndMoon probe compile failed.' }

. (Join-Path $PSScriptRoot 'Invoke-GodotProcess.ps1')
$env:DOTNET_ROOT = Join-Path $taskRoot '.tmp\dotnet9'
$env:DOTNET_MULTILEVEL_LOOKUP = '0'

$modeFlag = if ($RenderPreview) { '--sun-and-moon-preview' } else { '--sun-and-moon-actions' }
$taskArgs = @('--path', $taskProbe, '--rendering-method', 'gl_compatibility', '--', $modeFlag, '--sun-and-moon-output', $taskOutput)
$taskStdout = Join-Path $taskOutput "probe-$TargetVersion.stdout.log"
$taskStderr = Join-Path $taskOutput "probe-$TargetVersion.stderr.log"
$taskTimeoutMs = if ($RenderPreview) { 360000 } else { 240000 }
$taskRun = Start-HeadlessSafeProcess -FilePath $GodotExe -ArgumentList $taskArgs -TimeoutMs $taskTimeoutMs -StdoutPath $taskStdout -StderrPath $taskStderr
if ($taskRun.TimedOut) { throw "SunAndMoon $subDir probe timed out." }
Get-Content -LiteralPath $taskStdout -Tail 14
if ($taskRun.ExitCode -ne 0) {
    Get-Content -LiteralPath $taskStderr -TotalCount 20
    throw "SunAndMoon $subDir probe failed: $($taskRun.ExitCode)"
}
$taskErrors = Get-Content -LiteralPath $taskStderr | Where-Object {
    ($_ -match '^ERROR:|SCRIPT ERROR') -and
    ($_ -notmatch 'res://src/Core/Nodes/(Audio/NRunMusicController|Combat/NCreatureVisuals|Combat/NCreature|Rooms/NCombatBackground|Rooms/NCombatRoom)\.cs')
}
if ($taskErrors) {
    $taskErrors | Select-Object -First 8 | ForEach-Object { Write-Output $_ }
    throw "SunAndMoon $subDir probe logged $($taskErrors.Count) errors; see $taskStderr"
}
$taskPass = if ($RenderPreview) { '(ThingsMoonCelestial|SunAndMoon Phase [23]) preview render: PASS' } else { '(ThingsMoonCelestial|SunAndMoon [23]-Phase) action regression: PASS' }
if (-not (Select-String -LiteralPath $taskStdout -Pattern $taskPass -Quiet)) { throw "SunAndMoon $subDir probe did not report PASS." }
