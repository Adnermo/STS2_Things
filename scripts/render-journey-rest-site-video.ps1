[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$OutputVideo,

    [string]$AudioFile = '',

    [double]$DurationSec = 94.0,

    [int]$Fps = 60,

    [int]$Width = 1920,

    [int]$Height = 1080,

    [double]$FadeInSec = 2.4,

    [double]$FadeOutSec = 3.8,

    [int]$WarmupFrames = 240,

    [ValidateSet('station', 'corridor')]
    [string]$Scene = 'station',

    [ValidateSet('daylight', 'dusk', 'starry')]
    [string]$CorridorMood = 'dusk',

    [switch]$UseLiveSceneOverride = $false,

    [string]$StillsDir = '',

    [ValidateSet('v111.1', 'v115.0')]
    [string]$TargetVersion = 'v115.0',

    [string]$GameDir = $env:STS2_GAME_DIR,

    [string]$DataDir = $env:STS2_DATA_DIR,

    [string]$GodotExe = $env:GODOT_4_5_1_MONO,

    [switch]$SkipProbeBuild
)

$ErrorActionPreference = 'Stop'

$Root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$TaskRoot = (Resolve-Path -LiteralPath (Join-Path $Root '..')).Path

if (-not (Get-Command 'dotnet' -ErrorAction SilentlyContinue)) {
    foreach ($cand in @('C:\Program Files\dotnet', 'C:\Program Files (x86)\dotnet')) {
        if (Test-Path -LiteralPath (Join-Path $cand 'dotnet.exe')) {
            $env:PATH = "$cand;$env:PATH"
            break
        }
    }
}

if ([string]::IsNullOrWhiteSpace($GodotExe)) {
    foreach ($cand in @(
        'D:\Godot\Godot_v4.5.1-stable_mono_win64_console.exe',
        'D:\Download\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64_console.exe'
    )) {
        if (Test-Path -LiteralPath $cand -PathType Leaf) {
            $GodotExe = $cand
            break
        }
    }
}
if ([string]::IsNullOrWhiteSpace($GodotExe) -or -not (Test-Path -LiteralPath $GodotExe -PathType Leaf)) {
    throw 'Missing Godot 4.5.1 Mono console executable.'
}

if ([string]::IsNullOrWhiteSpace($GameDir)) {
    $GameDir = if ($TargetVersion -eq 'v111.1') {
        Join-Path $TaskRoot 'STS2-MCP\.state\runtimes\v111.1\b0460083b012\game'
    } else {
        Join-Path $TaskRoot 'STS2-MCP\.state\runtimes\v115\00ba6d0a8508\game'
    }
}
if ([string]::IsNullOrWhiteSpace($DataDir)) {
    $DataDir = Join-Path $GameDir 'data_sts2_windows_x86_64'
}

$GamePck = Join-Path $GameDir 'SlayTheSpire2.pck'
$ModPck = Join-Path $Root "build\$TargetVersion\STS2_Things.pck"
$ModDll = Join-Path $Root "build\$TargetVersion\STS2_Things.dll"
$ProbeDir = Join-Path $Root 'tools\JourneyRestSiteProbe'
$ProbeProj = Join-Path $ProbeDir 'JourneyRestSiteProbe.csproj'

if (-not $SkipProbeBuild) {
    Write-Host "Building JourneyRestSiteProbe ($TargetVersion)..."
    Remove-Item Env:DOTNET_ROOT, Env:DOTNET_MULTILEVEL_LOOKUP -ErrorAction SilentlyContinue
    & dotnet build $ProbeProj --no-restore --nologo `
        "/p:Sts2TargetVersion=$TargetVersion" `
        "/p:Sts2DataDir=$DataDir" `
        "/p:RuntimeDependencyDir=$DataDir" `
        "/p:ImplementationDll=$ModDll"
    if ($LASTEXITCODE -ne 0) {
        throw "JourneyRestSiteProbe build failed with exit code $LASTEXITCODE"
    }
}

$portableDotnet = Join-Path $Root '.tmp\dotnet9'
if (Test-Path -LiteralPath $portableDotnet -PathType Container) {
    $env:DOTNET_ROOT = $portableDotnet
    $env:DOTNET_MULTILEVEL_LOOKUP = '0'
    $env:DOTNET_ROLL_FORWARD = 'Major'
}

$env:THINGS_PROBE_GAME_PCK = $GamePck
$env:THINGS_PROBE_PCK = $ModPck
$env:THINGS_REST_VIDEO_OUT = [IO.Path]::GetFullPath($OutputVideo)
$env:THINGS_REST_VIDEO_AUDIO = if ([string]::IsNullOrWhiteSpace($AudioFile)) { '' } else { [IO.Path]::GetFullPath($AudioFile) }
$env:THINGS_REST_VIDEO_DURATION = $DurationSec.ToString([Globalization.CultureInfo]::InvariantCulture)
$env:THINGS_REST_VIDEO_FPS = $Fps.ToString([Globalization.CultureInfo]::InvariantCulture)
$env:THINGS_REST_VIDEO_WIDTH = $Width.ToString([Globalization.CultureInfo]::InvariantCulture)
$env:THINGS_REST_VIDEO_HEIGHT = $Height.ToString([Globalization.CultureInfo]::InvariantCulture)
$env:THINGS_REST_VIDEO_FADE_IN = $FadeInSec.ToString([Globalization.CultureInfo]::InvariantCulture)
$env:THINGS_REST_VIDEO_FADE_OUT = $FadeOutSec.ToString([Globalization.CultureInfo]::InvariantCulture)
$env:THINGS_REST_VIDEO_WARMUP = $WarmupFrames.ToString([Globalization.CultureInfo]::InvariantCulture)
$env:THINGS_REST_VIDEO_SCENE = $Scene
$env:THINGS_REST_VIDEO_MOOD = $CorridorMood
$env:THINGS_REST_VIDEO_OVERRIDE_LIVE = if ($UseLiveSceneOverride) { '1' } else { '0' }
$env:THINGS_REST_VIDEO_STILLS_DIR = if ([string]::IsNullOrWhiteSpace($StillsDir)) { '' } else { [IO.Path]::GetFullPath($StillsDir) }

$quitAfter = [int][Math]::Ceiling($DurationSec * $Fps) + $WarmupFrames + 600
Write-Host "Rendering Journey rest-site ambient video (scene=$Scene, mood=$CorridorMood, ${Width}x${Height}@${Fps}fps, ${DurationSec}s) -> $($env:THINGS_REST_VIDEO_OUT)"
& $GodotExe --path $ProbeDir --rendering-driver vulkan --fixed-fps $Fps --quit-after $quitAfter
if ($LASTEXITCODE -ne 0) {
    throw "Journey rest-site video export failed with exit code $LASTEXITCODE"
}
