[CmdletBinding()]
param(
    [ValidateSet('v111.1', 'v115.0')][string]$TargetVersion = 'v115.0',
    [string]$DataDir = '',
    [string]$RuntimeDependencyDir = '',
    [string]$ImplementationDll = '',
    [string]$PackagePck = '',
    [string]$OutputDir = 'build\corsair-galleon-verify',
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
        (Join-Path $taskRoot 'build\v115.0\STS2_Things.pck'),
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
if ($LASTEXITCODE -ne 0) { throw 'CorsairGalleon probe compile failed.' }

. (Join-Path $PSScriptRoot 'Invoke-GodotProcess.ps1')
$env:DOTNET_ROOT = Join-Path $taskRoot '.tmp\dotnet9'
$env:DOTNET_MULTILEVEL_LOOKUP = '0'

$modeFlag = if ($RenderGif) { '--corsair-galleon-gif' } elseif ($RenderPreview) { '--corsair-galleon-preview' } else { '--corsair-galleon' }
$timeoutMs = if ($RenderGif) { 300000 } else { 180000 }
$taskArgs = @('--path', $taskProbe, '--rendering-method', 'gl_compatibility', '--', $modeFlag, '--corsair-galleon-output', $taskOutput)
$taskStdout = Join-Path $taskOutput "probe-$TargetVersion.stdout.log"
$taskStderr = Join-Path $taskOutput "probe-$TargetVersion.stderr.log"
$taskRun = Start-HeadlessSafeProcess -FilePath $GodotExe -ArgumentList $taskArgs -TimeoutMs $timeoutMs -StdoutPath $taskStdout -StderrPath $taskStderr
if ($taskRun.TimedOut) { throw "CorsairGalleon $subDir probe timed out." }
Get-Content -LiteralPath $taskStdout -Tail 40
if ($taskRun.ExitCode -ne 0) {
    Get-Content -LiteralPath $taskStderr -TotalCount 40
    throw "CorsairGalleon $subDir probe failed: $($taskRun.ExitCode)"
}

# Strict stderr empty check (zero Godot warnings/errors/script faults allowed)
$stderrRaw = if (Test-Path -LiteralPath $taskStderr -PathType Leaf) { Get-Content -LiteralPath $taskStderr -Raw } else { '' }
if (-not [string]::IsNullOrWhiteSpace($stderrRaw)) {
    Get-Content -LiteralPath $taskStderr -TotalCount 40 | ForEach-Object { Write-Output $_ }
    throw "CorsairGalleon $subDir probe produced non-empty stderr ($($stderrRaw.Length) chars); see $taskStderr"
}

$expectedPass = if ($RenderGif) {
    'ThingsCorsairGalleon gif render: PASS'
}
elseif ($RenderPreview) {
    'ThingsCorsairGalleon preview render: PASS'
}
else {
    'ThingsCorsairGalleon action regression: PASS'
}
if (-not (Select-String -LiteralPath $taskStdout -Pattern ([regex]::Escape($expectedPass)) -Quiet)) {
    throw "CorsairGalleon $subDir probe did not report expected PASS marker '$expectedPass'."
}

if ($RenderPreview) {
    foreach ($still in @(
        '01_opening_idle.png',
        '02_zipline_slide_mid.png',
        '03_all_five_variants_board.png',
        '04_broadside_and_snap.png',
        '05_all_severed_reeling.png',
        'contact_sheet_2x2.png'
    )) {
        $stillPath = Join-Path $taskOutput $still
        if (-not (Test-Path -LiteralPath $stillPath -PathType Leaf)) {
            throw "CorsairGalleon preview missing expected image: $stillPath"
        }
    }
    Write-Output "Verified 5 1080p preview stills + contact_sheet_2x2.png under $taskOutput"
}

if ($RenderGif) {
    $panoFramesDir = Join-Path $taskOutput 'gif_frames'
    $closeFramesDir = Join-Path $taskOutput 'gif_closeup_frames'
    $panoGifPath = Join-Path $taskOutput 'corsair-galleon-panoramic.gif'
    $panoDecodePath = Join-Path $taskOutput 'gif_panoramic_decode.png'
    $panoDensePath = Join-Path $taskOutput 'gif_panoramic_dense_strip.png'
    $closeGifPath = Join-Path $taskOutput 'corsair-galleon-closeup.gif'
    $closeDecodePath = Join-Path $taskOutput 'gif_closeup_decode.png'
    $closeDensePath = Join-Path $taskOutput 'gif_closeup_dense_strip.png'
    $resolvedPython = Resolve-PillowPython -Requested $PythonExe

    $pyEncode = @'
import glob
import os
import sys
from PIL import Image, ImageDraw, ImageStat

(
    pano_dir,
    close_dir,
    pano_gif_path,
    pano_decode_path,
    pano_dense_path,
    close_gif_path,
    close_decode_path,
    close_dense_path,
) = sys.argv[1:9]

pano_paths = sorted(glob.glob(os.path.join(pano_dir, "frame_*.png")))
if len(pano_paths) < 120:
    raise RuntimeError(f"Expected >= 120 panoramic frames in {pano_dir}, found {len(pano_paths)}")

close_paths = sorted(glob.glob(os.path.join(close_dir, "frame_*.png")))
use_native_closeup = len(close_paths) == len(pano_paths)


def build_contact_sheet(decoded, n_frames, cols, rows, tile_w, tile_h, out_path, label):
    count = cols * rows
    indices = [int(round(i * (n_frames - 1) / max(1, count - 1))) for i in range(count)]
    sheet = Image.new("RGB", (tile_w * cols, tile_h * rows), (16, 18, 22))
    draw = ImageDraw.Draw(sheet)

    for slot, fi in enumerate(indices):
        decoded.seek(fi)
        frame_rgb = decoded.convert("RGB")
        stat = ImageStat.Stat(frame_rgb)
        mean_luma = sum(stat.mean) / 3.0
        mean_std = sum(stat.stddev) / 3.0
        if mean_luma < 5.0 or mean_std < 2.0:
            raise RuntimeError(
                f"{label}: Decoded GIF frame #{fi} appears blank/flat "
                f"(luma={mean_luma:.2f}, std={mean_std:.2f})"
            )

        r, c = divmod(slot, cols)
        tile = (
            frame_rgb
            if frame_rgb.size == (tile_w, tile_h)
            else frame_rgb.resize((tile_w, tile_h), Image.Resampling.LANCZOS)
        )
        sheet.paste(tile, (c * tile_w, r * tile_h))
        badge_w = min(tile_w - 8, 128)
        draw.rectangle(
            [c * tile_w + 4, r * tile_h + 4, c * tile_w + 4 + badge_w, r * tile_h + 22],
            fill=(14, 16, 20),
        )
        draw.text(
            (c * tile_w + 9, r * tile_h + 7),
            f"F{fi:03d} ({fi * 0.05:.2f}s)",
            fill=(244, 234, 210),
        )

    for c in range(1, cols):
        draw.line([(c * tile_w, 0), (c * tile_w, tile_h * rows)], fill=(10, 12, 14), width=2)
    for r in range(1, rows):
        draw.line([(0, r * tile_h), (tile_w * cols, r * tile_h)], fill=(10, 12, 14), width=2)

    sheet.save(out_path)


def encode_and_verify(rgb_frames, gif_path, decode_path, dense_path, tile_size, dense_tile_size, label):
    w, h = rgb_frames[0].size

    # Locked 224-color adaptive master palette from 16 evenly spaced key frames so sunlit blue sea,
    # ruined mahogany sill, braided hemp zip-lines, golden sparks, back-blast bursts & all 5 bot coats
    # animate cleanly with zero palette flicker.
    sample_count = min(16, len(rgb_frames))
    sample_indices = sorted(
        {int(round(i * (len(rgb_frames) - 1) / max(1, sample_count - 1))) for i in range(sample_count)}
    )
    thumb_w, thumb_h = max(120, w // 4), max(68, h // 4)
    cols = 4
    rows = (len(sample_indices) + cols - 1) // cols
    palette_montage = Image.new("RGB", (cols * thumb_w, rows * thumb_h))
    for idx, fi in enumerate(sample_indices):
        r, c = divmod(idx, cols)
        palette_montage.paste(
            rgb_frames[fi].resize((thumb_w, thumb_h), Image.Resampling.LANCZOS),
            (c * thumb_w, r * thumb_h),
        )

    master_palette = palette_montage.convert("P", palette=Image.Palette.ADAPTIVE, colors=224)
    quantized = [fr.quantize(palette=master_palette, dither=Image.Dither.NONE) for fr in rgb_frames]

    # Exact 20 FPS (50 ms/frame), infinite loop, delta-optimized
    quantized[0].save(
        gif_path,
        save_all=True,
        append_images=quantized[1:],
        duration=50,
        loop=0,
        optimize=True,
    )

    with Image.open(gif_path) as decoded:
        if not getattr(decoded, "is_animated", False):
            raise RuntimeError(f"{label}: Encoded GIF is not animated!")
        n_frames = decoded.n_frames
        if n_frames != len(rgb_frames):
            raise RuntimeError(
                f"{label}: Decoded GIF frame count mismatch: got {n_frames}, expected {len(rgb_frames)}"
            )
        if decoded.size != (w, h):
            raise RuntimeError(
                f"{label}: Decoded GIF size mismatch: got {decoded.size}, expected {(w, h)}"
            )

        # 4x2 (8-frame) overview decode contact sheet
        build_contact_sheet(decoded, n_frames, 4, 2, tile_size[0], tile_size[1], decode_path, label)
        # 6x4 (24-frame) dense timeline review strip (~0.35s cadence across full reel)
        build_contact_sheet(decoded, n_frames, 6, 4, dense_tile_size[0], dense_tile_size[1], dense_path, label)

    size_kb = os.path.getsize(gif_path) / 1024.0
    print(f"CorsairGalleon {label} GIF encode & decode check: PASS ({n_frames} frames @ 20 FPS, {w}x{h}, {size_kb:.1f} KB)")
    print(f"  GIF:         {gif_path}")
    print(f"  Decode 4x2:  {decode_path}")
    print(f"  Dense 6x4:   {dense_path}")


pano_frames = []
close_frames = []
fallback_crop_box = (380, 20, 956, 425)  # 760..1912, 40..850 scaled to 960x540

for i, p in enumerate(pano_paths):
    with Image.open(p) as im:
        src = im.convert("RGB")
        if src.size != (960, 540):
            src = src.resize((960, 540), Image.Resampling.LANCZOS)
        pano_frames.append(src)
        if not use_native_closeup:
            close_frames.append(src.crop(fallback_crop_box).resize((768, 540), Image.Resampling.LANCZOS))

if use_native_closeup:
    for p in close_paths:
        with Image.open(p) as im:
            src = im.convert("RGB")
            if src.size != (768, 540):
                src = src.resize((768, 540), Image.Resampling.LANCZOS)
            close_frames.append(src)

encode_and_verify(
    pano_frames,
    pano_gif_path,
    pano_decode_path,
    pano_dense_path,
    tile_size=(480, 270),
    dense_tile_size=(320, 180),
    label="panoramic",
)
encode_and_verify(
    close_frames,
    close_gif_path,
    close_decode_path,
    close_dense_path,
    tile_size=(384, 270),
    dense_tile_size=(256, 180),
    label="closeup",
)
'@

    $encodeScript = Join-Path $taskOutput '_encode_gif.py'
    [System.IO.File]::WriteAllText($encodeScript, $pyEncode, (New-Object System.Text.UTF8Encoding($false)))
    & $resolvedPython -X utf8 $encodeScript `
        $panoFramesDir $closeFramesDir `
        $panoGifPath $panoDecodePath $panoDensePath `
        $closeGifPath $closeDecodePath $closeDensePath
    if ($LASTEXITCODE -ne 0) {
        throw 'CorsairGalleon GIF encoding or decode check failed.'
    }
}
