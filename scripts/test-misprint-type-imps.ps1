[CmdletBinding()]
param(
    [ValidateSet('v111.1', 'v114.0')][string]$TargetVersion = 'v114.0',
    [string]$DataDir = '',
    [string]$RuntimeDependencyDir = '',
    [string]$ImplementationDll = '',
    [string]$PackagePck = '',
    [string]$OutputDir = 'build\misprint-type-imps-verify',
    [string]$GodotExe = '',
    [string]$PythonExe = '',
    [switch]$RenderPreview,
    [switch]$RenderGif
)
$ErrorActionPreference = 'Stop'

function Resolve-PillowPython {
    param([string]$Requested)

    $candidates = @()
    if (-not [string]::IsNullOrWhiteSpace($Requested)) {
        $candidates += $Requested
    }
    if (-not [string]::IsNullOrWhiteSpace($env:STS2_PYTHON)) {
        $candidates += $env:STS2_PYTHON
    }

    # Prefer deterministic runtime ahead of PATH so Windows Store aliases cannot hijack execution.
    $candidates += (Join-Path $env:USERPROFILE `
        '.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe')

    foreach ($name in 'python.exe', 'python3.exe', 'python') {
        $command = Get-Command $name -CommandType Application -ErrorAction SilentlyContinue |
            Select-Object -First 1
        if ($null -ne $command) {
            $candidates += $command.Source
        }
    }

    $localPrograms = Join-Path $env:LOCALAPPDATA 'Programs\Python'
    if (Test-Path -LiteralPath $localPrograms -PathType Container) {
        $candidates += Get-ChildItem -LiteralPath $localPrograms -Filter 'python.exe' `
            -File -Recurse -ErrorAction SilentlyContinue |
            Sort-Object FullName -Descending |
            Select-Object -ExpandProperty FullName
    }

    foreach ($candidate in ($candidates | Where-Object { $_ } | Select-Object -Unique)) {
        $path = $candidate
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
            $command = Get-Command $path -CommandType Application -ErrorAction SilentlyContinue |
                Select-Object -First 1
            if ($null -eq $command) {
                continue
            }
            $path = $command.Source
        }

        $probe = & $path -X utf8 -c `
            'import sys, PIL; assert sys.version_info >= (3, 10); print(sys.executable)' `
            2>$null | Select-Object -Last 1
        if ($LASTEXITCODE -eq 0 -and -not [string]::IsNullOrWhiteSpace($probe)) {
            return (Resolve-Path -LiteralPath $path).Path
        }
    }

    $launcher = Get-Command 'py.exe' -CommandType Application -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($null -ne $launcher) {
        $launchedPath = & $launcher.Source -3 -X utf8 -c `
            'import sys, PIL; assert sys.version_info >= (3, 10); print(sys.executable)' `
            2>$null | Select-Object -Last 1
        if ($LASTEXITCODE -eq 0 -and (Test-Path -LiteralPath $launchedPath -PathType Leaf)) {
            return (Resolve-Path -LiteralPath $launchedPath).Path
        }
    }

    throw 'Python 3.10+ with Pillow was not found. Pass -PythonExe or set STS2_PYTHON.'
}

$taskRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$taskProbe = Join-Path $taskRoot 'tools\CaveGodProbe'
$taskEvidence = if ([IO.Path]::IsPathRooted($OutputDir)) { [IO.Path]::GetFullPath($OutputDir) } else { [IO.Path]::GetFullPath((Join-Path $taskRoot $OutputDir)) }
$subDir = if ($RenderGif) { 'gif' } elseif ($RenderPreview) { 'preview' } else { 'actions' }
$taskOutput = Join-Path $taskEvidence $subDir
New-Item -ItemType Directory -Path $taskOutput -Force | Out-Null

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
        (Join-Path $taskRoot 'build\v114.0\STS2_Things.pck'),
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

Remove-Item Env:DOTNET_ROOT, Env:DOTNET_MULTILEVEL_LOOKUP -ErrorAction SilentlyContinue
& 'C:\Program Files\dotnet\dotnet.exe' build (Join-Path $taskProbe 'CaveGodProbe.csproj') -c Debug --nologo "/p:Sts2TargetVersion=$TargetVersion" "/p:Sts2DataDir=$DataDir" "/p:RuntimeDependencyDir=$RuntimeDependencyDir" "/p:ImplementationDll=$taskImplementation"
if ($LASTEXITCODE -ne 0) { throw 'MisprintTypeImps probe compile failed.' }

