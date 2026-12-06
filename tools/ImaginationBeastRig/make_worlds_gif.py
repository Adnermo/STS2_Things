"""Encode the direct-chain 7-worlds looping GIF & visual verification sheets from
`build/imagination-beast-actions/worlds-preview/` produced by `test-imagination-beast.ps1 -WorldsPreview`.

Outputs to `docs/previews/`:
  - `imagination-beast-worlds-direct-chain.gif` (720x436, 12 FPS, palettegen/paletteuse 2-pass ffmpeg)
  - `imagination-beast-worlds-7heroes-sheet.png` (4x2 contact sheet: 7 worlds 1P + opening progress strip)
  - `imagination-beast-worlds-4p-grounding-sheet.png` (3x2 contact sheet: all 6 new worlds with live 4P party!)
  - `imagination-beast-worlds-waves-sheet.png` (4x2 contact sheet: progressive opening 0/33/66/100% + mid-wave direct transitions!)
And decoded GIF verification contact sheet in `build/imagination-beast-actions/worlds-preview/worlds_gif_decoded_audit.png`.
"""
from __future__ import annotations

import json
import shutil
import subprocess
import tempfile
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
REPO_ROOT = HERE.parents[1]
SRC_DIR = REPO_ROOT / "build" / "imagination-beast-actions" / "worlds-preview"
PREV_DIR = REPO_ROOT / "docs" / "previews"


def _load_cjk_font(size: int) -> ImageFont.FreeTypeFont:
    for p in (
        r"C:\Windows\Fonts\msyhbd.ttc",
        r"C:\Windows\Fonts\msyh.ttc",
        r"C:\Windows\Fonts\simhei.ttf",
        r"C:\Windows\Fonts\consolab.ttf",
    ):
        if Path(p).exists():
            return ImageFont.truetype(p, size)
    return ImageFont.load_default()


def _truncate_text(dr: ImageDraw.ImageDraw, text: str, font: ImageFont.FreeTypeFont, max_w: int) -> str:
    if dr.textlength(text, font=font) <= max_w:
        return text
    ell = "…"
    while text and dr.textlength(text + ell, font=font) > max_w:
        text = text[:-1]
    return text + ell


def _make_grid(items: list[tuple[Path, str]], cols: int, tw: int, th: int, out_path: Path, banner_h: int = 28) -> None:
    rows = (len(items) + cols - 1) // cols
    pad = 10
    sheet = Image.new("RGB", (cols * tw + (cols + 1) * pad, rows * (th + banner_h) + (rows + 1) * pad), (12, 14, 22))
    dr = ImageDraw.Draw(sheet)
    font = _load_cjk_font(15)
    for idx, (path, label) in enumerate(items):
        r, c = divmod(idx, cols)
        x = pad + c * (tw + pad)
        y = pad + r * (th + banner_h + pad)
        dr.rectangle([x, y, x + tw, y + banner_h], fill=(20, 24, 38))
        dr.text((x + 10, y + 5), _truncate_text(dr, label, font, tw - 20), fill=(238, 244, 255), font=font)
        if path.exists():
            im = Image.open(path).convert("RGB").resize((tw, th), Image.Resampling.LANCZOS)
            sheet.paste(im, (x, y + banner_h))
        else:
            dr.rectangle([x, y + banner_h, x + tw, y + banner_h + th], fill=(40, 18, 22))
            dr.text((x + 16, y + banner_h + 16), f"MISSING: {path.name}", fill=(255, 130, 130), font=font)
    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_path, optimize=True)
    print(f"SAVED_SHEET {out_path.name} {sheet.size[0]}x{sheet.size[1]} ({out_path.stat().st_size} bytes)")


