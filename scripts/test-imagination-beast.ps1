[CmdletBinding()]
param(
    [ValidateSet('v111.1', 'v115.0')][string]$TargetVersion = 'v115.0',
    [string]$DataDir = '',
    [string]$RuntimeDependencyDir = '',
    [string]$ImplementationDll = '',
    [string]$PackagePck = '',
    [string]$OutputDir = 'build\imagination-beast-actions',
    [string]$GodotExe = '',
    [switch]$RenderPreview,
    [switch]$CardPreview,
    [switch]$CollagePreview,
    [switch]$CollageCardPreview,
    [switch]$PicassoPreview,
    [switch]$DeconstructedCardPreview,
    [switch]$InkWashPreview,
    [switch]$BlankSpaceCardPreview,
    [switch]$AeroPreview,
    [switch]$MaximalistPreview,
    [switch]$AsciiPreview,
    [switch]$AsciiCardPreview,
    [switch]$NameplatePreview,
    [switch]$WorldsPreview,
    [switch]$RealismOceanPreview,
    [switch]$DeathPreview,
    [switch]$MobilePreview
)
$ErrorActionPreference = 'Stop'
$taskRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$taskProbe = Join-Path $taskRoot 'tools\CaveGodProbe'
$taskEvidence = if ([IO.Path]::IsPathRooted($OutputDir)) { [IO.Path]::GetFullPath($OutputDir) } else { [IO.Path]::GetFullPath((Join-Path $taskRoot $OutputDir)) }
$sub = if ($MobilePreview) { 'mobile-preview' } elseif ($DeathPreview) { 'death-preview' } elseif ($RealismOceanPreview) { 'realism-ocean-preview' } elseif ($WorldsPreview) { 'worlds-preview' } elseif ($NameplatePreview) { 'nameplate-preview' } elseif ($AsciiCardPreview) { 'ascii-card-preview' } elseif ($AsciiPreview) { 'ascii-preview' } elseif ($MaximalistPreview) { 'maximalist-preview' } elseif ($AeroPreview) { 'aero-preview' } elseif ($BlankSpaceCardPreview) { 'blankspace-card-preview' } elseif ($InkWashPreview) { 'inkwash-preview' } elseif ($DeconstructedCardPreview) { 'deconstructed-card-preview' } elseif ($PicassoPreview) { 'picasso-preview' } elseif ($CollageCardPreview) { 'collage-card-preview' } elseif ($CollagePreview) { 'collage-preview' } elseif ($CardPreview) { 'card-preview' } elseif ($RenderPreview) { 'preview' } else { 'actions' }
$taskOutput = Join-Path $taskEvidence $sub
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

$debugBin = Join-Path $taskProbe '.godot\mono\temp\bin\Debug'
if (Test-Path -LiteralPath $debugBin) {
    Remove-Item -LiteralPath $debugBin -Recurse -Force
}

Remove-Item Env:DOTNET_ROOT, Env:DOTNET_MULTILEVEL_LOOKUP -ErrorAction SilentlyContinue
& 'C:\Program Files\dotnet\dotnet.exe' build (Join-Path $taskProbe 'CaveGodProbe.csproj') -c Debug --nologo "/p:Sts2TargetVersion=$TargetVersion" "/p:Sts2DataDir=$DataDir" "/p:RuntimeDependencyDir=$RuntimeDependencyDir" "/p:ImplementationDll=$taskImplementation"
if ($LASTEXITCODE -ne 0) { throw 'ImaginationBeast probe compile failed.' }

. (Join-Path $PSScriptRoot 'Invoke-GodotProcess.ps1')
$env:DOTNET_ROOT = Join-Path $taskRoot '.tmp\dotnet9'
$env:DOTNET_MULTILEVEL_LOOKUP = '0'

