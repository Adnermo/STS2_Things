"""Build polished GIF previews and a contact strip from headless Godot ASCII Beast renders."""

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
DEFAULT_SOURCE = ROOT / "build" / "imagination-beast-actions" / "ascii-preview"
DEFAULT_CARD_SOURCE = ROOT / "build" / "imagination-beast-actions" / "ascii-card-preview"
DEFAULT_NAMEPLATE_SOURCE = ROOT / "build" / "imagination-beast-actions" / "nameplate-preview"
DEFAULT_OUT_DIR = ROOT / "docs" / "previews"

SEGMENT_CODES = {
    "starry_hold": "00::STARRY_BASELINE",
    "morph_to_ascii": "01::ANSI_COMPILE_MORPH",
    "ascii_idle": "02::ANSI_CATHEDRAL_IDLE",
    "ascii_pulse": "03::ASCII_PULSE_MOVE",
    "syntax_compile": "04::SYNTAX_COMPILE_MOVE",
    "ascii_hurt": "05::RGB_SCANLINE_GLITCH",
    "terminal_overflow": "06::TERMINAL_OVERFLOW",
}

SEGMENT_TITLES = {
    "starry_hold": "星夜基线 · 形态切入前基准",
    "morph_to_ascii": "纯字符切入 · 编译波扩散 + CRT 拉起",
    "ascii_idle": "纯字符主舞台 · 光雕塑大教堂与星盘光环",
    "ascii_pulse": "字符脉冲 · 双载波高密月牙声波",
    "syntax_compile": "语法编译 · 背后八角阵 + 格挡/力量增益",
    "ascii_hurt": "受击故障 · CP437 撕裂闪断 + CRT 消磁波",
    "terminal_overflow": "终端溢出 · 咽喉吸扯 → 同步谐振光炮",
}

