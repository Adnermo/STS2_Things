param(
    [string]$BuildDir = "",
    [string]$GameDir = "",
    [string]$Ig2Dir = "",
    [string]$OutDir = "",
    [string]$GodotExe = "D:\Godot\Godot_v4.5.1-stable_mono_win64_console.exe",
    [switch]$SkipExporterBuild
)

$ErrorActionPreference = "Stop"

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
if (-not $BuildDir) { $BuildDir = Join-Path $RepoRoot "build\v115.0" }
if (-not $OutDir)   { $OutDir   = Join-Path $RepoRoot "docs\intentgraph-web" }

if (-not $GameDir) {
    $candidates = @(
        "D:\Things\Things-Workspace\STS2-MCP\.state\runtimes\v115\00ba6d0a8508\game",
        "D:\Steam\steamapps\common\Slay the Spire 2"
    )
    foreach ($c in $candidates) {
        if (Test-Path (Join-Path $c "SlayTheSpire2.pck")) {
            $GameDir = $c
            break
        }
    }
}
if (-not $GameDir -or -not (Test-Path (Join-Path $GameDir "SlayTheSpire2.pck"))) {
    throw "Could not locate SlayTheSpire2.pck. Pass -GameDir explicitly."
}

if (-not $Ig2Dir) {
    $ig2Candidates = @(
        "D:\Steam\steamapps\workshop\content\2868840\3747528152",
        (Join-Path $GameDir "mods\intentgraph2")
    )
    foreach ($c in $ig2Candidates) {
        if (Test-Path (Join-Path $c "intentgraph2.json")) {
            $Ig2Dir = $c
            break
        }
    }
}
if (-not $Ig2Dir -or -not (Test-Path (Join-Path $Ig2Dir "intentgraph2.json"))) {
    throw "Could not locate intentgraph2 mod directory. Pass -Ig2Dir explicitly."
}

$GamePck = Join-Path $GameDir "SlayTheSpire2.pck"
$Sts2DataDir = Join-Path $GameDir "data_sts2_windows_x86_64"
$ExporterDir = Join-Path $RepoRoot "tools\IntentGraphWebExporter"
$TmpDir = Join-Path $RepoRoot ".tmp\intentgraph-web-export"
New-Item -ItemType Directory -Force -Path $TmpDir | Out-Null
$RawJsonPath = Join-Path $TmpDir "raw_export.json"
$AssetsDir = Join-Path $OutDir "assets"

$DotnetDir = Join-Path $RepoRoot ".tmp\dotnet9"
if (Test-Path (Join-Path $DotnetDir "dotnet.exe")) {
    $env:DOTNET_ROOT = $DotnetDir
    $env:DOTNET_MULTILEVEL_LOOKUP = "0"
    $env:PATH = "$DotnetDir;$env:PATH"
    $DotnetExe = Join-Path $DotnetDir "dotnet.exe"
} else {
    $DotnetExe = "dotnet"
}

Write-Host "[1/3] Exporter project: $ExporterDir"
if (-not $SkipExporterBuild) {
    & $DotnetExe build (Join-Path $ExporterDir "IntentGraphWebExporter.csproj") `
        -c Debug `
        /p:Sts2DataDir="$Sts2DataDir" `
        /p:RuntimeDependencyDir="$Sts2DataDir" `
        /p:NuGetAudit=false
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

$RepoSourceDir = Join-Path $RepoRoot "STS2_Things"

Write-Host "[2/3] Running Godot headless exporter against $BuildDir + $Ig2Dir (with live overlay from $RepoSourceDir) ..."
& $GodotExe --headless --path $ExporterDir -- `
    $BuildDir `
    $Ig2Dir `
    $GamePck `
    $AssetsDir `
    $RawJsonPath `
    $RepoSourceDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "[3/3] Building deduplicated web dataset ($OutDir\data.js) ..."
python -X utf8 (Join-Path $ExporterDir "build_web_data.py") `
    --repo-root $RepoRoot `
    --raw-json $RawJsonPath `
    --out-web-dir $OutDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Done! Open $(Join-Path $OutDir 'index.html') in any browser."