$modeArg = if ($MobilePreview) { '--imagination-mobile-preview' } elseif ($DeathPreview) { '--death-preview' } elseif ($RealismOceanPreview) { '--realism-ocean-preview' } elseif ($WorldsPreview) { '--worlds-preview' } elseif ($NameplatePreview) { '--nameplate-preview' } elseif ($AsciiCardPreview) { '--ascii-card-preview' } elseif ($AsciiPreview) { '--ascii-preview' } elseif ($MaximalistPreview) { '--maximalist-preview' } elseif ($AeroPreview) { '--aero-preview' } elseif ($BlankSpaceCardPreview) { '--blankspace-card-preview' } elseif ($InkWashPreview) { '--inkwash-preview' } elseif ($DeconstructedCardPreview) { '--deconstructed-card-preview' } elseif ($PicassoPreview) { '--picasso-preview' } elseif ($CollageCardPreview) { '--collage-card-preview' } elseif ($CollagePreview) { '--collage-preview' } elseif ($CardPreview) { '--scribbled-card-preview' } elseif ($RenderPreview) { '--imagination-beast-preview' } else { '--imagination-beast-actions' }
$taskArgs = @('--path', $taskProbe, '--rendering-method', 'gl_compatibility', '--', $modeArg, '--imagination-beast-output', $taskOutput)
$taskStdout = Join-Path $taskOutput 'probe.stdout.log'
$taskStderr = Join-Path $taskOutput 'probe.stderr.log'
$timeoutMs = if ($DeathPreview -or $RealismOceanPreview -or $WorldsPreview -or $NameplatePreview -or $RenderPreview -or $CollagePreview -or $PicassoPreview -or $InkWashPreview -or $AeroPreview -or $MaximalistPreview -or $AsciiPreview -or $AsciiCardPreview) { 300000 } else { 150000 }

$taskRun = Start-HeadlessSafeProcess -FilePath $GodotExe -ArgumentList $taskArgs -TimeoutMs $timeoutMs -StdoutPath $taskStdout -StderrPath $taskStderr
if ($taskRun.TimedOut) { throw 'ImaginationBeast probe timed out.' }
Get-Content -LiteralPath $taskStdout -Tail 14
if ($taskRun.ExitCode -ne 0) {
    Get-Content -LiteralPath $taskStderr -TotalCount 20
    throw "ImaginationBeast probe failed: $($taskRun.ExitCode)"
}
$taskErrors = Select-String -LiteralPath $taskStderr -Pattern '^ERROR:|SCRIPT ERROR'
if ($taskErrors) {
    $taskErrors | Select-Object -First 8 | ForEach-Object { Write-Output $_.Line }
    throw "ImaginationBeast probe logged $($taskErrors.Count) errors; see $taskStderr"
}
$expectedPass = if ($MobilePreview) { 'ImaginationBeast mobile shaders probe: PASS' } elseif ($DeathPreview) { 'DEATH_PREVIEW_OK frames=89' } elseif ($RealismOceanPreview) { 'ImaginationBeast realism ocean loop showcase render: PASS' } elseif ($WorldsPreview) { 'ImaginationBeast seven worlds direct-chain showcase render: PASS' } elseif ($NameplatePreview) { 'ImaginationBeast nameplate morph showcase render: PASS' } elseif ($AsciiCardPreview) { 'ThingsAsciiEncoded card VFX showcase render: PASS' } elseif ($AsciiPreview) { 'AsciiForm showcase render: PASS' } elseif ($MaximalistPreview) { 'MaximalistForm showcase render: PASS' } elseif ($AeroPreview) { 'AeroForm showcase render: PASS' } elseif ($BlankSpaceCardPreview) { 'ThingsBlankSpace card VFX showcase render: PASS' } elseif ($InkWashPreview) { 'InkWashForm showcase render: PASS' } elseif ($DeconstructedCardPreview) { 'ThingsDeconstructed card VFX showcase render: PASS' } elseif ($PicassoPreview) { 'PicassoForm showcase render: PASS' } elseif ($CollageCardPreview) { 'ThingsCollaged card VFX showcase render: PASS' } elseif ($CollagePreview) { 'CollageForm showcase render: PASS' } elseif ($CardPreview) { 'ThingsScribbled card VFX preview render: PASS' } elseif ($RenderPreview) { 'ThingsImaginationBeast preview render: PASS' } else { 'ThingsImaginationBeast action regression: PASS' }
if (-not (Select-String -LiteralPath $taskStdout -Pattern $expectedPass -Quiet)) {
    throw "ImaginationBeast probe did not report PASS ($expectedPass)."
}
