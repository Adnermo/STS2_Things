[CmdletBinding()]
param(
    [ValidateSet('v111.1', 'v115.0')][string]$TargetVersion = 'v115.0',
    [string]$OutputDir = 'build\imagination-beast-videos\raw_loops',
    [string]$Only = '',
    [double]$Seconds = 33.0,
    [int]$WarmupFrames = 90,
    [int]$Crf = 11,
    [switch]$SkipBuild,
    [ValidateSet('gl_compatibility', 'mobile', 'forward_plus')][string]$RenderingMethod = 'gl_compatibility',
    [int]$TimeoutMs = 1800000
)
$ErrorActionPreference = 'Stop'

$taskRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$taskProbe = Join-Path $taskRoot 'tools\CaveGodProbe'
$taskOutput = if ([IO.Path]::IsPathRooted($OutputDir)) {
    [IO.Path]::GetFullPath($OutputDir)
} else {
    [IO.Path]::GetFullPath((Join-Path $taskRoot $OutputDir))
}
New-Item -ItemType Directory -Path $taskOutput -Force | Out-Null

$DataDir = 'D:\Things\Things-Workspace\STS2-MCP\.state\runtimes\v115\00ba6d0a8508\game\data_sts2_windows_x86_64'
if (-not (Test-Path -LiteralPath $DataDir -PathType Container)) {
    $DataDir = 'D:\Steam\steamapps\common\Slay the Spire 2\data_sts2_windows_x86_64'
}
$candidateGamePck = Join-Path (Split-Path $DataDir -Parent) 'SlayTheSpire2.pck'
if (Test-Path -LiteralPath $candidateGamePck) {
    $env:THINGS_PROBE_GAME_PCK = $candidateGamePck
}
$implDll = Join-Path $taskRoot "build\$TargetVersion\STS2_Things.dll"
$env:THINGS_PROBE_PCK = Join-Path $taskRoot "build\$TargetVersion\STS2_Things.pck"

$GodotExe = 'D:\Godot\Godot_v4.5.1-stable_mono_win64_console.exe'
if (-not (Test-Path -LiteralPath $GodotExe -PathType Leaf)) {
    $GodotExe = $env:GODOT_4_5_1_MONO
}
if ([string]::IsNullOrWhiteSpace($GodotExe) -or -not (Test-Path -LiteralPath $GodotExe -PathType Leaf)) {
    throw 'Missing Godot 4.5.1 Mono console executable.'
}

if (-not $SkipBuild) {
    Remove-Item Env:DOTNET_ROOT, Env:DOTNET_MULTILEVEL_LOOKUP -ErrorAction SilentlyContinue
    & 'C:\Program Files\dotnet\dotnet.exe' build (Join-Path $taskProbe 'CaveGodProbe.csproj') -c Debug --nologo `
        "/p:Sts2TargetVersion=$TargetVersion" `
        "/p:Sts2DataDir=$DataDir" `
        "/p:RuntimeDependencyDir=$DataDir" `
        "/p:ImplementationDll=$implDll"
    if ($LASTEXITCODE -ne 0) { throw 'CaveGodProbe compile failed.' }
}

. (Join-Path $PSScriptRoot 'Invoke-GodotProcess.ps1')
$env:DOTNET_ROOT = Join-Path $taskRoot '.tmp\dotnet9'
$env:DOTNET_MULTILEVEL_LOOKUP = '0'

$secStr = $Seconds.ToString('0.###', [Globalization.CultureInfo]::InvariantCulture)
$taskArgs = @(
    '--path', $taskProbe,
    '--rendering-method', $RenderingMethod,
    '--fixed-fps', '60',
    '--',
    '--imagination-bg-60fps',
    '--bg-out', $taskOutput,
    '--bg-seconds', $secStr,
    '--bg-warmup', $WarmupFrames.ToString([Globalization.CultureInfo]::InvariantCulture),
    '--bg-crf', $Crf.ToString([Globalization.CultureInfo]::InvariantCulture)
)
if (-not [string]::IsNullOrWhiteSpace($Only)) {
    $taskArgs += @('--bg-only', $Only)
}

$stdout = Join-Path $taskOutput 'capture.stdout.log'
$stderr = Join-Path $taskOutput 'capture.stderr.log'
$run = Start-HeadlessSafeProcess -FilePath $GodotExe -ArgumentList $taskArgs -TimeoutMs $TimeoutMs -StdoutPath $stdout -StderrPath $stderr
if ($run.TimedOut) { throw 'Imagination background 60fps capture timed out.' }
Get-Content -LiteralPath $stdout -Tail 60
if ($run.ExitCode -ne 0) {
    Write-Output '--- STDERR ---'
    Get-Content -LiteralPath $stderr -TotalCount 60
    throw "Imagination background 60fps capture failed with exit code $($run.ExitCode)"
}
