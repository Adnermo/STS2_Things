"""Build 7-Form Rework highlight reel GIF, panoramic contact sheet, and decoded GIF audit sheet."""

from __future__ import annotations

import argparse
import json
import os
import subprocess
import tempfile
from pathlib import Path

import imageio_ffmpeg
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
DEFAULT_ACTIONS_ROOT = ROOT / "build" / "imagination-beast-actions"
DEFAULT_OUT_DIR = ROOT / "docs" / "previews"


def load_font(candidates: list[str], size: int) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    for path in candidates:
        if os.path.isfile(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def fit_text_width(
    draw: ImageDraw.ImageDraw,
    text: str,
    font: ImageFont.FreeTypeFont | ImageFont.ImageFont,
    max_w: int,
) -> str:
    if max_w <= 20:
        return ""
    bbox = draw.textbbox((0, 0), text, font=font)
    if (bbox[2] - bbox[0]) <= max_w:
        return text
    ellipsis = "…"
    lo, hi = 0, len(text)
    while lo < hi:
        mid = (lo + hi + 1) // 2
        cand = text[:mid] + ellipsis
        cb = draw.textbbox((0, 0), cand, font=font)
        if (cb[2] - cb[0]) <= max_w:
            lo = mid
        else:
            hi = mid - 1
    return text[:lo] + ellipsis if lo > 0 else ""


def annotate_image(
    base: Image.Image,
    badge: str,
    title: str,
    accent: str,
    idx: int,
    total: int,
    header_h: int,
    zh_font: ImageFont.FreeTypeFont | ImageFont.ImageFont,
    mono_font: ImageFont.FreeTypeFont | ImageFont.ImageFont,
) -> Image.Image:
    base = base.convert("RGB")
    w, h = base.size
    canvas = Image.new("RGB", (w, h + header_h), "#070B16")
    canvas.paste(base, (0, header_h))

    draw = ImageDraw.Draw(canvas)
    draw.rectangle([0, 0, w, header_h - 1], fill="#070B16")
    draw.line([(0, header_h - 2), (w, header_h - 2)], fill="#1A2C46", width=2)
    progress_w = max(8, int(round(w * ((idx + 1) / max(1, total)))))
    draw.line([(0, header_h - 2), (progress_w, header_h - 2)], fill=accent, width=2)

    text_y = max(6, (header_h - 18) // 2)
    badge_txt = f"[{badge}]"
    draw.text((12, text_y + 1), badge_txt, font=mono_font, fill=accent)
    badge_box = draw.textbbox((12, text_y + 1), badge_txt, font=mono_font)
    title_x = badge_box[2] + 10

    counter = f"{idx + 1:03d}/{total:03d}"
    cbox = draw.textbbox((0, 0), counter, font=mono_font)
    counter_x = w - (cbox[2] - cbox[0]) - 12
    draw.text((counter_x, text_y + 1), counter, font=mono_font, fill="#8AA4C4")

    fitted = fit_text_width(draw, title, zh_font, counter_x - title_x - 10)
    draw.text((title_x, text_y), fitted, font=zh_font, fill="#EDF5FF")
    return canvas


def encode_palette_gif(frames: list[Image.Image], out_gif: Path, fps: int, max_colors: int = 128) -> dict[str, object]:
    assert frames, f"No frames provided for {out_gif}"
    w, h = frames[0].size
    ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()
    out_gif.parent.mkdir(parents=True, exist_ok=True)

    with tempfile.TemporaryDirectory() as tmp:
        palette_png = Path(tmp) / "palette.png"
        raw_path = Path(tmp) / "frames.rgb"
        with open(raw_path, "wb") as f:
            for im in frames:
                if im.size != (w, h):
                    im = im.resize((w, h), Image.Resampling.LANCZOS)
                f.write(im.convert("RGB").tobytes())

        base_in = [
            ffmpeg,
            "-y",
            "-loglevel",
            "error",
            "-f",
            "rawvideo",
            "-pix_fmt",
            "rgb24",
            "-s",
            f"{w}x{h}",
            "-r",
            str(fps),
            "-i",
            str(raw_path),
        ]
        p1 = subprocess.run(
            [*base_in, "-vf", f"palettegen=max_colors={max_colors}:stats_mode=diff", str(palette_png)],
            capture_output=True,
            text=True,
            creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0,
        )
        if p1.returncode != 0:
            raise RuntimeError(f"ffmpeg palettegen failed: {p1.stderr}")

        p2 = subprocess.run(
            [
                *base_in,
                "-i",
                str(palette_png),
                "-lavfi",
                "paletteuse=dither=bayer:bayer_scale=3:diff_mode=rectangle",
                "-loop",
                "0",
                str(out_gif),
            ],
            capture_output=True,
            text=True,
            creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0,
        )
        if p2.returncode != 0:
            raise RuntimeError(f"ffmpeg paletteuse failed: {p2.stderr}")

    return {
        "path": str(out_gif),
        "width": w,
        "height": h,
        "frames": len(frames),
        "fps": fps,
        "bytes": out_gif.stat().st_size,
    }


def _pick_segment_frames(
    form_dir: Path,
    seg_filter: list[str],
    max_frames: int,
) -> list[tuple[Path, str]]:
    manifest = json.loads((form_dir / "frames.json").read_text(encoding="utf-8"))
    chosen = [e for e in manifest if e.get("segment") in seg_filter and e.get("wide")]
    if not chosen:
        chosen = [e for e in manifest if e.get("wide")]
    if len(chosen) <= max_frames:
        picked = chosen
    else:
        step = (len(chosen) - 1) / max(1, max_frames - 1)
        picked = [chosen[int(round(i * step))] for i in range(max_frames)]
    return [(form_dir / e["wide"], e.get("segment", "")) for e in picked]


def _pick_first_existing(candidates: list[Path]) -> Path:
    for p in candidates:
        if p.is_file():
            return p
    raise FileNotFoundError(f"None of candidate stills exist: {candidates}")


def _fit_panel(src_path: Path, box_w: int, box_h: int, bg: str = "#070B16") -> Image.Image:
    im = Image.open(src_path).convert("RGBA")
    scale = min(box_w / max(1, im.width), box_h / max(1, im.height))
    nw = max(1, int(round(im.width * scale)))
    nh = max(1, int(round(im.height * scale)))
    resized = im.resize((nw, nh), Image.Resampling.LANCZOS)
    panel = Image.new("RGBA", (box_w, box_h), bg)
    panel.alpha_composite(resized, ((box_w - nw) // 2, (box_h - nh) // 2))
    return panel.convert("RGB")


def build_7forms_sheet(
    actions_root: Path,
    out_path: Path,
    zh_font: ImageFont.FreeTypeFont | ImageFont.ImageFont,
    mono_font: ImageFont.FreeTypeFont | ImageFont.ImageFont,
) -> str:
    panels = [
        (
            _pick_first_existing([
                actions_root / "preview" / "starry_full_tail_slam.png",
                actions_root / "preview" / "starry_full_deluge.png",
            ]),
            "01::STARRY",
            "星夜开篇 · T3 星漩拍击 66%→100% + 600 HP 基准",
            "#66A8FF",
        ),
        (
            _pick_first_existing([
                actions_root / "collage-preview" / "collage_full_rebind_wave.png",
                actions_root / "collage-preview" / "collage_full_snip.png",
            ]),
            "02::COLLAGE",
            "拼贴形态 · brush_sweep 裁切重击 + 撕纸同步潮涌",
            "#E2B26B",
        ),
        (
            _pick_first_existing([
                actions_root / "picasso-preview" / "picasso_full_cleave.png",
                actions_root / "picasso-preview" / "picasso_full_lance.png",
            ]),
            "03::PICASSO",
            "立体主义 · impasto_tide 三段棱镜碎裂连斩",
            "#FF6B4A",
        ),
        (
            _pick_first_existing([
                actions_root / "inkwash-preview" / "inkwash_full_torrent.png",
                actions_root / "inkwash-preview" / "inkwash_full_sweep.png",
            ]),
            "04::INKWASH",
            "宋元水墨 · 飞瀑焦墨贯穿 + 留白云岚 manic_draft",
            "#E64A45",
        ),
        (
            _pick_first_existing([
                actions_root / "aero-preview" / "aero_full_torrent.png",
                actions_root / "aero-preview" / "aero_full_slash.png",
                actions_root / "aero-preview" / "aero_full_hero.png",
                actions_root / "aero-preview" / "aero_full_wave.png",
            ]),
            "05::AERO",
            "千禧梦核 · 三段递增水刃 + 纯净 / 活力复访意图",
            "#3AE8D8",
        ),
        (
            _pick_first_existing([
                actions_root / "maximalist-preview" / "maximalist_full_finale.png",
                actions_root / "maximalist-preview" / "maximalist_full_hoard.png",
            ]),
            "06::MAXIMAL",
            "极繁主义 · 入场极繁峰值 + 4人精准缩放 + 离场蒸馏",
            "#FFD24C",
        ),
        (
            _pick_first_existing([
                actions_root / "ascii-preview" / "ascii_full_cannon.png",
                actions_root / "ascii-preview" / "ascii_full_hero.png",
            ]),
            "07::ASCII",
            "纯字符终端 · Trinitron CRT + 同步 ANSI 谐振光炮",
            "#16EEFF",
        ),
        (
            _pick_first_existing([
                actions_root / "ascii-card-preview" / "ascii_cards_shift_and_err.png",
                actions_root / "ascii-card-preview" / "ascii_cards_hero.png",
            ]),
            "08::CARDS",
            "整手牌字符化 · 首位 [×2](费≤3) 与其余 [÷2] 实时晋升",
            "#2AF292",
        ),
    ]

    cw, ch, hh = 680, 382, 34
    canvas = Image.new("RGB", (cw * 2 + 24, (ch + hh) * 4 + 24), "#040812")
    draw = ImageDraw.Draw(canvas)
    for idx, (img_p, code, title, accent) in enumerate(panels):
        r, c = divmod(idx, 2)
        ox = 8 + c * (cw + 8)
        oy = 8 + r * (ch + hh + 6)
        draw.rectangle([ox, oy, ox + cw, oy + hh - 1], fill="#091224", outline="#1A3554")
        draw.line([(ox, oy + hh - 1), (ox + cw, oy + hh - 1)], fill=accent, width=2)
        draw.text((ox + 10, oy + 8), f"[{code}]", font=mono_font, fill=accent)
        cbox = draw.textbbox((ox + 10, oy + 8), f"[{code}]", font=mono_font)
        fitted = fit_text_width(draw, title, zh_font, cw - (cbox[2] - ox) - 16)
        draw.text((cbox[2] + 10, oy + 7), fitted, font=zh_font, fill="#EDF5FF")
        canvas.paste(_fit_panel(img_p, cw, ch), (ox, oy + hh))

    out_path.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(out_path)
    return str(out_path)


def main() -> None:
    parser = argparse.ArgumentParser(description="Build 7-form Boss rework highlight reel GIF and contact sheet.")
    parser.add_argument("--actions-root", type=Path, default=DEFAULT_ACTIONS_ROOT)
    parser.add_argument("--out-dir", type=Path, default=DEFAULT_OUT_DIR)
    parser.add_argument("--fps", type=int, default=12)
    args = parser.parse_args()

    zh_font = load_font(["C:/Windows/Fonts/msyh.ttc", "C:/Windows/Fonts/simhei.ttf"], 15)
    mono_font = load_font(["C:/Windows/Fonts/consolab.ttf", "C:/Windows/Fonts/consola.ttf"], 14)
    zh_small = load_font(["C:/Windows/Fonts/msyh.ttc", "C:/Windows/Fonts/simhei.ttf"], 13)
    mono_small = load_font(["C:/Windows/Fonts/consolab.ttf", "C:/Windows/Fonts/consola.ttf"], 12)

    sheet_path = build_7forms_sheet(
        args.actions_root,
        args.out_dir / "imagination-beast-rework-7forms-sheet.png",
        zh_small,
        mono_small,
    )

    # Curated 7-form highlight reel (~140 frames @ 12 FPS = ~11.7s, rich action across all 7 forms)
    reel_plan = [
        (
            "preview",
            ["tail_slam", "starry_deluge"],
            20,
            "01::STARRY",
            "星夜开篇 · T3 星漩拍击 100% 满溢 + 星夜鲸吞",
            "#66A8FF",
        ),
        (
            "collage-preview",
            ["radial_to_collage", "scissor_snip", "cutout_rebind"],
            20,
            "02::COLLAGE",
            "拼贴形态 · 停格剪刀连剪 + brush_sweep 裁切重装",
            "#E2B26B",
        ),
        (
            "picasso-preview",
            ["radial_to_picasso", "perspective_cleave", "prism_refract"],
            20,
            "03::PICASSO",
            "立体主义 · 三段棱镜裂切 + 同步彩窗光矛贯穿",
            "#FF6B4A",
        ),
        (
            "inkwash-preview",
            ["radial_to_inkwash", "ink_calligraphy", "waterfall_ink", "cloud_blank"],
            20,
            "04::INKWASH",
            "宋元水墨 · 重墨挥鳍 + 飞瀑焦墨 + 留白云岚",
            "#E64A45",
        ),
        (
            "aero-preview",
            ["radial_to_aero", "aqua_ripple", "bubble_cascade"],
            20,
            "05::AERO",
            "千禧梦核 · 三段水刃连斩 + 同步气泡潮汐",
            "#3AE8D8",
        ),
        (
            "maximalist-preview",
            ["radial_to_maximalist", "gilded_menagerie", "kaleidoscope_finale"],
            20,
            "06::MAXIMAL",
            "极繁主义 · 镀金珍奇双拍 + 万花筒管风琴巨炮",
            "#FFD24C",
        ),
        (
            "ascii-preview",
            ["morph_to_ascii", "ascii_pulse", "terminal_overflow"],
            22,
            "07::ASCII",
            "纯字符终端 · CP437 阶梯切入 + 同步 ANSI 谐振光炮",
            "#16EEFF",
        ),
    ]

    raw_items: list[tuple[Path, str, str, str]] = []
    form_mid_indices: list[int] = []
    for subdir, segs, count, badge, title, accent in reel_plan:
        form_dir = args.actions_root / subdir
        picked = _pick_segment_frames(form_dir, segs, count)
        start_idx = len(raw_items)
        for img_p, _seg in picked:
            raw_items.append((img_p, badge, title, accent))
        form_mid_indices.append(start_idx + max(0, int(round(len(picked) * 0.72))))

    target_size = (720, 405)
    header_h = 34
    total = len(raw_items)
    frames: list[Image.Image] = []
    for idx, (img_p, badge, title, accent) in enumerate(raw_items):
        base = Image.open(img_p).convert("RGB").resize(target_size, Image.Resampling.LANCZOS)
        frames.append(annotate_image(base, badge, title, accent, idx, total, header_h, zh_font, mono_font))

    gif_info = encode_palette_gif(
        frames,
        args.out_dir / "imagination-beast-rework-7forms.gif",
        fps=args.fps,
        max_colors=128,
    )

    # Extract 8 real decoded frames (1 per form + opening starry) into a review contact sheet
    gif_im = Image.open(gif_info["path"])
    sample_indices = [0] + form_mid_indices
    tiles: list[Image.Image] = []
    for fi in sample_indices[:8]:
        fi = min(gif_im.n_frames - 1, max(0, fi))
        gif_im.seek(fi)
        tiles.append(gif_im.convert("RGB").resize((640, 390), Image.Resampling.LANCZOS))

    audit = Image.new("RGB", (640 * 2, 390 * 4), "#040812")
    for idx, tile in enumerate(tiles):
        r, c = divmod(idx, 2)
        audit.paste(tile, (c * 640, r * 390))
    audit_path = args.actions_root / "rework_7forms_gif_decoded_audit.png"
    audit.save(audit_path)

    print(
        json.dumps(
            {
                "gif": gif_info,
                "sheet": sheet_path,
                "audit_sheet": str(audit_path),
            },
            ensure_ascii=False,
            indent=2,
        )
    )


if __name__ == "__main__":
    main()
