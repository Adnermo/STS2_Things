[CmdletBinding()]
param(
    [ValidateSet('v111.1', 'v115.0')]
    [string]$TargetVersion = 'v115.0',

    [switch]$Render,

    [string]$DataDir = '',

    [string]$GameDir = '',

    [string]$ImplementationDll = '',

    [string]$PackagePck = '',

    [string]$OutputDir = '',

    [string]$GodotExe = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path

if ([string]::IsNullOrWhiteSpace($GameDir)) {
    $GameDir = 'D:\Steam\steamapps\common\Slay the Spire 2'
}
$GameDir = [IO.Path]::GetFullPath($GameDir)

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
            $DataDir = Join-Path $GameDir 'data_sts2_windows_x86_64'
        }
    }
}
$DataDir = [IO.Path]::GetFullPath($DataDir)

if ([string]::IsNullOrWhiteSpace($ImplementationDll)) {
    $ImplementationDll = Join-Path $Root "build\$TargetVersion\STS2_Things.dll"
}
$ImplementationDll = [IO.Path]::GetFullPath($ImplementationDll)

if ([string]::IsNullOrWhiteSpace($PackagePck)) {
    $candidates = @(
        (Join-Path $Root "build\$TargetVersion\STS2_Things.pck"),
        (Join-Path $Root 'build\v115.0\STS2_Things.pck'),
        (Join-Path $Root 'build\unified\STS2_Things.pck')
    ) | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
        ForEach-Object { Get-Item -LiteralPath $_ } |
        Sort-Object LastWriteTimeUtc -Descending
    if ($candidates) {
        $PackagePck = $candidates[0].FullName
    }
}

$candidateGamePck = Join-Path (Split-Path $DataDir -Parent) 'SlayTheSpire2.pck'
if (-not (Test-Path -LiteralPath $candidateGamePck -PathType Leaf)) {
    $candidateGamePck = Join-Path $GameDir 'SlayTheSpire2.pck'
}

if ([string]::IsNullOrWhiteSpace($GodotExe)) {
    foreach ($cand in @(
        $env:GODOT_4_5_1_MONO,
        'D:\Godot\Godot_v4.5.1-stable_mono_win64_console.exe',
        'D:\Download\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64_console.exe'
    )) {
        if (-not [string]::IsNullOrWhiteSpace($cand) -and (Test-Path -LiteralPath $cand -PathType Leaf)) {
            $GodotExe = [IO.Path]::GetFullPath($cand)
            break
        }
    }
}

$probeDir = Join-Path $Root 'tools\ChristmasHatProbe'
if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $probeDir "out\$TargetVersion"
}
else {
    $OutputDir = [IO.Path]::GetFullPath($OutputDir)
}
New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

$probeCsproj = Join-Path $probeDir 'ChristmasHatProbe.csproj'

Write-Host "Building ChristmasHatProbe against $TargetVersion..."
Remove-Item Env:DOTNET_ROOT, Env:DOTNET_MULTILEVEL_LOOKUP -ErrorAction SilentlyContinue
& 'C:\Program Files\dotnet\dotnet.exe' build $probeCsproj -c Debug --nologo `
    "/p:Sts2TargetVersion=$TargetVersion" `
    "/p:Sts2DataDir=$DataDir" `
    "/p:RuntimeDependencyDir=$DataDir" `
    "/p:ImplementationDll=$ImplementationDll"
if ($LASTEXITCODE -ne 0) {
    throw "ChristmasHatProbe build failed with exit code $LASTEXITCODE"
}

$env:THINGS_VANILLA_PCK = [IO.Path]::GetFullPath($candidateGamePck)
$env:THINGS_PROBE_PCK = $PackagePck
$env:THINGS_PROBE_OUTPUT = $OutputDir
$env:THINGS_CHRISTMAS_HAT_RENDER = if ($Render) { '1' } else { '0' }

$env:DOTNET_ROOT = Join-Path $Root '.tmp\dotnet9'
$env:DOTNET_MULTILEVEL_LOOKUP = '0'

$stdout = Join-Path $OutputDir 'probe.stdout.log'
$stderr = Join-Path $OutputDir 'probe.stderr.log'

$godotArgs = if ($Render) {
    @('--path', ('"' + $probeDir + '"'), '--rendering-driver', 'vulkan')
}
else {
    @('--headless', '--path', ('"' + $probeDir + '"'), '--rendering-method', 'gl_compatibility')
}

Write-Host "Running ChristmasHatProbe ($TargetVersion, Render=$Render) -> $OutputDir"
$process = Start-Process -FilePath $GodotExe -ArgumentList $godotArgs -WorkingDirectory $probeDir `
    -WindowStyle Hidden -RedirectStandardOutput $stdout -RedirectStandardError $stderr -PassThru
$procHandle = $process.Handle
try {
    if (-not $process.WaitForExit(180000)) {
        try { Stop-Process -Id $process.Id -Force } catch {}
        throw 'ChristmasHatProbe timed out after 180s'
    }
    $process.WaitForExit()
    $process.Refresh()
    if (Test-Path -LiteralPath $stdout) { Get-Content -LiteralPath $stdout -Tail 15 -Encoding UTF8 }
    if (-not (Select-String -LiteralPath $stdout -Pattern 'Christmas Hat probe: PASS' -Quiet)) {
        if (Test-Path -LiteralPath $stderr) { Get-Content -LiteralPath $stderr -Tail 40 -Encoding UTF8 }
        throw 'Missing PASS marker in ChristmasHatProbe output'
    }
    if ($null -ne $process.ExitCode -and $process.ExitCode -ne 0) {
        if (Test-Path -LiteralPath $stderr) { Get-Content -LiteralPath $stderr -Tail 40 -Encoding UTF8 }
        throw "ChristmasHatProbe exited with code $($process.ExitCode)"
    }
}
finally {
    if (-not $process.HasExited) {
        try { Stop-Process -Id $process.Id -Force } catch {}
    }
}

if ($Render) {
    $composeScript = Join-Path $probeDir 'compose_christmas_hat_sheets.py'
    & python $composeScript $OutputDir
    if ($LASTEXITCODE -ne 0) {
        throw "compose_christmas_hat_sheets.py failed with exit code $LASTEXITCODE"
    }
}
