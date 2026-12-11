[CmdletBinding()]
param(
    [ValidateSet('v111.1', 'v115.0')][string]$TargetVersion = 'v115.0',
    [string]$OutputDir = 'build/journey-monsters-gif-20261128',
    [ValidateSet('all', 'totems', 'arsonist', 'snuffer', 'eclipse', 'pocketwatch', 'vakuu_library')][string]$Only = 'all'
)
$ErrorActionPreference = 'Stop'
$taskRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$py = 'C:\Users\adner\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe'

$DataDir = 'D:\Things\Things-Workspace\STS2-MCP\.state\runtimes\v115\00ba6d0a8508\game\data_sts2_windows_x86_64'
if ($TargetVersion -eq 'v111.1') {
    $DataDir = 'D:\Things\Things-Workspace\STS2-MCP\.state\runtimes\v111.1\b0460083b012\game\data_sts2_windows_x86_64'
}
$DataDir = [IO.Path]::GetFullPath($DataDir)
$ImplementationDll = [IO.Path]::GetFullPath((Join-Path $taskRoot "build\$TargetVersion\STS2_Things.dll"))
$env:THINGS_PROBE_PCK = [IO.Path]::GetFullPath((Join-Path $taskRoot "build\$TargetVersion\STS2_Things.pck"))
$env:THINGS_JOURNEY_MONSTERS_GIF = '1'
if ($Only -ne 'all') { $env:THINGS_JOURNEY_ONLY = $Only } else { Remove-Item Env:THINGS_JOURNEY_ONLY -ErrorAction SilentlyContinue }

$GodotExe = 'D:\Godot\Godot_v4.5.1-stable_mono_win64_console.exe'
if (-not (Test-Path -LiteralPath $GodotExe -PathType Leaf)) {
    $GodotExe = 'D:\Download\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64_console.exe'
}

$env:PATH = 'C:/Program Files/dotnet;' + $env:PATH
Remove-Item Env:DOTNET_ROOT, Env:DOTNET_MULTILEVEL_LOOKUP -ErrorAction SilentlyContinue
& dotnet build (Join-Path $taskRoot 'tools/JourneyCorridorPreviewProbe/JourneyCorridorPreviewProbe.csproj') -c Debug --nologo "/p:ImplementationDll=$ImplementationDll" "/p:Sts2TargetVersion=$TargetVersion" "/p:Sts2DataDir=$DataDir" "/p:RuntimeDependencyDir=$DataDir"
if ($LASTEXITCODE -ne 0) { throw 'Journey corridor showcase probe build failed' }

$env:DOTNET_ROOT = Join-Path $taskRoot '.tmp\dotnet9'
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
$outRoot = if ([IO.Path]::IsPathRooted($OutputDir)) { [IO.Path]::GetFullPath($OutputDir) } else { [IO.Path]::GetFullPath((Join-Path $taskRoot $OutputDir)) }
$framesDir = Join-Path $outRoot 'frames'
$gifsDir = Join-Path $outRoot 'gifs'
New-Item -ItemType Directory -Path $framesDir, $gifsDir -Force | Out-Null
$env:THINGS_PROBE_OUTPUT = $framesDir

$arguments = @('--path', ('"' + (Join-Path $taskRoot 'tools/JourneyCorridorPreviewProbe') + '"'), '--rendering-method', 'gl_compatibility')
$stdout = Join-Path $outRoot 'render.stdout.log'
$stderr = Join-Path $outRoot 'render.stderr.log'
$process = Start-Process -FilePath $GodotExe -ArgumentList $arguments -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
try {
    if (-not $process.WaitForExit(600000)) { throw 'Journey corridor monster showcase timed out' }
    if (Select-String -LiteralPath $stderr -Pattern '^ERROR:|SCRIPT ERROR:' -Quiet) {
        Get-Content -LiteralPath $stderr -TotalCount 30
        throw 'Journey corridor monster showcase had stderr errors'
    }
    if (-not (Select-String -LiteralPath $stdout -Pattern 'Journey monsters showcase render: PASS' -Quiet)) {
        Get-Content -LiteralPath $stderr -TotalCount 30
        throw "Missing render PASS marker (ExitCode=$($process.ExitCode))"
    }
    Get-Content -LiteralPath $stdout -Tail 6
}
finally {
    if (-not $process.HasExited) { Stop-Process -InputObject $process }
    $process.Dispose()
    Remove-Item Env:THINGS_JOURNEY_MONSTERS_GIF -ErrorAction SilentlyContinue
}

& $py (Join-Path $taskRoot 'tools/JourneyCorridorPreviewProbe/pack_monster_gifs.py') $framesDir $gifsDir $Only
if ($LASTEXITCODE -ne 0) { throw 'GIF packing failed' }