def _encode_gif(manifest: list[dict], out_gif: Path, w: int = 720, h: int = 405, bar_h: int = 31, fps: int = 12) -> None:
    font_title = _load_cjk_font(15)
    font_meta = _load_cjk_font(13)
    total = len(manifest)
    with tempfile.TemporaryDirectory(prefix="worlds_gif_") as tmp_str:
        tmp = Path(tmp_str)
        for i, entry in enumerate(manifest):
            src = SRC_DIR / entry["file"]
            frame = Image.open(src).convert("RGB").resize((w, h), Image.Resampling.LANCZOS)
            canvas = Image.new("RGB", (w, h + bar_h), (11, 14, 24))
            canvas.paste(frame, (0, bar_h))
            dr = ImageDraw.Draw(canvas)
            dr.line([(0, bar_h - 1), (w - 1, bar_h - 1)], fill=(64, 92, 138), width=1)
            counter = f"{i + 1:03d}/{total:03d}"
            cw = int(dr.textlength(counter, font=font_meta)) + 16
            title = _truncate_text(dr, entry["label"], font_title, w - cw - 18)
            dr.text((10, 6), title, fill=(236, 246, 255), font=font_title)
            dr.text((w - cw + 4, 8), counter, fill=(140, 198, 255), font=font_meta)
            canvas.save(tmp / f"f_{i:04d}.png")

        ffmpeg = shutil.which("ffmpeg")
        if ffmpeg:
            pal = tmp / "palette.png"
            subprocess.run([
                ffmpeg, "-y", "-framerate", str(fps), "-i", str(tmp / "f_%04d.png"),
                "-vf", "palettegen=max_colors=192:stats_mode=diff", str(pal),
            ], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            subprocess.run([
                ffmpeg, "-y", "-framerate", str(fps), "-i", str(tmp / "f_%04d.png"),
                "-i", str(pal),
                "-lavfi", "paletteuse=dither=bayer:bayer_scale=3:diff_mode=rectangle",
                "-loop", "0", str(out_gif),
            ], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        else:
            imgs = [Image.open(tmp / f"f_{i:04d}.png").quantize(colors=192, method=Image.Quantize.MEDIANCUT) for i in range(total)]
            imgs[0].save(out_gif, save_all=True, append_images=imgs[1:], duration=int(round(1000 / fps)), loop=0, optimize=True)

    print(f"ENCODED_GIF {out_gif.name} {w}x{h + bar_h} frames={total} fps={fps} bytes={out_gif.stat().st_size}")


def _decode_audit_sheet(gif_path: Path, out_path: Path) -> None:
    im = Image.open(gif_path)
    n = getattr(im, "n_frames", 1)
    picks = [min(n - 1, int(round(i * (n - 1) / 7.0))) for i in range(8)]
    tiles: list[Image.Image] = []
    for fidx in picks:
        im.seek(fidx)
        tiles.append(im.convert("RGB").resize((460, 279), Image.Resampling.LANCZOS))
    pad = 8
    cols, rows = 4, 2
    sheet = Image.new("RGB", (cols * 460 + (cols + 1) * pad, rows * 279 + (rows + 1) * pad), (10, 12, 18))
    for i, t in enumerate(tiles):
        r, c = divmod(i, cols)
        sheet.paste(t, (pad + c * (460 + pad), pad + r * (279 + pad)))
    sheet.save(out_path, optimize=True)
    print(f"DECODED_AUDIT {out_path.name} ({n} total frames sampled -> {picks})")


def main() -> None:
    PREV_DIR.mkdir(parents=True, exist_ok=True)
    manifest = json.loads((SRC_DIR / "frames.json").read_text(encoding="utf-8"))

    # 1. Looping GIF of random non-Starry progressive opening + direct 7-world radial chain
    gif_out = PREV_DIR / "imagination-beast-worlds-direct-chain.gif"
    _encode_gif(manifest, gif_out, w=720, h=405, bar_h=31, fps=12)
    _decode_audit_sheet(gif_out, SRC_DIR / "worlds_gif_decoded_audit.png")

    # 2. All 8 Worlds Hero Sheet (2 cols x 4 rows — clean ripple-free whales incl. Realism!)
    heroes = [
        (SRC_DIR / "world_starry_night_hero.png", "01 · 星夜之兽 · 梵高星夜走廊（固定3回合开场）"),
        (SRC_DIR / "world_collage_hero.png",      "02 · 拼贴之兽 · 维多利亚剪报戏台（新世界）"),
        (SRC_DIR / "world_picasso_hero.png",      "03 · 立体之兽 · 立体主义地中海画室（新世界）"),
        (SRC_DIR / "world_inkwash_hero.png",      "04 · 水墨之兽 · 宋元千里泼墨长卷（新世界）"),
        (SRC_DIR / "world_aero_hero.png",         "05 · 千禧之兽 · 手绘 Frutiger 晴空浅海（v6融合）"),
        (SRC_DIR / "world_maximalist_hero.png",   "06 · 极繁之兽 · 鎏金天球珍奇阁（新世界）"),
        (SRC_DIR / "world_ascii_hero.png",        "07 · 字符之兽 · 轨道线框主机深渊（新世界）"),
        (SRC_DIR / "world_realism_hero.png",      "08 · 现实之兽 · 暴风雨大西洋灯塔海岸（压轴实拍）"),
    ]
    _make_grid(heroes, cols=2, tw=680, th=382, out_path=PREV_DIR / "imagination-beast-worlds-7heroes-sheet.png")

    # 3. 4-Player Grounding Audit Sheet (all 7 full-bleed independent worlds + base 0% corridor, back Y=620 / front Y=740)
    four_p = [
        (SRC_DIR / "open_starry_00.png",      "固定开场 0% · 原始石廊（去波纹净体）"),
        (SRC_DIR / "world_collage_4p.png",    "4P 站位验收 · 拼贴之兽（剪报戏台）"),
        (SRC_DIR / "world_picasso_4p.png",    "4P 站位验收 · 立体之兽（地中海画室）"),
        (SRC_DIR / "world_inkwash_4p.png",    "4P 站位验收 · 水墨之兽（宋元山水）"),
        (SRC_DIR / "world_aero_4p.png",       "4P 站位验收 · 千禧之兽（手绘 Frutiger 浅海）"),
        (SRC_DIR / "world_maximalist_4p.png", "4P 站位验收 · 极繁之兽（天球珍奇阁）"),
        (SRC_DIR / "world_ascii_4p.png",      "4P 站位验收 · 字符之兽（轨道主机深渊）"),
        (SRC_DIR / "world_realism_4p.png",    "4P 站位验收 · 现实之兽（暴风雨大西洋海岸）"),
    ]
    _make_grid(four_p, cols=2, tw=680, th=382, out_path=PREV_DIR / "imagination-beast-worlds-4p-grounding-sheet.png")

    # 4. Opening Progression & Mid-Wave Direct Cross-World Transition Sheet (all 8 worlds incl. Camera Shutter Wave!)
    waves = [
        (SRC_DIR / "open_starry_33.png",               "固定开场 T1 · 石廊 → 33% 星夜走廊"),
        (SRC_DIR / "open_starry_66.png",               "固定开场 T2 · 石廊 → 66% 星夜走廊"),
        (SRC_DIR / "wave_starry_night_to_inkwash.png", "直连波纹 · 星夜走廊 → 水墨长卷（朱砂封窗波）"),
        (SRC_DIR / "wave_inkwash_to_collage.png",      "直连波纹 · 水墨长卷 → 拼贴戏台（撕纸胶带波）"),
        (SRC_DIR / "wave_collage_to_picasso.png",      "直连波纹 · 拼贴戏台 → 立体画室（棱镜碎裂波）"),
        (SRC_DIR / "wave_picasso_to_aero.png",         "直连波纹 · 立体画室 → 千禧浅海（肥皂泡折射波）"),
        (SRC_DIR / "wave_aero_to_maximalist.png",      "直连波纹 · 千禧浅海 → 极繁穹顶（玫瑰彩窗波）"),
        (SRC_DIR / "wave_maximalist_to_ascii.png",     "直连波纹 · 极繁穹顶 → 字符深渊（ANSI 编译波）"),
        (SRC_DIR / "wave_ascii_to_realism.png",        "压轴波纹 · 字符深渊 → 现实海岸（六叶快门对焦波）"),
        (SRC_DIR / "wave_realism_to_starry_night.png", "闭环波纹 · 现实海岸 → 星夜走廊（开窗重绘波）"),
    ]
    _make_grid(waves, cols=2, tw=680, th=382, out_path=PREV_DIR / "imagination-beast-worlds-waves-sheet.png")
    print("MAKE_WORLDS_GIF_ALL_PASS")


if __name__ == "__main__":
    main()