SEGMENT_ACCENTS = {
    "starry_hold": "#62A8FF",
    "morph_to_ascii": "#16EEFF",
    "ascii_idle": "#2AF292",
    "ascii_pulse": "#FF44CC",
    "syntax_compile": "#FFD24C",
    "ascii_hurt": "#FF2E54",
    "terminal_overflow": "#38F4FF",
}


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
    segment: str,
    label: str,
    idx: int,
    total: int,
    header_h: int,
    zh_font: ImageFont.FreeTypeFont | ImageFont.ImageFont,
    mono_font: ImageFont.FreeTypeFont | ImageFont.ImageFont,
) -> Image.Image:
    base = base.convert("RGB")
    w, h = base.size
    canvas = Image.new("RGB", (w, h + header_h), "#060A16")
    canvas.paste(base, (0, header_h))

    draw = ImageDraw.Draw(canvas)
    accent = SEGMENT_ACCENTS.get(segment, "#16EEFF")
    code = SEGMENT_CODES.get(segment, segment.upper())

    # Sleek CRT terminal header strip + segmented bottom rule
    draw.rectangle([0, 0, w, header_h - 1], fill="#060A16")
    draw.line([(0, header_h - 2), (w, header_h - 2)], fill="#16304E", width=2)
    progress_w = max(8, int(round(w * ((idx + 1) / max(1, total)))))
    draw.line([(0, header_h - 2), (progress_w, header_h - 2)], fill=accent, width=2)

    text_y = max(6, (header_h - 18) // 2)
    badge_text = f"[{code}]"
    draw.text((12, text_y + 1), badge_text, font=mono_font, fill=accent)
    badge_bbox = draw.textbbox((12, text_y + 1), badge_text, font=mono_font)
    title_x = badge_bbox[2] + 10

    counter = f"{idx + 1:03d}/{total:03d}"
    counter_bbox = draw.textbbox((0, 0), counter, font=mono_font)
    counter_x = w - (counter_bbox[2] - counter_bbox[0]) - 12
    draw.text((counter_x, text_y + 1), counter, font=mono_font, fill="#7FA4C8")

    fitted_label = fit_text_width(draw, label, zh_font, counter_x - title_x - 10)
    draw.text((title_x, text_y), fitted_label, font=zh_font, fill="#E8F4FF")
    return canvas


def annotate_frame(
    img_path: Path,
    segment: str,
    label: str,
    idx: int,
    total: int,
    header_h: int,
    zh_font: ImageFont.FreeTypeFont | ImageFont.ImageFont,
    mono_font: ImageFont.FreeTypeFont | ImageFont.ImageFont,
    resize_to: tuple[int, int] | None = None,
) -> Image.Image:
    base = Image.open(img_path).convert("RGB")
    if resize_to is not None and base.size != resize_to:
        base = base.resize(resize_to, Image.Resampling.LANCZOS)
    return annotate_image(base, segment, label, idx, total, header_h, zh_font, mono_font)


def encode_palette_gif(frames: list[Image.Image], out_gif: Path, fps: int, max_colors: int = 144) -> dict[str, object]:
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


def build_card_gif(
    card_dir: Path,
    out_gif: Path,
    zh_font: ImageFont.FreeTypeFont | ImageFont.ImageFont,
    mono_font: ImageFont.FreeTypeFont | ImageFont.ImageFont,
) -> dict[str, object]:
    card_frames = sorted(card_dir.glob("card_*.png"))
    target_w, target_h, header_h = 880, 382, 36
    if card_frames:
        seq: list[Image.Image] = []
        total = len(card_frames)
        for idx, path in enumerate(card_frames):
            if idx < 16:
                seg = "ascii_idle"
                label = "整手牌字符化：首位 [首位 ×2] 数值与费翻倍(≤3)，其余 [其余 ÷2] 数值减半(费不变)"
            elif idx < 32:
                seg = "syntax_compile"
                label = "打出首位痛击+：剑柄打击瞬时晋升 [首位 ×2]（1→2费、9→18伤、抽1→2）"
            else:
                seg = "ascii_pulse"
                label = "打出首位剑柄打击：打击晋升 [首位 ×2]（1→2费、6→12伤），耸肩维持减半"
            seq.append(
                annotate_frame(
                    path, seg, label, idx, total, header_h, zh_font, mono_font,
                    resize_to=(target_w, target_h),
                )
            )
        return encode_palette_gif(seq, out_gif, fps=14, max_colors=160)

    hero = card_dir / "ascii_cards_hero.png"
    shift = card_dir / "ascii_cards_shift_and_err.png"
    if not hero.is_file() or not shift.is_file():
        raise FileNotFoundError(f"Missing card preview stills in {card_dir}")

    pairs = [
        (hero, "syntax_compile", "开局手牌编译顺序：[01 · OK] 先打，[02/03 · WAIT] 越序警告"),
        (shift, "ascii_hurt", "动态重排 + 越序惩罚：[01] 出牌后 [02] 瞬时晋升 [01 · OK]，越序触发 [SYNTAX ERR] 撕裂闪光"),
    ]
    seq = []
    for p_idx, (path, seg, label) in enumerate(pairs):
        annotated = annotate_frame(
            path, seg, label, p_idx, len(pairs), header_h, zh_font, mono_font,
            resize_to=(target_w, target_h),
        )
        for _ in range(18):
            seq.append(annotated)

    return encode_palette_gif(seq, out_gif, fps=10, max_colors=160)


def build_nameplate_gif(
    nameplate_dir: Path,
    out_gif: Path,
    zh_font: ImageFont.FreeTypeFont | ImageFont.ImageFont,
    mono_font: ImageFont.FreeTypeFont | ImageFont.ImageFont,
) -> dict[str, object] | None:
    manifest_path = nameplate_dir / "frames.json"
    if not manifest_path.is_file():
        return None
    entries = json.loads(manifest_path.read_text(encoding="utf-8"))
    if not entries:
        return None

    form_accents = {
        "starry_night": "#62A8FF",
        "collage": "#E2B26B",
        "picasso": "#FF6B4A",
        "inkwash": "#E64A45",
        "aero": "#3AE8D8",
        "maximalist": "#FFD24C",
        "ascii": "#2AF292",
    }
    target_w, target_h, header_h = 600, 396, 34
    # Subsample 16 FPS -> 12 FPS smoothly so GIF stays lightweight (~10 MB) and super fluid
    step = 16.0 / 12.0
    out_n = max(1, int(round(len(entries) / step)))
    sampled = [entries[min(len(entries) - 1, int(round(i * step)))] for i in range(out_n)]
    seq: list[Image.Image] = []
    total = len(sampled)
    for idx, entry in enumerate(sampled):
        img_p = nameplate_dir / entry["file"]
        base = Image.open(img_p).convert("RGB").resize((target_w, target_h), Image.Resampling.LANCZOS)
        canvas = Image.new("RGB", (target_w, target_h + header_h), "#060A16")
        canvas.paste(base, (0, header_h))
        draw = ImageDraw.Draw(canvas)
        accent = form_accents.get(entry.get("form", ""), "#16EEFF")
        phase_tag = f"[NAME::{entry.get('phase', 'HOLD').upper()}]"

        draw.rectangle([0, 0, target_w, header_h - 1], fill="#060A16")
        draw.line([(0, header_h - 2), (target_w, header_h - 2)], fill="#16304E", width=2)
        pw = max(8, int(round(target_w * ((idx + 1) / max(1, total)))))
        draw.line([(0, header_h - 2), (pw, header_h - 2)], fill=accent, width=2)

        text_y = max(6, (header_h - 18) // 2)
        draw.text((12, text_y + 1), phase_tag, font=mono_font, fill=accent)
        bbox = draw.textbbox((12, text_y + 1), phase_tag, font=mono_font)
        title_x = bbox[2] + 10
        counter = f"{idx + 1:03d}/{total:03d}"
        cbox = draw.textbbox((0, 0), counter, font=mono_font)
        counter_x = target_w - (cbox[2] - cbox[0]) - 12
        draw.text((counter_x, text_y + 1), counter, font=mono_font, fill="#7FA4C8")
        fitted = fit_text_width(draw, entry.get("label", ""), zh_font, counter_x - title_x - 10)
        draw.text((title_x, text_y), fitted, font=zh_font, fill="#E8F4FF")
        seq.append(canvas)

    info = encode_palette_gif(seq, out_gif, fps=12, max_colors=112)

    # Save 6-tile decoded audit sheet spanning all 4 glitch-typewriter phases
    gif_im = Image.open(info["path"])
    tiles: list[Image.Image] = []
    for frac in (0.04, 0.14, 0.21, 0.44, 0.68, 0.90):
        fi = min(gif_im.n_frames - 1, max(0, int(round((gif_im.n_frames - 1) * frac))))
        gif_im.seek(fi)
        tiles.append(gif_im.convert("RGB").resize((640, 424), Image.Resampling.LANCZOS))
    audit = Image.new("RGB", (640 * 2, 424 * 3), "#040812")
    for idx, tile in enumerate(tiles):
        r, c = divmod(idx, 2)
        audit.paste(tile, (c * 640, r * 424))
    audit_path = nameplate_dir / "nameplate_gif_decoded_audit.png"
    audit.save(audit_path)
    info["audit_sheet"] = str(audit_path)
    return info


def _fit_panel(src_path: Path, box_w: int, box_h: int, bg: str = "#060A16", resample=Image.Resampling.LANCZOS) -> Image.Image:
    im = Image.open(src_path).convert("RGBA")
    scale = min(box_w / max(1, im.width), box_h / max(1, im.height))
    nw = max(1, int(round(im.width * scale)))
    nh = max(1, int(round(im.height * scale)))
    resized = im.resize((nw, nh), resample)
    panel = Image.new("RGBA", (box_w, box_h), bg)
    panel.alpha_composite(resized, ((box_w - nw) // 2, (box_h - nh) // 2))
    return panel.convert("RGB")


def export_finished_and_derivative_sheets(
    source_dir: Path,
    card_dir: Path,
    out_dir: Path,
    zh_font: ImageFont.FreeTypeFont | ImageFont.ImageFont,
    mono_font: ImageFont.FreeTypeFont | ImageFont.ImageFont,
) -> dict[str, str]:
    out_dir.mkdir(parents=True, exist_ok=True)
    rig_work = ROOT / "tools" / "ImaginationBeastRig" / "work" / "ascii"
    skin_atlas = ROOT / "STS2_Things" / "animations" / "monsters" / "imagination_beast" / "imagination_beast_ascii.png"
    rooms_dir = ROOT / "images" / "rooms" / "imagination_beast"
    ramp_path = ROOT / "images" / "vfx" / "imagination_beast" / "ascii" / "ascii_glyph_ramp.png"

    # 1. Finished Hero Still (clean crisp 1280x720 preview)
    hero_out = out_dir / "imagination-beast-ascii-hero.png"
    Image.open(source_dir / "ascii_full_hero.png").convert("RGB").resize((1280, 720), Image.Resampling.LANCZOS).save(hero_out)

    # 2. Finished 8-Stage Keyframes Sheet (2 cols x 4 rows)
    hurt_still = source_dir / "ascii_full_hurt.png"
    if not hurt_still.is_file():
        hurt_still = source_dir / "ascii_full_hero.png"
    stage_items = [
        (source_dir / "ascii_full_wave.png", "[WAVE]", "形态切入 · CP437 阶梯编译波 + Trinitron CRT 拉起"),
        (source_dir / "ascii_full_hero.png", "[IDLE]", "纯字符主舞台 · 光雕塑 ANSI 大教堂 + 三环星盘光环"),
        (source_dir / "ascii_full_pulse.png", "[PULSE]", "字符脉冲 · 双载波高密月牙声波 + 无框角标锁定"),
        (source_dir / "ascii_full_compile.png", "[COMPILE]", "语法编译 · 严格背后八角编译阵 + 悬浮符文柱"),
        (hurt_still, "[HURT]", "受击反馈 · CP437 撕裂闪断 + CRT 径向消磁波"),
        (source_dir / "ascii_full_vacuum.png", "[VACUUM]", "溢流前摇 · 曲线对数螺旋吸扯 + 咽喉 [ ◎ ] 奇点"),
        (source_dir / "ascii_full_cannon.png", "[CANNON]", "终端溢出 · 同步命中 ANSI 谐振光炮 + 透视八角星门"),
        (card_dir / "ascii_cards_shift_and_err.png", "[CARDS]", "整手牌字符化 · 首位 [×2](费≤3) 与其余 [÷2] 动态晋升"),
    ]
    cw, ch, hh = 680, 382, 34
    stages_canvas = Image.new("RGB", (cw * 2 + 24, (ch + hh) * 4 + 24), "#040812")
    sdraw = ImageDraw.Draw(stages_canvas)
    for idx, (img_p, code, title) in enumerate(stage_items):
        r, c = divmod(idx, 2)
        ox = 8 + c * (cw + 8)
        oy = 8 + r * (ch + hh + 6)
        sdraw.rectangle([ox, oy, ox + cw, oy + hh - 1], fill="#091224", outline="#1A3C5E")
        sdraw.text((ox + 10, oy + 7), code, font=mono_font, fill="#16EEFF")
        code_box = sdraw.textbbox((ox + 10, oy + 7), code, font=mono_font)
        sdraw.text((code_box[2] + 10, oy + 6), title, font=zh_font, fill="#E8F4FF")
        stages_canvas.paste(_fit_panel(img_p, cw, ch), (ox, oy + hh))
    stages_out = out_dir / "imagination-beast-ascii-stages-sheet.png"
    stages_canvas.save(stages_out)

    # 3. Derivative Sheet A: Spine Skin Audit + Page 7 Atlas + All 12 Dissected Parts
    part_names = [
        "torso_mesh", "mouth_interior", "jaw_lower", "eye_iris",
        "fin_near", "fin_far", "ribbon_cobalt", "ribbon_gold",
        "ribbon_crimson", "doodle_star_a", "doodle_star_b", "doodle_crescent",
    ]
    parts_dir = rig_work / "parts"
    parts_canvas = Image.new("RGB", (1360, 1260), "#040812")
    pdraw = ImageDraw.Draw(parts_canvas)
    # Row 1: Skin Audit (Starry vs Ascii) + Full Page 7 2048x1024 Atlas
    pdraw.rectangle([12, 10, 812, 360], fill="#060A16", outline="#1D4468")
    pdraw.text((22, 16), "[DERIV::01] StarryNight 原版 vs Pure ASCII Skin（IoU = 1.000 等比对照）", font=zh_font, fill="#24FF9E")
    parts_canvas.paste(_fit_panel(rig_work / "ascii_skin_audit.png", 784, 304), (20, 44))

    pdraw.rectangle([824, 10, 1348, 360], fill="#060A16", outline="#1D4468")
    pdraw.text((834, 16), "[DERIV::02] Page 7 图集 imagination_beast_ascii.png (2048x1024)", font=zh_font, fill="#FFD24C")
    parts_canvas.paste(_fit_panel(skin_atlas, 508, 304), (832, 44))

    # Rows 2-4: 12 individual Spine parts in a 4x3 grid
    pdraw.text((16, 372), "[DERIV::03] 12 枚 Spine 独立切分部件与配饰（work/ascii/parts/*.png）", font=zh_font, fill="#16EEFF")
    tw, th = 324, 240
    for idx, pname in enumerate(part_names):
        r, c = divmod(idx, 4)
        pp = parts_dir / f"{pname}.png"
        ox = 12 + c * (tw + 12)
        oy = 406 + r * (th + 42)
        pdraw.rectangle([ox, oy, ox + tw, oy + th + 30], fill="#060A16", outline="#16324E")
        with Image.open(pp) as pim:
            dim_txt = f"{pname}.png ({pim.width}x{pim.height})"
        pdraw.text((ox + 10, oy + 6), dim_txt, font=mono_font, fill="#9CEBFF")
        parts_canvas.paste(_fit_panel(pp, tw - 12, th - 6), (ox + 6, oy + 28))
    parts_out = out_dir / "imagination-beast-ascii-derivatives-parts.png"
    parts_canvas.save(parts_out)

    # 4. Derivative Sheet B: Corridor + Sky Composite, Raw Maps, Flow Maps, Accessories & Glyph Ramp
    env_canvas = Image.new("RGB", (1360, 1140), "#040812")
    edraw = ImageDraw.Draw(env_canvas)
    # Row 1: Composite audit full width
    edraw.rectangle([12, 10, 1348, 366], fill="#060A16", outline="#1D4468")
    edraw.text((22, 16), "[ENV::01] 走廊 + 3号空心星盘拱窗全幅合成校样（ascii_corridor_sky_composite_audit.png）", font=zh_font, fill="#16EEFF")
    env_canvas.paste(_fit_panel(rig_work / "ascii_corridor_sky_composite_audit.png", 1316, 308), (22, 44))

    # Row 2: Raw Corridor & Sky Panorama (2048x960)
    edraw.rectangle([12, 380, 674, 718], fill="#060A16", outline="#16324E")
    edraw.text((22, 386), "[ENV::02] ascii_corridor.png (2048x960) · 建筑墙体与平地轨道", font=zh_font, fill="#24FF9E")
    env_canvas.paste(_fit_panel(rooms_dir / "ascii_corridor.png", 644, 294), (21, 414))

    edraw.rectangle([686, 380, 1348, 718], fill="#060A16", outline="#16324E")
    edraw.text((696, 386), "[ENV::03] ascii_sky_panorama.png (2048x960) · 彩窗代码雨与星盘", font=zh_font, fill="#FFD24C")
    env_canvas.paste(_fit_panel(rooms_dir / "ascii_sky_panorama.png", 644, 294), (695, 414))

    # Row 3: Flow maps + Accessories + Ramp
    row3_y = 732
    sub_boxes = [
        (12, 330, rooms_dir / "ascii_corridor_flow.png", "[FLOW] corridor_flow (1024x480)", Image.Resampling.LANCZOS),
        (354, 330, rooms_dir / "ascii_sky_flow.png", "[FLOW] sky_flow (1024x480)", Image.Resampling.LANCZOS),
        (696, 390, rig_work / "ascii_accessories_audit.png", "[PARTS] 丝带 & 眼珠 & 三枚印记", Image.Resampling.LANCZOS),
        (1098, 250, ramp_path, "[RAMP] glyph_ramp (320x32)", Image.Resampling.NEAREST),
    ]
    for bx, bw, bpath, btitle, bresamp in sub_boxes:
        edraw.rectangle([bx, row3_y, bx + bw, 1126], fill="#060A16", outline="#16324E")
        edraw.text((bx + 10, row3_y + 8), btitle, font=zh_font if any(ord(ch) > 127 for ch in btitle) else mono_font, fill="#9CEBFF")
        env_canvas.paste(_fit_panel(bpath, bw - 16, 344, resample=bresamp), (bx + 8, row3_y + 38))
    env_out = out_dir / "imagination-beast-ascii-derivatives-env.png"
    env_canvas.save(env_out)

    return {
        "hero": str(hero_out),
        "stages": str(stages_out),
        "parts": str(parts_out),
        "env": str(env_out),
    }


def main() -> None:
    parser = argparse.ArgumentParser(description="Export GIF previews and derivative sheets for 想象之兽 ASCII form.")
    parser.add_argument("--source", type=Path, default=DEFAULT_SOURCE)
    parser.add_argument("--card-source", type=Path, default=DEFAULT_CARD_SOURCE)
    parser.add_argument("--nameplate-source", type=Path, default=DEFAULT_NAMEPLATE_SOURCE)
    parser.add_argument("--out-dir", type=Path, default=DEFAULT_OUT_DIR)
    parser.add_argument("--fps", type=int, default=12)
    parser.add_argument("--sheets-only", action="store_true")
    args = parser.parse_args()

    manifest_path = args.source / "frames.json"
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))

    zh_font = load_font(
        ["C:/Windows/Fonts/msyh.ttc", "C:/Windows/Fonts/simhei.ttf"],
        15,
    )
    mono_font = load_font(
        ["C:/Windows/Fonts/consolab.ttf", "C:/Windows/Fonts/consola.ttf"],
        14,
    )
    zh_small = load_font(["C:/Windows/Fonts/msyh.ttc", "C:/Windows/Fonts/simhei.ttf"], 13)
    mono_small = load_font(["C:/Windows/Fonts/consolab.ttf", "C:/Windows/Fonts/consola.ttf"], 12)

    sheets_info = export_finished_and_derivative_sheets(
        args.source,
        args.card_source,
        args.out_dir,
        zh_small,
        mono_small,
    )
    if args.sheets_only:
        print(json.dumps({"sheets": sheets_info}, ensure_ascii=False, indent=2))
        return

    # Resample smoothly from 20 FPS rendered frames to target FPS so GIFs stay crisp & lightweight
    src_fps = 20.0
    target_fps = max(8, min(20, args.fps))
    step_ratio = src_fps / target_fps

    def sample_entries(entries: list[dict]) -> list[dict]:
        if abs(step_ratio - 1.0) < 1e-3:
            return entries
        out_n = max(1, int(round(len(entries) / step_ratio)))
        return [entries[min(len(entries) - 1, int(round(i * step_ratio)))] for i in range(out_n)]

    sampled_wide = sample_entries(manifest)
    wide_frames: list[Image.Image] = []
    for idx, entry in enumerate(sampled_wide):
        wide_path = args.source / entry["wide"]
        seg = entry["segment"]
        wide_frames.append(
            annotate_frame(
                wide_path,
                seg,
                SEGMENT_TITLES.get(seg, entry["label"]),
                idx,
                len(sampled_wide),
                header_h=34,
                zh_font=zh_font,
                mono_font=mono_font,
                resize_to=(720, 405),
            )
        )
    wide_info = encode_palette_gif(
        wide_frames,
        args.out_dir / "imagination-beast-ascii-showcase.gif",
        fps=target_fps,
        max_colors=112,
    )

    closeup_entries = sample_entries([e for e in manifest if e.get("closeup")])
    close_frames: list[Image.Image] = []
    for idx, entry in enumerate(closeup_entries):
        close_path = args.source / entry["closeup"]
        seg = entry["segment"]
        close_frames.append(
            annotate_frame(
                close_path,
                seg,
                SEGMENT_TITLES.get(seg, entry["label"]),
                idx,
                len(closeup_entries),
                header_h=32,
                zh_font=zh_small,
                mono_font=mono_small,
                resize_to=(576, 324),
            )
        )
    close_info = encode_palette_gif(
        close_frames,
        args.out_dir / "imagination-beast-ascii-closeup.gif",
        fps=target_fps,
        max_colors=112,
    )

    cards_info = build_card_gif(
        args.card_source,
        args.out_dir / "imagination-beast-ascii-cards.gif",
        zh_small,
        mono_small,
    )

    nameplate_info = build_nameplate_gif(
        args.nameplate_source,
        args.out_dir / "imagination-beast-nameplate-morph.gif",
        zh_small,
        mono_small,
    )

    # Extract real decoded frames from ALL 3 generated GIFs into a review contact sheet
    # so caption text, glyph readability, and quantization artifacts are verified post-encode.
    audit_tiles: list[Image.Image] = []
    wide_gif = Image.open(wide_info["path"])
    for frac in (0.14, 0.34, 0.56, 0.84):
        f_idx = min(wide_gif.n_frames - 1, max(0, int(round((wide_gif.n_frames - 1) * frac))))
        wide_gif.seek(f_idx)
        audit_tiles.append(wide_gif.convert("RGB").resize((640, 386), Image.Resampling.LANCZOS))
    close_gif = Image.open(close_info["path"])
    close_gif.seek(min(close_gif.n_frames - 1, int(round(close_gif.n_frames * 0.62))))
    audit_tiles.append(close_gif.convert("RGB").resize((640, 386), Image.Resampling.LANCZOS))
    cards_gif = Image.open(cards_info["path"])
    cards_gif.seek(min(cards_gif.n_frames - 1, int(round(cards_gif.n_frames * 0.72))))
    audit_tiles.append(cards_gif.convert("RGB").resize((640, 386), Image.Resampling.LANCZOS))

    sheet = Image.new("RGB", (640 * 2, 386 * 3), "#040812")
    for idx, tile in enumerate(audit_tiles):
        r, c = divmod(idx, 2)
        sheet.paste(tile, (c * 640, r * 386))
    audit_path = args.source / "ascii_gif_decoded_audit.png"
    sheet.save(audit_path)

    print(
        json.dumps(
            {
                "wide": wide_info,
                "closeup": close_info,
                "cards": cards_info,
                "nameplate": nameplate_info,
                "sheets": sheets_info,
                "audit_sheet": str(audit_path),
            },
            ensure_ascii=False,
            indent=2,
        )
    )


if __name__ == "__main__":
    main()