. (Join-Path $PSScriptRoot 'Invoke-GodotProcess.ps1')
$env:DOTNET_ROOT = Join-Path $taskRoot '.tmp\dotnet9'
$env:DOTNET_MULTILEVEL_LOOKUP = '0'

$modeFlag = if ($RenderGif) { '--misprint-type-imps-gif' } elseif ($RenderPreview) { '--misprint-type-imps-preview' } else { '--misprint-type-imps-actions' }
$timeoutMs = if ($RenderGif) { 240000 } else { 180000 }
$taskArgs = @('--path', $taskProbe, '--rendering-method', 'gl_compatibility', '--', $modeFlag, '--misprint-type-imps-output', $taskOutput)
$taskStdout = Join-Path $taskOutput "probe-$TargetVersion.stdout.log"
$taskStderr = Join-Path $taskOutput "probe-$TargetVersion.stderr.log"
$taskRun = Start-HeadlessSafeProcess -FilePath $GodotExe -ArgumentList $taskArgs -TimeoutMs $timeoutMs -StdoutPath $taskStdout -StderrPath $taskStderr
if ($taskRun.TimedOut) { throw "MisprintTypeImps $subDir probe timed out." }
Get-Content -LiteralPath $taskStdout -Tail 32
if ($taskRun.ExitCode -ne 0) {
    Get-Content -LiteralPath $taskStderr -TotalCount 30
    throw "MisprintTypeImps $subDir probe failed: $($taskRun.ExitCode)"
}
$taskErrors = Select-String -LiteralPath $taskStderr -Pattern '^ERROR:|SCRIPT ERROR'
if ($taskErrors) {
    $taskErrors | Select-Object -First 10 | ForEach-Object { Write-Output $_.Line }
    throw "MisprintTypeImps $subDir probe logged Godot runtime errors; see $taskStderr"
}

$expectedPass = if ($RenderGif) {
    'ThingsMisprintTypeImp gif render: PASS'
}
elseif ($RenderPreview) {
    'ThingsMisprintTypeImp preview render: PASS'
}
else {
    'ThingsMisprintTypeImp action regression: PASS'
}
if (-not (Select-String -LiteralPath $taskStdout -Pattern $expectedPass -Quiet)) {
    throw "MisprintTypeImps $subDir probe did not report expected PASS marker '$expectedPass'."
}

if ($RenderPreview) {
    foreach ($still in @(
        '01_idle_dual_stamps.png',
        '02_type_slam_impact.png',
        '03_ink_roller_flurry.png',
        '04_stamp_swap_midflip.png',
        '05_swapped_and_die.png',
        'contact_sheet_2x2.png'
    )) {
        $stillPath = Join-Path $taskOutput $still
        if (-not (Test-Path -LiteralPath $stillPath -PathType Leaf)) {
            throw "MisprintTypeImps preview missing expected image: $stillPath"
        }
    }
    Write-Output "Verified 5 1080p preview stills + contact_sheet_2x2.png under $taskOutput"
}

