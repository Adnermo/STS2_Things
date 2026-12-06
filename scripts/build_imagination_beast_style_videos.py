"""STS2_Things (尖塔：琐事) v3.0.0 — 想象之兽 (Beast of Imagination)
8 Art-Style Living Background + Unstretched Original Suno V6 Master Music Video Builder.

Consumes raw 1920x1080 @ 60fps pure-background captures from CaveGodProbe (`--imagination-bg-60fps`)
and pairs each of the 8 styles with its unstretched 48 kHz raw Suno V6 master WAV:
  01_starry_night   星夜之兽   BEAST OF STARRY NIGHT
  02_collage        拼贴之兽   BEAST OF COLLAGE
  03_picasso        立体之兽   BEAST OF CUBISM
  04_inkwash        水墨之兽   BEAST OF INK WASH
  05_aero           千禧之兽   BEAST OF AERO
  06_maximalist     极繁之兽   BEAST OF MAXIMALISM
  07_ascii          字符之兽   BEAST OF ASCII
  08_realism        现实之兽   BEAST OF REALISM

Features:
  - Supports both full-length continuous live captures (zero loop seams) AND seamless
    C1 cosine-dissolve temporal loop tiles (zero freeze-frame, zero boundary pop).
  - Minimalist STS2 antique-gold foil opening corner title card (2x supersampled,
    unstroked fill over outer stroke, soft local shadow scrim) fading smoothly out
    after ~6.4s so 96% of every video is 100% pure clean animated art.
  - Pure linear two-pass EBU R128 loudnorm (-15.0 LUFS, TP <= -1.5 dBTP, LRA 11.0),
    verified normalization_type == "linear", 48 kHz stereo AAC-LC 320 kbps.
  - H.264 High@L4.2 BT.709 (tv range), yuv420p, CRF 15, preset medium, aq-mode=3,
    +faststart (moov < mdat), exact frame-aligned duration (AV_DRIFT ~ 0.000s).
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import re
import struct
import subprocess
import time
from dataclasses import dataclass
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

WORKSPACE = Path(__file__).resolve().parents[2]
MOD = WORKSPACE / "STS2_Things"
V111 = WORKSPACE / "STS2-V111"

MASTERS_DIR = MOD / "source_assets/music/imagination_beast/masters"
DEFAULT_RAW_DIR = MOD / "build/imagination-beast-videos/raw_loops"
DEFAULT_OUT_DIR = MOD / "build/imagination-beast-videos"

W, H, FPS = 1920, 1080, 60
TARGET_LUFS = -15.0
TARGET_TP = -1.5
TARGET_LRA = 11.0

# STS2 metallic gold-foil palette (matches v3.0.0 trailer, workshop media & video cover)
GOLD_LIGHT = (255, 245, 202)
GOLD_MID = (242, 200, 96)
GOLD_DEEP = (196, 138, 42)
GOLD_STROKE = (22, 13, 5)
BRASS_LINE = (232, 190, 96)
IVORY_TEXT = (246, 239, 222)
CHAMPAGNE_EN = (240, 226, 190)
DARK_STROKE = (10, 12, 18)


@dataclass(frozen=True)
class StyleSpec:
    index: int
    slug: str
    short_key: str
    master_wav: str
    title_zh: str
    title_en: str
    motif_zh: str
    overlap_sec: float
    tail_fade_sec: float
    title_x: int = 74
    title_bottom_y: int = 1006


STYLES: tuple[StyleSpec, ...] = (
    StyleSpec(1, "01_starry_night", "starry_night", "01_starry_night_master.wav", "星夜之兽", "BEAST OF STARRY NIGHT", "油画星夜", 3.0, 0.30),
    StyleSpec(2, "02_collage",      "collage",      "02_collage_master.wav",      "拼贴之兽", "BEAST OF COLLAGE",      "剪纸拼贴", 1.8, 0.30),
    StyleSpec(3, "03_picasso",      "picasso",      "03_picasso_master.wav",      "立体之兽", "BEAST OF CUBISM",       "立体几何", 1.8, 1.00),
    StyleSpec(4, "04_inkwash",      "inkwash",      "04_inkwash_master.wav",      "水墨之兽", "BEAST OF INK WASH",     "宋元水墨", 3.0, 0.30),
    StyleSpec(5, "05_aero",         "aero",         "05_aero_master.wav",         "千禧之兽", "BEAST OF AERO",         "千禧水光", 3.0, 0.30),
    StyleSpec(6, "06_maximalist",   "maximalist",   "06_maximalist_master.wav",   "极繁之兽", "BEAST OF MAXIMALISM",   "鎏金奇珍", 3.0, 0.30),
    StyleSpec(7, "07_ascii",        "ascii",        "07_ascii_master.wav",        "字符之兽", "BEAST OF ASCII",        "复古终端", 1.8, 0.30, title_x=104, title_bottom_y=986),
    StyleSpec(8, "08_realism",      "realism",      "08_realism_master.wav",      "现实之兽", "BEAST OF REALISM",      "纪实胶片", 3.0, 0.30, title_x=92, title_bottom_y=988),
)


def _find_font(candidates: list[str]) -> str:
    roots = [
        V111 / "fonts",
        WORKSPACE / "STS2-V114.0/fonts",
        WORKSPACE / "STS2-V113.1/fonts",
        MOD / "fonts",
        Path("C:/Windows/Fonts"),
    ]
    for name in candidates:
        for r in roots:
            if not r.exists():
                continue
            direct = r / name
            if direct.is_file():
                return str(direct)
            for hit in r.rglob(name):
                if hit.is_file():
                    return str(hit)
    raise FileNotFoundError(f"Font not found among {candidates}")


FONT_ZH_BOLD = _find_font(["SourceHanSerifSC-Bold.otf", "NotoSerifCJKsc-Bold.otf", "SourceHanSerifCN-Bold.otf"])
FONT_EN_BOLD = _find_font(["spectral_bold.ttf", "kreon_bold.ttf", "Spectral-Bold.ttf"])


def _apply_vertical_gradient(
    mask_l: Image.Image,
    c_top: tuple[int, int, int],
    c_mid: tuple[int, int, int],
    c_bot: tuple[int, int, int],
    mid_pos: float = 0.44,
) -> Image.Image:
    ma = np.asarray(mask_l, dtype=np.uint8)
    h, w = ma.shape
    ys = np.where(ma.max(axis=1) > 10)[0]
    y0 = int(ys[0]) if len(ys) else 0
    y1 = int(ys[-1]) if len(ys) else max(1, h - 1)
    span = max(1.0, float(y1 - y0))
    t = np.clip((np.arange(h, dtype=np.float32) - y0) / span, 0.0, 1.0)
    rgb = np.zeros((h, w, 3), dtype=np.float32)
    ct = np.array(c_top, dtype=np.float32)
    cm = np.array(c_mid, dtype=np.float32)
    cb = np.array(c_bot, dtype=np.float32)
    lo = t <= mid_pos
    hi = ~lo
    if np.any(lo):
        u = (t[lo] / max(1e-4, mid_pos))[:, None]
        rgb[lo] = (ct * (1.0 - u) + cm * u)[:, None, :]
    if np.any(hi):
        u = ((t[hi] - mid_pos) / max(1.0 - mid_pos, 1e-4))[:, None]
        rgb[hi] = (cm * (1.0 - u) + cb * u)[:, None, :]
    out = np.zeros((h, w, 4), dtype=np.uint8)
    out[:, :, :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    out[:, :, 3] = ma
    return Image.fromarray(out, mode="RGBA")


def _render_text_2x(
    text: str,
    size: int,
    *,
    font_path: str,
    tracking: float,
    stroke: float,
    shadow_offset: tuple[int, int],
    shadow_blur: float,
    shadow_alpha: int,
    stroke_rgb: tuple[int, int, int],
    fill_rgb: tuple[int, int, int] | None = None,
    gradient: tuple[tuple[int, int, int], tuple[int, int, int], tuple[int, int, int]] | None = None,
) -> Image.Image:
    """2x supersampled typography: outer stroke is drawn strictly BEHIND pure unstroked fill."""
    ss = 2
    f = ImageFont.truetype(font_path, int(round(size * ss)))
    tr = tracking * ss
    widths = [f.getlength(ch) for ch in text]
    total_w = int(math.ceil(sum(widths) + max(0, len(text) - 1) * tr))
    ascent, descent = f.getmetrics()
    pad = int(math.ceil((stroke + shadow_blur + 10) * ss))
    cw = total_w + pad * 2
    ch_h = ascent + descent + pad * 2

    fill_mask = Image.new("L", (cw, ch_h), 0)
    df = ImageDraw.Draw(fill_mask)
    x = float(pad)
    for ch, gw in zip(text, widths):
        df.text((x, pad), ch, font=f, fill=255)
        x += gw + tr

    out = Image.new("RGBA", (cw, ch_h), (0, 0, 0, 0))

    # Drop shadow
    if shadow_alpha > 0:
        sh_mask = fill_mask
        if stroke > 0:
            st_r = max(1, int(round(stroke * ss)))
            sh_mask = Image.new("L", (cw, ch_h), 0)
            ds = ImageDraw.Draw(sh_mask)
            x = float(pad)
            for ch, gw in zip(text, widths):
                ds.text((x, pad), ch, font=f, fill=255, stroke_width=st_r, stroke_fill=255)
                x += gw + tr
        if shadow_blur > 0:
            sh_mask = sh_mask.filter(ImageFilter.GaussianBlur(radius=shadow_blur * ss))
        sh_arr = (np.asarray(sh_mask, dtype=np.float32) * (shadow_alpha / 255.0)).clip(0, 255).astype(np.uint8)
        sh_layer = Image.new("RGBA", (cw, ch_h), (0, 0, 0, 0))
        sh_layer.putalpha(Image.fromarray(sh_arr, mode="L"))
        out.alpha_composite(sh_layer, (shadow_offset[0] * ss, shadow_offset[1] * ss))

    # Outer stroke BEHIND unstroked fill
    if stroke > 0:
        st_r = max(1, int(round(stroke * ss)))
        st_mask = Image.new("L", (cw, ch_h), 0)
        ds = ImageDraw.Draw(st_mask)
        x = float(pad)
        for ch, gw in zip(text, widths):
            ds.text((x, pad), ch, font=f, fill=255, stroke_width=st_r, stroke_fill=255)
            x += gw + tr
        st_layer = Image.new("RGBA", (cw, ch_h), (*stroke_rgb, 255))
        st_layer.putalpha(st_mask)
        out.alpha_composite(st_layer)

    # Pure unstroked fill on top
    if gradient is not None:
        fill_layer = _apply_vertical_gradient(fill_mask, *gradient, mid_pos=0.45)
    else:
        assert fill_rgb is not None
        fill_layer = Image.new("RGBA", (cw, ch_h), (*fill_rgb, 255))
        fill_layer.putalpha(fill_mask)
    out.alpha_composite(fill_layer)

    # Trim excess transparent margin uniformly after downsampling 2x -> 1x
    down = out.resize((cw // ss, ch_h // ss), Image.Resampling.LANCZOS)
    return down


def _tight_crop_alpha(im: Image.Image, pad: int = 2) -> Image.Image:
    bbox = im.getbbox()
    if bbox is None:
        return im
    x0 = max(0, bbox[0] - pad)
    y0 = max(0, bbox[1] - pad)
    x1 = min(im.width, bbox[2] + pad)
    y1 = min(im.height, bbox[3] + pad)
    return im.crop((x0, y0, x1, y1))


def _draw_diamond(draw: ImageDraw.ImageDraw, cx: float, cy: float, rx: float, ry: float, fill: tuple[int, int, int, int], outline: tuple[int, int, int, int] | None = None) -> None:
    pts = [(cx, cy - ry), (cx + rx, cy), (cx, cy + ry), (cx - rx, cy)]
    draw.polygon(pts, fill=fill, outline=outline)


def build_title_overlay_png(spec: StyleSpec, out_path: Path) -> Path:
    """Render a full 1920x1080 transparent RGBA PNG containing only the minimalist corner gold title."""
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    # Kicker row: 尖塔：琐事  ◆  想象之兽  ◆  01 / 08 (with crisp vector antique-gold diamonds!)
    k_parts = [
        _tight_crop_alpha(_render_text_2x(
            "尖塔：琐事", 17, font_path=FONT_ZH_BOLD, tracking=1.6, stroke=1.5,
            shadow_offset=(0, 2), shadow_blur=3.0, shadow_alpha=215,
            stroke_rgb=DARK_STROKE, fill_rgb=IVORY_TEXT,
        )),
        _tight_crop_alpha(_render_text_2x(
            "想象之兽", 17, font_path=FONT_ZH_BOLD, tracking=1.6, stroke=1.5,
            shadow_offset=(0, 2), shadow_blur=3.0, shadow_alpha=215,
            stroke_rgb=DARK_STROKE, fill_rgb=IVORY_TEXT,
        )),
        _tight_crop_alpha(_render_text_2x(
            spec.motif_zh, 17, font_path=FONT_ZH_BOLD, tracking=1.4, stroke=1.5,
            shadow_offset=(0, 2), shadow_blur=3.0, shadow_alpha=215,
            stroke_rgb=DARK_STROKE, fill_rgb=GOLD_LIGHT,
        )),
    ]
    k_gap = 14
    dia_w = 9
    k_h = max(p.height for p in k_parts)
    k_w = sum(p.width for p in k_parts) + 2 * (k_gap * 2 + dia_w)
    kicker_im = Image.new("RGBA", (k_w + 4, k_h + 4), (0, 0, 0, 0))
    kd = ImageDraw.Draw(kicker_im)
    kx = 2
    cy = kicker_im.height * 0.48
    for i, part in enumerate(k_parts):
        py = int(round((kicker_im.height - part.height) * 0.5))
        kicker_im.alpha_composite(part, (kx, py))
        kx += part.width
        if i < len(k_parts) - 1:
            dcx = kx + k_gap + dia_w * 0.5
            _draw_diamond(kd, dcx, cy + 1.0, 5.2, 5.2, (0, 0, 0, 170))
            _draw_diamond(kd, dcx, cy, 4.4, 4.4, (*GOLD_MID, 255), outline=(*GOLD_STROKE, 230))
            _draw_diamond(kd, dcx, cy - 0.6, 2.0, 2.0, (*GOLD_LIGHT, 255))
            kx += k_gap * 2 + dia_w

    # Main metallic gold-foil ZHS title
    title_im = _tight_crop_alpha(_render_text_2x(
        spec.title_zh, 54, font_path=FONT_ZH_BOLD, tracking=4.0, stroke=2.5,
        shadow_offset=(0, 3), shadow_blur=5.0, shadow_alpha=230,
        stroke_rgb=GOLD_STROKE, gradient=(GOLD_LIGHT, GOLD_MID, GOLD_DEEP),
    ))

    # Crisp uppercase EN subtitle + track numeral
    sub_im = _tight_crop_alpha(_render_text_2x(
        f"{spec.index:02d}  /  {spec.title_en}", 18, font_path=FONT_EN_BOLD, tracking=2.3, stroke=1.5,
        shadow_offset=(0, 2), shadow_blur=3.5, shadow_alpha=220,
        stroke_rgb=DARK_STROKE, fill_rgb=CHAMPAGNE_EN,
    ))

    content_w = max(kicker_im.width, title_im.width, sub_im.width)
    rule_w = max(content_w + 54, 420)

    # Vertical stack anchored to bottom-left corner
    y_sub = spec.title_bottom_y - sub_im.height
    y_title = y_sub - 10 - title_im.height
    y_rule = y_title - 12
    y_kicker = y_rule - 12 - kicker_im.height
    x0 = spec.title_x

    # Soft localized ambient obsidian shadow scrim (ZERO rectangular patch seam even on pure paper!)
    sx0 = 0
    sy0 = max(0, y_kicker - 140)
    sx1 = min(W, x0 + rule_w + 360)
    sy1 = H
    yy, xx = np.mgrid[sy0:sy1, sx0:sx1].astype(np.float32)
    cx_s = x0 + content_w * 0.42
    cy_s = (y_kicker + spec.title_bottom_y) * 0.52
    rx_s = (content_w * 0.62) + 110.0
    ry_s = (spec.title_bottom_y - y_kicker) * 0.72 + 48.0
    dx = (xx - cx_s) / rx_s
    dy = (yy - cy_s) / ry_s
    # Smooth C2 radial envelope that hits exact 0.0 inside dist = 2.0 (never clips at patch edge)
    r_norm = np.sqrt(dx * dx + dy * dy)
    gauss = np.exp(-1.95 * (r_norm * r_norm))
    taper = np.clip((2.05 - r_norm) / 0.55, 0.0, 1.0)
    taper = taper * taper * (3.0 - 2.0 * taper)
    # Also smoothly taper top/right patch borders just in case
    top_t = np.clip((yy - sy0) / 48.0, 0.0, 1.0)
    right_t = np.clip((sx1 - 1 - xx) / 64.0, 0.0, 1.0)
    scrim_a = (118.0 * gauss * taper * top_t * right_t).clip(0, 130).astype(np.uint8)
    scrim_patch = np.zeros((sy1 - sy0, sx1 - sx0, 4), dtype=np.uint8)
    scrim_patch[:, :, 0] = 7
    scrim_patch[:, :, 1] = 8
    scrim_patch[:, :, 2] = 12
    scrim_patch[:, :, 3] = scrim_a
    canvas.alpha_composite(Image.fromarray(scrim_patch, mode="RGBA"), (sx0, sy0))

    # Left vertical delicate gold accent bar alongside title block
    bar_x = x0 - 20
    bar_y0 = y_kicker + 4
    bar_y1 = spec.title_bottom_y - 4
    bar_h = max(10, bar_y1 - bar_y0)
    bar_arr = np.zeros((bar_h + 12, 14, 4), dtype=np.uint8)
    by = np.linspace(-1.0, 1.0, bar_h, dtype=np.float32)
    ba = np.clip(1.0 - (np.abs(by) ** 2.6), 0.0, 1.0)
    # Dark shadow behind bar
    bar_arr[6:6 + bar_h, 5:10, 3] = (ba * 145.0)[:, None].astype(np.uint8)
    # Warm gold 2px vertical line
    for col, mult in ((6, 0.85), (7, 1.0)):
        bar_arr[6:6 + bar_h, col, 0] = GOLD_MID[0]
        bar_arr[6:6 + bar_h, col, 1] = GOLD_MID[1]
        bar_arr[6:6 + bar_h, col, 2] = GOLD_MID[2]
        bar_arr[6:6 + bar_h, col, 3] = (ba * 235.0 * mult).astype(np.uint8)
    canvas.alpha_composite(Image.fromarray(bar_arr, mode="RGBA"), (bar_x - 6, bar_y0 - 6))

    # Horizontal tapering antique-gold hairline rule + diamond finial
    rule_arr = np.zeros((16, rule_w + 16, 4), dtype=np.uint8)
    rx = np.linspace(0.0, 1.0, rule_w, dtype=np.float32)
    ra = np.clip((1.0 - rx) ** 1.45, 0.0, 1.0)
    # Shadow line beneath rule
    rule_arr[8:11, 8:8 + rule_w, 3] = (ra * 150.0)[None, :].astype(np.uint8)
    # Gold 2px hairline
    rule_arr[6, 8:8 + rule_w, :3] = GOLD_LIGHT
    rule_arr[6, 8:8 + rule_w, 3] = (ra * 230.0).astype(np.uint8)
    rule_arr[7, 8:8 + rule_w, :3] = GOLD_DEEP
    rule_arr[7, 8:8 + rule_w, 3] = (ra * 220.0).astype(np.uint8)
    rule_im = Image.fromarray(rule_arr, mode="RGBA")
    rd = ImageDraw.Draw(rule_im)
    _draw_diamond(rd, 8.0, 7.5, 4.8, 4.8, (0, 0, 0, 175))
    _draw_diamond(rd, 8.0, 6.5, 4.0, 4.0, (*GOLD_MID, 255), outline=(*GOLD_STROKE, 230))
    _draw_diamond(rd, 8.0, 6.0, 1.7, 1.7, (*GOLD_LIGHT, 255))
    canvas.alpha_composite(rule_im, (x0 - 8, y_rule - 7))

    # Text rows
    canvas.alpha_composite(kicker_im, (x0, y_kicker))
    canvas.alpha_composite(title_im, (x0 - 2, y_title))
    canvas.alpha_composite(sub_im, (x0 + 2, y_sub))

    out_path.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(out_path, optimize=True)
    return out_path


def ffprobe_json(path: Path) -> dict:
    cmd = [
        "ffprobe", "-v", "error",
        "-show_format", "-show_streams",
        "-of", "json", str(path),
    ]
    res = subprocess.run(cmd, capture_output=True, text=True, check=True)
    return json.loads(res.stdout)


def mp4_atom_offsets(path: Path) -> dict[str, int]:
    offsets: dict[str, int] = {}
    size_total = path.stat().st_size
    with path.open("rb") as f:
        pos = 0
        while pos + 8 <= size_total:
            f.seek(pos)
            hdr = f.read(8)
            if len(hdr) < 8:
                break
            sz, atom = struct.unpack(">I4s", hdr)
            name = atom.decode("latin1", errors="replace")
            if name in ("ftyp", "moov", "mdat", "free") and name not in offsets:
                offsets[name] = pos
            if sz == 1:
                ext = f.read(8)
                if len(ext) < 8:
                    break
                sz = struct.unpack(">Q", ext)[0]
            elif sz == 0:
                break
            if sz < 8:
                break
            pos += sz
    return offsets


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest().upper()


def _parse_loudnorm_json(stderr_text: str) -> dict[str, str]:
    matches = re.findall(r"\{[^{}]*\"input_i\"[^{}]*\}", stderr_text, flags=re.DOTALL)
    if not matches:
        raise RuntimeError(f"Could not parse loudnorm JSON from ffmpeg stderr:\n{stderr_text[-1200:]}")
    return json.loads(matches[-1])


def master_audio_linear(
    src_wav: Path,
    out_wav: Path,
    tail_fade_sec: float,
    end_pad_sec: float = 0.25,
) -> tuple[dict, float]:
    """Two-pass pure linear EBU R128 loudnorm (-15.0 LUFS, TP <= -1.5 dBTP) at native 48 kHz / 24-bit."""
    info = ffprobe_json(src_wav)
    raw_dur = float(info["format"]["duration"])
    fade_start = max(0.0, raw_dur - tail_fade_sec)
    # Round final target duration up to exact 1/60s video frame boundary
    total_frames = math.ceil((raw_dur + end_pad_sec) * FPS)
    target_dur = total_frames / FPS

    pre_chain = (
        f"afade=t=in:st=0:d=0.012:curve=qsin,"
        f"afade=t=out:st={fade_start:.6f}:d={tail_fade_sec:.6f}:curve=hsin"
    )
    # Pass 1: measure
    p1 = subprocess.run(
        [
            "ffmpeg", "-hide_banner", "-nostats", "-i", str(src_wav),
            "-af", f"{pre_chain},loudnorm=I={TARGET_LUFS}:TP={TARGET_TP}:LRA={TARGET_LRA}:print_format=json",
            "-f", "null", "-",
        ],
        capture_output=True, text=True, check=True,
    )
    m1 = _parse_loudnorm_json(p1.stderr)

    # Pass 2: pure linear gain application + exact 48 kHz silence pad to frame boundary
    ln2 = (
        f"loudnorm=I={TARGET_LUFS}:TP={TARGET_TP}:LRA={TARGET_LRA}:linear=true:"
        f"measured_I={m1['input_i']}:measured_TP={m1['input_tp']}:"
        f"measured_LRA={m1['input_lra']}:measured_thresh={m1['input_thresh']}:"
        f"offset={m1['target_offset']}:print_format=json"
    )
    full_chain = f"{pre_chain},{ln2},aresample=48000,apad=whole_dur={target_dur:.6f},atrim=0:{target_dur:.6f}"
    out_wav.parent.mkdir(parents=True, exist_ok=True)
    p2 = subprocess.run(
        [
            "ffmpeg", "-y", "-hide_banner", "-nostats", "-i", str(src_wav),
            "-af", full_chain,
            "-c:a", "pcm_s24le", "-ar", "48000", "-ac", "2",
            str(out_wav),
        ],
        capture_output=True, text=True, check=True,
    )
    m2 = _parse_loudnorm_json(p2.stderr)
    norm_type = m2.get("normalization_type", "unknown")
    if norm_type != "linear":
        raise RuntimeError(f"Expected pure linear loudnorm for {src_wav.name}, got {norm_type!r}: {m2}")

    return {
        "raw_duration_s": round(raw_dur, 6),
        "target_duration_s": round(target_dur, 6),
        "target_frames": total_frames,
        "input_i_lufs": float(m1["input_i"]),
        "input_tp_dbtp": float(m1["input_tp"]),
        "input_lra_lu": float(m1["input_lra"]),
        "output_i_lufs": float(m2["output_i"]),
        "output_tp_dbtp": float(m2["output_tp"]),
        "output_lra_lu": float(m2["output_lra"]),
        "linear_offset_db": float(m1["target_offset"]),
        "normalization_type": norm_type,
    }, target_dur


def measure_ebur128(path: Path) -> dict[str, float]:
    res = subprocess.run(
        [
            "ffmpeg", "-hide_banner", "-nostats", "-i", str(path),
            "-vn", "-af", "ebur128=peak=true", "-f", "null", "-",
        ],
        capture_output=True, text=True, check=True,
    )
    txt = res.stderr
    m_i = re.findall(r"^\s*I:\s*([-\d.]+)\s*LUFS", txt, flags=re.MULTILINE)
    m_lra = re.findall(r"^\s*LRA:\s*([-\d.]+)\s*LU", txt, flags=re.MULTILINE)
    m_tp = re.findall(r"^\s*Peak:\s*([-\d.]+)\s*dBFS", txt, flags=re.MULTILINE)
    return {
        "integrated_lufs": float(m_i[-1]) if m_i else float("nan"),
        "lra_lu": float(m_lra[-1]) if m_lra else float("nan"),
        "true_peak_dbtp": float(m_tp[-1]) if m_tp else float("nan"),
    }


def _stream_raw_rgb24(video_path: Path) -> subprocess.Popen:
    return subprocess.Popen(
        [
            "ffmpeg", "-hide_banner", "-v", "error",
            "-i", str(video_path),
            "-f", "rawvideo", "-pix_fmt", "rgb24",
            "pipe:1",
        ],
        stdout=subprocess.PIPE,
    )


def build_seamless_tile_mp4(raw_mp4: Path, tile_mp4: Path, overlap_sec: float, crf: int = 10) -> tuple[int, int]:
    """Create a mathematically seamless loop tile [0..C) from raw [0..C+O) using C1 cosine crossfade.

    tile[0..O) = (1 - w)*raw[C..C+O) + w*raw[0..O),  w = 0.5 - 0.5*cos(pi*(i+0.5)/O)
    tile[O..C) = raw[O..C)
    Boundary continuity:
      tile[C-1] -> tile[0]  ==  raw[C-1] -> raw[C]  (exact native adjacent 1/60s step!)
      tile[O-1] -> tile[O]  ==  raw[O-1] -> raw[O]  (exact native adjacent 1/60s step!)
    Returns (cycle_frames, overlap_frames).
    """
    info = ffprobe_json(raw_mp4)
    vstream = next(s for s in info["streams"] if s["codec_type"] == "video")
    n_raw = int(vstream.get("nb_frames") or round(float(info["format"]["duration"]) * FPS))
    o_frames = max(12, int(round(overlap_sec * FPS)))
    c_frames = n_raw - o_frames
    if c_frames <= o_frames:
        raise ValueError(f"Raw clip {raw_mp4.name} too short ({n_raw}f) for overlap {o_frames}f.")

    # Use FFmpeg's exact C1 cosine blend (`blend` expr with frame index N) in fast lossless-tier yuv420p:
    #   head = [0..o_frames-1], body = [o_frames..c_frames-1], tail = [c_frames..n_raw-1]
    #   seam[N] = tail*(0.5+0.5*cos(PI*(N+0.5)/O)) + head*(0.5-0.5*cos(PI*(N+0.5)/O))
    blend_expr = f"A*(0.5+0.5*cos(PI*(N+0.5)/{o_frames}))+B*(0.5-0.5*cos(PI*(N+0.5)/{o_frames}))"
    fc = (
        f"[0:v]split=3[v0][v1][v2];"
        f"[v0]trim=start_frame=0:end_frame={o_frames},setpts=PTS-STARTPTS[head];"
        f"[v1]trim=start_frame={o_frames}:end_frame={c_frames},setpts=PTS-STARTPTS[body];"
        f"[v2]trim=start_frame={c_frames}:end_frame={n_raw},setpts=PTS-STARTPTS[tail];"
        f"[tail][head]blend=all_expr='{blend_expr}'[seam];"
        f"[seam][body]concat=n=2:v=1:a=0,fps={FPS},format=yuv420p[out]"
    )
    tile_mp4.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(
        [
            "ffmpeg", "-y", "-hide_banner", "-v", "warning",
            "-i", str(raw_mp4),
            "-filter_complex", fc,
            "-map", "[out]",
            "-c:v", "libx264", "-preset", "fast", "-crf", str(crf),
            "-profile:v", "high", "-level:v", "4.2",
            "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709", "-color_range", "tv",
            "-x264-params", "aq-mode=3:colorprim=bt709:transfer=bt709:colormatrix=bt709",
            str(tile_mp4),
        ],
        check=True,
    )
    return c_frames, o_frames


def render_final_video(
    spec: StyleSpec,
    raw_mp4: Path,
    audio_wav: Path,
    title_png: Path | None,
    out_mp4: Path,
    work_dir: Path,
    target_dur: float,
    target_frames: int,
    *,
    crf: int = 15,
    preset: str = "medium",
    fade_in_sec: float = 0.75,
    fade_out_sec: float = 2.00,
) -> dict:
    info = ffprobe_json(raw_mp4)
    vstream = next(s for s in info["streams"] if s["codec_type"] == "video")
    n_raw = int(vstream.get("nb_frames") or round(float(info["format"]["duration"]) * FPS))

    out_mp4.parent.mkdir(parents=True, exist_ok=True)
    fade_out_start = max(0.0, target_dur - fade_out_sec)

    title_inputs: list[str] = []
    if title_png is not None:
        title_inputs = ["-loop", "1", "-framerate", str(FPS), "-t", "7.0", "-i", str(title_png)]

    if n_raw >= target_frames:
        # Mode A: Continuous full-length live capture — zero loop seams!
        mode = "continuous_full_live"
        cycle_frames = target_frames
        overlap_frames = 0
        seam_times: list[float] = []
        cmd = ["ffmpeg", "-y", "-hide_banner", "-v", "warning", "-i", str(raw_mp4), "-i", str(audio_wav)]
        cmd += title_inputs
        base_v = f"[0:v]trim=start_frame=0:end_frame={target_frames},setpts=N/({FPS}*TB),format=yuv420p"
        if title_png is not None:
            fc = (
                f"{base_v}[bg];"
                f"[2:v]format=rgba,fade=t=in:st=0.90:d=0.85:alpha=1,fade=t=out:st=5.20:d=1.20:alpha=1,"
                f"scale=out_color_matrix=bt709:out_range=tv,format=yuva420p[ttl];"
                f"[bg][ttl]overlay=0:0:eof_action=pass:shortest=0:format=yuv420,"
                f"fade=t=in:st=0:d={fade_in_sec:.3f},fade=t=out:st={fade_out_start:.3f}:d={fade_out_sec:.3f},"
                f"format=yuv420p[vout]"
            )
        else:
            fc = (
                f"{base_v},"
                f"fade=t=in:st=0:d={fade_in_sec:.3f},fade=t=out:st={fade_out_start:.3f}:d={fade_out_sec:.3f},"
                f"format=yuv420p[vout]"
            )
        audio_map = "1:a:0"
    else:
        # Mode B: Pure opening cycle raw[0..C) + N repetitions of C1 cosine seamless tile[0..C)
        mode = "seamless_cosine_loop"
        tile_mp4 = work_dir / f"{spec.slug}_tile.mp4"
        cycle_frames, overlap_frames = build_seamless_tile_mp4(raw_mp4, tile_mp4, spec.overlap_sec, crf=10)
        rem_frames = target_frames - cycle_frames
        n_tiles = math.ceil(rem_frames / cycle_frames)
        seam_times = [round((k * cycle_frames) / FPS, 3) for k in range(1, n_tiles + 1) if k * cycle_frames < target_frames]

        cmd = [
            "ffmpeg", "-y", "-hide_banner", "-v", "warning",
            "-i", str(raw_mp4),
            "-stream_loop", str(max(0, n_tiles - 1)), "-i", str(tile_mp4),
            "-i", str(audio_wav),
        ]
        cmd += title_inputs
        base_v = (
            f"[0:v]trim=start_frame=0:end_frame={cycle_frames},setpts=N/({FPS}*TB)[first];"
            f"[1:v]trim=start_frame=0:end_frame={rem_frames},setpts=N/({FPS}*TB)[rest];"
            f"[first][rest]concat=n=2:v=1:a=0,setpts=N/({FPS}*TB),format=yuv420p"
        )
        if title_png is not None:
            fc = (
                f"{base_v}[bg];"
                f"[3:v]format=rgba,fade=t=in:st=0.90:d=0.85:alpha=1,fade=t=out:st=5.20:d=1.20:alpha=1,"
                f"scale=out_color_matrix=bt709:out_range=tv,format=yuva420p[ttl];"
                f"[bg][ttl]overlay=0:0:eof_action=pass:shortest=0:format=yuv420,"
                f"fade=t=in:st=0:d={fade_in_sec:.3f},fade=t=out:st={fade_out_start:.3f}:d={fade_out_sec:.3f},"
                f"format=yuv420p[vout]"
            )
        else:
            fc = (
                f"{base_v},"
                f"fade=t=in:st=0:d={fade_in_sec:.3f},fade=t=out:st={fade_out_start:.3f}:d={fade_out_sec:.3f},"
                f"format=yuv420p[vout]"
            )
        audio_map = "2:a:0"

    cmd += [
        "-filter_complex", fc,
        "-map", "[vout]",
        "-map", audio_map,
        "-c:v", "libx264", "-preset", preset, "-crf", str(crf),
        "-profile:v", "high", "-level:v", "4.2",
        "-pix_fmt", "yuv420p",
        "-r", str(FPS),
        "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709", "-color_range", "tv",
        "-x264-params", "aq-mode=3:aq-strength=1.0:deblock=-1,-1:bframes=4:ref=4:psy-rd=1.0,0.15:colorprim=bt709:transfer=bt709:colormatrix=bt709",
        "-c:a", "aac", "-b:a", "320k", "-ar", "48000", "-ac", "2",
        "-t", f"{target_dur:.6f}",
        "-movflags", "+faststart",
        str(out_mp4),
    ]
    subprocess.run(cmd, check=True)
    return {
        "loop_mode": mode,
        "raw_frames": n_raw,
        "cycle_frames": cycle_frames,
        "overlap_frames": overlap_frames,
        "overlap_sec": round(overlap_frames / FPS, 3),
        "seam_start_times_s": seam_times,
    }


def main() -> None:
    ap = argparse.ArgumentParser(description="Build 8 Imagination Beast style background music videos.")
    ap.add_argument("--raw-dir", type=Path, default=DEFAULT_RAW_DIR)
    ap.add_argument("--out-dir", type=Path, default=DEFAULT_OUT_DIR)
    ap.add_argument("--only", type=str, default="", help="Comma-separated slugs or short keys")
    ap.add_argument("--crf", type=int, default=15)
    ap.add_argument("--preset", type=str, default="medium")
    ap.add_argument("--no-title", action="store_true")
    ap.add_argument("--keep-work", action="store_true", help="Keep intermediate mastered WAVs and loop tiles")
    args = ap.parse_args()

    only_set = {s.strip().lower() for s in args.only.split(",") if s.strip()} if args.only else None
    selected = [
        sp for sp in STYLES
        if only_set is None or sp.short_key in only_set or sp.slug in only_set or f"{sp.index:02d}" in only_set
    ]
    if not selected:
        raise SystemExit(f"No styles matched --only={args.only!r}")

    out_dir: Path = args.out_dir.resolve()
    raw_dir: Path = args.raw_dir.resolve()
    work_dir = out_dir / "_work"
    titles_dir = out_dir / "title_overlays"
    out_dir.mkdir(parents=True, exist_ok=True)
    work_dir.mkdir(parents=True, exist_ok=True)
    if not args.no_title:
        titles_dir.mkdir(parents=True, exist_ok=True)

    manifest_path = out_dir / "manifest_imagination_beast_videos.json"
    existing_items: dict[str, dict] = {}
    if manifest_path.is_file():
        try:
            prev = json.loads(manifest_path.read_text(encoding="utf-8"))
            for item in prev.get("videos", []):
                existing_items[item["slug"]] = item
        except Exception:
            pass

    t_all = time.perf_counter()
    for sp in selected:
        t0 = time.perf_counter()
        raw_mp4 = raw_dir / f"{sp.slug}_raw_1080p60.mp4"
        src_wav = MASTERS_DIR / sp.master_wav
        if not raw_mp4.is_file():
            raise FileNotFoundError(f"Missing raw background clip: {raw_mp4}")
        if not src_wav.is_file():
            raise FileNotFoundError(f"Missing raw Suno master WAV: {src_wav}")

        print(f"\n[{sp.index}/8] {sp.slug} ({sp.title_zh} / {sp.title_en})")
        mastered_wav = work_dir / f"{sp.slug}_master_48k24.wav"
        audio_meta, target_dur = master_audio_linear(src_wav, mastered_wav, sp.tail_fade_sec)
        print(
            f"  audio: {audio_meta['raw_duration_s']:.3f}s -> {target_dur:.3f}s ({audio_meta['target_frames']}f) | "
            f"{audio_meta['input_i_lufs']:.2f} -> {audio_meta['output_i_lufs']:.2f} LUFS "
            f"(TP {audio_meta['output_tp_dbtp']:.2f} dBTP, offset {audio_meta['linear_offset_db']:+.2f} dB, {audio_meta['normalization_type']})"
        )

        title_png: Path | None = None
        if not args.no_title:
            title_png = build_title_overlay_png(sp, titles_dir / f"{sp.slug}_title.png")

        out_mp4 = out_dir / f"{sp.slug}_1080p60.mp4"
        loop_meta = render_final_video(
            sp, raw_mp4, mastered_wav, title_png, out_mp4, work_dir,
            target_dur, audio_meta["target_frames"],
            crf=args.crf, preset=args.preset,
        )

        # Verify output MP4 thoroughly
        probe = ffprobe_json(out_mp4)
        vs = next(s for s in probe["streams"] if s["codec_type"] == "video")
        aus = next(s for s in probe["streams"] if s["codec_type"] == "audio")
        v_dur = float(vs.get("duration", probe["format"]["duration"]))
        a_dur = float(aus.get("duration", probe["format"]["duration"]))
        av_drift = abs(v_dur - a_dur)
        atoms = mp4_atom_offsets(out_mp4)
        ebur = measure_ebur128(out_mp4)
        size_b = out_mp4.stat().st_size
        digest = sha256_file(out_mp4)
        elapsed = time.perf_counter() - t0

        faststart_ok = ("moov" in atoms and "mdat" in atoms and atoms["moov"] < atoms["mdat"])
        print(
            f"  video: {size_b / 1048576:.2f} MiB | {vs['width']}x{vs['height']}@{vs['r_frame_rate']} "
            f"{vs.get('color_space','?')} | {vs.get('nb_frames','?')}f | drift={av_drift:.6f}s | "
            f"faststart={faststart_ok} (moov@{atoms.get('moov')} mdat@{atoms.get('mdat')}) | "
            f"AAC I={ebur['integrated_lufs']:.2f} LUFS TP={ebur['true_peak_dbtp']:.2f} dBTP | {elapsed:.1f}s"
        )

        existing_items[sp.slug] = {
            "index": sp.index,
            "slug": sp.slug,
            "title_zh": sp.title_zh,
            "title_en": sp.title_en,
            "motif_zh": sp.motif_zh,
            "file": out_mp4.name,
            "path": str(out_mp4),
            "source_wav": sp.master_wav,
            "size_bytes": size_b,
            "size_mib": round(size_b / 1048576.0, 2),
            "sha256": digest,
            "width": int(vs["width"]),
            "height": int(vs["height"]),
            "fps": vs["r_frame_rate"],
            "pix_fmt": vs["pix_fmt"],
            "color_space": vs.get("color_space"),
            "color_primaries": vs.get("color_primaries"),
            "color_transfer": vs.get("color_transfer"),
            "video_frames": int(vs.get("nb_frames") or 0),
            "video_duration_s": round(v_dur, 6),
            "audio_duration_s": round(a_dur, 6),
            "av_drift_s": round(av_drift, 6),
            "video_bitrate_kbps": round(int(vs.get("bit_rate", 0)) / 1000.0, 1),
            "audio_bitrate_kbps": round(int(aus.get("bit_rate", 0)) / 1000.0, 1),
            "audio_sample_rate": int(aus.get("sample_rate", 0)),
            "faststart_ok": faststart_ok,
            "atoms": atoms,
            "audio_mastering": audio_meta,
            "final_aac_ebur128": ebur,
            "loop": loop_meta,
            "title_overlay": None if title_png is None else title_png.name,
            "crf": args.crf,
            "preset": args.preset,
        }

        if not args.keep_work:
            mastered_wav.unlink(missing_ok=True)
            tile_p = work_dir / f"{sp.slug}_tile.mp4"
            tile_p.unlink(missing_ok=True)

    ordered = [existing_items[sp.slug] for sp in STYLES if sp.slug in existing_items]
    total_mib = round(sum(v["size_bytes"] for v in ordered) / 1048576.0, 2)
    manifest = {
        "schema": "sts2_things_imagination_beast_videos_v1",
        "generated_at_epoch": int(time.time()),
        "target_lufs": TARGET_LUFS,
        "target_tp_dbtp": TARGET_TP,
        "crf": args.crf,
        "preset": args.preset,
        "count": len(ordered),
        "total_size_mib": total_mib,
        "videos": ordered,
    }
    manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    if not args.keep_work and work_dir.exists() and not any(work_dir.iterdir()):
        work_dir.rmdir()
    print(f"\n[DONE] Built {len(selected)} video(s) ({len(ordered)} total in manifest, {total_mib:.2f} MiB) in {time.perf_counter() - t_all:.1f}s -> {manifest_path}")


if __name__ == "__main__":
    main()
