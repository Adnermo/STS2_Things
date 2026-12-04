[CmdletBinding()]
param(
    [ValidateSet('v111.1', 'v114.0')][string]$TargetVersion = 'v114.0',
    [string]$DataDir = '',
    [string]$RuntimeDependencyDir = '',
    [string]$ImplementationDll = '',
    [string]$PackagePck = '',
    [string]$OutputDir = 'build/journey-train-preview/native',
    [switch]$SkipAnimations,
    [switch]$OnlyParallel,
    [switch]$OnlySnow,
    [switch]$OnlyCoastal,
    [string]$GodotExe = ''
)
$ErrorActionPreference = 'Stop'
$taskRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path

if ([string]::IsNullOrWhiteSpace($DataDir)) {
    if ($TargetVersion -eq 'v111.1') {
        $DataDir = 'D:\Things\Things-Workspace\STS2-MCP\.state\runtimes\v111.1\b0460083b012\game\data_sts2_windows_x86_64'
    }
    else {
        $v1140Data = 'D:\Things\Things-Workspace\STS2-MCP\.state\runtimes\v114\0e151996c7aa\game\data_sts2_windows_x86_64'
        if (Test-Path -LiteralPath $v1140Data -PathType Container) {
            $DataDir = $v1140Data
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

if (-not $ImplementationDll) {
    $ImplementationDll = Join-Path $taskRoot "build\$TargetVersion\STS2_Things.dll"
}
$ImplementationDll = [IO.Path]::GetFullPath($ImplementationDll)

if ($PackagePck) {
    $env:THINGS_PROBE_PCK = [IO.Path]::GetFullPath($PackagePck)
}
else {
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

$env:PATH = 'C:/Program Files/dotnet;' + $env:PATH
Remove-Item Env:DOTNET_ROOT, Env:DOTNET_MULTILEVEL_LOOKUP -ErrorAction SilentlyContinue
& dotnet build (Join-Path $taskRoot 'tools/JourneyCorridorPreviewProbe/JourneyCorridorPreviewProbe.csproj') -c Debug --nologo "/p:ImplementationDll=$ImplementationDll" "/p:Sts2TargetVersion=$TargetVersion" "/p:Sts2DataDir=$DataDir" "/p:RuntimeDependencyDir=$RuntimeDependencyDir"
if ($LASTEXITCODE -ne 0) { throw 'Journey train probe build failed' }

$env:DOTNET_ROOT = Join-Path $taskRoot '.tmp\dotnet9'
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
$env:THINGS_JOURNEY_TRAIN_MODE = '1'
$env:THINGS_JOURNEY_TRAIN_SKIP_ANIM = if ($SkipAnimations) { '1' } else { '0' }
$env:THINGS_JOURNEY_TRAIN_ONLY_PARALLEL = if ($OnlyParallel) { '1' } else { '0' }
$env:THINGS_JOURNEY_TRAIN_ONLY_SNOW = if ($OnlySnow) { '1' } else { '0' }
$env:THINGS_JOURNEY_TRAIN_ONLY_COASTAL = if ($OnlyCoastal) { '1' } else { '0' }
$env:THINGS_PROBE_OUTPUT = if ([IO.Path]::IsPathRooted($OutputDir)) { [IO.Path]::GetFullPath($OutputDir) } else { [IO.Path]::GetFullPath((Join-Path $taskRoot $OutputDir)) }
New-Item -ItemType Directory -Path $env:THINGS_PROBE_OUTPUT -Force | Out-Null

$arguments = @('--path', ('"' + (Join-Path $taskRoot 'tools/JourneyCorridorPreviewProbe') + '"'), '--rendering-method', 'gl_compatibility')
$logRoot = Split-Path -Parent $env:THINGS_PROBE_OUTPUT
$stdout = Join-Path $logRoot "train-$TargetVersion.stdout.log"
$stderr = Join-Path $logRoot "train-$TargetVersion.stderr.log"
$process = Start-Process -FilePath $GodotExe -ArgumentList $arguments -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
try {
    if (-not $process.WaitForExit(360000)) { throw 'Journey train probe timed out' }
    if (Select-String -LiteralPath $stderr -Pattern '^ERROR:|SCRIPT ERROR:' -Quiet) {
        Get-Content -LiteralPath $stderr -TotalCount 30
        throw "Journey train native render ($TargetVersion) had stderr errors"
    }
    if (-not (Select-String -LiteralPath $stdout -Pattern 'Journey train preview probe: PASS' -Quiet)) {
        Get-Content -LiteralPath $stderr -TotalCount 30
        throw "Missing result marker ($TargetVersion, ExitCode=$($process.ExitCode))"
    }
    Get-Content -LiteralPath $stdout -Tail 12
}
finally {
    Remove-Item Env:THINGS_JOURNEY_TRAIN_MODE, Env:THINGS_JOURNEY_TRAIN_SKIP_ANIM, Env:THINGS_JOURNEY_TRAIN_ONLY_PARALLEL, Env:THINGS_JOURNEY_TRAIN_ONLY_SNOW, Env:THINGS_JOURNEY_TRAIN_ONLY_COASTAL -ErrorAction SilentlyContinue
    if (-not $process.HasExited) { Stop-Process -InputObject $process }
    $process.Dispose()
}
