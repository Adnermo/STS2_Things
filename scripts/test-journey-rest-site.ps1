[CmdletBinding()]
param(
    [ValidateSet('v111.1', 'v114.0')]
    [string]$TargetVersion = 'v114.0',

    [string]$GameDir = $env:STS2_GAME_DIR,

    [string]$DataDir = $env:STS2_DATA_DIR,

    [string]$GodotExe = $env:GODOT_4_5_1_MONO,

    [switch]$MeasureOnly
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
        Join-Path $TaskRoot 'STS2-MCP\.state\runtimes\v114\0e151996c7aa\game'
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
$OutputDir = if ($MeasureOnly) {
    Join-Path $Root 'build\journey-rest-site\measure'
} else {
    Join-Path $Root "build\journey-rest-site\probe_$TargetVersion"
}

if (-not (Test-Path -LiteralPath $ModDll -PathType Leaf)) {
    throw "Missing built mod DLL: $ModDll (run scripts/build.ps1 -TargetVersion $TargetVersion first)."
}
if (-not (Test-Path -LiteralPath $ModPck -PathType Leaf)) {
    throw "Missing built mod PCK: $ModPck (run scripts/build.ps1 -TargetVersion $TargetVersion first)."
}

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

$portableDotnet = Join-Path $Root '.tmp\dotnet9'
if (Test-Path -LiteralPath $portableDotnet -PathType Container) {
    $env:DOTNET_ROOT = $portableDotnet
    $env:DOTNET_MULTILEVEL_LOOKUP = '0'
    $env:DOTNET_ROLL_FORWARD = 'Major'
}

$env:THINGS_PROBE_GAME_PCK = $GamePck
$env:THINGS_PROBE_PCK = $ModPck
$env:THINGS_PROBE_OUTPUT = $OutputDir
$env:THINGS_REST_MEASURE_ONLY = if ($MeasureOnly) { '1' } else { '0' }

Write-Host "Running JourneyRestSiteProbe ($TargetVersion) -> $OutputDir"
& $GodotExe --path $ProbeDir --rendering-driver vulkan --quit-after 3600
if ($LASTEXITCODE -ne 0) {
    throw "JourneyRestSiteProbe failed with exit code $LASTEXITCODE"
}
