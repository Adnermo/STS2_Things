param(
    [ValidateSet('v111.1', 'v115.0')]
    [string]$TargetVersion = 'v115.0',
    [string]$ImplementationDll = '',
    [string]$DataDir = '',
    [string]$RuntimeDependencyDir = '',
    [string]$VanillaPck = '',
    [string]$ModPck = '',
    [string]$OutputDir = '',
    [switch]$RenderBatch2,
    [switch]$RenderQuestSeries,
    [switch]$RenderBindery,
    [switch]$RenderBarSwitchbox,
    [switch]$RenderVanillaBatch,
    [switch]$RenderNonTemplateBatch,
    [switch]$RenderUniqueBatch,
    [int]$TimeoutMs = 120000,
    [string]$GodotExe = ''
)

$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'Invoke-GodotProcess.ps1')
$probeDir = Join-Path $taskRoot 'tools\JourneyEventsProbe'
$probeProj = Join-Path $probeDir 'JourneyEventsProbe.csproj'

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
if ([string]::IsNullOrWhiteSpace($ImplementationDll)) {
    $ImplementationDll = Join-Path $taskRoot "build\$TargetVersion\STS2_Things.dll"
}
if (-not $PSBoundParameters.ContainsKey('VanillaPck') -and [string]::IsNullOrWhiteSpace($VanillaPck)) {
    $VanillaPck = $candidateGamePck
}
if ([string]::IsNullOrWhiteSpace($ModPck)) {
    foreach ($candidateModPck in @(
        (Join-Path $taskRoot "build\$TargetVersion\STS2_Things.pck"),
        (Join-Path $taskRoot 'build\unified\STS2_Things.pck')
    )) {
        if (Test-Path -LiteralPath $candidateModPck -PathType Leaf) {
            $ModPck = $candidateModPck
            break
        }
    }
}
if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $taskRoot "build\probe-runs\journey-events-$TargetVersion"
}
$OutputDir = [IO.Path]::GetFullPath($OutputDir)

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

$dotnetExe = 'C:\Program Files\dotnet\dotnet.exe'
Remove-Item Env:DOTNET_ROOT, Env:DOTNET_MULTILEVEL_LOOKUP -ErrorAction SilentlyContinue
& $dotnetExe build $probeProj -c Debug --nologo `
    "/p:ImplementationDll=$([IO.Path]::GetFullPath($ImplementationDll))" `
    "/p:Sts2TargetVersion=$TargetVersion" `
    "/p:Sts2DataDir=$DataDir" `
    "/p:RuntimeDependencyDir=$([IO.Path]::GetFullPath($RuntimeDependencyDir))"
if ($LASTEXITCODE -ne 0) {
    throw "JourneyEventsProbe build failed ($TargetVersion) with exit code $LASTEXITCODE"
}

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$logPath = Join-Path $OutputDir 'probe.log'
$stdoutPath = Join-Path $OutputDir 'stdout.log'
$stderrPath = Join-Path $OutputDir 'stderr.log'
$reportPath = Join-Path $OutputDir 'report.json'
if (Test-Path -LiteralPath $reportPath) { Remove-Item -LiteralPath $reportPath -Force }

$hasVanilla = (-not [string]::IsNullOrWhiteSpace($VanillaPck)) -and (Test-Path -LiteralPath $VanillaPck)
$env:THINGS_VANILLA_PCK = if ($hasVanilla) { [IO.Path]::GetFullPath($VanillaPck) } else { '' }
$env:THINGS_PROBE_PCK = if ($ModPck -and (Test-Path -LiteralPath $ModPck)) { [IO.Path]::GetFullPath($ModPck) } else { '' }
$env:THINGS_PROBE_OUTPUT = [IO.Path]::GetFullPath($OutputDir)
$env:THINGS_JOURNEY_RENDER = if ($RenderBatch2) { '1' } else { '' }
$env:THINGS_JOURNEY_RENDER_ONLY = if ($RenderBatch2) { '1' } else { '' }
$env:THINGS_QUEST_SERIES_RENDER = if ($RenderQuestSeries) { '1' } else { '' }
$env:THINGS_QUEST_SERIES_ONLY = if ($RenderQuestSeries) { '1' } else { '' }
$env:THINGS_BINDERY_RENDER = if ($RenderBindery) { '1' } else { '' }
$env:THINGS_BINDERY_RENDER_ONLY = if ($RenderBindery) { '1' } else { '' }
$env:THINGS_BAR_SWITCHBOX_RENDER = if ($RenderBarSwitchbox) { '1' } else { '' }
$env:THINGS_BAR_SWITCHBOX_RENDER_ONLY = if ($RenderBarSwitchbox) { '1' } else { '' }
$env:THINGS_VANILLA_BATCH_RENDER = if ($RenderVanillaBatch) { '1' } else { '' }
$env:THINGS_VANILLA_BATCH_RENDER_ONLY = if ($RenderVanillaBatch) { '1' } else { '' }
$env:THINGS_NON_TEMPLATE_BATCH_RENDER = if ($RenderNonTemplateBatch) { '1' } else { '' }
$env:THINGS_NON_TEMPLATE_BATCH_RENDER_ONLY = if ($RenderNonTemplateBatch) { '1' } else { '' }
$env:THINGS_UNIQUE_BATCH_RENDER = if ($RenderUniqueBatch) { '1' } else { '' }
$env:THINGS_UNIQUE_BATCH_RENDER_ONLY = if ($RenderUniqueBatch) { '1' } else { '' }

if (Test-Path -LiteralPath (Join-Path $taskRoot '.tmp\dotnet9')) {
    $env:DOTNET_ROOT = Join-Path $taskRoot '.tmp\dotnet9'
    $env:DOTNET_MULTILEVEL_LOOKUP = '0'
    $env:DOTNET_ROLL_FORWARD = 'Major'
}

$godotArgs = if ($RenderBatch2 -or $RenderQuestSeries -or $RenderBindery -or $RenderBarSwitchbox -or $RenderVanillaBatch -or $RenderNonTemplateBatch -or $RenderUniqueBatch) {
    @('--path', $probeDir, '--rendering-method', 'gl_compatibility')
}
else {
    @('--headless', '--path', $probeDir, '--rendering-method', 'gl_compatibility', '--log-file', $logPath)
}
$runResult = Start-HeadlessSafeProcess `
    -FilePath $GodotExe `
    -ArgumentList $godotArgs `
    -TimeoutMs $TimeoutMs `
    -StdoutPath $stdoutPath `
    -StderrPath $stderrPath

if ($runResult.TimedOut) {
    throw "JourneyEventsProbe timed out after ${TimeoutMs}ms ($TargetVersion). See $logPath"
}
if ($runResult.ExitCode -ne 0) {
    if (Test-Path -LiteralPath $stderrPath) { Get-Content -LiteralPath $stderrPath -Tail 35 }
    if (Test-Path -LiteralPath $stdoutPath) { Get-Content -LiteralPath $stdoutPath -Tail 35 }
    throw "JourneyEventsProbe ($TargetVersion) exited with $($runResult.ExitCode). See $logPath"
}
Get-Content -LiteralPath $stdoutPath -Tail 15
if (-not (Test-Path -LiteralPath $reportPath)) {
    throw "JourneyEventsProbe ($TargetVersion) did not write report.json. See $logPath"
}
Write-Host "JourneyEventsProbe ($TargetVersion) PASS. Report: $reportPath"
