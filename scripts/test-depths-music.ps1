[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$GameDir,
    [Parameter(Mandatory)][string]$GodotExe,
    [string]$DotnetExe = 'dotnet',
    [ValidateSet('v111.1', 'v114.0')][string]$TargetVersion = 'v114.0',
    [switch]$SkipExport
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$data = Join-Path $GameDir 'data_sts2_windows_x86_64'
$out = Join-Path $repo "build/depths-music/$TargetVersion"
New-Item -ItemType Directory -Force $out | Out-Null
$DotnetExe = (Get-Command $DotnetExe).Source
$env:DOTNET_ROOT = Split-Path $DotnetExe -Parent
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
. (Join-Path $PSScriptRoot 'Invoke-GodotProcess.ps1')
function Invoke-Checked([string]$Executable, [string[]]$Arguments, [string]$Log) {
    $result = Start-HeadlessSafeProcess -FilePath $Executable -ArgumentList $Arguments -TimeoutMs 900000 -StdoutPath $Log -StderrPath "$Log.stderr"
    if (Test-Path -LiteralPath "$Log.stderr") { Get-Content -LiteralPath "$Log.stderr" | Add-Content -LiteralPath $Log }
    if ($result.TimedOut -or $result.ExitCode -ne 0) {
        Get-Content $Log -Tail 25
        throw "Command failed or timed out ($($result.ExitCode)): $Executable; log: $Log"
    }
}
Invoke-Checked $DotnetExe @('run', '--project', "$repo/tools/DepthsMusicTests/DepthsMusicTests.csproj") "$out/sequence.log"
Invoke-Checked $DotnetExe @('build', "$repo/STS2_Things.csproj", '-c', 'Debug', "-p:Sts2GameDir=$GameDir", "-p:Sts2TargetVersion=$TargetVersion", '-p:InstallMod=false', '--nologo') "$out/build.log"
$pck = "$out/STS2_Things.pck"
if (-not $SkipExport) {
    Invoke-Checked $GodotExe @('--headless', '--editor', '--path', $repo, '--import', '--quit') "$out/import.log"
    Invoke-Checked $GodotExe @('--headless', '--editor', '--path', $repo, '--export-pack', 'STS2 PCK', $pck, '--quit') "$out/export.log"
}
if (-not (Test-Path -LiteralPath $pck)) { throw "Missing package: $pck" }
$audioProject = "$out/audio-project"
New-Item -ItemType Directory -Force $audioProject | Out-Null
@'
config_version=5
[audio]
driver/mix_rate=48000
'@ | Set-Content "$audioProject/project.godot"
Invoke-Checked $GodotExe @('--headless', '--path', $audioProject, '--script', "$repo/tools/DepthsMusicTests/sync_probe.gd", '--', "$repo/music/depths/release02") "$out/sync.log"
Invoke-Checked $GodotExe @('--headless', '--path', $audioProject, '--script', "$repo/tools/DepthsMusicTests/package_probe.gd", '--', $pck, "$repo/docs/depths-music-assets.json") "$out/package.log"
$implementation = "$repo/.godot/mono/temp/bin/Debug/STS2_Things.dll"
Invoke-Checked $DotnetExe @('build', "$repo/tools/DepthsProbe/DepthsProbe.csproj", '-c', 'Debug', "-p:Sts2TargetVersion=$TargetVersion", "-p:Sts2DataDir=$data", "-p:RuntimeDependencyDir=$data", "-p:ImplementationDll=$implementation", '--nologo') "$out/probe-build.log"
$env:THINGS_PROBE_GAME_PCK = Join-Path $GameDir 'SlayTheSpire2.pck'
$env:THINGS_PROBE_PCK = $pck
$env:THINGS_PROBE_OUTPUT = "$out/native-probe"
Invoke-Checked $GodotExe @('--headless', '--path', "$repo/tools/DepthsProbe", '--', '--depths-music-only') "$out/native.log"
foreach ($name in @('sync', 'package', 'native')) {
    if (Select-String "$out/$name.log" -Pattern 'ERROR:|SCRIPT ERROR|\[ERROR\]' -Quiet) { throw "Engine error: $out/$name.log" }
}
if (-not (Select-String "$out/native.log" -Pattern 'music stage probe: PASS' -Quiet)) { throw 'Missing native PASS marker' }
$evidence = [ordered]@{
    target = $TargetVersion
    game_dll_sha256 = (Get-FileHash "$data/sts2.dll").Hash
    implementation_sha256 = (Get-FileHash $implementation).Hash
    pck_sha256 = (Get-FileHash $pck).Hash
    validation = 'Sequence tests, engine mixing, packaged resource loading, native music notifications with FMOD Proxy double'
    live_game_playthrough = $false
    installed = $false
}
$evidence | ConvertTo-Json | Set-Content "$out/evidence.json"
Write-Output "PASS: Depths music; evidence and logs in $out. No installation or publication performed."