if ($RenderGif) {
    $framesDir = Join-Path $taskOutput 'gif_frames'
    $gifPath = Join-Path $taskOutput 'misprint-type-imps-showcase.gif'
    $decodeCheckPath = Join-Path $taskOutput 'misprint-type-imps-gif-decode-check.png'
    $resolvedPython = Resolve-PillowPython -Requested $PythonExe

    $pyEncode = @'
import glob
import os
import sys
from PIL import Image, ImageDraw, ImageStat

frames_dir, gif_path, contact_path = sys.argv[1], sys.argv[2], sys.argv[3]
frame_paths = sorted(glob.glob(os.path.join(frames_dir, "frame_*.png")))
if len(frame_paths) < 60:
    raise RuntimeError(f"Expected >= 60 rendered frames in {frames_dir}, found {len(frame_paths)}")

rgb_frames = []
for p in frame_paths:
    with Image.open(p) as im:
        rgb_frames.append(im.convert("RGB").resize((640, 360), Image.Resampling.LANCZOS))

w, h = rgb_frames[0].size

# Build a locked 192-color adaptive master palette from 16 evenly spaced key frames
# so crimson/cobalt stamps, woodblock VFX, warm Infinite Library walls, and 4 heroes never flicker.
sample_count = min(16, len(rgb_frames))
sample_indices = sorted({int(round(i * (len(rgb_frames) - 1) / max(1, sample_count - 1))) for i in range(sample_count)})
thumb_w, thumb_h = max(160, w // 4), max(90, h // 4)
cols = 4
rows = (len(sample_indices) + cols - 1) // cols
palette_montage = Image.new("RGB", (cols * thumb_w, rows * thumb_h))
for idx, fi in enumerate(sample_indices):
    r, c = divmod(idx, cols)
    palette_montage.paste(rgb_frames[fi].resize((thumb_w, thumb_h), Image.Resampling.LANCZOS), (c * thumb_w, r * thumb_h))

master_palette = palette_montage.convert("P", palette=Image.Palette.ADAPTIVE, colors=192)
quantized = [fr.quantize(palette=master_palette, dither=Image.Dither.NONE) for fr in rgb_frames]

# Encode at exact 20 FPS (50 ms/frame), infinite loop, delta-optimized for crisp gouache & ~9 MB size
quantized[0].save(
    gif_path,
    save_all=True,
    append_images=quantized[1:],
    duration=50,
    loop=0,
    optimize=True,
)

# Decode verification + 4x2 contact-sheet check from the actual written GIF
with Image.open(gif_path) as decoded:
    if not getattr(decoded, "is_animated", False):
        raise RuntimeError("Encoded GIF is not animated!")
    n_frames = decoded.n_frames
    if n_frames != len(rgb_frames):
        raise RuntimeError(f"Decoded GIF frame count mismatch: got {n_frames}, expected {len(rgb_frames)}")
    if decoded.size != (w, h):
        raise RuntimeError(f"Decoded GIF size mismatch: got {decoded.size}, expected {(w, h)}")

    check_count = 8
    check_indices = [int(round(i * (n_frames - 1) / (check_count - 1))) for i in range(check_count)]
    tile_w, tile_h = 480, 270
    sheet = Image.new("RGB", (tile_w * 4, tile_h * 2), (18, 15, 13))
    draw = ImageDraw.Draw(sheet)

    for slot, fi in enumerate(check_indices):
        decoded.seek(fi)
        frame_rgb = decoded.convert("RGB")
        stat = ImageStat.Stat(frame_rgb)
        mean_luma = sum(stat.mean) / 3.0
        mean_std = sum(stat.stddev) / 3.0
        if mean_luma < 5.0 or mean_std < 2.0:
            raise RuntimeError(f"Decoded GIF frame #{fi} appears blank/flat (luma={mean_luma:.2f}, std={mean_std:.2f})")

        r, c = divmod(slot, 4)
        tile = frame_rgb.resize((tile_w, tile_h), Image.Resampling.LANCZOS)
        sheet.paste(tile, (c * tile_w, r * tile_h))
        draw.rectangle([c * tile_w + 6, r * tile_h + 6, c * tile_w + 132, r * tile_h + 26], fill=(16, 14, 12))
        draw.text((c * tile_w + 12, r * tile_h + 10), f"F{fi:03d} ({fi * 0.05:.2f}s)", fill=(244, 231, 207))

    for cx in (tile_w, tile_w * 2, tile_w * 3):
        draw.line([(cx, 0), (cx, tile_h * 2)], fill=(12, 10, 9), width=2)
    draw.line([(0, tile_h), (tile_w * 4, tile_h)], fill=(12, 10, 9), width=2)
    sheet.save(contact_path)

size_kb = os.path.getsize(gif_path) / 1024.0
print(f"MisprintTypeImps GIF encode & decode check: PASS ({n_frames} frames @ 20 FPS, {w}x{h}, {size_kb:.1f} KB)")
print(f"  GIF: {gif_path}")
print(f"  Decode sheet: {contact_path}")
'@

    $encodeScript = Join-Path $taskOutput '_encode_gif.py'
    [System.IO.File]::WriteAllText($encodeScript, $pyEncode, (New-Object System.Text.UTF8Encoding($false)))
    & $resolvedPython -X utf8 $encodeScript $framesDir $gifPath $decodeCheckPath
    if ($LASTEXITCODE -ne 0) {
        throw 'MisprintTypeImps GIF encoding or decode check failed.'
    }
}
